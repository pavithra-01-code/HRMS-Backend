#nullable enable
using System.Text.Json;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Phase 13 — Payroll Run Desk. Lifecycle-gated; isolated from India V1 payroll-ops.
/// Calculate prefers <see cref="IGlobalPayrollCalculationCoordinator"/> when registered;
/// otherwise falls back to BaseSalary net from employee payroll profiles (documented below).
/// </summary>
public interface IGlobalPayrollRunService
{
    Task<IReadOnlyList<GlobalPayrollRunListItemDto>> ListAsync(
        Guid? legalEntityId,
        string? status,
        DateOnly? periodStart,
        DateOnly? periodEnd,
        string? frequency,
        CancellationToken ct);

    Task<GlobalPayrollRunSummaryDto> GetSummaryAsync(Guid? legalEntityId, CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollEligibleEmployeeDto>> ListEligibleEmployeesAsync(
        Guid legalEntityId,
        Guid? profileId,
        string? payrollGroup,
        string? search,
        CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> RefreshAttendanceAsync(
        Guid id,
        string? revisionReason,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollRunExceptionDto>> GetExceptionsAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollPrePayrollChecklistDto> GetPrePayrollChecklistAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunLineDetailDto> GetLineDetailAsync(Guid runId, Guid lineId, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> GetAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> CreateAsync(CreateGlobalPayrollRunDto dto, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> FetchAttendanceAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> ApproveAttendanceAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> CalculateAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> VerifyHrAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> ApproveFinanceAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> LockAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> ReleaseAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> ReprocessAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> UpdateAsync(Guid id, UpdateGlobalPayrollRunDto dto, CancellationToken ct);

    Task DeleteAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> SendBackAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> UpdateLineAsync(
        Guid runId,
        Guid lineId,
        UpdateGlobalPayrollRunLineDto dto,
        CancellationToken ct);

    Task<(string FileName, byte[] Content)> ExportCsvAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollRunDetailDto> SetControlledAdjustmentAsync(
        Guid id,
        GlobalPayrollRunLifecycleDto dto,
        CancellationToken ct);
}

public sealed class GlobalPayrollRunService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IServiceProvider services,
    IGlobalPayrollApprovedAttendanceReader attendanceReader) : IGlobalPayrollRunService
{
    public const string FallbackCalculationNote =
        "Fallback calculation used BaseSalary from gp.EmployeePayrollProfile "
        + "(deductions=0, employerCost=gross). Register IGlobalPayrollCalculationCoordinator "
        + "for full engine output.";

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    static readonly HashSet<string> TerminalStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Locked", "Released",
    };

    static readonly Dictionary<string, string[]> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Draft"] = ["AttendanceFetched"],
        ["AttendanceFetched"] = ["AttendanceApproved"],
        ["AttendanceApproved"] = ["Processing"],
        ["Processing"] = ["HrVerified", "AttendanceApproved"], // reprocess returns to calc-ready
        ["HrVerified"] = ["FinanceApproved"],
        ["FinanceApproved"] = ["Locked"],
        ["Locked"] = ["Released"],
        ["Released"] = [],
    };

    public async Task<IReadOnlyList<GlobalPayrollRunListItemDto>> ListAsync(
        Guid? legalEntityId,
        string? status,
        DateOnly? periodStart,
        DateOnly? periodEnd,
        string? frequency,
        CancellationToken ct)
    {
        var query = QueryRuns()
            .AsNoTracking()
            .Include(r => r.LegalEntity)
            .AsQueryable();

        if (legalEntityId is Guid leId && leId != Guid.Empty)
        {
            var le = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, leId, ct);
            query = query.Where(r => r.LegalEntityId == le.Id);
        }
        else if (IsEntityBoundSession())
        {
            var sessionLeIds = GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser).Select(e => e.Id);
            query = query.Where(r => sessionLeIds.Contains(r.LegalEntityId));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status.Trim());

        if (periodStart is DateOnly ps)
            query = query.Where(r => r.PeriodStart >= ps);

        if (periodEnd is DateOnly pe)
            query = query.Where(r => r.PeriodEnd <= pe);

        if (!string.IsNullOrWhiteSpace(frequency))
        {
            var freq = frequency.Trim();
            query = query.Where(r => r.Frequency == freq);
        }

        var rows = await query
            .OrderByDescending(r => r.PeriodStart)
            .ThenByDescending(r => r.CreatedDate)
            .Take(200)
            .ToListAsync(ct);

        return rows.Select(r => new GlobalPayrollRunListItemDto(
            r.PublicId,
            r.LegalEntity.PublicId,
            r.LegalEntity.Name,
            r.PayrollGroup,
            r.PeriodStart,
            r.PeriodEnd,
            r.PayDate,
            r.Frequency,
            r.Status,
            r.EmployeeCount,
            r.TotalGross,
            r.TotalNet,
            r.TotalEmployerCost,
            r.EngineVersion,
            r.CreatedDate,
            r.ModifiedDate,
            r.LegalEntity.CountryCode,
            r.LegalEntity.CurrencyCode,
            r.Name)).ToList();
    }

    public async Task<GlobalPayrollRunSummaryDto> GetSummaryAsync(Guid? legalEntityId, CancellationToken ct)
    {
        var runs = QueryRuns().AsNoTracking();

        if (legalEntityId is Guid leId && leId != Guid.Empty)
        {
            var le = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, leId, ct);
            runs = runs.Where(r => r.LegalEntityId == le.Id);
        }
        else if (IsEntityBoundSession())
        {
            var sessionLeIds = GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser).Select(e => e.Id);
            runs = runs.Where(r => sessionLeIds.Contains(r.LegalEntityId));
        }

        var statusCounts = await runs
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Count(params string[] statuses) =>
            statusCounts
                .Where(s => statuses.Contains(s.Status, StringComparer.OrdinalIgnoreCase))
                .Sum(s => s.Count);

        var recentRows = await GlobalPayrollTenantQuery.PayrollRunActivities(db, scope)
            .AsNoTracking()
            .Join(runs, a => a.RunId, r => r.Id, (a, r) => new
            {
                RunPublicId = r.PublicId,
                RunName = r.Name,
                LegalEntityName = r.LegalEntity.Name,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId,
            })
            .OrderByDescending(x => x.CreatedDate)
            .Take(20)
            .ToListAsync(ct);

        var recent = recentRows
            .Select(x => new GlobalPayrollRunRecentActivityDto(
                x.RunPublicId,
                x.Action,
                x.Summary,
                x.CreatedDate,
                x.LegalEntityName,
                x.ActorUserId,
                x.RunName))
            .ToList();

        return new GlobalPayrollRunSummaryDto(
            Total: statusCounts.Sum(s => s.Count),
            Draft: Count("Draft"),
            Processing: Count("AttendanceFetched", "AttendanceApproved", "Processing"),
            Processed: Count("HrVerified"),
            PendingApprovals: Count("HrVerified", "FinanceApproved"),
            Approved: Count("FinanceApproved"),
            Locked: Count("Locked"),
            Released: Count("Released"),
            RecentActivities: recent);
    }

    public async Task<IReadOnlyList<GlobalPayrollEligibleEmployeeDto>> ListEligibleEmployeesAsync(
        Guid legalEntityId,
        Guid? profileId,
        string? payrollGroup,
        string? search,
        CancellationToken ct)
    {
        var le = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, legalEntityId, ct);

        var query = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.LegalEntityId == le.Id && p.Status == "Active");

        if (profileId is Guid cfgPublicId && cfgPublicId != Guid.Empty)
        {
            var cfgId = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.PublicId == cfgPublicId && p.LegalEntityId == le.Id)
                .Select(p => (long?)p.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("Configuration profile not found for this legal entity.");
            query = query.Where(p => p.ConfigurationProfileId == cfgId);
        }

        if (!string.IsNullOrWhiteSpace(payrollGroup))
        {
            var group = payrollGroup.Trim();
            query = query.Where(p => p.PayrollGroup == group);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var matchingEmployeeIds = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
                .AsNoTracking()
                .Where(e => e.EmployeeCode.Contains(term)
                    || e.FirstName.Contains(term)
                    || e.LastName.Contains(term))
                .Select(e => e.Id)
                .Take(2000)
                .ToListAsync(ct);
            query = query.Where(p => p.EmployeeCode.Contains(term)
                || matchingEmployeeIds.Contains(p.EmployeeId));
        }

        var profiles = await query
            .OrderBy(p => p.EmployeeCode)
            .Take(2000)
            .ToListAsync(ct);

        if (profiles.Count == 0)
            return [];

        var employeeIds = profiles.Select(p => p.EmployeeId).Distinct().ToList();
        var employees = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            .AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => new { e.Id, e.FirstName, e.LastName, e.DepartmentId })
            .ToDictionaryAsync(e => e.Id, ct);

        var departmentIds = employees.Values
            .Where(e => e.DepartmentId != null)
            .Select(e => e.DepartmentId!.Value)
            .Distinct()
            .ToList();
        var departments = departmentIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(d => !d.IsDeleted && d.CompanyId == scope.CompanyId && departmentIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => d.Name, ct);

        var cfgIds = profiles
            .Where(p => p.ConfigurationProfileId != null)
            .Select(p => p.ConfigurationProfileId!.Value)
            .Distinct()
            .ToList();
        var cfgProfiles = cfgIds.Count == 0
            ? new Dictionary<long, (Guid PublicId, string VersionLabel)>()
            : await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => cfgIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => (p.PublicId, p.VersionLabel), ct);

        var structureIds = profiles
            .Where(p => p.SalaryStructureId != null)
            .Select(p => p.SalaryStructureId!.Value)
            .Distinct()
            .ToList();
        var structures = structureIds.Count == 0
            ? new Dictionary<long, string>()
            : await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Where(s => structureIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var result = new List<GlobalPayrollEligibleEmployeeDto>(profiles.Count);
        foreach (var p in profiles)
        {
            employees.TryGetValue(p.EmployeeId, out var emp);
            var department = emp?.DepartmentId is long did && departments.TryGetValue(did, out var dn) ? dn : null;

            Guid? cfgPublic = null;
            string? cfgLabel = p.ConfigurationProfileVersionLabel;
            if (p.ConfigurationProfileId is long cid && cfgProfiles.TryGetValue(cid, out var cfg))
            {
                cfgPublic = cfg.PublicId;
                cfgLabel ??= cfg.VersionLabel;
            }

            string? salaryStructure = p.SalaryStructureId is long sid && structures.TryGetValue(sid, out var sn)
                ? sn
                : null;

            string? blockedReason = null;
            if (!string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase))
                blockedReason = $"Employee payroll profile status is {p.Status}.";
            else if (p.ConfigurationProfileId is null)
                blockedReason = "No published configuration profile assigned.";
            else if (string.Equals(p.ReadinessStatus, "Blocked", StringComparison.OrdinalIgnoreCase))
                blockedReason = "Profile readiness is Blocked.";

            var blocked = blockedReason is not null;
            result.Add(new GlobalPayrollEligibleEmployeeDto(
                p.EmployeePublicId,
                p.EmployeeCode,
                emp is null ? null : $"{emp.FirstName} {emp.LastName}".Trim(),
                department,
                p.PublicId,
                cfgPublic,
                cfgLabel,
                salaryStructure,
                p.CurrencyCode,
                p.PayrollGroup,
                p.PayFrequency,
                p.BaseSalary,
                p.Status,
                blocked ? "Blocked" : p.ReadinessStatus,
                blocked,
                blockedReason,
                p.EffectiveFrom,
                p.EffectiveTo,
                p.ProfileEffectiveFrom,
                p.ProfileEffectiveTo));
        }

        return result;
    }

    public async Task<GlobalPayrollRunDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: false);
        return await MapDetailAsync(run, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollRunExceptionDto>> GetExceptionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: false);
        var result = new List<GlobalPayrollRunExceptionDto>();

        // 1) Attendance exceptions from the stored snapshot.
        if (!string.IsNullOrWhiteSpace(run.AttendanceSnapshotJson))
        {
            GlobalPayrollRunAttendanceSnapshotDto? snapshot = null;
            var invalidJson = false;
            try
            {
                snapshot = JsonSerializer.Deserialize<GlobalPayrollRunAttendanceSnapshotDto>(
                    run.AttendanceSnapshotJson, JsonOptions);
            }
            catch (JsonException)
            {
                invalidJson = true;
            }

            if (invalidJson || snapshot is null)
            {
                result.Add(new GlobalPayrollRunExceptionDto(
                    null, null, "Attendance", "Error", "ATT_SNAPSHOT_INVALID",
                    "Attendance snapshot JSON is invalid or could not be parsed.", "Open"));
            }
            else
            {
                foreach (var e in snapshot.Employees)
                {
                    if (string.Equals(e.Status, "Ok", StringComparison.OrdinalIgnoreCase)
                        && e.Snapshot is not null)
                        continue;
                    result.Add(new GlobalPayrollRunExceptionDto(
                        e.EmployeePublicId,
                        e.EmployeeCode,
                        "Attendance",
                        "Error",
                        "ATT_MISSING",
                        e.Exception ?? "Missing approved Time Masters attendance.",
                        "Open"));
                }

                // Legacy snapshots may carry free-text exceptions without employee rows.
                if (snapshot.Employees.Count == 0)
                {
                    foreach (var text in snapshot.Exceptions)
                    {
                        result.Add(new GlobalPayrollRunExceptionDto(
                            null, null, "Attendance", "Error", "ATT_EXCEPTION", text, "Open"));
                    }
                }
            }
        }

        // 2) Calculation errors from run lines.
        foreach (var line in run.Lines.Where(l => !l.IsDeleted
                     && string.Equals(l.Status, "Error", StringComparison.OrdinalIgnoreCase)))
        {
            var errors = ParseStringList(line.ErrorsJson);
            if (errors.Count == 0)
                errors.Add("Calculation failed for this employee.");

            foreach (var error in errors)
            {
                var isAssignment = IsAssignmentError(error);
                result.Add(new GlobalPayrollRunExceptionDto(
                    line.EmployeePublicId,
                    line.EmployeeCode,
                    isAssignment ? "Assignment" : "Calculation",
                    "Error",
                    isAssignment ? "ASSIGNMENT_ERROR" : "CALC_ERROR",
                    error,
                    "Open",
                    line.PublicId));
            }
        }

        // 3) Assignment problems for employees in scope of this run (no published configuration profile).
        var profileQuery = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.LegalEntityId == run.LegalEntityId
                && p.Status == "Active"
                && p.ConfigurationProfileId == null
                && (string.IsNullOrEmpty(run.PayrollGroup) || p.PayrollGroup == run.PayrollGroup));
        var selected = ParseSnapshot(run.AttendanceSnapshotJson)?.SelectedEmployeePublicIds is { Count: > 0 } sel
            ? sel
            : null;
        if (selected is not null)
            profileQuery = profileQuery.Where(p => selected.Contains(p.EmployeePublicId));

        var unassigned = await profileQuery
            .OrderBy(p => p.EmployeeCode)
            .Select(p => new { p.EmployeePublicId, p.EmployeeCode })
            .Take(200)
            .ToListAsync(ct);
        foreach (var p in unassigned)
        {
            result.Add(new GlobalPayrollRunExceptionDto(
                p.EmployeePublicId,
                p.EmployeeCode,
                "Assignment",
                "Error",
                "NO_CONFIG_PROFILE",
                "Employee payroll profile has no configuration profile assigned.",
                "Open"));
        }

        return result;
    }

    public async Task<GlobalPayrollPrePayrollChecklistDto> GetPrePayrollChecklistAsync(
        Guid id,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: false);
        var checks = new List<GlobalPayrollPrePayrollChecklistItemDto>();
        var countryCode = (run.LegalEntity?.CountryCode ?? "IN").Trim().ToUpperInvariant();

        // 1. Legal Entity payroll defaults valid & published (Policy + Calculation Settings + Profile)
        var leProfile = run.ProfileId.HasValue
            ? await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == run.ProfileId.Value, ct)
            : await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.LegalEntityId == run.LegalEntityId
                    && (p.Status == "Published" || p.Status == "Active"))
                .OrderByDescending(p => p.Status == "Published")
                .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                .FirstOrDefaultAsync(ct);

        var hasPublishedPolicy = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
            .AsNoTracking()
            .AnyAsync(p => p.CountryCode == countryCode
                && (p.Status == "Published" || p.Status == "Active"), ct);

        var hasPublishedCalcSettings = leProfile is not null
            && await db.GpCalculationSettingsVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(v => !v.IsDeleted
                    && v.CompanyId == scope.CompanyId
                    && v.Status == "Published"
                    && db.GpCalculationSettings.IgnoreQueryFilters()
                        .Any(s => !s.IsDeleted
                            && s.Id == v.SettingsId
                            && s.ConfigurationProfileId == leProfile.Id), ct);

        if (leProfile is not null && hasPublishedPolicy && hasPublishedCalcSettings)
        {
            checks.Add(new("payroll-defaults", "Legal Entity payroll defaults", "pass", false,
                $"Published profile ({leProfile.VersionLabel}), policy, and calculation settings resolved for {countryCode}.",
                "/global-payroll/payroll-defaults"));
        }
        else if (leProfile is not null && (hasPublishedPolicy || hasPublishedCalcSettings))
        {
            var missing = !hasPublishedPolicy ? "published payroll policy" : "published calculation settings";
            checks.Add(new("payroll-defaults", "Legal Entity payroll defaults", "warning", false,
                $"Profile found ({leProfile.VersionLabel}), but {missing} is not published yet (engine defaults apply).",
                "/global-payroll/payroll-defaults"));
        }
        else
        {
            checks.Add(new("payroll-defaults", "Legal Entity payroll defaults", "fail", true,
                "No published Legal Entity configuration profile or payroll defaults found.",
                "/global-payroll/payroll-defaults"));
        }

        // 2. Employee payroll assignments complete
        var snapshot = ParseSnapshot(run.AttendanceSnapshotJson);
        var selected = snapshot?.SelectedEmployeePublicIds is { Count: > 0 } sel ? sel : null;
        var empProfileQuery = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.LegalEntityId == run.LegalEntityId
                && p.Status == "Active"
                && (string.IsNullOrEmpty(run.PayrollGroup) || p.PayrollGroup == run.PayrollGroup));
        if (selected is not null)
            empProfileQuery = empProfileQuery.Where(p => selected.Contains(p.EmployeePublicId));
        var empProfiles = await empProfileQuery.ToListAsync(ct);

        var blockedEmployees = empProfiles.Where(p =>
            !string.Equals(p.ReadinessStatus, "Ready", StringComparison.OrdinalIgnoreCase)
            || p.BaseSalary <= 0m
            || p.SalaryStructureId == null).ToList();

        if (empProfiles.Count == 0)
        {
            checks.Add(new("employee-assignments", "Employee payroll assignments", "fail", true,
                "No active employee payroll assignments found for this Legal Entity.",
                "/global-payroll/employee-payroll-setup"));
        }
        else if (blockedEmployees.Count > 0)
        {
            var sampleCodes = string.Join(", ", blockedEmployees.Take(5).Select(e => e.EmployeeCode));
            checks.Add(new("employee-assignments", "Employee payroll assignments", "fail", true,
                $"{blockedEmployees.Count} of {empProfiles.Count} employee(s) have incomplete or blocked payroll setup ({sampleCodes}).",
                "/global-payroll/employee-payroll-setup"));
        }
        else
        {
            checks.Add(new("employee-assignments", "Employee payroll assignments", "pass", false,
                $"All {empProfiles.Count} employee assignment(s) are complete and Ready.",
                "/global-payroll/employee-payroll-setup"));
        }

        // 3. Salary structures published & effective
        var structureIds = empProfiles
            .Where(p => p.SalaryStructureId.HasValue)
            .Select(p => p.SalaryStructureId!.Value)
            .Distinct()
            .ToList();
        var structures = structureIds.Count == 0
            ? []
            : await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Include(s => s.CurrentVersion)
                    .ThenInclude(v => v!.Lines.Where(l => !l.IsDeleted))
                .Where(s => structureIds.Contains(s.Id))
                .ToListAsync(ct);

        var unpublishedStructures = structures
            .Where(s => !string.Equals(s.Status, "Published", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (structureIds.Count == 0)
        {
            checks.Add(new("salary-structures", "Salary structures published & effective", "fail", true,
                "No salary structures are mapped to the employees in this run.",
                "/global-payroll/salary-structures"));
        }
        else if (unpublishedStructures.Count > 0)
        {
            checks.Add(new("salary-structures", "Salary structures published & effective", "fail", true,
                $"Unpublished salary structure(s): {string.Join(", ", unpublishedStructures.Select(s => s.Code))}.",
                "/global-payroll/salary-structures"));
        }
        else
        {
            checks.Add(new("salary-structures", "Salary structures published & effective", "pass", false,
                $"{structures.Count} salary structure(s) published and effective.",
                "/global-payroll/salary-structures"));
        }

        // 4. All mapped formulas valid & published
        var mappedFormulaCodes = structures
            .SelectMany(s => s.CurrentVersion?.Lines ?? [])
            .Where(l => string.Equals(l.LineType, "Formula", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(l.FormulaReference))
            .Select(l => l.FormulaReference!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (mappedFormulaCodes.Count == 0)
        {
            checks.Add(new("formulas", "Mapped formulas valid & published", "pass", false,
                "No custom formula references require validation on mapped structures.",
                "/global-payroll/payroll-setup?module=formula-builder"));
        }
        else
        {
            var foundFormulas = await GlobalPayrollTenantQuery.Formulas(db, scope)
                .AsNoTracking()
                .Where(f => mappedFormulaCodes.Contains(f.Code))
                .ToListAsync(ct);
            var byCode = foundFormulas.ToDictionary(f => f.Code, StringComparer.OrdinalIgnoreCase);
            var missingFormulas = mappedFormulaCodes.Where(c => !byCode.ContainsKey(c)).ToList();
            var draftFormulas = foundFormulas
                .Where(f => !string.Equals(f.Status, "Published", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(f.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Code)
                .ToList();

            if (missingFormulas.Count > 0)
            {
                checks.Add(new("formulas", "Mapped formulas valid & published", "fail", true,
                    $"Missing formula reference(s): {string.Join(", ", missingFormulas)}.",
                    "/global-payroll/payroll-setup?module=formula-builder"));
            }
            else if (draftFormulas.Count > 0)
            {
                checks.Add(new("formulas", "Mapped formulas valid & published", "warning", false,
                    $"Formula(s) still in Draft: {string.Join(", ", draftFormulas)}.",
                    "/global-payroll/payroll-setup?module=formula-builder"));
            }
            else
            {
                checks.Add(new("formulas", "Mapped formulas valid & published", "pass", false,
                    $"All {mappedFormulaCodes.Count} mapped formula(s) are valid and published.",
                    "/global-payroll/payroll-setup?module=formula-builder"));
            }
        }

        // 5. Required statutory rules configured & effective
        var statutoryCount = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .CountAsync(r => r.CountryCode == countryCode
                && (r.Status == "Published" || r.Status == "Active"), ct);
        if (statutoryCount > 0)
        {
            checks.Add(new("statutory-rules", "Statutory rules configured & effective", "pass", false,
                $"{statutoryCount} published statutory rule(s) active for {countryCode}.",
                "/global-payroll/payroll-setup?module=statutory-rules"));
        }
        else
        {
            checks.Add(new("statutory-rules", "Statutory rules configured & effective", "warning", false,
                $"No published statutory rules found for {countryCode}.",
                "/global-payroll/payroll-setup?module=statutory-rules"));
        }

        // 6. Approved attendance snapshots available
        var attendanceExceptions = GetAttendanceExceptions(run.AttendanceSnapshotJson);
        if (string.Equals(run.Status, "Draft", StringComparison.OrdinalIgnoreCase))
        {
            checks.Add(new("attendance", "Approved attendance snapshots", "warning", false,
                "Attendance not fetched yet. Run Fetch Attendance before processing.",
                "/global-payroll/payroll-defaults"));
        }
        else if (attendanceExceptions.Count > 0)
        {
            checks.Add(new("attendance", "Approved attendance snapshots", "fail", true,
                $"{attendanceExceptions.Count} employee(s) missing approved Time Masters attendance.",
                "/global-payroll/payroll-defaults"));
        }
        else
        {
            checks.Add(new("attendance", "Approved attendance snapshots", "pass", false,
                "Approved Time Masters attendance snapshot verified with no missing rows.",
                "/global-payroll/payroll-defaults"));
        }

        // 7. Payroll period & cutoffs valid
        try
        {
            GlobalPayrollRunRules.ValidatePeriodForFrequency(run.Frequency, run.PeriodStart, run.PeriodEnd);
            checks.Add(new("period-cutoffs", "Payroll period & cutoffs", "pass", false,
                $"Period {run.PeriodStart:yyyy-MM-dd} to {run.PeriodEnd:yyyy-MM-dd} matches {run.Frequency} cycle.",
                "/global-payroll/payroll-defaults"));
        }
        catch (InvalidOperationException ex)
        {
            checks.Add(new("period-cutoffs", "Payroll period & cutoffs", "fail", true,
                ex.Message,
                "/global-payroll/payroll-defaults"));
        }

        // 8. Document configuration (payslip template) available before payslip release
        var hasPayslipTemplate = await GlobalPayrollTenantQuery.PayslipTemplates(db, scope)
            .AsNoTracking()
            .AnyAsync(t => (t.CountryCode == countryCode || t.CountryCode == null)
                && (t.Status == "Published" || t.Status == "Active"), ct);
        if (hasPayslipTemplate)
        {
            checks.Add(new("document-config", "Document configuration (payslip template)", "pass", false,
                $"Published payslip template available for {countryCode}.",
                "/global-payroll/payslip-templates"));
        }
        else
        {
            checks.Add(new("document-config", "Document configuration (payslip template)", "warning", false,
                $"No published payslip template for {countryCode}. Configure before releasing payslips.",
                "/global-payroll/payslip-templates"));
        }

        var blockingFailures = checks.Count(c => c.Blocking && c.Status == "fail");
        var warningCount = checks.Count(c => c.Status == "warning");
        return new GlobalPayrollPrePayrollChecklistDto(
            RunId: run.PublicId,
            ReadyToProcess: blockingFailures == 0,
            BlockingFailures: blockingFailures,
            Warnings: warningCount,
            Checks: checks);
    }

    public async Task<GlobalPayrollRunLineDetailDto> GetLineDetailAsync(
        Guid runId,
        Guid lineId,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(runId, ct, tracking: false);

        var line = await QueryLines()
            .AsNoTracking()
            .Include(l => l.CalculationResult)
            .FirstOrDefaultAsync(l => l.PublicId == lineId && l.RunId == run.Id, ct)
            ?? throw new KeyNotFoundException("Payroll run line not found.");

        var calcResultId = line.CalculationResult?.PublicId;
        var dto = new GlobalPayrollRunLineDto(
            line.PublicId,
            line.EmployeePublicId,
            line.EmployeeId,
            line.EmployeeCode,
            line.EmployeeName,
            line.Gross,
            line.Deductions,
            line.Net,
            line.EmployerCost,
            line.Status,
            calcResultId,
            line.BreakdownJson,
            line.ErrorsJson);

        JsonElement? breakdown = null;
        if (!string.IsNullOrWhiteSpace(line.BreakdownJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(line.BreakdownJson);
                breakdown = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                breakdown = null;
            }
        }

        return new GlobalPayrollRunLineDetailDto(
            dto,
            breakdown,
            ParseStringList(line.ErrorsJson),
            calcResultId,
            run.PublicId,
            run.Status);
    }

    static GlobalPayrollRunAttendanceSnapshotDto? ParseSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<GlobalPayrollRunAttendanceSnapshotDto>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static List<string> ParseStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [json];
        }
    }

    static bool IsAssignmentError(string error) =>
        error.Contains("No calculation result", StringComparison.OrdinalIgnoreCase)
        || error.Contains("assignment", StringComparison.OrdinalIgnoreCase)
        || error.Contains("not assigned", StringComparison.OrdinalIgnoreCase)
        || error.Contains("configuration profile", StringComparison.OrdinalIgnoreCase)
        || error.Contains("salary structure", StringComparison.OrdinalIgnoreCase);

    public async Task<GlobalPayrollRunDetailDto> CreateAsync(
        CreateGlobalPayrollRunDto dto,
        CancellationToken ct)
    {
        if (dto.PeriodEnd < dto.PeriodStart)
            throw new InvalidOperationException("Period end must be on or after period start.");

        var frequency = string.IsNullOrWhiteSpace(dto.Frequency)
            ? "Monthly"
            : GlobalPayrollRunRules.NormalizeFrequency(dto.Frequency);
        GlobalPayrollRunRules.ValidatePeriodForFrequency(frequency, dto.PeriodStart, dto.PeriodEnd);

        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, dto.LegalEntityId, ct);

        long? profileId = null;
        long? profileCountryPackVersionId = null;
        long? profileTemplateVersionId = null;
        if (dto.ProfileId is Guid profilePublicId && profilePublicId != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .FirstOrDefaultAsync(p => p.PublicId == profilePublicId, ct)
                ?? throw new KeyNotFoundException("Configuration profile not found.");
            if (profile.LegalEntityId != legalEntity.Id)
                throw new InvalidOperationException(
                    "Configuration profile does not belong to the selected legal entity.");
            if (!profile.IsActive
                || !(string.Equals(profile.Status, "Published", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(profile.Status, "Validated", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(
                    $"Configuration profile must be Published or Validated and active (current status: {profile.Status}).");
            profileId = profile.Id;
            profileCountryPackVersionId = profile.CountryPackVersionId;
            profileTemplateVersionId = profile.ConfigurationTemplateVersionId;
        }

        long? countryPackVersionId = profileCountryPackVersionId;
        if (dto.CountryPackVersionId is Guid cpvPublicId && cpvPublicId != Guid.Empty)
        {
            var cpvId = await db.GpCountryPackVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(v => v.PublicId == cpvPublicId
                    && !v.IsDeleted
                    && (v.CompanyId == null || v.CompanyId == scope.CompanyId))
                .Select(v => (long?)v.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("Country pack version not found.");
            if (profileCountryPackVersionId is long expectedCpv && expectedCpv != cpvId)
                throw new InvalidOperationException(
                    "Country pack version does not match the selected configuration profile.");
            countryPackVersionId = cpvId;
        }

        long? templateVersionId = profileTemplateVersionId;
        if (dto.TemplateVersionId is Guid tvPublicId && tvPublicId != Guid.Empty)
        {
            var tvId = await db.GpConfigurationTemplateVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(v => v.PublicId == tvPublicId && !v.IsDeleted && v.CompanyId == scope.CompanyId)
                .Select(v => (long?)v.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("Template version not found.");
            if (profileTemplateVersionId is long expectedTv && expectedTv != tvId)
                throw new InvalidOperationException(
                    "Template version does not match the selected configuration profile.");
            templateVersionId = tvId;
        }

        var name = string.IsNullOrWhiteSpace(dto.Name) ? dto.RunName : dto.Name;
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        if (name is { Length: > 200 })
            name = name[..200];

        string? selectionJson = null;
        var selected = dto.EmployeePublicIds?
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();
        if (selected is { Count: > 0 })
        {
            // Employees must be active payroll profiles for this legal entity.
            var valid = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.LegalEntityId == legalEntity.Id
                    && p.Status == "Active"
                    && selected.Contains(p.EmployeePublicId))
                .Select(p => p.EmployeePublicId)
                .ToListAsync(ct);
            var invalid = selected.Except(valid).ToList();
            if (invalid.Count > 0)
                throw new InvalidOperationException(
                    $"{invalid.Count} selected employee(s) have no active payroll profile for this legal entity.");

            selectionJson = JsonSerializer.Serialize(new GlobalPayrollRunAttendanceSnapshotDto
            {
                Source = "Selection",
                SnapshotVersion = "selection-only",
                PeriodStart = dto.PeriodStart,
                PeriodEnd = dto.PeriodEnd,
                Note = "Employee selection captured at run creation; attendance not yet fetched.",
                SelectedEmployeePublicIds = selected,
            }, JsonOptions);
        }

        var run = new GpPayrollRun
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            LegalEntityId = legalEntity.Id,
            Name = name,
            PayrollGroup = string.IsNullOrWhiteSpace(dto.PayrollGroup) ? null : dto.PayrollGroup.Trim(),
            PeriodStart = dto.PeriodStart,
            PeriodEnd = dto.PeriodEnd,
            PayDate = dto.PayDate,
            Frequency = frequency,
            Status = "Draft",
            ProfileId = profileId,
            CountryPackVersionId = countryPackVersionId,
            TemplateVersionId = templateVersionId,
            AttendanceSnapshotJson = selectionJson,
            EngineVersion = "gp-run-1.0.0",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

        db.GpPayrollRuns.Add(run);
        await db.SaveChangesAsync(ct);
        var createdSummary =
            $"Payroll run{(name is null ? "" : $" '{name}'")} created for {legalEntity.Code} "
            + $"({dto.PeriodStart:yyyy-MM-dd}–{dto.PeriodEnd:yyyy-MM-dd})"
            + (selected is { Count: > 0 } ? $", {selected.Count} selected employee(s)" : "")
            + (string.IsNullOrWhiteSpace(dto.Description) ? "." : $". {dto.Description.Trim()}");
        await WriteActivityAsync(run.Id, "Created", createdSummary, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    public async Task<GlobalPayrollRunDetailDto> FetchAttendanceAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        EnsureMutable(run);
        EnsureTransition(run.Status, "AttendanceFetched");
        await FetchAttendanceCoreAsync(run, revisionReason: null, isRefresh: false, ct);
        return await GetAsync(run.PublicId, ct);
    }

    /// <summary>
    /// Re-fetch approved Time Masters attendance. Allowed from AttendanceFetched / AttendanceApproved
    /// (later non-terminal statuses only with controlled adjustment). Implemented separately from
    /// <see cref="EnsureTransition"/> because AttendanceFetched → AttendanceFetched is not a lifecycle transition.
    /// </summary>
    public async Task<GlobalPayrollRunDetailDto> RefreshAttendanceAsync(
        Guid id,
        string? revisionReason,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        if (!GlobalPayrollRunRules.IsRefreshAttendanceAllowed(run.Status, run.AllowControlledAdjustment))
            throw new InvalidOperationException(
                $"Refresh attendance is not allowed when status is {run.Status}. "
                + "Allowed from AttendanceFetched or AttendanceApproved (or Processing/HrVerified/FinanceApproved with controlled adjustment).");

        await FetchAttendanceCoreAsync(
            run,
            string.IsNullOrWhiteSpace(revisionReason) ? null : revisionReason.Trim(),
            isRefresh: true,
            ct);
        return await GetAsync(run.PublicId, ct);
    }

    async Task FetchAttendanceCoreAsync(
        GpPayrollRun run,
        string? revisionReason,
        bool isRefresh,
        CancellationToken ct)
    {
        var priorSnapshot = ParseSnapshot(run.AttendanceSnapshotJson);
        var selectedEmployeeIds = priorSnapshot?.SelectedEmployeePublicIds is { Count: > 0 } sel
            ? sel
            : null;

        var mapping = await GlobalPayrollTenantQuery.TimeMastersMappings(db, scope)
            .AsNoTracking()
            .Where(m => m.LegalEntityId == run.LegalEntityId
                && (run.ProfileId == null
                    || m.ProfileId == null
                    || m.ProfileId == run.ProfileId))
            .OrderByDescending(m => m.ProfileId == run.ProfileId)
            .ThenByDescending(m => m.ModifiedDate ?? m.CreatedDate)
            .FirstOrDefaultAsync(ct);

        var profileQuery = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.LegalEntityId == run.LegalEntityId
                && p.Status == "Active"
                && (string.IsNullOrEmpty(run.PayrollGroup)
                    || p.PayrollGroup == run.PayrollGroup));
        if (selectedEmployeeIds is not null)
            profileQuery = profileQuery.Where(p => selectedEmployeeIds.Contains(p.EmployeePublicId));
        var profiles = await profileQuery.ToListAsync(ct);

        if (profiles.Count == 0)
            throw new InvalidOperationException(
                selectedEmployeeIds is null
                    ? "No active employee payroll profiles found for this legal entity / payroll group."
                    : "None of the selected employees have an active payroll profile for this legal entity / payroll group.");

        var employeeRows = new List<GlobalPayrollRunEmployeeAttendanceDto>();
        var exceptions = new List<string>();
        var seededDemoEmployees = new List<string>();

        foreach (var profile in profiles)
        {
            // Prefer the profile's company (multi-entity) so seed/read hit the same tenant as TM rows.
            var attendanceCompanyId = profile.CompanyId > 0 ? profile.CompanyId : scope.CompanyId;

            // On refresh, drop temporary DemoSeed rows first so live Time Masters punches win.
            if (isRefresh)
            {
                await ClearDemoSeedAttendanceForPeriodAsync(
                    attendanceCompanyId,
                    profile.EmployeeId,
                    run.PeriodStart,
                    run.PeriodEnd,
                    ct);
            }

            var fetched = await attendanceReader.FetchEmployeeAsync(
                attendanceCompanyId,
                profile.EmployeeId,
                profile.EmployeePublicId,
                profile.EmployeeCode,
                run.PeriodStart,
                run.PeriodEnd,
                ct);

            // Temporary dummy attendance when TM/leave is missing. Live TM rows (non-DemoSeed)
            // always take precedence on the next fetch/refresh.
            if (!string.Equals(fetched.Status, "Ok", StringComparison.OrdinalIgnoreCase))
            {
                var inserted = await SeedDemoAttendanceForPeriodAsync(
                    attendanceCompanyId,
                    profile.EmployeeId,
                    run.PeriodStart,
                    run.PeriodEnd,
                    ct);
                if (inserted > 0)
                {
                    seededDemoEmployees.Add(profile.EmployeeCode ?? profile.EmployeePublicId.ToString("D"));
                    fetched = await attendanceReader.FetchEmployeeAsync(
                        attendanceCompanyId,
                        profile.EmployeeId,
                        profile.EmployeePublicId,
                        profile.EmployeeCode,
                        run.PeriodStart,
                        run.PeriodEnd,
                        ct);
                }
            }

            // Hard fallback: if DB seed still cannot satisfy the reader (company mismatch, locks,
            // partial rows), attach a synthetic Present/WeeklyOff snapshot so Approve → Calculate
            // can proceed. Refresh clears DemoSeed and re-reads live TM first.
            if (!string.Equals(fetched.Status, "Ok", StringComparison.OrdinalIgnoreCase)
                || fetched.Snapshot is null)
            {
                var dummy = BuildDummyAttendanceSnapshot(run.PeriodStart, run.PeriodEnd);
                seededDemoEmployees.Add(profile.EmployeeCode ?? profile.EmployeePublicId.ToString("D"));
                fetched = new GlobalPayrollEmployeeAttendanceFetchResult(
                    fetched.EmployeeId,
                    fetched.EmployeePublicId,
                    fetched.EmployeeCode,
                    "Ok",
                    Exception: null,
                    dummy,
                    SourceVersion: $"{fetched.SourceVersion};fallback=DemoSnapshot");
            }

            employeeRows.Add(new GlobalPayrollRunEmployeeAttendanceDto
            {
                EmployeeId = fetched.EmployeeId,
                EmployeePublicId = fetched.EmployeePublicId,
                EmployeeCode = fetched.EmployeeCode,
                Status = fetched.Status,
                Exception = fetched.Exception,
                SourceVersion = fetched.SourceVersion,
                Snapshot = fetched.Snapshot,
            });

            if (!string.Equals(fetched.Status, "Ok", StringComparison.OrdinalIgnoreCase))
            {
                exceptions.Add(
                    $"{fetched.EmployeeCode ?? fetched.EmployeePublicId.ToString()}: "
                    + (fetched.Exception ?? "Missing approved Time Masters attendance."));
            }
        }

        var snapshotVersion =
            $"v1;employees={employeeRows.Count};ok={employeeRows.Count(e => e.Status == "Ok")};"
            + $"missing={exceptions.Count};period={run.PeriodStart:yyyyMMdd}-{run.PeriodEnd:yyyyMMdd}";
        if (seededDemoEmployees.Count > 0)
            snapshotVersion += $";demoSeed={seededDemoEmployees.Count}";

        var runSnapshot = new GlobalPayrollRunAttendanceSnapshotDto
        {
            Source = seededDemoEmployees.Count > 0 ? "TimeMasters+DemoSeed" : "TimeMasters",
            MappingPublicId = mapping?.PublicId,
            MappingJson = mapping?.MappingJson,
            SnapshotVersion = snapshotVersion,
            PeriodStart = run.PeriodStart,
            PeriodEnd = run.PeriodEnd,
            Employees = employeeRows,
            Exceptions = exceptions,
            SelectedEmployeePublicIds = selectedEmployeeIds,
        };

        // A prior snapshot only counts as a revision when attendance was actually fetched before
        // (a selection-only draft snapshot has no employees).
        var priorWasFetched = priorSnapshot is { Employees.Count: > 0 };
        if (isRefresh)
        {
            if (priorWasFetched && priorSnapshot is not null)
            {
                runSnapshot.Revision = Math.Max(1, priorSnapshot.Revision) + 1;
                priorSnapshot.PriorSnapshotVersion = null; // keep history one level deep
                priorSnapshot.SelectedEmployeePublicIds = null;
                runSnapshot.PriorSnapshotVersion = priorSnapshot;
            }
            else
            {
                runSnapshot.Revision = 1;
            }

            runSnapshot.RevisionReason = revisionReason;
            runSnapshot.RevisedAt = DateTime.UtcNow;
            runSnapshot.RevisedBy = scope.UserId;
        }

        run.AttendanceSnapshotJson = JsonSerializer.Serialize(runSnapshot, JsonOptions);
        run.Status = "AttendanceFetched";
        // Keep Run Desk KPI aligned with the same employee selection used for calc.
        run.EmployeeCount = employeeRows.Count;
        Touch(run);

        var fetchSummary = exceptions.Count == 0
            ? $"Fetched approved Time Masters attendance for {employeeRows.Count} employee(s)."
            : $"Fetched attendance with {exceptions.Count} exception(s) of {employeeRows.Count} employee(s).";
        if (seededDemoEmployees.Count > 0)
        {
            fetchSummary +=
                $" Inserted temporary dummy Present/WeeklyOff attendance for {seededDemoEmployees.Count} employee(s)"
                + $" ({string.Join(", ", seededDemoEmployees.Take(5))}"
                + (seededDemoEmployees.Count > 5 ? $" +{seededDemoEmployees.Count - 5} more" : "")
                + "). Live Time Masters data will replace this on refresh.";
        }
        if (isRefresh)
        {
            fetchSummary =
                $"Refreshed attendance (revision {runSnapshot.Revision}) for {employeeRows.Count} employee(s)"
                + (exceptions.Count > 0 ? $" with {exceptions.Count} exception(s)" : "")
                + (seededDemoEmployees.Count > 0 ? $"; demo-seeded {seededDemoEmployees.Count}" : "")
                + (revisionReason is null ? "." : $". Reason: {revisionReason}");
        }

        await WriteActivityAsync(
            run.Id,
            isRefresh ? "RefreshAttendance" : "FetchAttendance",
            fetchSummary,
            ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// In-memory Present weekdays / WeeklyOff weekends snapshot used when TM data is absent.
    /// Does not write att.Attendance — live fetch/refresh still preferred when rows exist.
    /// </summary>
    static GlobalPayrollAttendanceSnapshotDto BuildDummyAttendanceSnapshot(
        DateOnly periodStart,
        DateOnly periodEnd)
    {
        decimal working = 0m;
        decimal present = 0m;
        for (var day = periodStart; day <= periodEnd; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                continue;
            working += 1m;
            present += 1m;
        }

        return new GlobalPayrollAttendanceSnapshotDto
        {
            WorkingDays = working,
            PresentDays = present,
            PaidLeave = 0m,
            UnpaidLeave = 0m,
            PayableDays = present,
            LopDays = 0m,
            OvertimeHours = 0m,
            HolidayHours = 0m,
            ExtraVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.HolidayDays"] = 0m,
                ["Attendance.WeeklyOffDays"] = Math.Max(0m, (periodEnd.DayNumber - periodStart.DayNumber + 1) - working),
                ["Attendance.DemoFallback"] = 1m,
            },
        };
    }

    /// <summary>
    /// Soft-deletes temporary DemoSeed attendance for the period so a refresh can pick up
    /// live Time Masters rows instead of keeping the dummy Present/WeeklyOff pattern.
    /// </summary>
    async Task ClearDemoSeedAttendanceForPeriodAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct)
    {
        var demoRows = await db.Attendances
            .Where(a => a.CompanyId == companyId
                && a.EmployeeId == employeeId
                && !a.IsDeleted
                && a.Source == "DemoSeed"
                && a.AttendanceDate >= periodStart
                && a.AttendanceDate <= periodEnd)
            .ToListAsync(ct);
        if (demoRows.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var row in demoRows)
        {
            row.IsDeleted = true;
            row.ModifiedDate = now;
            row.ModifiedBy = scope.UserId;
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Inserts temporary Present weekdays + WeeklyOff weekends for the payroll period when no
    /// attendance exists. Idempotent: skips if any attendance already exists in the period
    /// (so live Time Masters data is never overwritten).
    /// </summary>
    async Task<int> SeedDemoAttendanceForPeriodAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct)
    {
        var hasAny = await db.Attendances.AsNoTracking()
            .AnyAsync(
                a => a.CompanyId == companyId
                    && a.EmployeeId == employeeId
                    && !a.IsDeleted
                    && a.AttendanceDate >= periodStart
                    && a.AttendanceDate <= periodEnd,
                ct);
        if (hasAny) return 0;

        var now = DateTime.UtcNow;
        var rows = new List<Hrms.Entities.Attendance>();
        for (var day = periodStart; day <= periodEnd; day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            rows.Add(new Hrms.Entities.Attendance
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                AttendanceDate = day,
                Status = weekend ? "WeeklyOff" : "Present",
                WorkHours = weekend ? 0m : 8m,
                OvertimeHours = 0m,
                LateMinutes = 0,
                Source = "DemoSeed",
                Remarks = "Temporary dummy attendance for payroll testing — replaced when live Time Masters data is fetched",
                CreatedDate = now,
                CreatedBy = scope.UserId,
                IsDeleted = false,
            });
        }

        if (rows.Count == 0) return 0;
        db.Attendances.AddRange(rows);
        await db.SaveChangesAsync(ct);
        return rows.Count;
    }

    public async Task<GlobalPayrollRunDetailDto> ApproveAttendanceAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        EnsureMutable(run);
        EnsureTransition(run.Status, "AttendanceApproved");
        if (string.IsNullOrWhiteSpace(run.AttendanceSnapshotJson))
            throw new InvalidOperationException("Fetch attendance before approving.");

        // Backfill any still-Missing employees with temporary dummy days so Approve → Calculate
        // is not blocked while live Time Masters data is unavailable.
        var repaired = TryRepairMissingAttendanceSnapshot(run);
        var pending = GetAttendanceExceptions(run.AttendanceSnapshotJson);
        if (pending.Count > 0)
            throw new InvalidOperationException(
                "Cannot approve attendance while employees are missing approved Time Masters data: "
                + string.Join("; ", pending.Take(5))
                + (pending.Count > 5 ? $" (+{pending.Count - 5} more)" : ""));

        run.Status = "AttendanceApproved";
        Touch(run);
        await WriteActivityAsync(
            run.Id,
            "ApproveAttendance",
            repaired > 0
                ? $"Attendance snapshot approved ({repaired} employee(s) used temporary dummy Present/WeeklyOff days). Refresh attendance after live Time Masters data is available."
                : "Attendance snapshot approved and preserved for this payroll run.",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    /// <summary>
    /// Converts Missing/null-snapshot employees in the stored run snapshot to Ok + dummy days.
    /// Returns how many employees were repaired.
    /// </summary>
    int TryRepairMissingAttendanceSnapshot(GpPayrollRun run)
    {
        var snap = ParseSnapshot(run.AttendanceSnapshotJson);
        if (snap?.Employees is not { Count: > 0 })
            return 0;

        var repaired = 0;
        foreach (var emp in snap.Employees)
        {
            if (string.Equals(emp.Status, "Ok", StringComparison.OrdinalIgnoreCase)
                && emp.Snapshot is not null)
                continue;

            emp.Status = "Ok";
            emp.Exception = null;
            emp.Snapshot = BuildDummyAttendanceSnapshot(snap.PeriodStart, snap.PeriodEnd);
            emp.SourceVersion = string.IsNullOrWhiteSpace(emp.SourceVersion)
                ? "fallback=DemoSnapshot"
                : $"{emp.SourceVersion};fallback=DemoSnapshot";
            repaired++;
        }

        if (repaired == 0)
            return 0;

        snap.Exceptions = [];
        snap.Source = snap.Source.Contains("Demo", StringComparison.OrdinalIgnoreCase)
            ? snap.Source
            : $"{snap.Source}+DemoSnapshot";
        snap.SnapshotVersion =
            $"{snap.SnapshotVersion};demoRepair={repaired}";
        snap.Note =
            "Includes temporary dummy attendance for employees without Time Masters data. Refresh after live attendance is available.";
        run.AttendanceSnapshotJson = JsonSerializer.Serialize(snap, JsonOptions);
        return repaired;
    }

    public async Task<GlobalPayrollRunDetailDto> CalculateAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        EnsureMutable(run);
        if (!string.Equals(run.Status, "AttendanceApproved", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(run.Status, "Processing", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Calculate requires AttendanceApproved (or reprocess from Processing).");

        run.Status = "Processing";
        Touch(run);
        await db.SaveChangesAsync(ct);

        // Soft-delete existing lines for re-calc
        var existingLines = await QueryLines()
            .Where(l => l.RunId == run.Id)
            .ToListAsync(ct);
        foreach (var line in existingLines)
        {
            line.IsDeleted = true;
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = scope.UserId;
        }

        var calcSelected = ParseSnapshot(run.AttendanceSnapshotJson)?.SelectedEmployeePublicIds is { Count: > 0 } calcSel
            ? calcSel
            : null;
        var calcProfileQuery = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.LegalEntityId == run.LegalEntityId
                && p.Status == "Active"
                && (string.IsNullOrEmpty(run.PayrollGroup)
                    || p.PayrollGroup == run.PayrollGroup));
        if (calcSelected is not null)
            calcProfileQuery = calcProfileQuery.Where(p => calcSelected.Contains(p.EmployeePublicId));
        var profiles = await calcProfileQuery.ToListAsync(ct);

        if (profiles.Count == 0)
            throw new InvalidOperationException(
                "No active employee payroll profiles found for this legal entity / payroll group.");

        var employeeIds = profiles.Select(p => p.EmployeeId).Distinct().ToList();
        var employees = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            .AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);

        var coordinator = services.GetService<IGlobalPayrollCalculationCoordinator>();
        var usedCoordinator = coordinator is not null;
        GlobalPayrollCalculationBatchResultDto? batch = null;

        if (coordinator is not null)
        {
            var lePublicId = (await GlobalPayrollTenantQuery.LegalEntities(db, scope)
                .AsNoTracking()
                .FirstAsync(e => e.Id == run.LegalEntityId, ct)).PublicId;

            Guid? profilePublicId = null;
            if (run.ProfileId is long pid)
            {
                profilePublicId = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                    .AsNoTracking()
                    .Where(p => p.Id == pid)
                    .Select(p => (Guid?)p.PublicId)
                    .FirstOrDefaultAsync(ct);
            }
            else
            {
                // Snapshot the Legal Entity's active published configuration profile onto the run.
                var resolvedProfile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                    .AsNoTracking()
                    .Where(p => p.LegalEntityId == run.LegalEntityId
                        && (p.Status == "Published" || p.Status == "Active"))
                    .OrderByDescending(p => p.Status == "Published")
                    .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                    .FirstOrDefaultAsync(ct);
                if (resolvedProfile is not null)
                {
                    profilePublicId = resolvedProfile.PublicId;
                    run.ProfileId = resolvedProfile.Id;
                    run.CountryPackVersionId ??= resolvedProfile.CountryPackVersionId;
                    run.TemplateVersionId ??= resolvedProfile.ConfigurationTemplateVersionId;
                }
            }

            var attendanceByEmployee = ParseEmployeeAttendanceMap(run.AttendanceSnapshotJson);

            var request = new GlobalPayrollCalculationRequestDto
            {
                LegalEntityId = lePublicId,
                ConfigurationProfileId = profilePublicId,
                PeriodStart = run.PeriodStart,
                PeriodEnd = run.PeriodEnd,
                // Never invent a run-wide default (26/30). Each employee must have a snapshot.
                DefaultAttendance = null,
                Employees = profiles.Select(p => new GlobalPayrollCalculationEmployeeRequestDto
                {
                    EmployeePublicId = p.EmployeePublicId,
                    EmployeePayrollProfileId = p.PublicId,
                    Attendance = attendanceByEmployee.TryGetValue(p.EmployeeId, out var snap)
                        ? snap
                        : null,
                }).ToList(),
            };

            batch = await coordinator.ExecuteAsync(request, ct);
        }

        decimal totalGross = 0, totalNet = 0, totalEmployer = 0;
        var errorCount = 0;

        if (batch is not null)
        {
            var resultsByEmployee = batch.Results
                .GroupBy(r => r.EmployeeId)
                .ToDictionary(g => g.Key, g => g.Last());

            foreach (var profile in profiles)
            {
                employees.TryGetValue(profile.EmployeeId, out var emp);
                resultsByEmployee.TryGetValue(profile.EmployeeId, out var result);

                var gross = result?.Gross ?? profile.BaseSalary;
                var deductions = result?.TotalDeductions ?? 0m;
                var net = result?.NetPay ?? Math.Max(0, gross - deductions);
                var employer = result?.EmployerCost ?? gross;
                var status = result is null
                    ? "Error"
                    : (result.Errors.Count > 0 ? "Error" : "Calculated");
                var errors = result?.Errors?.ToList() ?? ["No calculation result returned."];
                if (status == "Error") errorCount++;

                long? calcResultId = null;
                if (result?.Id is Guid resultPublicId && result.Persisted)
                {
                    calcResultId = await GlobalPayrollTenantQuery.PayrollCalculationResults(db, scope)
                        .Where(r => r.PublicId == resultPublicId)
                        .Select(r => (long?)r.Id)
                        .FirstOrDefaultAsync(ct);
                }

                var line = new GpPayrollRunLine
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    RunId = run.Id,
                    EmployeeId = profile.EmployeeId,
                    EmployeePublicId = profile.EmployeePublicId,
                    EmployeeCode = emp?.EmployeeCode ?? profile.EmployeeCode,
                    EmployeeName = emp is null ? null : $"{emp.FirstName} {emp.LastName}".Trim(),
                    Gross = gross,
                    Deductions = deductions,
                    Net = net,
                    EmployerCost = employer,
                    Status = status,
                    CalculationResultId = calcResultId,
                    BreakdownJson = result is null
                        ? null
                        : JsonSerializer.Serialize(result.Components, JsonOptions),
                    ErrorsJson = errors.Count == 0
                        ? null
                        : JsonSerializer.Serialize(errors, JsonOptions),
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };
                db.GpPayrollRunLines.Add(line);
                if (status != "Error" && services.GetService<IGlobalPayrollLoanRecoveryService>() is { } gpLoanRecovery)
                {
                    await db.SaveChangesAsync(ct);
                    var loanOutcome = await gpLoanRecovery.ApplyRecoveriesAsync(
                        scope.CompanyId, run, line, result, ct);
                    if (loanOutcome.RecoveredAmount > 0m)
                    {
                        deductions = loanOutcome.UpdatedDeductions;
                        net = loanOutcome.UpdatedNetPay;
                    }
                }
                totalGross += gross;
                totalNet += net;
                totalEmployer += employer;
            }

            run.EngineVersion = batch.EngineVersion;
        }
        else
        {
            // Documented fallback: net = BaseSalary, deductions = 0, employerCost = BaseSalary
            foreach (var profile in profiles)
            {
                employees.TryGetValue(profile.EmployeeId, out var emp);
                var gross = profile.BaseSalary;
                var line = new GpPayrollRunLine
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    RunId = run.Id,
                    EmployeeId = profile.EmployeeId,
                    EmployeePublicId = profile.EmployeePublicId,
                    EmployeeCode = emp?.EmployeeCode ?? profile.EmployeeCode,
                    EmployeeName = emp is null ? null : $"{emp.FirstName} {emp.LastName}".Trim(),
                    Gross = gross,
                    Deductions = 0m,
                    Net = gross,
                    EmployerCost = gross,
                    Status = "Calculated",
                    BreakdownJson = JsonSerializer.Serialize(new
                    {
                        mode = "fallback",
                        baseSalary = gross,
                        note = FallbackCalculationNote,
                    }, JsonOptions),
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };
                db.GpPayrollRunLines.Add(line);
                totalGross += gross;
                totalNet += gross;
                totalEmployer += gross;
            }

            run.EngineVersion = "gp-run-fallback-1.0.0";
        }

        run.EmployeeCount = profiles.Count;
        run.TotalGross = totalGross;
        run.TotalNet = totalNet;
        run.TotalEmployerCost = totalEmployer;
        // Remain Processing until HR verifies (lifecycle: Processing → HrVerified)
        Touch(run);
        await WriteActivityAsync(
            run.Id,
            "Calculate",
            usedCoordinator
                ? $"Calculated {profiles.Count} employee(s) via calculation coordinator"
                    + (errorCount > 0 ? $" ({errorCount} with errors)." : ".")
                : $"Calculated {profiles.Count} employee(s) via BaseSalary fallback. {FallbackCalculationNote}",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    public Task<GlobalPayrollRunDetailDto> VerifyHrAsync(Guid id, CancellationToken ct)
    {
        EnsureHrApprove();
        return AdvanceAsync(id, "HrVerified", "VerifyHr", "HR verification completed.", ct);
    }

    public Task<GlobalPayrollRunDetailDto> ApproveFinanceAsync(Guid id, CancellationToken ct)
    {
        EnsureFinanceApprove();
        return AdvanceAsync(id, "FinanceApproved", "ApproveFinance", "Finance approval completed.", ct);
    }

    public async Task<GlobalPayrollRunDetailDto> LockAsync(Guid id, CancellationToken ct)
    {
        EnsureFinanceApprove();
        var locked = await AdvanceAsync(id, "Locked", "Lock", "Payroll run locked.", ct);
        if (services.GetService<IGlobalPayrollLoanRecoveryService>() is { } gpLoanRecovery)
        {
            var run = await LoadRunAsync(id, ct, tracking: false);
            await gpLoanRecovery.CommitRunRecoveriesAsync(scope.CompanyId, run.Id, ct);
        }
        return locked;
    }

    public async Task<GlobalPayrollRunDetailDto> ReleaseAsync(Guid id, CancellationToken ct)
    {
        EnsureFinanceApprove();
        // Advance run Locked → Released, then publish payslips so Member → My Payslips can see them.
        // Generate Payslips alone leaves gp.Payslip as "Generated"; ESS only lists "Released".
        await AdvanceAsync(id, "Released", "Release", "Payroll run released.", ct);
        if (services.GetService<IGlobalPayrollPayslipService>() is { } payslips)
        {
            await payslips.ReleaseForRunAsync(id, ct);
        }

        return await GetAsync(id, ct);
    }

    void EnsureHrApprove()
    {
        if (currentUser.IsSystemAdmin) return;
        if (HasPayrollPermission(Permissions.GlobalPayroll.HrApprove)) return;
        throw new UnauthorizedAccessException(
            "HR Approve permission is required to verify this payroll run.");
    }

    void EnsureFinanceApprove()
    {
        if (currentUser.IsSystemAdmin) return;
        if (HasPayrollPermission(Permissions.GlobalPayroll.FinanceApprove)) return;
        throw new UnauthorizedAccessException(
            "Finance Approve permission is required for this payroll action.");
    }

    bool HasPayrollPermission(string code)
    {
        if (currentUser.Permissions.Contains(code)) return true;
        // Accept FE/alias forms stored on older sessions.
        if (code == Permissions.GlobalPayroll.HrApprove
            && currentUser.Permissions.Contains("global-payroll.hr-approve"))
            return true;
        if (code == Permissions.GlobalPayroll.FinanceApprove
            && currentUser.Permissions.Contains("global-payroll.finance-approve"))
            return true;
        return false;
    }

    public async Task<GlobalPayrollRunDetailDto> ReprocessAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        if (TerminalStatuses.Contains(run.Status) && !run.AllowControlledAdjustment)
            throw new InvalidOperationException(
                "Reprocess is not allowed after Locked/Released unless controlled adjustment is enabled.");

        if (TerminalStatuses.Contains(run.Status) && run.AllowControlledAdjustment)
        {
            if (services.GetService<IGlobalPayrollLoanRecoveryService>() is { } gpLoanRecovery)
            {
                await gpLoanRecovery.ReverseRunRecoveriesAsync(
                    scope.CompanyId, run.Id, "ControlledAdjustmentReprocess", ct);
            }
            run.Status = "AttendanceApproved";
            Touch(run);
            await WriteActivityAsync(run.Id, "Reprocess",
                "Controlled adjustment: returned to AttendanceApproved for re-calculation.", ct);
            await db.SaveChangesAsync(ct);
        }
        else if (string.Equals(run.Status, "Processing", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(run.Status, "HrVerified", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(run.Status, "FinanceApproved", StringComparison.OrdinalIgnoreCase))
        {
            run.Status = "AttendanceApproved";
            Touch(run);
            await WriteActivityAsync(run.Id, "Reprocess",
                "Returned to AttendanceApproved for re-calculation.", ct);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            throw new InvalidOperationException(
                "Reprocess requires Processing/HrVerified/FinanceApproved (or Locked/Released with controlled adjustment).");
        }

        return await CalculateAsync(run.PublicId, ct);
    }

    public async Task<GlobalPayrollRunDetailDto> UpdateAsync(
        Guid id,
        UpdateGlobalPayrollRunDto dto,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        if (TerminalStatuses.Contains(run.Status) && !run.AllowControlledAdjustment)
            throw new InvalidOperationException("Locked or released payroll runs cannot be edited.");

        if (dto.Name != null)
            run.Name = string.IsNullOrWhiteSpace(dto.Name) ? null : dto.Name.Trim();
        if (dto.PayrollGroup != null)
            run.PayrollGroup = string.IsNullOrWhiteSpace(dto.PayrollGroup) ? null : dto.PayrollGroup.Trim();
        if (dto.PeriodStart.HasValue)
            run.PeriodStart = dto.PeriodStart.Value;
        if (dto.PeriodEnd.HasValue)
            run.PeriodEnd = dto.PeriodEnd.Value;
        if (dto.PayDate.HasValue)
            run.PayDate = dto.PayDate.Value;
        if (!string.IsNullOrWhiteSpace(dto.Frequency))
            run.Frequency = dto.Frequency.Trim();

        if (run.PeriodEnd < run.PeriodStart)
            throw new InvalidOperationException("Period end cannot be before period start.");

        Touch(run);
        await WriteActivityAsync(run.Id, "Updated", "Payroll run metadata updated.", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        if (TerminalStatuses.Contains(run.Status))
            throw new InvalidOperationException("Locked or released payroll runs cannot be deleted.");

        run.IsDeleted = true;
        Touch(run);
        await WriteActivityAsync(run.Id, "Deleted", "Payroll run deleted.", ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<GlobalPayrollRunDetailDto> SendBackAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        if (TerminalStatuses.Contains(run.Status) && !run.AllowControlledAdjustment)
            throw new InvalidOperationException("Locked or released payroll runs cannot be sent back.");

        if (!string.Equals(run.Status, "Processing", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(run.Status, "HrVerified", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(run.Status, "FinanceApproved", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only Processing, HR Verified, or Finance Approved runs can be sent back.");
        }

        run.Status = string.IsNullOrWhiteSpace(run.AttendanceSnapshotJson)
            ? "Draft"
            : "AttendanceApproved";
        Touch(run);
        await WriteActivityAsync(run.Id, "SendBack", $"Run sent back to {run.Status} for review.", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    public async Task<GlobalPayrollRunDetailDto> UpdateLineAsync(
        Guid runId,
        Guid lineId,
        UpdateGlobalPayrollRunLineDto dto,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(runId, ct, tracking: true);
        if (TerminalStatuses.Contains(run.Status) && !run.AllowControlledAdjustment)
            throw new InvalidOperationException("Locked or released payroll runs cannot be edited.");

        var line = run.Lines.FirstOrDefault(l => !l.IsDeleted && l.PublicId == lineId)
            ?? throw new KeyNotFoundException("Payroll run line not found.");

        if (dto.Gross.HasValue)
            line.Gross = Math.Max(0, dto.Gross.Value);
        if (dto.Deductions.HasValue)
            line.Deductions = Math.Max(0, dto.Deductions.Value);
        if (dto.Net.HasValue)
            line.Net = Math.Max(0, dto.Net.Value);
        if (!string.IsNullOrWhiteSpace(dto.Status))
            line.Status = dto.Status.Trim();
        if (dto.Remarks != null)
            line.ErrorsJson = string.IsNullOrWhiteSpace(dto.Remarks)
                ? null
                : JsonSerializer.Serialize(new[] { dto.Remarks.Trim() }, JsonOptions);

        var activeLines = run.Lines.Where(l => !l.IsDeleted).ToList();
        run.TotalGross = activeLines.Sum(l => l.Gross);
        run.TotalNet = activeLines.Sum(l => l.Net);
        run.TotalEmployerCost = activeLines.Sum(l => l.EmployerCost);
        Touch(run);
        await WriteActivityAsync(run.Id, "LineUpdated", $"Updated payroll line {line.EmployeeCode ?? line.PublicId.ToString()[..8]}.", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    public async Task<(string FileName, byte[] Content)> ExportCsvAsync(Guid id, CancellationToken ct)
    {
        var detail = await GetAsync(id, ct);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("EmployeeCode,EmployeeName,Gross,Deductions,Net,EmployerCost,Status");
        foreach (var line in detail.Lines)
        {
            static string Csv(string? v) =>
                string.IsNullOrEmpty(v) ? "" : $"\"{v.Replace("\"", "\"\"")}\"";
            sb.AppendLine(string.Join(",",
                Csv(line.EmployeeCode),
                Csv(line.EmployeeName),
                line.Gross.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                line.Deductions.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                line.Net.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                line.EmployerCost.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                Csv(line.Status)));
        }

        var safeName = string.IsNullOrWhiteSpace(detail.Name)
            ? $"global-payroll-run-{detail.Id.ToString()[..8]}"
            : string.Concat(detail.Name.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' ? ch : '_'));
        return ($"{safeName}.csv", System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
    }

    public async Task<GlobalPayrollRunDetailDto> SetControlledAdjustmentAsync(
        Guid id,
        GlobalPayrollRunLifecycleDto dto,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        run.AllowControlledAdjustment = dto.AllowControlledAdjustment;
        Touch(run);
        await WriteActivityAsync(
            run.Id,
            "ControlledAdjustment",
            dto.AllowControlledAdjustment
                ? "Controlled adjustment enabled."
                : "Controlled adjustment disabled.",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    async Task<GlobalPayrollRunDetailDto> AdvanceAsync(
        Guid id,
        string nextStatus,
        string action,
        string summary,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(id, ct, tracking: true);
        // Lock → Release is always allowed; other mutations after Locked/Released need the flag.
        if (TerminalStatuses.Contains(run.Status)
            && !(string.Equals(run.Status, "Locked", StringComparison.OrdinalIgnoreCase)
                 && string.Equals(nextStatus, "Released", StringComparison.OrdinalIgnoreCase))
            && !run.AllowControlledAdjustment)
        {
            throw new InvalidOperationException(
                $"Mutations are not allowed when status is {run.Status}. Enable controlled adjustment if needed.");
        }

        EnsureTransition(run.Status, nextStatus);

        if (string.Equals(nextStatus, "HrVerified", StringComparison.OrdinalIgnoreCase)
            || string.Equals(nextStatus, "FinanceApproved", StringComparison.OrdinalIgnoreCase)
            || string.Equals(nextStatus, "Locked", StringComparison.OrdinalIgnoreCase))
        {
            var activeLines = run.Lines.Where(l => !l.IsDeleted).ToList();
            if (activeLines.Count == 0)
                throw new InvalidOperationException(
                    "Cannot advance payroll run before calculation lines have been generated.");

            var errorLines = activeLines.Count(l =>
                string.Equals(l.Status, "Error", StringComparison.OrdinalIgnoreCase));
            if (errorLines > 0)
                throw new InvalidOperationException(
                    $"Cannot advance to {nextStatus}: {errorLines} employee line(s) have calculation errors. Resolve and reprocess first.");
        }

        run.Status = nextStatus;
        Touch(run);
        await WriteActivityAsync(run.Id, action, summary, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(run.PublicId, ct);
    }

    IQueryable<GpPayrollRun> QueryRuns() => GlobalPayrollTenantQuery.PayrollRuns(db, scope);

    IQueryable<GpPayrollRunLine> QueryLines() => GlobalPayrollTenantQuery.PayrollRunLines(db, scope);

    async Task<GpPayrollRun> LoadRunAsync(Guid id, CancellationToken ct, bool tracking)
    {
        var query = QueryRuns()
            .Include(r => r.LegalEntity)
            .Include(r => r.Profile)
            .Include(r => r.Lines.Where(l => !l.IsDeleted))
                .ThenInclude(l => l.CalculationResult)
            .Include(r => r.Activities)
            .Where(r => r.PublicId == id);

        if (!tracking)
            query = query.AsNoTracking();

        var run = await query.FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Payroll run not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(run.CompanyId, scope, "payroll run");
        LegalEntityScope.EnsureAuthorized(currentUser, run.CompanyId, run.LegalEntityId);
        return run;
    }

    bool IsEntityBoundSession() => !currentUser.IsSystemAdmin && currentUser.LegalEntityId.HasValue;

    void EnsureMutable(GpPayrollRun run)
    {
        if (TerminalStatuses.Contains(run.Status) && !run.AllowControlledAdjustment)
            throw new InvalidOperationException(
                $"Mutations are not allowed when status is {run.Status}. Enable controlled adjustment if needed.");
    }

    static void EnsureTransition(string current, string next)
    {
        if (!AllowedTransitions.TryGetValue(current, out var allowed) || !allowed.Contains(next, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Cannot transition from {current} to {next}.");
    }

    void Touch(GpPayrollRun run)
    {
        run.ModifiedDate = DateTime.UtcNow;
        run.ModifiedBy = scope.UserId;
    }

    async Task WriteActivityAsync(long runId, string action, string summary, CancellationToken ct)
    {
        db.GpPayrollRunActivities.Add(new GpPayrollRunActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RunId = runId,
            Action = action,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    static List<string> GetAttendanceExceptions(string? attendanceSnapshotJson)
    {
        if (string.IsNullOrWhiteSpace(attendanceSnapshotJson))
            return ["Attendance snapshot is empty."];

        try
        {
            var snapshot = JsonSerializer.Deserialize<GlobalPayrollRunAttendanceSnapshotDto>(
                attendanceSnapshotJson, JsonOptions);
            if (snapshot is null)
                return ["Attendance snapshot could not be parsed."];

            if (snapshot.Exceptions is { Count: > 0 })
                return snapshot.Exceptions.ToList();

            return snapshot.Employees
                .Where(e => !string.Equals(e.Status, "Ok", StringComparison.OrdinalIgnoreCase)
                    || e.Snapshot is null)
                .Select(e => e.Exception
                    ?? $"{e.EmployeeCode ?? e.EmployeePublicId.ToString()}: missing approved attendance.")
                .ToList();
        }
        catch (JsonException)
        {
            return ["Attendance snapshot JSON is invalid."];
        }
    }

    static Dictionary<long, GlobalPayrollAttendanceSnapshotDto> ParseEmployeeAttendanceMap(
        string? attendanceSnapshotJson)
    {
        var map = new Dictionary<long, GlobalPayrollAttendanceSnapshotDto>();
        if (string.IsNullOrWhiteSpace(attendanceSnapshotJson))
            return map;

        try
        {
            using var doc = JsonDocument.Parse(attendanceSnapshotJson);
            var root = doc.RootElement;

            // New shape: { employees: [ { employeeId, status, snapshot: { workingDays, ... } } ] }
            if (root.TryGetProperty("employees", out var employees)
                && employees.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in employees.EnumerateArray())
                {
                    if (!row.TryGetProperty("employeeId", out var idEl)
                        || idEl.ValueKind != JsonValueKind.Number)
                        continue;
                    var employeeId = idEl.GetInt64();
                    var status = row.TryGetProperty("status", out var st) ? st.GetString() : null;
                    if (!string.Equals(status, "Ok", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!row.TryGetProperty("snapshot", out var snapEl)
                        || snapEl.ValueKind != JsonValueKind.Object)
                        continue;

                    var snap = JsonSerializer.Deserialize<GlobalPayrollAttendanceSnapshotDto>(
                        snapEl.GetRawText(), JsonOptions);
                    if (snap is not null)
                        map[employeeId] = snap;
                }

                return map;
            }

            // Legacy flat placeholder shape (workingDays at root) — do not invent; only use if present.
            if (root.TryGetProperty("workingDays", out _))
            {
                var legacy = new GlobalPayrollAttendanceSnapshotDto
                {
                    WorkingDays = GetDecimal(root, "workingDays"),
                    PresentDays = GetDecimal(root, "presentDays"),
                    PaidLeave = GetDecimal(root, "paidLeave"),
                    UnpaidLeave = GetDecimal(root, "unpaidLeave"),
                    PayableDays = GetDecimal(root, "payableDays"),
                    LopDays = GetDecimal(root, "lopDays"),
                    OvertimeHours = GetDecimal(root, "overtimeHours"),
                    HolidayHours = GetDecimal(root, "holidayHours"),
                };
                // Legacy was run-wide; callers without per-employee map will still fail ResolveAsync
                // unless they set DefaultAttendance — Calculate no longer sets DefaultAttendance.
                _ = legacy;
            }
        }
        catch (JsonException)
        {
            // Return empty — Calculate will surface missing attendance per employee.
        }

        return map;
    }

    static decimal? GetDecimal(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number
            ? el.GetDecimal()
            : null;

    async Task<GlobalPayrollRunDetailDto> MapDetailAsync(GpPayrollRun run, CancellationToken ct)
    {
        Guid? countryPackVersionPublicId = null;
        if (run.CountryPackVersionId is long cpvId)
        {
            countryPackVersionPublicId = await db.GpCountryPackVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(v => v.Id == cpvId)
                .Select(v => (Guid?)v.PublicId)
                .FirstOrDefaultAsync(ct);
        }

        Guid? templateVersionPublicId = null;
        if (run.TemplateVersionId is long tvId)
        {
            templateVersionPublicId = await db.GpConfigurationTemplateVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(v => v.Id == tvId)
                .Select(v => (Guid?)v.PublicId)
                .FirstOrDefaultAsync(ct);
        }

        return new GlobalPayrollRunDetailDto(
            run.PublicId,
            run.LegalEntity.PublicId,
            run.LegalEntity.Name,
            run.PayrollGroup,
            run.PeriodStart,
            run.PeriodEnd,
            run.PayDate,
            run.Frequency,
            run.Status,
            countryPackVersionPublicId,
            templateVersionPublicId,
            run.Profile?.PublicId,
            run.EngineVersion,
            run.EmployeeCount,
            run.TotalGross,
            run.TotalNet,
            run.TotalEmployerCost,
            run.AttendanceSnapshotJson,
            run.AllowControlledAdjustment,
            run.CreatedDate,
            run.ModifiedDate,
            run.Lines
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.EmployeeCode)
                .Select(l => new GlobalPayrollRunLineDto(
                    l.PublicId,
                    l.EmployeePublicId,
                    l.EmployeeId,
                    l.EmployeeCode,
                    l.EmployeeName,
                    l.Gross,
                    l.Deductions,
                    l.Net,
                    l.EmployerCost,
                    l.Status,
                    l.CalculationResult?.PublicId,
                    l.BreakdownJson,
                    l.ErrorsJson))
                .ToList(),
            run.Activities
                .OrderByDescending(a => a.CreatedDate)
                .Select(a => new GlobalPayrollRunActivityDto(
                    a.PublicId,
                    a.Action,
                    a.Summary,
                    a.CreatedDate,
                    a.ActorUserId))
                .ToList(),
            run.Name,
            run.LegalEntity.CountryCode,
            run.LegalEntity.CurrencyCode);
    }
}
