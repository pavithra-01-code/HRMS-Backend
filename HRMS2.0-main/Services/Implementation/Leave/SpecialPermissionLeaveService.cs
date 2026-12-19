#nullable enable
using System.Data;
using System.Text;
using System.Text.Json;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Leave;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Leave;

public sealed class SpecialPermissionLeaveService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IActivityLogger activityLogger) : ISpecialPermissionLeaveService
{
    static readonly string[] InitialLeaderSearchNames =
    [
        "Pavithra",
        "Dhanajeyan",
        "Sankaraman",
        "Anand",
        "Hari Prakash",
        "Jagadeesh"
    ];

    public async Task<SplPolicyDto> GetPolicyAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        RequireConfigViewer();
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);
        return await MapPolicyAsync(policy, cancellationToken);
    }

    public async Task<SplPolicyDto> SavePolicyAsync(SaveSplPolicyDto dto, CancellationToken cancellationToken)
    {
        RequirePolicyManager();
        var companyId = RequireCompanyId();
        var year = dto.LeaveYear > 2000 ? dto.LeaveYear : (short)DateTime.Today.Year;

        if (string.IsNullOrWhiteSpace(dto.LeaveName))
            throw new ProfileRuleException("Leave Name is required.");
        if (string.IsNullOrWhiteSpace(dto.LeaveCode))
            throw new ProfileRuleException("Leave Code is required.");
        if (dto.EffectiveTo is DateOnly effTo && effTo < dto.EffectiveFrom)
            throw new ProfileRuleException("Effective To cannot be earlier than Effective From.");
        if (dto.MinTransferableUnit <= 0m)
            throw new ProfileRuleException("Minimum transferable unit must be greater than zero.");

        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);
        var oldJson = JsonSerializer.Serialize(policy);

        long? branchId = null;
        if (dto.BranchId is Guid bPub)
        {
            branchId = await db.Branches.AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.PublicId == bPub && !b.IsDeleted)
                .Select(b => (long?)b.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        string? deptIdsCsv = null;
        if (dto.AllowedRecipientDepartmentIds is { Count: > 0 })
        {
            var ids = await db.Departments.AsNoTracking()
                .Where(d => d.CompanyId == companyId && dto.AllowedRecipientDepartmentIds.Contains(d.PublicId) && !d.IsDeleted)
                .Select(d => d.Id)
                .ToListAsync(cancellationToken);
            deptIdsCsv = ids.Count > 0 ? string.Join(',', ids) : null;
        }

        policy.BranchId = branchId;
        policy.IsEnabled = dto.IsEnabled;
        policy.LeaveName = dto.LeaveName.Trim();
        policy.LeaveCode = dto.LeaveCode.Trim().ToUpperInvariant();
        policy.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        policy.Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim();
        policy.EffectiveFrom = dto.EffectiveFrom;
        policy.EffectiveTo = dto.EffectiveTo;
        policy.LeaveYear = year;
        policy.ApplicableCategoriesCsv = JoinCsv(dto.ApplicableCategories);
        policy.EnableSalaryStructureEligibility = dto.EnableSalaryStructureEligibility;
        policy.EnableManualLeaderEligibility = dto.EnableManualLeaderEligibility;
        policy.EnableAutoEligibilityValidation = dto.EnableAutoEligibilityValidation;
        policy.AllowHrEligibilityOverride = dto.AllowHrEligibilityOverride;
        policy.EntitlementMethod = NormalizeOption(dto.EntitlementMethod, ["Fixed", "Individual", "Manual"], "Individual");
        policy.FixedEntitlementDays = dto.FixedEntitlementDays;
        policy.RenewalFrequency = NormalizeOption(dto.RenewalFrequency, ["Annual", "None", "Custom"], "Annual");
        policy.AnnualRenewalEnabled = dto.AnnualRenewalEnabled;
        policy.EntitlementEffectiveDate = dto.EntitlementEffectiveDate;
        policy.EntitlementExpiryDate = dto.EntitlementExpiryDate;
        policy.CarryForwardEnabled = dto.CarryForwardEnabled;
        policy.MaxCarryForwardDays = dto.MaxCarryForwardDays;
        policy.ExpiryHandling = NormalizeOption(dto.ExpiryHandling, ["Lapse", "CarryForwardWithCap"], "Lapse");
        policy.MaxEntitlementDays = dto.MaxEntitlementDays;
        policy.AllowAdditionalGrants = dto.AllowAdditionalGrants;
        policy.AllowNegativeBalance = dto.AllowNegativeBalance;
        policy.TransfersEnabled = dto.TransfersEnabled;
        policy.AllowTransferToAnyActiveEmployee = dto.AllowTransferToAnyActiveEmployee;
        policy.AllowedRecipientDepartmentIdsCsv = deptIdsCsv;
        policy.AllowedRecipientCategoriesCsv = JoinCsv(dto.AllowedRecipientCategories);
        policy.AllowMultipleTransfers = dto.AllowMultipleTransfers;
        policy.MaxDaysPerTransfer = dto.MaxDaysPerTransfer;
        policy.MaxCumulativeDaysPerRecipient = dto.MaxCumulativeDaysPerRecipient;
        policy.AllowPartialDayTransfer = dto.AllowPartialDayTransfer;
        policy.MinTransferableUnit = dto.MinTransferableUnit;
        policy.RequireTransferReason = dto.RequireTransferReason;
        policy.RequireTransferRemarks = dto.RequireTransferRemarks;
        policy.RequireTransferApproval = dto.RequireTransferApproval;
        policy.AllowTransferCancellation = dto.AllowTransferCancellation;
        policy.AllowTransferReversal = dto.AllowTransferReversal;
        policy.AllowSelfTransfer = dto.AllowSelfTransfer;
        policy.AllowRecipientRedistribution = dto.AllowRecipientRedistribution;
        policy.TransferApprovalMode = NormalizeOption(dto.TransferApprovalMode, ["NoApproval", "HrOrSuperAdmin", "ConfiguredHierarchy"], dto.RequireTransferApproval ? "HrOrSuperAdmin" : "NoApproval");
        policy.LeaveApplicationApprovalMode = NormalizeOption(dto.LeaveApplicationApprovalMode, ["ExistingWorkflow", "GrantingLeader", "HrOrSuperAdmin", "ConfiguredHierarchy"], "ExistingWorkflow");
        policy.ConfigurationVersion += 1;
        policy.ModifiedDate = DateTime.UtcNow;
        policy.ModifiedBy = currentUser.UserId;

        await EnsureSplLeaveTypeAsync(policy, cancellationToken);

        // Sync eligible salary structures
        var existingSal = await db.SplPolicySalaryStructures
            .Where(x => x.CompanyId == companyId && x.PolicyId == policy.Id && !x.IsDeleted)
            .ToListAsync(cancellationToken);

        var requestedSalIds = dto.EligibleSalaryStructureIds is { Count: > 0 }
            ? await db.SalaryStructures.AsNoTracking()
                .Where(s => s.CompanyId == companyId && dto.EligibleSalaryStructureIds.Contains(s.PublicId) && !s.IsDeleted)
                .Select(s => s.Id)
                .ToListAsync(cancellationToken)
            : [];

        foreach (var row in existingSal.Where(x => !requestedSalIds.Contains(x.SalaryStructureId)))
            row.IsDeleted = true;

        var existingSet = existingSal.Where(x => !x.IsDeleted).Select(x => x.SalaryStructureId).ToHashSet();
        foreach (var salId in requestedSalIds.Where(id => !existingSet.Contains(id)))
        {
            db.SplPolicySalaryStructures.Add(new SplPolicySalaryStructure
            {
                CompanyId = companyId,
                PolicyId = policy.Id,
                SalaryStructureId = salId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        await WriteAuditAsync(companyId, "PolicyUpdated", "SplPolicy", policy.PublicId, oldJson, JsonSerializer.Serialize(policy), $"Updated SPL policy v{policy.ConfigurationVersion}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await activityLogger.LogAsync("Leave", "SplPolicyUpdated", $"Updated SPL policy ({policy.LeaveCode} v{policy.ConfigurationVersion})", "SplPolicy", policy.PublicId, cancellationToken: cancellationToken);

        return await MapPolicyAsync(policy, cancellationToken);
    }

    public async Task<SplLookupsDto> GetLookupsAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetPolicyReadOnlyAsync(companyId, year, cancellationToken);

        var structures = await db.SalaryStructures.AsNoTracking()
            .Where(s => s.CompanyId == companyId && !s.IsDeleted && s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new SplLookupItemDto(s.PublicId, s.Name, s.Code))
            .ToListAsync(cancellationToken);

        var departments = await db.Departments.AsNoTracking()
            .Where(d => d.CompanyId == companyId && !d.IsDeleted && d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new SplLookupItemDto(d.PublicId, d.Name, d.Code))
            .ToListAsync(cancellationToken);

        var branches = await db.Branches.AsNoTracking()
            .Where(b => b.CompanyId == companyId && !b.IsDeleted && b.IsActive)
            .OrderBy(b => b.Name)
            .Select(b => new SplLookupItemDto(b.PublicId, b.Name, b.Code))
            .ToListAsync(cancellationToken);

        var activeEmps = await LoadEmployeeLookupsAsync(companyId, policy?.Id, year, null, cancellationToken);
        var employmentTypes = await db.Employees.AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.EmploymentType != null && e.EmploymentType != "")
            .Select(e => e.EmploymentType!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        return new SplLookupsDto(structures, departments, branches, employmentTypes, activeEmps);
    }

    public async Task<IReadOnlyList<SplLeaderEligibilityDto>> GetEligibleLeadersAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        RequireConfigViewer();
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);

        var eligRows = await db.SplLeadershipEligibilities.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.PolicyId == policy.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.CreatedDate)
            .ToListAsync(cancellationToken);

        var empIds = eligRows.Select(x => x.EmployeeId).Distinct().ToList();
        var empMap = await LoadEmployeeInfoMapAsync(companyId, empIds, cancellationToken);
        var salSet = await GetEligibleSalaryStructureIdSetAsync(companyId, policy.Id, cancellationToken);

        return eligRows.Select(row =>
        {
            var info = empMap.GetValueOrDefault(row.EmployeeId);
            var meetsSal = info?.SalaryStructureId is long sid && salSet.Contains(sid);
            var currentlyEligible = row.IsActive && SplRules.IsLeaderEligible(
                info?.IsActive ?? false, policy, meetsSal, isInManualList: true, row.IsHrOverride);
            return new SplLeaderEligibilityDto(
                row.PublicId,
                info?.PublicId ?? Guid.Empty,
                info?.EmployeeCode ?? "",
                info?.Name ?? "Unknown",
                info?.DepartmentName,
                info?.DesignationName,
                info?.SalaryStructureName,
                row.SourceType,
                row.IndividualEntitlementDays,
                row.IsHrOverride,
                row.OverrideReason,
                row.EffectiveFrom,
                row.EffectiveTo,
                row.IsActive,
                meetsSal,
                currentlyEligible);
        }).ToList();
    }

    public async Task<SplLeaderEligibilityDto> AddOrUpdateEligibleLeaderAsync(SaveSplLeaderEligibilityDto dto, CancellationToken cancellationToken)
    {
        RequireEligibilityManager();
        var companyId = RequireCompanyId();
        var year = (short)DateTime.Today.Year;
        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);

        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.CompanyId == companyId && e.PublicId == dto.EmployeeId && !e.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee not found.");

        if (!employee.IsActive)
            throw new ProfileRuleException("Only active employees can be added to leadership SPL eligibility.");

        if (dto.IsHrOverride && !policy.AllowHrEligibilityOverride)
            throw new ProfileRuleException("HR eligibility override is disabled by SPL policy.");

        var existing = await db.SplLeadershipEligibilities
            .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.PolicyId == policy.Id && x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);

        var oldJson = existing is null ? null : JsonSerializer.Serialize(existing);
        if (existing is null)
        {
            existing = new SplLeadershipEligibility
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                EmployeeId = employee.Id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.SplLeadershipEligibilities.Add(existing);
        }

        existing.SourceType = dto.IsHrOverride ? "Override" : "Manual";
        existing.IndividualEntitlementDays = dto.IndividualEntitlementDays;
        existing.IsHrOverride = dto.IsHrOverride;
        existing.OverrideReason = string.IsNullOrWhiteSpace(dto.OverrideReason) ? null : dto.OverrideReason.Trim();
        existing.EffectiveFrom = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.Today);
        existing.EffectiveTo = dto.EffectiveTo;
        existing.IsActive = true;
        existing.ModifiedDate = DateTime.UtcNow;
        existing.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(companyId, existing.Id == 0 ? "LeaderAdded" : "LeaderUpdated", "SplLeadershipEligibility", existing.PublicId, oldJson, JsonSerializer.Serialize(existing), dto.OverrideReason ?? $"Updated eligibility for {employee.EmployeeCode}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var list = await GetEligibleLeadersAsync(year, cancellationToken);
        return list.First(x => x.EmployeeId == employee.PublicId);
    }

    public async Task RemoveEligibleLeaderAsync(Guid id, string? reason, CancellationToken cancellationToken)
    {
        RequireEligibilityManager();
        var companyId = RequireCompanyId();
        var row = await db.SplLeadershipEligibilities
            .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.PublicId == id && !x.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Eligibility record not found.");

        // Deactivate instead of deleting so historical entitlement and transactions remain intact.
        var oldJson = JsonSerializer.Serialize(row);
        row.IsActive = false;
        row.EffectiveTo ??= DateOnly.FromDateTime(DateTime.Today);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(companyId, "LeaderRemoved", "SplLeadershipEligibility", row.PublicId, oldJson, JsonSerializer.Serialize(row), reason ?? "Removed leadership SPL eligibility", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SplSeedInitialLeadersResultDto> SeedInitialLeadersAsync(CancellationToken cancellationToken)
    {
        RequireEligibilityManager();
        var companyId = RequireCompanyId();
        var year = (short)DateTime.Today.Year;
        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);

        // Link any active Leadership Salary Structure if not already linked
        var leadershipStructures = await db.SalaryStructures.AsNoTracking()
            .Where(s => s.CompanyId == companyId && !s.IsDeleted && s.IsActive && s.Name.Contains("Leadership"))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var existingSal = await db.SplPolicySalaryStructures
            .Where(x => x.CompanyId == companyId && x.PolicyId == policy.Id && !x.IsDeleted)
            .Select(x => x.SalaryStructureId)
            .ToListAsync(cancellationToken);

        var salLinked = 0;
        foreach (var sid in leadershipStructures.Where(id => !existingSal.Contains(id)))
        {
            db.SplPolicySalaryStructures.Add(new SplPolicySalaryStructure
            {
                CompanyId = companyId,
                PolicyId = policy.Id,
                SalaryStructureId = sid,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            salLinked++;
        }

        var activeEmployees = await LoadEmployeeLookupsAsync(companyId, policy.Id, year, null, cancellationToken);
        var activeEmpRows = await db.Employees.AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.IsActive)
            .Select(e => new { e.Id, e.PublicId, FullName = (e.FirstName + " " + e.LastName).Trim(), e.FirstName, e.LastName })
            .ToListAsync(cancellationToken);

        var existingElig = await db.SplLeadershipEligibilities
            .Where(x => x.CompanyId == companyId && x.PolicyId == policy.Id && !x.IsDeleted && x.IsActive)
            .Select(x => x.EmployeeId)
            .ToHashSetAsync(cancellationToken);

        var candidates = new List<SplInitialLeaderCandidateDto>();
        var added = 0;
        var alreadyPresent = 0;

        foreach (var targetName in InitialLeaderSearchNames)
        {
            var matched = activeEmpRows
                .Where(e => NameMatches(e.FullName, e.FirstName, targetName))
                .ToList();

            var lookupMatches = matched
                .Select(m => activeEmployees.FirstOrDefault(a => a.Id == m.PublicId))
                .Where(a => a is not null)
                .Cast<SplEmployeeLookupDto>()
                .ToList();

            if (matched.Count == 0)
            {
                candidates.Add(new SplInitialLeaderCandidateDto(targetName, "NotFound", []));
                continue;
            }

            if (matched.Count > 1)
            {
                // Requirement: if names are ambiguous, do not select an employee automatically.
                candidates.Add(new SplInitialLeaderCandidateDto(targetName, "Ambiguous", lookupMatches));
                continue;
            }

            var emp = matched[0];
            if (existingElig.Contains(emp.Id))
            {
                alreadyPresent++;
                candidates.Add(new SplInitialLeaderCandidateDto(targetName, "AlreadyConfigured", lookupMatches));
                continue;
            }

            var elig = new SplLeadershipEligibility
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                EmployeeId = emp.Id,
                SourceType = "Manual",
                EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.SplLeadershipEligibilities.Add(elig);
            existingElig.Add(emp.Id);
            added++;
            candidates.Add(new SplInitialLeaderCandidateDto(targetName, "Matched", lookupMatches));
        }

        if (added > 0 || salLinked > 0)
        {
            await WriteAuditAsync(companyId, "InitialLeadersSeeded", "SplPolicy", policy.PublicId, null, JsonSerializer.Serialize(new { added, salLinked }), $"Seeded {added} unambiguous initial leader(s) and {salLinked} leadership salary structure(s).", cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new SplSeedInitialLeadersResultDto(added, alreadyPresent, salLinked, candidates);
    }

    public async Task<SplEntitlementGrantDto> GrantEntitlementAsync(GrantSplEntitlementDto dto, CancellationToken cancellationToken)
    {
        RequireEntitlementGranter();
        var companyId = RequireCompanyId();
        var year = dto.LeaveYear > 2000 ? dto.LeaveYear : (short)DateTime.Today.Year;
        if (dto.GrantedDays <= 0m)
            throw new ProfileRuleException("Granted SPL days must be greater than zero.");
        if (dto.CarriedForwardDays < 0m)
            throw new ProfileRuleException("Carried forward days cannot be negative.");

        var policy = await GetOrCreatePolicyAsync(companyId, year, cancellationToken);
        await EnsureSplLeaveTypeAsync(policy, cancellationToken);

        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.CompanyId == companyId && e.PublicId == dto.EmployeeId && !e.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee not found.");

        if (!employee.IsActive)
            throw new ProfileRuleException("Cannot grant SPL entitlement to an inactive employee.");

        if (!policy.AllowAdditionalGrants)
        {
            var priorGrant = await db.SplLeaderEntitlements.AsNoTracking()
                .AnyAsync(x => x.CompanyId == companyId && x.PolicyId == policy.Id && x.EmployeeId == employee.Id && x.LeaveYear == year && !x.IsDeleted, cancellationToken);
            if (priorGrant)
                throw new ProfileRuleException("Additional entitlement grants are disabled by SPL policy.");
        }

        var effDate = dto.EffectiveDate ?? DateOnly.FromDateTime(DateTime.Today);
        var expDate = dto.ExpiryDate ?? policy.EntitlementExpiryDate;
        if (expDate is DateOnly exp && exp < effDate)
            throw new ProfileRuleException("Expiry date cannot be earlier than effective date.");

        var grantType = NormalizeOption(dto.GrantType, ["Fixed", "Individual", "Manual", "Additional"], "Manual");
        var totalCredit = dto.GrantedDays + dto.CarriedForwardDays;

        return await ExecuteInTransactionAsync(async () =>
        {
            var balance = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, employee.Id, year, cancellationToken);
            if (policy.MaxEntitlementDays is decimal maxEnt && maxEnt > 0m && balance.EntitledDays + totalCredit > maxEnt)
                throw new ProfileRuleException($"Grant would exceed configured maximum entitlement of {maxEnt:0.##} day(s).");

            var grant = new SplLeaderEntitlement
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                EmployeeId = employee.Id,
                LeaveYear = year,
                GrantType = grantType,
                GrantedDays = dto.GrantedDays,
                CarriedForwardDays = dto.CarriedForwardDays,
                EffectiveDate = effDate,
                ExpiryDate = expDate,
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.SplLeaderEntitlements.Add(grant);

            balance.EntitledDays += totalCredit;
            balance.AvailableDays = SplRules.ComputeAvailable(
                balance.EntitledDays, balance.ReceivedDays, balance.TransferredOutDays,
                balance.ReservedDays, balance.ConsumedDays, balance.ExpiredDays);
            balance.ModifiedDate = DateTime.UtcNow;

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                LeaveYear = year,
                EmployeeId = employee.Id,
                TransactionType = SplRules.TxTypes.EntitlementGrant,
                CreditDays = totalCredit,
                DebitDays = 0m,
                OriginalEntitlementOwnerId = employee.Id,
                Description = string.IsNullOrWhiteSpace(dto.Remarks)
                    ? $"SPL {grantType} entitlement grant ({totalCredit:0.##} day(s))"
                    : dto.Remarks.Trim(),
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await WriteAuditAsync(companyId, "EntitlementGranted", "SplLeaderEntitlement", grant.PublicId, null, JsonSerializer.Serialize(new { employee.EmployeeCode, dto.GrantedDays, dto.CarriedForwardDays, grantType }), dto.Remarks, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return new SplEntitlementGrantDto(
                grant.PublicId,
                employee.PublicId,
                employee.EmployeeCode,
                $"{employee.FirstName} {employee.LastName}".Trim(),
                grant.LeaveYear,
                grant.GrantType,
                grant.GrantedDays,
                grant.CarriedForwardDays,
                grant.EffectiveDate,
                grant.ExpiryDate,
                grant.Remarks,
                grant.CreatedDate);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<SplEntitlementGrantDto>> GetEntitlementGrantsAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        RequireConfigViewer();
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var rows = await db.SplLeaderEntitlements.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.LeaveYear == year && !x.IsDeleted)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync(cancellationToken);
        var empMap = await LoadEmployeeInfoMapAsync(companyId, rows.Select(x => x.EmployeeId).Distinct().ToList(), cancellationToken);
        return rows.Select(r =>
        {
            var emp = empMap.GetValueOrDefault(r.EmployeeId);
            return new SplEntitlementGrantDto(
                r.PublicId,
                emp?.PublicId ?? Guid.Empty,
                emp?.EmployeeCode ?? "",
                emp?.Name ?? "Unknown",
                r.LeaveYear,
                r.GrantType,
                r.GrantedDays,
                r.CarriedForwardDays,
                r.EffectiveDate,
                r.ExpiryDate,
                r.Remarks,
                r.CreatedDate);
        }).ToList();
    }

    public async Task<SplLeadershipDashboardDto> GetLeadershipDashboardAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetPolicyReadOnlyAsync(companyId, year, cancellationToken);
        var canOrg = CanViewOrgWide();
        var me = await employees.TryAsync(cancellationToken);

        var eligibleIds = policy is null
            ? new HashSet<long>()
            : await ResolveCurrentlyEligibleLeaderIdsAsync(companyId, policy, cancellationToken);

        var isAuthorizedLeader = me is not null && eligibleIds.Contains(me.Id);
        if (!canOrg && !isAuthorizedLeader)
            throw new ProfileRuleException("You are not authorized to access the SPL Leadership Dashboard.");

        if (policy is null)
        {
            return new SplLeadershipDashboardDto(
                canOrg, isAuthorizedLeader, false, "Special Permission Leave", "SPL", year,
                new SplDashboardSummaryDto(0, 0, 0, 0, 0), []);
        }

        // Scope: Admin sees all eligible leaders + anyone with entitlement; leader sees only self.
        var leaderIds = new HashSet<long>();
        if (canOrg)
        {
            foreach (var id in eligibleIds) leaderIds.Add(id);
            var grantedIds = await db.SplBalances.AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.PolicyId == policy.Id && b.LeaveYear == year && b.EntitledDays > 0)
                .Select(b => b.EmployeeId)
                .ToListAsync(cancellationToken);
            foreach (var id in grantedIds) leaderIds.Add(id);
        }
        else if (me is not null)
        {
            leaderIds.Add(me.Id);
        }

        var idList = leaderIds.ToList();
        var empMap = await LoadEmployeeInfoMapAsync(companyId, idList, cancellationToken);
        var balances = await db.SplBalances.AsNoTracking()
            .Where(b => b.CompanyId == companyId && b.PolicyId == policy.Id && b.LeaveYear == year && idList.Contains(b.EmployeeId))
            .ToDictionaryAsync(b => b.EmployeeId, cancellationToken);

        var pendingTransfersByLeader = await db.SplTransfers.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == year && !t.IsDeleted && t.TransferStatus == "PendingApproval" && idList.Contains(t.SourceEmployeeId))
            .GroupBy(t => t.SourceEmployeeId)
            .Select(g => new { SourceId = g.Key, Days = g.Sum(x => x.Days) })
            .ToDictionaryAsync(x => x.SourceId, x => x.Days, cancellationToken);

        var rows = idList.Select(empId =>
        {
            var info = empMap.GetValueOrDefault(empId);
            var bal = balances.GetValueOrDefault(empId);
            var pendingXfer = pendingTransfersByLeader.GetValueOrDefault(empId, 0m);
            var entitled = bal?.EntitledDays ?? 0m;
            var received = bal?.ReceivedDays ?? 0m;
            var transferred = bal?.TransferredOutDays ?? 0m;
            var consumed = bal?.ConsumedDays ?? 0m;
            var available = bal?.AvailableDays ?? 0m;
            var canTransfer = policy.IsEnabled && policy.TransfersEnabled && eligibleIds.Contains(empId) && available > 0m;
            return new SplLeaderRowDto(
                info?.PublicId ?? Guid.Empty,
                info?.EmployeeCode ?? "",
                info?.Name ?? "Unknown",
                info?.DepartmentName,
                info?.DesignationName,
                info?.SalaryStructureName,
                entitled,
                received,
                transferred,
                consumed,
                pendingXfer,
                available,
                policy.IsEnabled ? policy.Status : "Disabled",
                canTransfer);
        }).OrderBy(r => r.EmployeeName).ToList();

        var summary = new SplDashboardSummaryDto(
            rows.Sum(r => r.OriginalEntitlement),
            rows.Sum(r => r.TransferredDays),
            rows.Sum(r => r.ConsumedDays),
            rows.Sum(r => r.PendingTransferDays),
            rows.Sum(r => r.AvailableBalance));

        return new SplLeadershipDashboardDto(
            canOrg, isAuthorizedLeader, policy.IsEnabled, policy.LeaveName, policy.LeaveCode, year, summary, rows);
    }

    public async Task<IReadOnlyList<SplEmployeeLookupDto>> SearchRecipientsAsync(string? search, short? leaveYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetPolicyReadOnlyAsync(companyId, year, cancellationToken)
            ?? throw new ProfileRuleException("SPL policy is not configured.");

        var me = await employees.TryAsync(cancellationToken);
        var eligible = await ResolveCurrentlyEligibleLeaderIdsAsync(companyId, policy, cancellationToken);
        if (!CanViewOrgWide() && (me is null || !eligible.Contains(me.Id)) && !policy.AllowRecipientRedistribution)
            throw new ProfileRuleException("You are not authorized to search SPL recipients.");

        var allowedDepts = ParseLongCsv(policy.AllowedRecipientDepartmentIdsCsv);
        var allowedCats = ParseStringCsv(policy.AllowedRecipientCategoriesCsv);

        var query = db.Employees.AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.IsActive);

        if (!policy.AllowSelfTransfer && me is not null && !CanViewOrgWide())
            query = query.Where(e => e.Id != me.Id);

        if (!policy.AllowTransferToAnyActiveEmployee)
        {
            if (allowedDepts.Count > 0)
                query = query.Where(e => e.DepartmentId != null && allowedDepts.Contains(e.DepartmentId.Value));
            if (allowedCats.Count > 0)
                query = query.Where(e => e.EmploymentType != null && allowedCats.Contains(e.EmploymentType));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.FirstName.Contains(term) ||
                e.LastName.Contains(term) ||
                e.EmployeeCode.Contains(term));
        }

        var emps = await query.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).Take(60).ToListAsync(cancellationToken);
        return await HydrateEmployeeLookupsAsync(companyId, policy.Id, year, emps, cancellationToken);
    }

    public async Task<SplTransferDto> CreateTransferAsync(CreateSplTransferDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = (short)(dto.EffectiveDate?.Year ?? DateTime.Today.Year);
        var policy = await GetPolicyReadOnlyAsync(companyId, year, cancellationToken)
            ?? throw new ProfileRuleException("Special Permission Leave policy is not configured.");

        // Idempotency protection against duplicate submissions
        if (!string.IsNullOrWhiteSpace(dto.IdempotencyKey))
        {
            var key = dto.IdempotencyKey.Trim();
            var existingTransfer = await db.SplTransfers.AsNoTracking()
                .FirstOrDefaultAsync(t => t.CompanyId == companyId && t.IdempotencyKey == key && !t.IsDeleted, cancellationToken);
            if (existingTransfer is not null)
                return (await MapTransfersAsync(companyId, [existingTransfer], cancellationToken))[0];
        }

        var me = await employees.TryAsync(cancellationToken);
        Employee sourceEmp;
        if (dto.SourceEmployeeId is Guid srcPub && CanViewOrgWide())
        {
            sourceEmp = await db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.CompanyId == companyId && e.PublicId == srcPub && !e.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Source leader employee not found.");
        }
        else
        {
            sourceEmp = me ?? throw new ProfileRuleException("Your account is not linked to an employee profile.");
        }

        var recipientEmp = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.CompanyId == companyId && e.PublicId == dto.RecipientEmployeeId && !e.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Recipient employee not found.");

        var eligibleIds = await ResolveCurrentlyEligibleLeaderIdsAsync(companyId, policy, cancellationToken);
        var sourceIsLeader = eligibleIds.Contains(sourceEmp.Id);
        var hasTransferPerm = currentUser.IsSystemAdmin
            || currentUser.Permissions.Contains(Permissions.Spl.Transfer)
            || sourceIsLeader;

        if (!hasTransferPerm)
            throw new ProfileRuleException("You do not have permission to transfer Special Permission Leave.");

        var effDate = dto.EffectiveDate ?? DateOnly.FromDateTime(DateTime.Today);
        var expDate = dto.ExpiryDate ?? policy.EntitlementExpiryDate;
        var allowedDepts = ParseLongCsv(policy.AllowedRecipientDepartmentIdsCsv);
        var allowedCats = ParseStringCsv(policy.AllowedRecipientCategoriesCsv);

        var createdTransfer = await ExecuteInTransactionAsync(async () =>
        {
            var sourceBal = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, sourceEmp.Id, year, cancellationToken);
            var recipientBal = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, recipientEmp.Id, year, cancellationToken);

            var priorRecipientTransfers = await db.SplTransfers.AsNoTracking()
                .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == year
                    && t.RecipientEmployeeId == recipientEmp.Id && !t.IsDeleted
                    && t.TransferStatus != "Rejected" && t.TransferStatus != "Cancelled" && t.TransferStatus != "Reversed")
                .ToListAsync(cancellationToken);

            var priorCumulative = priorRecipientTransfers.Sum(t => t.Days - t.ReversedDays);
            var ownEntitledAvailable = Math.Max(0m, sourceBal.EntitledDays - sourceBal.TransferredOutDays - sourceBal.ReservedDays - sourceBal.ConsumedDays - sourceBal.ExpiredDays);

            SplRules.ValidateTransfer(
                policy,
                sourceEmp.Id,
                recipientEmp.Id,
                sourceIsLeader,
                recipientEmp.IsActive,
                recipientEmp.DepartmentId,
                recipientEmp.EmploymentType,
                sourceBal.AvailableDays,
                ownEntitledAvailable,
                priorCumulative,
                priorRecipientTransfers.Count,
                dto.Days,
                effDate,
                expDate,
                dto.Reason,
                dto.Remarks,
                allowedDepts,
                allowedCats);

            // Preserve original owner provenance if redistributing received SPL
            var originalOwnerId = sourceEmp.Id;
            if (!sourceIsLeader && policy.AllowRecipientRedistribution)
            {
                var lot = await db.SplTransfers.AsNoTracking()
                    .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == year
                        && t.RecipientEmployeeId == sourceEmp.Id && t.TransferStatus == "Completed" && !t.IsDeleted)
                    .OrderBy(t => t.TransferDate)
                    .FirstOrDefaultAsync(cancellationToken);
                if (lot is not null) originalOwnerId = lot.OriginalOwnerEmployeeId;
            }

            var needsApproval = policy.RequireTransferApproval
                && !string.Equals(policy.TransferApprovalMode, "NoApproval", StringComparison.OrdinalIgnoreCase);

            var transfer = new SplTransfer
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                LeaveYear = year,
                SourceEmployeeId = sourceEmp.Id,
                RecipientEmployeeId = recipientEmp.Id,
                OriginalOwnerEmployeeId = originalOwnerId,
                Days = dto.Days,
                TransferDate = DateTime.UtcNow,
                EffectiveDate = effDate,
                ExpiryDate = expDate,
                Reason = dto.Reason.Trim(),
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
                TransferStatus = needsApproval ? "PendingApproval" : "Completed",
                ApprovalStatus = needsApproval ? "Pending" : "NotRequired",
                IdempotencyKey = string.IsNullOrWhiteSpace(dto.IdempotencyKey) ? null : dto.IdempotencyKey.Trim(),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.SplTransfers.Add(transfer);
            await db.SaveChangesAsync(cancellationToken);

            if (needsApproval)
            {
                // Reserve on source balance while transfer awaits approval so concurrent transfers cannot overdraw
                sourceBal.ReservedDays += dto.Days;
                sourceBal.AvailableDays = SplRules.ComputeAvailable(
                    sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                    sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
                sourceBal.ModifiedDate = DateTime.UtcNow;

                db.SplTransactions.Add(new SplTransaction
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    PolicyId = policy.Id,
                    LeaveYear = year,
                    EmployeeId = sourceEmp.Id,
                    TransactionType = SplRules.TxTypes.LeaveReserved,
                    CreditDays = 0m,
                    DebitDays = dto.Days,
                    ReferenceTransferId = transfer.Id,
                    OriginalEntitlementOwnerId = originalOwnerId,
                    Description = $"Reserved {dto.Days:0.##} SPL day(s) pending transfer approval to {recipientEmp.FirstName} {recipientEmp.LastName}".Trim(),
                    TransactionDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
            }
            else
            {
                // Immediate atomic debit from source and credit to recipient
                sourceBal.TransferredOutDays += dto.Days;
                sourceBal.AvailableDays = SplRules.ComputeAvailable(
                    sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                    sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
                sourceBal.ModifiedDate = DateTime.UtcNow;

                recipientBal.ReceivedDays += dto.Days;
                recipientBal.AvailableDays = SplRules.ComputeAvailable(
                    recipientBal.EntitledDays, recipientBal.ReceivedDays, recipientBal.TransferredOutDays,
                    recipientBal.ReservedDays, recipientBal.ConsumedDays, recipientBal.ExpiredDays);
                recipientBal.ModifiedDate = DateTime.UtcNow;

                db.SplTransactions.Add(new SplTransaction
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    PolicyId = policy.Id,
                    LeaveYear = year,
                    EmployeeId = sourceEmp.Id,
                    TransactionType = SplRules.TxTypes.TransferOut,
                    CreditDays = 0m,
                    DebitDays = dto.Days,
                    ReferenceTransferId = transfer.Id,
                    OriginalEntitlementOwnerId = originalOwnerId,
                    Description = $"Transferred {dto.Days:0.##} SPL day(s) to {recipientEmp.FirstName} {recipientEmp.LastName} ({recipientEmp.EmployeeCode})",
                    TransactionDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });

                db.SplTransactions.Add(new SplTransaction
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    PolicyId = policy.Id,
                    LeaveYear = year,
                    EmployeeId = recipientEmp.Id,
                    TransactionType = SplRules.TxTypes.TransferIn,
                    CreditDays = dto.Days,
                    DebitDays = 0m,
                    ReferenceTransferId = transfer.Id,
                    OriginalEntitlementOwnerId = originalOwnerId,
                    Description = $"Received {dto.Days:0.##} SPL day(s) from {sourceEmp.FirstName} {sourceEmp.LastName} ({sourceEmp.EmployeeCode})",
                    TransactionDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
            }

            await WriteAuditAsync(companyId, needsApproval ? "TransferSubmitted" : "TransferCompleted", "SplTransfer", transfer.PublicId, null, JsonSerializer.Serialize(new { sourceEmp.EmployeeCode, recipient = recipientEmp.EmployeeCode, dto.Days, transfer.TransferStatus }), dto.Reason, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return transfer;
        }, cancellationToken);

        await activityLogger.LogAsync("Leave", "SplTransfer", $"SPL transfer of {dto.Days:0.##} day(s) from {sourceEmp.EmployeeCode} to {recipientEmp.EmployeeCode}", "SplTransfer", createdTransfer.PublicId, cancellationToken: cancellationToken);
        return (await MapTransfersAsync(companyId, [createdTransfer], cancellationToken))[0];
    }

    public async Task<SplTransferDto> ApproveTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken)
    {
        RequireTransferApprover();
        var companyId = RequireCompanyId();

        var updated = await ExecuteInTransactionAsync(async () =>
        {
            var transfer = await db.SplTransfers
                .FirstOrDefaultAsync(t => t.CompanyId == companyId && t.PublicId == id && !t.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("SPL transfer not found.");

            if (transfer.TransferStatus != "PendingApproval")
                throw new ProfileRuleException("Only transfers pending approval can be approved.");

            var sourceBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.SourceEmployeeId, transfer.LeaveYear, cancellationToken);
            var recipientBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.RecipientEmployeeId, transfer.LeaveYear, cancellationToken);

            // Convert source reservation into TransferredOut and credit recipient
            sourceBal.ReservedDays = Math.Max(0m, sourceBal.ReservedDays - transfer.Days);
            sourceBal.TransferredOutDays += transfer.Days;
            sourceBal.AvailableDays = SplRules.ComputeAvailable(
                sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
            sourceBal.ModifiedDate = DateTime.UtcNow;

            recipientBal.ReceivedDays += transfer.Days;
            recipientBal.AvailableDays = SplRules.ComputeAvailable(
                recipientBal.EntitledDays, recipientBal.ReceivedDays, recipientBal.TransferredOutDays,
                recipientBal.ReservedDays, recipientBal.ConsumedDays, recipientBal.ExpiredDays);
            recipientBal.ModifiedDate = DateTime.UtcNow;

            transfer.TransferStatus = "Completed";
            transfer.ApprovalStatus = "Approved";
            transfer.ApprovedByUserId = currentUser.UserId;
            transfer.ApprovedDate = DateTime.UtcNow;
            transfer.ModifiedDate = DateTime.UtcNow;
            transfer.ModifiedBy = currentUser.UserId;

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.SourceEmployeeId,
                TransactionType = SplRules.TxTypes.TransferOut,
                CreditDays = 0m,
                DebitDays = transfer.Days,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Transfer approved and debited ({transfer.Days:0.##} SPL day(s))",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.RecipientEmployeeId,
                TransactionType = SplRules.TxTypes.TransferIn,
                CreditDays = transfer.Days,
                DebitDays = 0m,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Transfer approved and credited ({transfer.Days:0.##} SPL day(s))",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await WriteAuditAsync(companyId, "TransferApproved", "SplTransfer", transfer.PublicId, null, JsonSerializer.Serialize(new { transfer.Days, transfer.TransferStatus }), dto.Remarks, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return transfer;
        }, cancellationToken);

        return (await MapTransfersAsync(companyId, [updated], cancellationToken))[0];
    }

    public async Task<SplTransferDto> RejectTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken)
    {
        RequireTransferApprover();
        var companyId = RequireCompanyId();
        if (string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ProfileRuleException("Rejection reason is required.");

        var updated = await ExecuteInTransactionAsync(async () =>
        {
            var transfer = await db.SplTransfers
                .FirstOrDefaultAsync(t => t.CompanyId == companyId && t.PublicId == id && !t.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("SPL transfer not found.");

            if (transfer.TransferStatus != "PendingApproval")
                throw new ProfileRuleException("Only transfers pending approval can be rejected.");

            var sourceBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.SourceEmployeeId, transfer.LeaveYear, cancellationToken);
            sourceBal.ReservedDays = Math.Max(0m, sourceBal.ReservedDays - transfer.Days);
            sourceBal.AvailableDays = SplRules.ComputeAvailable(
                sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
            sourceBal.ModifiedDate = DateTime.UtcNow;

            transfer.TransferStatus = "Rejected";
            transfer.ApprovalStatus = "Rejected";
            transfer.RejectionReason = dto.Remarks.Trim();
            transfer.ApprovedByUserId = currentUser.UserId;
            transfer.ApprovedDate = DateTime.UtcNow;
            transfer.ModifiedDate = DateTime.UtcNow;
            transfer.ModifiedBy = currentUser.UserId;

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.SourceEmployeeId,
                TransactionType = SplRules.TxTypes.TransferReversed,
                CreditDays = transfer.Days,
                DebitDays = 0m,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Pending transfer rejected — released {transfer.Days:0.##} reserved SPL day(s)",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await WriteAuditAsync(companyId, "TransferRejected", "SplTransfer", transfer.PublicId, null, JsonSerializer.Serialize(new { transfer.TransferStatus, transfer.RejectionReason }), dto.Remarks, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return transfer;
        }, cancellationToken);

        return (await MapTransfersAsync(companyId, [updated], cancellationToken))[0];
    }

    public async Task<SplTransferDto> CancelTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var me = await employees.TryAsync(cancellationToken);

        var updated = await ExecuteInTransactionAsync(async () =>
        {
            var transfer = await db.SplTransfers
                .FirstOrDefaultAsync(t => t.CompanyId == companyId && t.PublicId == id && !t.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("SPL transfer not found.");

            var policy = await db.SplPolicies.AsNoTracking().FirstAsync(p => p.Id == transfer.PolicyId, cancellationToken);
            if (!policy.AllowTransferCancellation)
                throw new ProfileRuleException("Transfer cancellation is disabled by policy.");

            if (!CanViewOrgWide() && (me is null || me.Id != transfer.SourceEmployeeId))
                throw new ProfileRuleException("Only the initiating leader or HR Admin can cancel this transfer.");

            if (transfer.TransferStatus != "PendingApproval")
                throw new ProfileRuleException("Only pending transfers can be cancelled. Use Reversal for completed transfers.");

            var sourceBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.SourceEmployeeId, transfer.LeaveYear, cancellationToken);
            sourceBal.ReservedDays = Math.Max(0m, sourceBal.ReservedDays - transfer.Days);
            sourceBal.AvailableDays = SplRules.ComputeAvailable(
                sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
            sourceBal.ModifiedDate = DateTime.UtcNow;

            transfer.TransferStatus = "Cancelled";
            transfer.ModifiedDate = DateTime.UtcNow;
            transfer.ModifiedBy = currentUser.UserId;

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.SourceEmployeeId,
                TransactionType = SplRules.TxTypes.TransferReversed,
                CreditDays = transfer.Days,
                DebitDays = 0m,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Transfer cancelled — released {transfer.Days:0.##} reserved SPL day(s)",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await WriteAuditAsync(companyId, "TransferCancelled", "SplTransfer", transfer.PublicId, null, JsonSerializer.Serialize(new { transfer.TransferStatus }), dto.Remarks, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return transfer;
        }, cancellationToken);

        return (await MapTransfersAsync(companyId, [updated], cancellationToken))[0];
    }

    public async Task<SplTransferDto> ReverseTransferAsync(Guid id, ReverseSplTransferDto dto, CancellationToken cancellationToken)
    {
        RequireTransferReverser();
        var companyId = RequireCompanyId();

        var updated = await ExecuteInTransactionAsync(async () =>
        {
            var transfer = await db.SplTransfers
                .FirstOrDefaultAsync(t => t.CompanyId == companyId && t.PublicId == id && !t.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("SPL transfer not found.");

            var policy = await db.SplPolicies.AsNoTracking().FirstAsync(p => p.Id == transfer.PolicyId, cancellationToken);
            var amount = SplRules.ValidateReversal(policy, transfer, dto.ReverseDays, dto.Reason);

            var sourceBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.SourceEmployeeId, transfer.LeaveYear, cancellationToken);
            var recipientBal = await GetOrCreateBalanceLockedAsync(companyId, transfer.PolicyId, transfer.RecipientEmployeeId, transfer.LeaveYear, cancellationToken);

            if (recipientBal.AvailableDays < amount)
                throw new ProfileRuleException($"Recipient only has {recipientBal.AvailableDays:0.##} available SPL day(s) to reverse.");

            transfer.ReversedDays += amount;
            transfer.TransferStatus = SplRules.ReversibleDays(transfer) == 0m && transfer.ConsumedDays == 0m && transfer.ReservedDays == 0m
                ? "Reversed"
                : "PartiallyReversed";
            transfer.ModifiedDate = DateTime.UtcNow;
            transfer.ModifiedBy = currentUser.UserId;

            sourceBal.TransferredOutDays = Math.Max(0m, sourceBal.TransferredOutDays - amount);
            sourceBal.AvailableDays = SplRules.ComputeAvailable(
                sourceBal.EntitledDays, sourceBal.ReceivedDays, sourceBal.TransferredOutDays,
                sourceBal.ReservedDays, sourceBal.ConsumedDays, sourceBal.ExpiredDays);
            sourceBal.ModifiedDate = DateTime.UtcNow;

            recipientBal.ReceivedDays = Math.Max(0m, recipientBal.ReceivedDays - amount);
            recipientBal.AvailableDays = SplRules.ComputeAvailable(
                recipientBal.EntitledDays, recipientBal.ReceivedDays, recipientBal.TransferredOutDays,
                recipientBal.ReservedDays, recipientBal.ConsumedDays, recipientBal.ExpiredDays);
            recipientBal.ModifiedDate = DateTime.UtcNow;

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.SourceEmployeeId,
                TransactionType = SplRules.TxTypes.TransferReversed,
                CreditDays = amount,
                DebitDays = 0m,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Reversed {amount:0.##} unused SPL day(s): {dto.Reason.Trim()}",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = transfer.PolicyId,
                LeaveYear = transfer.LeaveYear,
                EmployeeId = transfer.RecipientEmployeeId,
                TransactionType = SplRules.TxTypes.TransferReversed,
                CreditDays = 0m,
                DebitDays = amount,
                ReferenceTransferId = transfer.Id,
                OriginalEntitlementOwnerId = transfer.OriginalOwnerEmployeeId,
                Description = $"Reversed {amount:0.##} unused SPL day(s) back to source: {dto.Reason.Trim()}",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await WriteAuditAsync(companyId, "TransferReversed", "SplTransfer", transfer.PublicId, null, JsonSerializer.Serialize(new { amount, transfer.TransferStatus, transfer.ReversedDays }), dto.Reason, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return transfer;
        }, cancellationToken);

        return (await MapTransfersAsync(companyId, [updated], cancellationToken))[0];
    }

    public async Task<IReadOnlyList<SplTransferDto>> GetTransferHistoryAsync(short? leaveYear, Guid? leaderId, Guid? recipientId, string? status, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var canOrg = CanViewOrgWide();
        var me = await employees.TryAsync(cancellationToken);

        var query = db.SplTransfers.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.LeaveYear == year && !t.IsDeleted);

        if (!canOrg)
        {
            if (me is null) return [];
            query = query.Where(t => t.SourceEmployeeId == me.Id || t.RecipientEmployeeId == me.Id);
        }

        if (leaderId is Guid lPub)
        {
            var lId = await db.Employees.AsNoTracking().Where(e => e.CompanyId == companyId && e.PublicId == lPub).Select(e => (long?)e.Id).FirstOrDefaultAsync(cancellationToken);
            if (lId is null) return [];
            query = query.Where(t => t.SourceEmployeeId == lId.Value);
        }

        if (recipientId is Guid rPub)
        {
            var rId = await db.Employees.AsNoTracking().Where(e => e.CompanyId == companyId && e.PublicId == rPub).Select(e => (long?)e.Id).FirstOrDefaultAsync(cancellationToken);
            if (rId is null) return [];
            query = query.Where(t => t.RecipientEmployeeId == rId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.TransferStatus == status.Trim());

        var rows = await query.OrderByDescending(t => t.TransferDate).Take(250).ToListAsync(cancellationToken);
        return await MapTransfersAsync(companyId, rows, cancellationToken);
    }

    public async Task<MySplSummaryDto> GetMySplSummaryAsync(short? leaveYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var policy = await GetPolicyReadOnlyAsync(companyId, year, cancellationToken);
        var me = await employees.TryAsync(cancellationToken);

        if (policy is null || me is null)
        {
            return new MySplSummaryDto(false, null, "Special Permission Leave", "SPL", year, false, false, 0, 0, 0, 0, 0, 0, []);
        }

        Guid? leaveTypePub = null;
        if (policy.LeaveTypeId is long ltId)
        {
            leaveTypePub = await db.LeaveTypes.AsNoTracking()
                .Where(lt => lt.Id == ltId)
                .Select(lt => (Guid?)lt.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var bal = await db.SplBalances.AsNoTracking()
            .FirstOrDefaultAsync(b => b.CompanyId == companyId && b.PolicyId == policy.Id && b.EmployeeId == me.Id && b.LeaveYear == year, cancellationToken);

        var eligibleIds = await ResolveCurrentlyEligibleLeaderIdsAsync(companyId, policy, cancellationToken);
        var isLeader = eligibleIds.Contains(me.Id);
        var canTransfer = policy.IsEnabled && policy.TransfersEnabled && (isLeader || policy.AllowRecipientRedistribution) && (bal?.AvailableDays ?? 0m) > 0m;

        var txRows = await db.SplTransactions.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.EmployeeId == me.Id && t.LeaveYear == year)
            .OrderByDescending(t => t.TransactionDate)
            .Take(100)
            .ToListAsync(cancellationToken);

        var mappedTx = await MapTransactionsAsync(companyId, txRows, cancellationToken);

        return new MySplSummaryDto(
            policy.IsEnabled && string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase),
            leaveTypePub,
            policy.LeaveName,
            policy.LeaveCode,
            year,
            isLeader,
            canTransfer,
            bal?.AvailableDays ?? 0m,
            bal?.EntitledDays ?? 0m,
            bal?.ReceivedDays ?? 0m,
            bal?.TransferredOutDays ?? 0m,
            bal?.ConsumedDays ?? 0m,
            bal?.ReservedDays ?? 0m,
            mappedTx);
    }

    public async Task<IReadOnlyList<SplTransactionDto>> GetTransactionHistoryAsync(Guid? employeeId, short? leaveYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var year = leaveYear ?? (short)DateTime.Today.Year;
        var canOrg = CanViewOrgWide();
        var me = await employees.TryAsync(cancellationToken);

        long targetEmployeeId;
        if (employeeId is Guid ePub)
        {
            var resolved = await db.Employees.AsNoTracking()
                .Where(e => e.CompanyId == companyId && e.PublicId == ePub && !e.IsDeleted)
                .Select(e => (long?)e.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Employee not found.");

            if (!canOrg && (me is null || me.Id != resolved))
                throw new ProfileRuleException("You are not authorized to view another employee's SPL history.");

            targetEmployeeId = resolved;
        }
        else
        {
            if (me is null) return [];
            targetEmployeeId = me.Id;
        }

        var rows = await db.SplTransactions.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.EmployeeId == targetEmployeeId && t.LeaveYear == year)
            .OrderByDescending(t => t.TransactionDate)
            .Take(200)
            .ToListAsync(cancellationToken);

        return await MapTransactionsAsync(companyId, rows, cancellationToken);
    }

    public async Task<SplReportDto> GetAdminReportAsync(SplReportFilterRequest filter, CancellationToken cancellationToken)
    {
        RequireReportsViewer();
        var companyId = RequireCompanyId();
        var year = filter.LeaveYear ?? (short)DateTime.Today.Year;

        var query = db.SplTransfers.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.LeaveYear == year && !t.IsDeleted);

        if (filter.FromDate is DateOnly from)
            query = query.Where(t => t.TransferDate >= from.ToDateTime(TimeOnly.MinValue));
        if (filter.ToDate is DateOnly to)
            query = query.Where(t => t.TransferDate <= to.ToDateTime(TimeOnly.MaxValue));
        if (!string.IsNullOrWhiteSpace(filter.TransferStatus))
            query = query.Where(t => t.TransferStatus == filter.TransferStatus.Trim());

        var transfers = await query.OrderByDescending(t => t.TransferDate).Take(500).ToListAsync(cancellationToken);
        var empIds = transfers.SelectMany(t => new[] { t.SourceEmployeeId, t.RecipientEmployeeId, t.OriginalOwnerEmployeeId }).Distinct().ToList();
        var empMap = await LoadEmployeeInfoMapAsync(companyId, empIds, cancellationToken);

        var rows = new List<SplReportRowDto>();
        foreach (var t in transfers)
        {
            var src = empMap.GetValueOrDefault(t.SourceEmployeeId);
            var rec = empMap.GetValueOrDefault(t.RecipientEmployeeId);
            var own = empMap.GetValueOrDefault(t.OriginalOwnerEmployeeId);

            if (filter.LeaderId is Guid lPub && src?.PublicId != lPub) continue;
            if (filter.EmployeeId is Guid ePub && rec?.PublicId != ePub && src?.PublicId != ePub) continue;
            if (filter.DepartmentId is Guid dPub && rec?.DepartmentPublicId != dPub) continue;
            if (filter.SalaryStructureId is Guid sPub && src?.SalaryStructurePublicId != sPub) continue;

            var rem = Math.Max(0m, t.Days - t.ConsumedDays - t.ReservedDays - t.ReversedDays - t.ExpiredDays);
            rows.Add(new SplReportRowDto(
                t.PublicId,
                t.TransferDate,
                own?.Name ?? src?.Name ?? "Unknown",
                src?.EmployeeCode ?? "",
                src?.Name ?? "Unknown",
                src?.SalaryStructureName,
                rec?.EmployeeCode ?? "",
                rec?.Name ?? "Unknown",
                rec?.DepartmentName,
                t.Days,
                t.ConsumedDays,
                t.ReservedDays,
                t.ReversedDays,
                rem,
                t.TransferStatus,
                t.ApprovalStatus,
                t.EffectiveDate,
                t.ExpiryDate,
                t.Reason));
        }

        var balances = await db.SplBalances.AsNoTracking()
            .Where(b => b.CompanyId == companyId && b.LeaveYear == year)
            .ToListAsync(cancellationToken);

        var summary = new SplDashboardSummaryDto(
            balances.Sum(b => b.EntitledDays),
            balances.Sum(b => b.TransferredOutDays),
            balances.Sum(b => b.ConsumedDays),
            transfers.Where(t => t.TransferStatus == "PendingApproval").Sum(t => t.Days),
            balances.Sum(b => b.AvailableDays));

        var audits = await db.SplAuditLogs.AsNoTracking()
            .Where(a => a.CompanyId == companyId)
            .OrderByDescending(a => a.PerformedAt)
            .Take(50)
            .Select(a => new SplAuditLogDto(a.PublicId, a.Action, a.EntityType, a.EntityPublicId, a.Remarks, a.PerformedByName, a.PerformedAt))
            .ToListAsync(cancellationToken);

        return new SplReportDto(summary, rows, audits);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)> ExportAdminReportCsvAsync(SplReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var report = await GetAdminReportAsync(filter, cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("TransferDate,OriginalOwner,FromLeaderCode,FromLeader,SalaryStructure,ToEmployeeCode,ToEmployee,Department,TransferredDays,ConsumedDays,ReservedDays,ReversedDays,RemainingDays,TransferStatus,ApprovalStatus,EffectiveDate,ExpiryDate,Reason");
        foreach (var r in report.Rows)
        {
            sb.AppendLine(string.Join(',',
                Csv(r.TransferDate.ToString("yyyy-MM-dd HH:mm")),
                Csv(r.OriginalOwnerName),
                Csv(r.FromLeaderCode),
                Csv(r.FromLeaderName),
                Csv(r.FromSalaryStructure ?? ""),
                Csv(r.ToEmployeeCode),
                Csv(r.ToEmployeeName),
                Csv(r.ToDepartment ?? ""),
                r.TransferredDays.ToString("0.##"),
                r.ConsumedDays.ToString("0.##"),
                r.ReservedDays.ToString("0.##"),
                r.ReversedDays.ToString("0.##"),
                r.RemainingDays.ToString("0.##"),
                Csv(r.TransferStatus),
                Csv(r.ApprovalStatus),
                r.EffectiveDate.ToString("yyyy-MM-dd"),
                r.ExpiryDate?.ToString("yyyy-MM-dd") ?? "",
                Csv(r.Reason)));
        }
        return (Encoding.UTF8.GetBytes(sb.ToString()), "text/csv; charset=utf-8", $"spl-report-{filter.LeaveYear ?? DateTime.Today.Year}.csv");
    }

    // ─── Leave Application & Approval Integration Hooks ───────────────────────────

    public async Task<bool> IsSplLeaveTypeAsync(long companyId, long leaveTypeId, CancellationToken cancellationToken)
    {
        var policyMatch = await db.SplPolicies.AsNoTracking()
            .AnyAsync(p => p.CompanyId == companyId && !p.IsDeleted && p.LeaveTypeId == leaveTypeId, cancellationToken);
        if (policyMatch) return true;

        var code = await db.LeaveTypes.AsNoTracking()
            .Where(lt => lt.CompanyId == companyId && lt.Id == leaveTypeId)
            .Select(lt => lt.Code)
            .FirstOrDefaultAsync(cancellationToken);
        return string.Equals(code, "SPL", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<decimal> GetAvailableUnexpiredSplAsync(long companyId, long employeeId, short leaveYear, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var policy = await GetPolicyReadOnlyAsync(companyId, leaveYear, cancellationToken);
        if (policy is null || !policy.IsEnabled || !string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase))
            return 0m;

        var bal = await db.SplBalances.AsNoTracking()
            .FirstOrDefaultAsync(b => b.CompanyId == companyId && b.PolicyId == policy.Id && b.EmployeeId == employeeId && b.LeaveYear == leaveYear, cancellationToken);
        if (bal is null || bal.AvailableDays <= 0m) return 0m;

        // Exclude expired transfer lots if expiry date has passed
        var expiredTransferDays = await db.SplTransfers.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == leaveYear
                && t.RecipientEmployeeId == employeeId && !t.IsDeleted
                && t.TransferStatus == "Completed"
                && t.ExpiryDate != null && t.ExpiryDate < asOfDate)
            .SumAsync(t => (decimal?)(t.Days - t.ConsumedDays - t.ReservedDays - t.ReversedDays - t.ExpiredDays), cancellationToken) ?? 0m;

        var effective = bal.AvailableDays - Math.Max(0m, expiredTransferDays);
        return effective > 0m ? effective : 0m;
    }

    public async Task ReserveForLeaveRequestAsync(
        long companyId,
        long employeeId,
        long leaveRequestId,
        short leaveYear,
        DateOnly startDate,
        DateOnly endDate,
        decimal days,
        CancellationToken cancellationToken)
    {
        var policy = await GetPolicyReadOnlyAsync(companyId, leaveYear, cancellationToken)
            ?? throw new ProfileRuleException("Special Permission Leave policy is not active.");

        var hasOverlap = await db.LeaveRequests.AsNoTracking()
            .AnyAsync(r => r.CompanyId == companyId && r.EmployeeId == employeeId && r.Id != leaveRequestId
                && (r.Status == "Pending" || r.Status == "Approved")
                && r.StartDate <= endDate && r.EndDate >= startDate, cancellationToken);

        await ExecuteInTransactionAsync(async () =>
        {
            var bal = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, employeeId, leaveYear, cancellationToken);

            // Prevent duplicate reservation if editing an already-reserved request
            var existingReserved = await db.SplTransactions.AsNoTracking()
                .Where(t => t.CompanyId == companyId && t.ReferenceLeaveRequestId == leaveRequestId && t.TransactionType == SplRules.TxTypes.LeaveReserved)
                .SumAsync(t => (decimal?)t.DebitDays, cancellationToken) ?? 0m;

            var delta = days - existingReserved;
            if (delta == 0m) return true;

            var unexpiredAvail = await GetAvailableUnexpiredSplAsync(companyId, employeeId, leaveYear, startDate, cancellationToken);
            SplRules.ValidateLeaveApplication(policy, delta > 0m ? delta : days, unexpiredAvail + Math.Max(0m, existingReserved), startDate, endDate, hasOverlap);

            bal.ReservedDays = Math.Max(0m, bal.ReservedDays + delta);
            bal.AvailableDays = SplRules.ComputeAvailable(
                bal.EntitledDays, bal.ReceivedDays, bal.TransferredOutDays,
                bal.ReservedDays, bal.ConsumedDays, bal.ExpiredDays);
            bal.ModifiedDate = DateTime.UtcNow;

            // Reserve against recipient transfer lots (FIFO by expiry then transfer date)
            if (delta > 0m)
            {
                var toReserve = delta;
                var lots = await db.SplTransfers
                    .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == leaveYear
                        && t.RecipientEmployeeId == employeeId && !t.IsDeleted
                        && (t.TransferStatus == "Completed" || t.TransferStatus == "PartiallyReversed")
                        && (t.ExpiryDate == null || t.ExpiryDate >= startDate))
                    .OrderBy(t => t.ExpiryDate ?? DateOnly.MaxValue)
                    .ThenBy(t => t.TransferDate)
                    .ToListAsync(cancellationToken);

                foreach (var lot in lots)
                {
                    if (toReserve <= 0m) break;
                    var lotAvail = SplRules.ReversibleDays(lot);
                    if (lotAvail <= 0m) continue;
                    var take = Math.Min(lotAvail, toReserve);
                    lot.ReservedDays += take;
                    toReserve -= take;
                }
            }

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                LeaveYear = leaveYear,
                EmployeeId = employeeId,
                TransactionType = SplRules.TxTypes.LeaveReserved,
                CreditDays = delta < 0m ? -delta : 0m,
                DebitDays = delta > 0m ? delta : 0m,
                ReferenceLeaveRequestId = leaveRequestId,
                OriginalEntitlementOwnerId = employeeId,
                Description = $"Reserved {days:0.##} SPL day(s) for leave request ({startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd})",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    public async Task ConsumeForApprovedLeaveAsync(
        long companyId,
        long employeeId,
        long leaveRequestId,
        short leaveYear,
        decimal days,
        long? actorUserId,
        CancellationToken cancellationToken)
    {
        var policy = await GetPolicyReadOnlyAsync(companyId, leaveYear, cancellationToken);
        if (policy is null) return;

        await ExecuteInTransactionAsync(async () =>
        {
            // Guard against double consumption
            var alreadyConsumed = await db.SplTransactions.AsNoTracking()
                .AnyAsync(t => t.CompanyId == companyId && t.ReferenceLeaveRequestId == leaveRequestId && t.TransactionType == SplRules.TxTypes.LeaveConsumed, cancellationToken);
            if (alreadyConsumed) return true;

            var bal = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, employeeId, leaveYear, cancellationToken);
            var hadReservation = await db.SplTransactions.AsNoTracking()
                .AnyAsync(t => t.CompanyId == companyId && t.ReferenceLeaveRequestId == leaveRequestId && t.TransactionType == SplRules.TxTypes.LeaveReserved, cancellationToken);

            if (hadReservation)
                bal.ReservedDays = Math.Max(0m, bal.ReservedDays - days);

            bal.ConsumedDays += days;
            bal.AvailableDays = SplRules.ComputeAvailable(
                bal.EntitledDays, bal.ReceivedDays, bal.TransferredOutDays,
                bal.ReservedDays, bal.ConsumedDays, bal.ExpiredDays);
            bal.ModifiedDate = DateTime.UtcNow;

            // Convert reserved transfer lot days into consumed days (FIFO) so consumed lots cannot be reversed
            var toConsume = days;
            var lots = await db.SplTransfers
                .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == leaveYear
                    && t.RecipientEmployeeId == employeeId && !t.IsDeleted
                    && (t.TransferStatus == "Completed" || t.TransferStatus == "PartiallyReversed"))
                .OrderBy(t => t.ExpiryDate ?? DateOnly.MaxValue)
                .ThenBy(t => t.TransferDate)
                .ToListAsync(cancellationToken);

            long? primaryOwnerId = employeeId;
            foreach (var lot in lots)
            {
                if (toConsume <= 0m) break;
                var fromReserved = Math.Min(lot.ReservedDays, toConsume);
                if (fromReserved > 0m)
                {
                    lot.ReservedDays -= fromReserved;
                    lot.ConsumedDays += fromReserved;
                    toConsume -= fromReserved;
                    primaryOwnerId = lot.OriginalOwnerEmployeeId;
                }
                else
                {
                    var free = SplRules.ReversibleDays(lot);
                    if (free <= 0m) continue;
                    var take = Math.Min(free, toConsume);
                    lot.ConsumedDays += take;
                    toConsume -= take;
                    primaryOwnerId = lot.OriginalOwnerEmployeeId;
                }
            }

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                LeaveYear = leaveYear,
                EmployeeId = employeeId,
                TransactionType = SplRules.TxTypes.LeaveConsumed,
                CreditDays = 0m,
                DebitDays = hadReservation ? 0m : days, // If already debited on reservation, avoid double-debit in net sum
                ReferenceLeaveRequestId = leaveRequestId,
                OriginalEntitlementOwnerId = primaryOwnerId,
                Description = $"Approved SPL leave consumed ({days:0.##} day(s))",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = actorUserId
            });

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    public async Task ReleaseForRejectedOrCancelledLeaveAsync(
        long companyId,
        long employeeId,
        long leaveRequestId,
        short leaveYear,
        decimal days,
        bool wasApproved,
        long? actorUserId,
        CancellationToken cancellationToken)
    {
        var policy = await GetPolicyReadOnlyAsync(companyId, leaveYear, cancellationToken);
        if (policy is null) return;

        await ExecuteInTransactionAsync(async () =>
        {
            // Prevent duplicate restoration
            var alreadyReleased = await db.SplTransactions.AsNoTracking()
                .AnyAsync(t => t.CompanyId == companyId && t.ReferenceLeaveRequestId == leaveRequestId && t.TransactionType == SplRules.TxTypes.LeaveReversed, cancellationToken);
            if (alreadyReleased) return true;

            var bal = await GetOrCreateBalanceLockedAsync(companyId, policy.Id, employeeId, leaveYear, cancellationToken);

            if (wasApproved)
                bal.ConsumedDays = Math.Max(0m, bal.ConsumedDays - days);
            else
                bal.ReservedDays = Math.Max(0m, bal.ReservedDays - days);

            bal.AvailableDays = SplRules.ComputeAvailable(
                bal.EntitledDays, bal.ReceivedDays, bal.TransferredOutDays,
                bal.ReservedDays, bal.ConsumedDays, bal.ExpiredDays);
            bal.ModifiedDate = DateTime.UtcNow;

            // Release lot reservations/consumption
            var toRestore = days;
            var lots = await db.SplTransfers
                .Where(t => t.CompanyId == companyId && t.PolicyId == policy.Id && t.LeaveYear == leaveYear
                    && t.RecipientEmployeeId == employeeId && !t.IsDeleted)
                .OrderByDescending(t => t.TransferDate)
                .ToListAsync(cancellationToken);

            foreach (var lot in lots)
            {
                if (toRestore <= 0m) break;
                if (wasApproved && lot.ConsumedDays > 0m)
                {
                    var take = Math.Min(lot.ConsumedDays, toRestore);
                    lot.ConsumedDays -= take;
                    toRestore -= take;
                }
                else if (!wasApproved && lot.ReservedDays > 0m)
                {
                    var take = Math.Min(lot.ReservedDays, toRestore);
                    lot.ReservedDays -= take;
                    toRestore -= take;
                }
            }

            db.SplTransactions.Add(new SplTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PolicyId = policy.Id,
                LeaveYear = leaveYear,
                EmployeeId = employeeId,
                TransactionType = SplRules.TxTypes.LeaveReversed,
                CreditDays = days,
                DebitDays = 0m,
                ReferenceLeaveRequestId = leaveRequestId,
                OriginalEntitlementOwnerId = employeeId,
                Description = wasApproved
                    ? $"Cancelled approved SPL leave — restored {days:0.##} day(s)"
                    : $"Rejected/cancelled pending SPL leave — released {days:0.##} reserved day(s)",
                TransactionDate = DateTime.UtcNow,
                CreatedBy = actorUserId
            });

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    // ─── Private Helpers ──────────────────────────────────────────────────────────

    async Task<SplPolicy> GetOrCreatePolicyAsync(long companyId, short year, CancellationToken cancellationToken)
    {
        var policy = await db.SplPolicies
            .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.LeaveYear == year && !p.IsDeleted, cancellationToken);
        if (policy is not null)
        {
            if (policy.LeaveTypeId is null)
            {
                await EnsureSplLeaveTypeAsync(policy, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            return policy;
        }

        policy = new SplPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            IsEnabled = true,
            LeaveName = "Special Permission Leave",
            LeaveCode = "SPL",
            Description = "Configurable leadership Special Permission Leave with voluntary balance transfer.",
            Status = "Active",
            EffectiveFrom = new DateOnly(year, 1, 1),
            EffectiveTo = new DateOnly(year, 12, 31),
            LeaveYear = year,
            EnableSalaryStructureEligibility = true,
            EnableManualLeaderEligibility = true,
            EnableAutoEligibilityValidation = true,
            AllowHrEligibilityOverride = true,
            EntitlementMethod = "Individual",
            RenewalFrequency = "Annual",
            AnnualRenewalEnabled = true,
            ExpiryHandling = "Lapse",
            AllowAdditionalGrants = true,
            AllowNegativeBalance = false,
            TransfersEnabled = true,
            AllowTransferToAnyActiveEmployee = true,
            AllowMultipleTransfers = true,
            AllowPartialDayTransfer = true,
            MinTransferableUnit = 0.5m,
            RequireTransferReason = true,
            RequireTransferRemarks = false,
            RequireTransferApproval = false,
            AllowTransferCancellation = true,
            AllowTransferReversal = true,
            AllowSelfTransfer = false,
            AllowRecipientRedistribution = false,
            TransferApprovalMode = "NoApproval",
            LeaveApplicationApprovalMode = "ExistingWorkflow",
            ConfigurationVersion = 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };

        db.SplPolicies.Add(policy);
        await EnsureSplLeaveTypeAsync(policy, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return policy;
    }

    Task<SplPolicy?> GetPolicyReadOnlyAsync(long companyId, short year, CancellationToken cancellationToken) =>
        db.SplPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.LeaveYear == year && !p.IsDeleted, cancellationToken);

    async Task EnsureSplLeaveTypeAsync(SplPolicy policy, CancellationToken cancellationToken)
    {
        var code = string.IsNullOrWhiteSpace(policy.LeaveCode) ? "SPL" : policy.LeaveCode.Trim().ToUpperInvariant();
        var lt = await db.LeaveTypes
            .FirstOrDefaultAsync(x => x.CompanyId == policy.CompanyId && !x.IsDeleted && (x.Id == policy.LeaveTypeId || x.Code == code), cancellationToken);

        if (lt is null)
        {
            lt = new LeaveType
            {
                PublicId = Guid.NewGuid(),
                CompanyId = policy.CompanyId,
                Code = code,
                Name = policy.LeaveName,
                MaxDaysPerYear = 0m,
                IsPaid = true,
                IsCarryForward = policy.CarryForwardEnabled,
                MaxCarryForwardDays = policy.MaxCarryForwardDays,
                RequiresApproval = true,
                Description = policy.Description ?? "Special Permission Leave (balance-transferred)",
                AccrualFrequency = "OnApproval",
                HoursPerDay = 8m,
                IsEncashable = false,
                Category = "Special",
                IsDescriptionMandatory = true,
                IsActive = policy.IsEnabled && string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.LeaveTypes.Add(lt);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            lt.Name = policy.LeaveName;
            lt.IsCarryForward = policy.CarryForwardEnabled;
            lt.MaxCarryForwardDays = policy.MaxCarryForwardDays;
            lt.IsActive = policy.IsEnabled && string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase);
            lt.ModifiedDate = DateTime.UtcNow;
            lt.ModifiedBy = currentUser.UserId;
        }

        policy.LeaveTypeId = lt.Id;
    }

    async Task<SplBalance> GetOrCreateBalanceLockedAsync(long companyId, long policyId, long employeeId, short year, CancellationToken cancellationToken)
    {
        var bal = await db.SplBalances
            .FirstOrDefaultAsync(b => b.CompanyId == companyId && b.PolicyId == policyId && b.EmployeeId == employeeId && b.LeaveYear == year, cancellationToken);

        if (bal is not null) return bal;

        bal = new SplBalance
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            PolicyId = policyId,
            EmployeeId = employeeId,
            LeaveYear = year,
            CreatedDate = DateTime.UtcNow
        };
        db.SplBalances.Add(bal);
        await db.SaveChangesAsync(cancellationToken);
        return bal;
    }

    async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (!db.Database.IsRelational() || db.Database.CurrentTransaction is not null)
            return await action();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var result = await action();
            await tx.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    async Task<HashSet<long>> ResolveCurrentlyEligibleLeaderIdsAsync(long companyId, SplPolicy policy, CancellationToken cancellationToken)
    {
        if (!policy.IsEnabled || !string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase))
            return [];

        var today = DateOnly.FromDateTime(DateTime.Today);
        var manualRows = await db.SplLeadershipEligibilities.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.PolicyId == policy.Id && !x.IsDeleted && x.IsActive
                && x.EffectiveFrom <= today && (x.EffectiveTo == null || x.EffectiveTo >= today))
            .ToListAsync(cancellationToken);

        var manualSet = manualRows.Select(x => x.EmployeeId).ToHashSet();
        var overrideSet = manualRows.Where(x => x.IsHrOverride).Select(x => x.EmployeeId).ToHashSet();

        var salStructSet = await GetEligibleSalaryStructureIdSetAsync(companyId, policy.Id, cancellationToken);
        var salaryEligibleEmpIds = salStructSet.Count == 0
            ? new HashSet<long>()
            : (await db.EmployeeSalaries.AsNoTracking()
                .Where(es => es.CompanyId == companyId && !es.IsDeleted && es.SalaryStructureId != null
                    && salStructSet.Contains(es.SalaryStructureId.Value)
                    && (es.EffectiveTo == null || es.EffectiveTo >= today))
                .Select(es => es.EmployeeId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

        var candidateIds = manualSet.Union(salaryEligibleEmpIds).ToList();
        if (candidateIds.Count == 0) return [];

        var activeIds = (await db.Employees.AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.IsActive && candidateIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var result = new HashSet<long>();
        foreach (var empId in activeIds)
        {
            if (SplRules.IsLeaderEligible(
                true, policy,
                salaryEligibleEmpIds.Contains(empId),
                manualSet.Contains(empId),
                overrideSet.Contains(empId)))
            {
                result.Add(empId);
            }
        }
        return result;
    }

    async Task<HashSet<long>> GetEligibleSalaryStructureIdSetAsync(long companyId, long policyId, CancellationToken cancellationToken) =>
        (await db.SplPolicySalaryStructures.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.PolicyId == policyId && !x.IsDeleted)
            .Select(x => x.SalaryStructureId)
            .ToListAsync(cancellationToken)).ToHashSet();

    async Task<SplPolicyDto> MapPolicyAsync(SplPolicy policy, CancellationToken cancellationToken)
    {
        Guid? branchPub = null;
        if (policy.BranchId is long bId)
        {
            branchPub = await db.Branches.AsNoTracking().Where(b => b.Id == bId).Select(b => (Guid?)b.PublicId).FirstOrDefaultAsync(cancellationToken);
        }

        Guid? ltPub = null;
        if (policy.LeaveTypeId is long ltId)
        {
            ltPub = await db.LeaveTypes.AsNoTracking().Where(lt => lt.Id == ltId).Select(lt => (Guid?)lt.PublicId).FirstOrDefaultAsync(cancellationToken);
        }

        var salIds = await GetEligibleSalaryStructureIdSetAsync(policy.CompanyId, policy.Id, cancellationToken);
        var salPubs = salIds.Count == 0
            ? new List<Guid>()
            : await db.SalaryStructures.AsNoTracking().Where(s => salIds.Contains(s.Id)).Select(s => s.PublicId).ToListAsync(cancellationToken);

        var deptIds = ParseLongCsv(policy.AllowedRecipientDepartmentIdsCsv);
        var deptPubs = deptIds.Count == 0
            ? new List<Guid>()
            : await db.Departments.AsNoTracking().Where(d => deptIds.Contains(d.Id)).Select(d => d.PublicId).ToListAsync(cancellationToken);

        return new SplPolicyDto(
            policy.PublicId,
            branchPub,
            ltPub,
            policy.IsEnabled,
            policy.LeaveName,
            policy.LeaveCode,
            policy.Description,
            policy.Status,
            policy.EffectiveFrom,
            policy.EffectiveTo,
            policy.LeaveYear,
            ParseStringCsv(policy.ApplicableCategoriesCsv).ToList(),
            policy.EnableSalaryStructureEligibility,
            salPubs,
            policy.EnableManualLeaderEligibility,
            policy.EnableAutoEligibilityValidation,
            policy.AllowHrEligibilityOverride,
            policy.EntitlementMethod,
            policy.FixedEntitlementDays,
            policy.RenewalFrequency,
            policy.AnnualRenewalEnabled,
            policy.EntitlementEffectiveDate,
            policy.EntitlementExpiryDate,
            policy.CarryForwardEnabled,
            policy.MaxCarryForwardDays,
            policy.ExpiryHandling,
            policy.MaxEntitlementDays,
            policy.AllowAdditionalGrants,
            policy.AllowNegativeBalance,
            policy.TransfersEnabled,
            policy.AllowTransferToAnyActiveEmployee,
            deptPubs,
            ParseStringCsv(policy.AllowedRecipientCategoriesCsv).ToList(),
            policy.AllowMultipleTransfers,
            policy.MaxDaysPerTransfer,
            policy.MaxCumulativeDaysPerRecipient,
            policy.AllowPartialDayTransfer,
            policy.MinTransferableUnit,
            policy.RequireTransferReason,
            policy.RequireTransferRemarks,
            policy.RequireTransferApproval,
            policy.AllowTransferCancellation,
            policy.AllowTransferReversal,
            policy.AllowSelfTransfer,
            policy.AllowRecipientRedistribution,
            policy.TransferApprovalMode,
            policy.LeaveApplicationApprovalMode,
            policy.ConfigurationVersion,
            policy.ModifiedDate);
    }

    sealed record EmpInfo(
        long Id,
        Guid PublicId,
        string EmployeeCode,
        string Name,
        bool IsActive,
        long? DepartmentId,
        Guid? DepartmentPublicId,
        string? DepartmentName,
        string? DesignationName,
        long? SalaryStructureId,
        Guid? SalaryStructurePublicId,
        string? SalaryStructureName);

    async Task<Dictionary<long, EmpInfo>> LoadEmployeeInfoMapAsync(long companyId, List<long> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return [];
        var emps = await db.Employees.AsNoTracking()
            .Where(e => e.CompanyId == companyId && ids.Contains(e.Id))
            .Select(e => new { e.Id, e.PublicId, e.EmployeeCode, e.FirstName, e.LastName, e.IsActive, e.DepartmentId, e.DesignationId })
            .ToListAsync(cancellationToken);

        var deptIds = emps.Where(e => e.DepartmentId.HasValue).Select(e => e.DepartmentId!.Value).Distinct().ToList();
        var depts = deptIds.Count == 0 ? [] : await db.Departments.AsNoTracking()
            .Where(d => deptIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => new { d.PublicId, d.Name }, cancellationToken);

        var desIds = emps.Where(e => e.DesignationId.HasValue).Select(e => e.DesignationId!.Value).Distinct().ToList();
        var desigs = desIds.Count == 0 ? [] : await db.Designations.AsNoTracking()
            .Where(d => desIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Name, cancellationToken);

        var salaries = await db.EmployeeSalaries.AsNoTracking()
            .Where(es => es.CompanyId == companyId && !es.IsDeleted && ids.Contains(es.EmployeeId) && es.SalaryStructureId != null)
            .OrderByDescending(es => es.EffectiveFrom)
            .ToListAsync(cancellationToken);

        var latestSalByEmp = salaries.GroupBy(s => s.EmployeeId).ToDictionary(g => g.Key, g => g.First().SalaryStructureId!.Value);
        var salStructIds = latestSalByEmp.Values.Distinct().ToList();
        var salStructs = salStructIds.Count == 0 ? [] : await db.SalaryStructures.AsNoTracking()
            .Where(s => salStructIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => new { s.PublicId, s.Name }, cancellationToken);

        return emps.ToDictionary(e => e.Id, e =>
        {
            var dept = e.DepartmentId.HasValue ? depts.GetValueOrDefault(e.DepartmentId.Value) : null;
            var des = e.DesignationId.HasValue ? desigs.GetValueOrDefault(e.DesignationId.Value) : null;
            long? sid = latestSalByEmp.TryGetValue(e.Id, out var sVal) ? sVal : null;
            var sInfo = sid.HasValue ? salStructs.GetValueOrDefault(sid.Value) : null;
            return new EmpInfo(
                e.Id, e.PublicId, e.EmployeeCode, $"{e.FirstName} {e.LastName}".Trim(),
                e.IsActive, e.DepartmentId, dept?.PublicId, dept?.Name, des,
                sid, sInfo?.PublicId, sInfo?.Name);
        });
    }

    async Task<IReadOnlyList<SplEmployeeLookupDto>> LoadEmployeeLookupsAsync(long companyId, long? policyId, short year, string? search, CancellationToken cancellationToken)
    {
        var q = db.Employees.AsNoTracking().Where(e => e.CompanyId == companyId && !e.IsDeleted && e.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim();
            q = q.Where(e => e.FirstName.Contains(t) || e.LastName.Contains(t) || e.EmployeeCode.Contains(t));
        }
        var emps = await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).Take(250).ToListAsync(cancellationToken);
        return await HydrateEmployeeLookupsAsync(companyId, policyId, year, emps, cancellationToken);
    }

    async Task<IReadOnlyList<SplEmployeeLookupDto>> HydrateEmployeeLookupsAsync(long companyId, long? policyId, short year, List<Employee> emps, CancellationToken cancellationToken)
    {
        if (emps.Count == 0) return [];
        var ids = emps.Select(e => e.Id).ToList();
        var infoMap = await LoadEmployeeInfoMapAsync(companyId, ids, cancellationToken);
        var balMap = policyId is null
            ? new Dictionary<long, decimal>()
            : await db.SplBalances.AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.PolicyId == policyId.Value && b.LeaveYear == year && ids.Contains(b.EmployeeId))
                .ToDictionaryAsync(b => b.EmployeeId, b => b.AvailableDays, cancellationToken);

        return emps.Select(e =>
        {
            var info = infoMap.GetValueOrDefault(e.Id);
            return new SplEmployeeLookupDto(
                e.PublicId,
                e.EmployeeCode,
                $"{e.FirstName} {e.LastName}".Trim(),
                info?.DepartmentName,
                info?.DesignationName,
                info?.SalaryStructureName,
                e.IsActive,
                balMap.GetValueOrDefault(e.Id, 0m));
        }).ToList();
    }

    async Task<IReadOnlyList<SplTransferDto>> MapTransfersAsync(long companyId, List<SplTransfer> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var empIds = rows.SelectMany(r => new[] { r.SourceEmployeeId, r.RecipientEmployeeId, r.OriginalOwnerEmployeeId }).Distinct().ToList();
        var empMap = await LoadEmployeeInfoMapAsync(companyId, empIds, cancellationToken);
        var userIds = rows.Where(r => r.CreatedBy.HasValue).Select(r => r.CreatedBy!.Value).Distinct().ToList();
        var users = userIds.Count == 0 ? [] : await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim(), cancellationToken);

        return rows.Select(r =>
        {
            var src = empMap.GetValueOrDefault(r.SourceEmployeeId);
            var rec = empMap.GetValueOrDefault(r.RecipientEmployeeId);
            var own = empMap.GetValueOrDefault(r.OriginalOwnerEmployeeId);
            var createdByName = r.CreatedBy.HasValue ? users.GetValueOrDefault(r.CreatedBy.Value) : null;
            return new SplTransferDto(
                r.PublicId,
                r.LeaveYear,
                src?.PublicId ?? Guid.Empty,
                src?.EmployeeCode ?? "",
                src?.Name ?? "Unknown",
                rec?.PublicId ?? Guid.Empty,
                rec?.EmployeeCode ?? "",
                rec?.Name ?? "Unknown",
                rec?.DepartmentName,
                own?.PublicId ?? src?.PublicId ?? Guid.Empty,
                own?.Name ?? src?.Name ?? "Unknown",
                r.Days,
                r.ConsumedDays,
                r.ReservedDays,
                r.ReversedDays,
                SplRules.ReversibleDays(r),
                r.TransferDate,
                r.EffectiveDate,
                r.ExpiryDate,
                r.Reason,
                r.Remarks,
                r.TransferStatus,
                r.ApprovalStatus,
                r.RejectionReason,
                createdByName);
        }).ToList();
    }

    async Task<IReadOnlyList<SplTransactionDto>> MapTransactionsAsync(long companyId, List<SplTransaction> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var empIds = rows.Select(r => r.EmployeeId)
            .Concat(rows.Where(r => r.OriginalEntitlementOwnerId.HasValue).Select(r => r.OriginalEntitlementOwnerId!.Value))
            .Distinct().ToList();
        var empMap = await LoadEmployeeInfoMapAsync(companyId, empIds, cancellationToken);

        var xferIds = rows.Where(r => r.ReferenceTransferId.HasValue).Select(r => r.ReferenceTransferId!.Value).Distinct().ToList();
        var xferMap = xferIds.Count == 0 ? [] : await db.SplTransfers.AsNoTracking()
            .Where(t => xferIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.PublicId, cancellationToken);

        var lrIds = rows.Where(r => r.ReferenceLeaveRequestId.HasValue).Select(r => r.ReferenceLeaveRequestId!.Value).Distinct().ToList();
        var lrMap = lrIds.Count == 0 ? [] : await db.LeaveRequests.AsNoTracking()
            .Where(l => lrIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.PublicId, cancellationToken);

        return rows.Select(r =>
        {
            var emp = empMap.GetValueOrDefault(r.EmployeeId);
            var own = r.OriginalEntitlementOwnerId.HasValue ? empMap.GetValueOrDefault(r.OriginalEntitlementOwnerId.Value) : null;
            return new SplTransactionDto(
                r.PublicId,
                r.LeaveYear,
                emp?.PublicId ?? Guid.Empty,
                emp?.EmployeeCode ?? "",
                emp?.Name ?? "Unknown",
                r.TransactionType,
                r.CreditDays,
                r.DebitDays,
                r.ReferenceTransferId.HasValue && xferMap.TryGetValue(r.ReferenceTransferId.Value, out var xPub) ? xPub : null,
                r.ReferenceLeaveRequestId.HasValue && lrMap.TryGetValue(r.ReferenceLeaveRequestId.Value, out var lPub) ? lPub : null,
                own?.Name,
                r.Description,
                r.TransactionDate);
        }).ToList();
    }

    async Task WriteAuditAsync(long companyId, string action, string entityType, Guid? entityPublicId, string? oldJson, string? newJson, string? remarks, CancellationToken cancellationToken)
    {
        string? actorName = null;
        if (currentUser.UserId is long uid)
        {
            actorName = await db.Users.AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => (u.FirstName + " " + u.LastName).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }

        db.SplAuditLogs.Add(new SplAuditLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Action = action,
            EntityType = entityType,
            EntityPublicId = entityPublicId,
            OldValuesJson = oldJson,
            NewValuesJson = newJson,
            Remarks = remarks,
            PerformedByUserId = currentUser.UserId,
            PerformedByName = actorName ?? "System",
            PerformedAt = DateTime.UtcNow
        });
    }

    long RequireCompanyId() =>
        currentUser.CompanyId ?? throw new ProfileRuleException("Active company context is required.");

    bool IsHrOrSuperAdmin() =>
        currentUser.IsSystemAdmin ||
        currentUser.Roles.Any(r =>
            r.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase) ||
            r.Contains("HR ADMIN", StringComparison.OrdinalIgnoreCase) ||
            r.Equals("HR", StringComparison.OrdinalIgnoreCase));

    bool CanViewOrgWide() =>
        IsHrOrSuperAdmin() ||
        currentUser.Permissions.Contains(Permissions.Spl.ViewOrgHistory) ||
        currentUser.Permissions.Contains(Permissions.Spl.ManagePolicy) ||
        currentUser.Permissions.Contains(Permissions.Spl.ViewReports);

    void RequireConfigViewer()
    {
        if (IsHrOrSuperAdmin()
            || currentUser.Permissions.Contains(Permissions.Spl.ViewConfig)
            || currentUser.Permissions.Contains(Permissions.Spl.ManagePolicy))
            return;
        throw new ProfileRuleException("You do not have permission to view SPL configuration.");
    }

    void RequirePolicyManager()
    {
        if (IsHrOrSuperAdmin() || currentUser.Permissions.Contains(Permissions.Spl.ManagePolicy)) return;
        throw new ProfileRuleException("You do not have permission to manage SPL policy.");
    }

    void RequireEligibilityManager()
    {
        if (IsHrOrSuperAdmin()
            || currentUser.Permissions.Contains(Permissions.Spl.ManageEligibility)
            || currentUser.Permissions.Contains(Permissions.Spl.ManagePolicy))
            return;
        throw new ProfileRuleException("You do not have permission to manage SPL leadership eligibility.");
    }

    void RequireEntitlementGranter()
    {
        if (IsHrOrSuperAdmin() || currentUser.Permissions.Contains(Permissions.Spl.GrantEntitlement)) return;
        throw new ProfileRuleException("You do not have permission to grant SPL entitlements.");
    }

    void RequireTransferApprover()
    {
        if (IsHrOrSuperAdmin() || currentUser.Permissions.Contains(Permissions.Spl.ApproveTransfer)) return;
        throw new ProfileRuleException("You do not have permission to approve or reject SPL transfers.");
    }

    void RequireTransferReverser()
    {
        if (IsHrOrSuperAdmin() || currentUser.Permissions.Contains(Permissions.Spl.ReverseTransfer)) return;
        throw new ProfileRuleException("You do not have permission to reverse SPL transfers.");
    }

    void RequireReportsViewer()
    {
        if (IsHrOrSuperAdmin()
            || currentUser.Permissions.Contains(Permissions.Spl.ViewReports)
            || currentUser.Permissions.Contains(Permissions.Spl.ViewOrgHistory))
            return;
        throw new ProfileRuleException("You do not have permission to view SPL reports.");
    }

    static bool NameMatches(string fullName, string firstName, string target)
    {
        var normFull = NormalizeAlpha(fullName);
        var normFirst = NormalizeAlpha(firstName);
        var normTarget = NormalizeAlpha(target);
        if (normFull.Equals(normTarget, StringComparison.OrdinalIgnoreCase)
            || normFirst.Equals(normTarget, StringComparison.OrdinalIgnoreCase)
            || normFull.StartsWith(normTarget, StringComparison.OrdinalIgnoreCase))
            return true;
        // Handle minor spelling variants (e.g., Dhanajeyan / Dhananjeyan, Jagadeesh / Jagadees)
        if (normTarget.Length >= 5 && normFull.StartsWith(normTarget[..Math.Min(5, normTarget.Length)], StringComparison.OrdinalIgnoreCase))
            return LevenshteinDistance(normFirst, normTarget.Split(' ')[0]) <= 2;
        return false;
    }

    static string NormalizeAlpha(string s) =>
        new string((s ?? "").Trim().ToLowerInvariant().Where(c => char.IsLetter(c) || c == ' ').ToArray());

    static int LevenshteinDistance(string a, string b)
    {
        if (string.IsNullOrEmpty(a)) return b.Length;
        if (string.IsNullOrEmpty(b)) return a.Length;
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    static string? JoinCsv(IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0) return null;
        var clean = values.Select(v => v?.Trim()).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return clean.Count == 0 ? null : string.Join(',', clean);
    }

    static HashSet<long> ParseLongCsv(string? csv)
    {
        var set = new HashSet<long>();
        if (string.IsNullOrWhiteSpace(csv)) return set;
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (long.TryParse(part, out var v)) set.Add(v);
        return set;
    }

    static HashSet<string> ParseStringCsv(string? csv)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(csv)) return set;
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            set.Add(part);
        return set;
    }

    static string NormalizeOption(string? value, string[] allowed, string fallback) =>
        allowed.FirstOrDefault(a => string.Equals(a, value?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? fallback;

    static string Csv(string value) =>
        $"\"{(value ?? "").Replace("\"", "\"\"")}\"";
}
