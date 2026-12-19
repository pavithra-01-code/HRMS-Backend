#nullable enable
using System.Globalization;
using System.Text.Json;
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Time;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public sealed class AttendanceRequestPolicyService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IAttendanceRequestPolicyService
{
    static readonly string[] RequestTypes = AttendanceSubmissionTypes.All;
    static readonly Dictionary<string, int> TargetPriority = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Employee"] = 10,
        ["Department"] = 20,
        ["EmploymentType"] = 30,
        ["Designation"] = 35,
        ["Company"] = 40
    };

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task EnsureSchemaSeededAsync(CancellationToken cancellationToken)
    {
        foreach (var companyId in await db.Companies.AsNoTracking().Where(row => !row.IsDeleted).Select(row => row.Id).ToListAsync(cancellationToken))
            await SeedDefaultsForCompanyAsync(companyId, cancellationToken);
    }

    public async Task<PagedResult<AttendanceRequestPolicyRowDto>> SearchAsync(AttendanceRequestPolicyListFilter filter, CancellationToken cancellationToken)
    {
        await SeedDefaultsForCompanyAsync(CompanyId, cancellationToken);
        var type = string.IsNullOrWhiteSpace(filter.RequestType) ? null : AttendanceSubmissionTypes.Normalize(filter.RequestType);
        var active = ActiveOf(filter.Status);
        var query = db.AttendanceRequestPolicies.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (type is not null) query = query.Where(row => row.RequestType == type);
        if (active is bool flag) query = query.Where(row => row.IsActive == flag);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Name)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var assignments = await db.AttendanceRequestPolicyAssignments.AsNoTracking()
            .Where(row => ids.Contains(row.AttendanceRequestPolicyId))
            .ToListAsync(cancellationToken);
        var deptIds = assignments.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var departments = await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        var items = rows.Select(row =>
        {
            var assigned = assignments.Where(item => item.AttendanceRequestPolicyId == row.Id).ToList();
            return new AttendanceRequestPolicyRowDto(
                row.PublicId,
                row.RequestType,
                row.Code,
                row.Name,
                row.Description,
                row.EffectiveFrom,
                row.EffectiveTo,
                row.IsDefault,
                row.IsActive,
                AppliesToLabel(assigned, departments),
                assigned.Count);
        }).ToList();

        return PagedResult<AttendanceRequestPolicyRowDto>.Create(items, total, filter.PageNumber, filter.PageSize);
    }

    public async Task<AttendanceRequestPolicyDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireAsync(id, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<AttendanceRequestPolicyDetailDto> SaveAsync(Guid? id, SaveAttendanceRequestPolicyDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var type = AttendanceSubmissionTypes.Normalize(dto.RequestType);
        var code = (dto.Code ?? "").Trim().ToUpperInvariant();
        var name = (dto.Name ?? "").Trim();
        if (code.Length == 0) throw new ProfileRuleException("Policy code is required.");
        if (name.Length == 0) throw new ProfileRuleException("Policy name is required.");
        if (dto.EffectiveFrom == default) throw new ProfileRuleException("Effective from date is required.");
        if (dto.EffectiveTo is DateOnly to && to < dto.EffectiveFrom)
            throw new ProfileRuleException("Effective to cannot be earlier than effective from.");

        if (await db.AttendanceRequestPolicies.AnyAsync(
                row => row.CompanyId == CompanyId && row.RequestType == type && row.Code == code && (id == null || row.PublicId != id),
                cancellationToken))
            throw new ProfileRuleException("A policy with this code already exists for the request type.");

        AttendanceRequestPolicy row;
        if (id is Guid publicId)
        {
            row = await RequireAsync(publicId, cancellationToken);
        }
        else
        {
            row = new AttendanceRequestPolicy
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.AttendanceRequestPolicies.Add(row);
        }

        row.RequestType = type;
        row.Code = code;
        row.Name = name;
        row.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        row.EffectiveFrom = dto.EffectiveFrom;
        row.EffectiveTo = dto.EffectiveTo;
        row.IsDefault = dto.IsDefault;
        row.IsActive = dto.IsActive;
        row.RulesJson = SerializeOrKeep(dto.Rules, row.RulesJson, AttendanceRequestPolicyDefaults.Rules(type));
        row.ReminderJson = SerializeOrKeep(dto.Reminder, row.ReminderJson, AttendanceRequestPolicyDefaults.Reminder(type));
        row.ApprovalJson = SerializeOrKeep(dto.Approval, row.ApprovalJson, AttendanceRequestPolicyDefaults.Approval());
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;

        if (row.IsDefault)
        {
            var others = await db.AttendanceRequestPolicies
                .Where(item => item.CompanyId == CompanyId && item.RequestType == type && item.IsDefault && item.PublicId != row.PublicId)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
                other.ModifiedDate = DateTime.UtcNow;
                other.ModifiedBy = currentUser.UserId;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete();
        var row = await RequireAsync(id, cancellationToken);
        if (row.IsDefault)
            throw new ProfileRuleException("Default policies cannot be deleted. Deactivate or duplicate first.");
        row.IsDeleted = true;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        var assignments = await db.AttendanceRequestPolicyAssignments.Where(item => item.AttendanceRequestPolicyId == row.Id).ToListAsync(cancellationToken);
        foreach (var assignment in assignments)
        {
            assignment.IsDeleted = true;
            assignment.DeletedDate = DateTime.UtcNow;
            assignment.DeletedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AttendanceRequestPolicyDetailDto> DuplicateAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var source = await RequireAsync(id, cancellationToken);
        var copy = new AttendanceRequestPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            RequestType = source.RequestType,
            Code = UniqueCode(source.Code),
            Name = source.Name + " (Copy)",
            Description = source.Description,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            IsDefault = false,
            IsActive = false,
            RulesJson = source.RulesJson,
            ReminderJson = source.ReminderJson,
            ApprovalJson = source.ApprovalJson,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.AttendanceRequestPolicies.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(copy, cancellationToken);
    }

    public async Task<AttendanceRequestPolicyAssignmentDto> AddAssignmentAsync(Guid policyId, SaveAttendanceRequestPolicyAssignmentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var policy = await RequireAsync(policyId, cancellationToken);
        var targetType = (dto.TargetType ?? "").Trim();
        if (!TargetPriority.ContainsKey(targetType))
            throw new ProfileRuleException("Unsupported assignment target type.");

        long? departmentId = null;
        long? designationId = null;
        long? employeeId = null;
        string? employmentType = null;
        string label;

        switch (targetType.ToLowerInvariant())
        {
            case "company":
                label = "All Employees";
                break;
            case "department":
                if (!Guid.TryParse(dto.TargetKey, out var deptPublic))
                    throw new ProfileRuleException("Select a department.");
                var department = await db.Departments.AsNoTracking()
                    .FirstOrDefaultAsync(row => row.PublicId == deptPublic && row.CompanyId == CompanyId, cancellationToken)
                    ?? throw new ProfileRuleException("Department was not found.");
                departmentId = department.Id;
                label = "Department: " + department.Name;
                break;
            case "designation":
                if (!Guid.TryParse(dto.TargetKey, out var desPublic))
                    throw new ProfileRuleException("Select a designation.");
                var designation = await db.Designations.AsNoTracking()
                    .FirstOrDefaultAsync(row => row.PublicId == desPublic && row.CompanyId == CompanyId, cancellationToken)
                    ?? throw new ProfileRuleException("Designation was not found.");
                designationId = designation.Id;
                label = "Designation: " + designation.Name;
                break;
            case "employee":
                if (!Guid.TryParse(dto.TargetKey, out var empPublic))
                    throw new ProfileRuleException("Select an employee.");
                var employee = await db.Employees.AsNoTracking()
                    .FirstOrDefaultAsync(row => row.PublicId == empPublic && row.CompanyId == CompanyId, cancellationToken)
                    ?? throw new ProfileRuleException("Employee was not found.");
                employeeId = employee.Id;
                label = employee.FirstName + " " + employee.LastName;
                break;
            case "employmenttype":
                employmentType = (dto.TargetKey ?? "").Trim();
                if (employmentType.Length == 0) throw new ProfileRuleException("Employment type is required.");
                label = "Employment Type: " + employmentType;
                targetType = "EmploymentType";
                break;
            default:
                throw new ProfileRuleException("Unsupported assignment target type.");
        }

        var exists = await db.AttendanceRequestPolicyAssignments.AnyAsync(item =>
            item.AttendanceRequestPolicyId == policy.Id
            && item.TargetType == targetType
            && item.DepartmentId == departmentId
            && item.DesignationId == designationId
            && item.EmployeeId == employeeId
            && item.EmploymentType == employmentType, cancellationToken);
        if (exists) throw new ProfileRuleException("This assignment already exists on the policy.");

        await EnsureNoConflictingAssignmentAsync(policy, targetType, departmentId, designationId, employeeId, employmentType, cancellationToken);

        var row = new AttendanceRequestPolicyAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            AttendanceRequestPolicyId = policy.Id,
            TargetType = targetType,
            DepartmentId = departmentId,
            DesignationId = designationId,
            EmployeeId = employeeId,
            EmploymentType = employmentType,
            Priority = TargetPriority[targetType],
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.AttendanceRequestPolicyAssignments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new AttendanceRequestPolicyAssignmentDto(row.PublicId, row.TargetType, label, row.Priority);
    }

    public async Task DeleteAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await db.AttendanceRequestPolicyAssignments
            .FirstOrDefaultAsync(item => item.PublicId == assignmentId && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment was not found.");
        row.IsDeleted = true;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<EffectiveAttendanceRequestPolicyDto?> ResolveEffectiveAsync(
        long companyId, long employeeId, string requestType, DateOnly asOf, CancellationToken cancellationToken)
    {
        var type = AttendanceSubmissionTypes.Normalize(requestType);
        await SeedDefaultsForCompanyAsync(companyId, cancellationToken);

        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == employeeId && row.CompanyId == companyId, cancellationToken);
        if (employee is null) return null;

        var policies = await db.AttendanceRequestPolicies.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.RequestType == type
                && row.IsActive
                && row.EffectiveFrom <= asOf
                && (row.EffectiveTo == null || row.EffectiveTo >= asOf))
            .ToListAsync(cancellationToken);
        if (policies.Count == 0) return null;

        var policyIds = policies.Select(row => row.Id).ToList();
        var assignments = await db.AttendanceRequestPolicyAssignments.AsNoTracking()
            .Where(row => policyIds.Contains(row.AttendanceRequestPolicyId) && row.IsActive)
            .ToListAsync(cancellationToken);

        AttendanceRequestPolicy? matched = null;
        foreach (var rank in new[] { "Employee", "Department", "EmploymentType", "Designation", "Company" })
        {
            matched = policies
                .Where(policy => assignments.Any(item =>
                    item.AttendanceRequestPolicyId == policy.Id
                    && item.TargetType.Equals(rank, StringComparison.OrdinalIgnoreCase)
                    && Matches(item, employee)))
                .OrderByDescending(policy => policy.IsDefault)
                .ThenBy(policy => policy.Name)
                .FirstOrDefault();
            if (matched is not null) break;
        }

        matched ??= policies.FirstOrDefault(row => row.IsDefault) ?? policies.OrderBy(row => row.Name).FirstOrDefault();
        if (matched is null) return null;

        var deadline = ComputeDeadline(matched, asOf, type);
        return new EffectiveAttendanceRequestPolicyDto(
            matched.PublicId,
            matched.RequestType,
            matched.Code,
            matched.Name,
            matched.IsActive,
            matched.EffectiveFrom,
            matched.EffectiveTo,
            AttendanceRequestPolicyJson.Parse(matched.RulesJson),
            AttendanceRequestPolicyJson.Parse(matched.ReminderJson),
            AttendanceRequestPolicyJson.Parse(matched.ApprovalJson),
            deadline?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            Guidance(type, matched.RulesJson, deadline));
    }

    public async Task ValidateSubmissionAsync(
        long companyId,
        long employeeId,
        string requestType,
        DateOnly attendanceDate,
        DateOnly? endDate,
        string? reason,
        int windowMinutes,
        CancellationToken cancellationToken)
    {
        var type = AttendanceSubmissionTypes.Normalize(requestType);
        var effective = await ResolveEffectiveAsync(companyId, employeeId, type, attendanceDate, cancellationToken);
        if (effective is null) return;

        using var rulesDoc = JsonDocument.Parse(effective.Rules.GetRawText());
        var root = rulesDoc.RootElement;
        var application = root.TryGetProperty("application", out var app) ? app : default;
        var validation = root.TryGetProperty("validation", out var val) ? val : default;
        var limits = root.TryGetProperty("limits", out var lim) ? lim : default;
        var duration = root.TryGetProperty("duration", out var dur) ? dur : default;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(row => row.Id == companyId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(company?.TimeZoneId))
        {
            try { today = AttendanceLocalCalendar.TodayForCompany(company.TimeZoneId); }
            catch { /* keep UTC date */ }
        }

        var allowSameDay = Bool(application, "allowSameDay", true);
        var allowBackdated = Bool(application, "allowBackdated", type is "Regularization" or "OnDuty" or "HourlyPermission");
        var allowFuture = Bool(application, "allowFuture", type != "Regularization");
        var maxBackdated = Int(application, "maxBackdatedDays", type == "Regularization" ? 7 : 0);
        var minAdvanceDays = Int(application, "minAdvanceNoticeDays", 0);

        if (attendanceDate == today && !allowSameDay)
            throw new ProfileRuleException($"{effective.PolicyName}: same-day applications are not allowed.");
        if (attendanceDate < today)
        {
            if (!allowBackdated)
                throw new ProfileRuleException($"{effective.PolicyName}: backdated applications are not allowed.");
            var days = today.DayNumber - attendanceDate.DayNumber;
            if (maxBackdated > 0 && days > maxBackdated)
                throw new ProfileRuleException($"{effective.PolicyName}: applications cannot be more than {maxBackdated} day(s) backdated.");
        }
        if (attendanceDate > today && !allowFuture)
            throw new ProfileRuleException($"{effective.PolicyName}: future-dated applications are not allowed.");
        if (attendanceDate > today && minAdvanceDays > 0)
        {
            var notice = attendanceDate.DayNumber - today.DayNumber;
            if (notice < minAdvanceDays)
                throw new ProfileRuleException($"{effective.PolicyName}: submit at least {minAdvanceDays} day(s) before the request date.");
        }

        if (effective.ApplicationDeadline is not null
            && DateTime.TryParse(effective.ApplicationDeadline, CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadlineLocal)
            && DateTime.UtcNow > deadlineLocal.ToUniversalTime())
            throw new ProfileRuleException($"{effective.PolicyName}: the application deadline ({effective.ApplicationDeadline}) has passed.");

        var reasonMandatory = Bool(validation, "reasonMandatory", true);
        var minReason = Int(validation, "minReasonLength", 5);
        var text = (reason ?? "").Trim();
        if (reasonMandatory && text.Length == 0)
            throw new ProfileRuleException($"{effective.PolicyName}: reason is mandatory.");
        if (text.Length > 0 && text.Length < minReason)
            throw new ProfileRuleException($"{effective.PolicyName}: reason must be at least {minReason} characters.");

        if (type == "HourlyPermission")
        {
            var minMinutes = Int(limits, "minDurationMinutes", 30);
            var maxMinutes = Int(limits, "maxDurationMinutes", 240);
            if (windowMinutes > 0 && windowMinutes < minMinutes)
                throw new ProfileRuleException($"{effective.PolicyName}: minimum duration is {minMinutes} minutes.");
            if (windowMinutes > 0 && windowMinutes > maxMinutes)
                throw new ProfileRuleException($"{effective.PolicyName}: maximum duration is {maxMinutes} minutes.");
        }

        if (type is "WorkFromHome" or "OnDuty")
        {
            var end = endDate ?? attendanceDate;
            var span = end.DayNumber - attendanceDate.DayNumber + 1;
            var maxDays = type == "OnDuty"
                ? Int(duration, "maxDaysPerRequest", 5)
                : Int(limits, "maxConsecutiveDays", 30);
            if (span > maxDays)
                throw new ProfileRuleException($"{effective.PolicyName}: maximum days per request is {maxDays}.");
        }

        if (Bool(validation, "preventDuplicates", true))
        {
            var open = await db.AttendanceRegularizations.AsNoTracking()
                .Where(row =>
                    row.CompanyId == companyId
                    && row.EmployeeId == employeeId
                    && row.AttendanceDate == attendanceDate
                    && (row.Status == "Pending" || row.Status == "Approved" || row.Status == "Verified"))
                .Select(row => row.RegularizationType)
                .ToListAsync(cancellationToken);
            if (open.Any(item => AttendanceSubmissionTypes.Normalize(item) == type))
                throw new ProfileRuleException($"{effective.PolicyName}: a request already exists for this date.");
        }

        await EnforcePeriodLimitsAsync(companyId, employeeId, type, attendanceDate, endDate ?? attendanceDate, limits, duration, effective.PolicyName, cancellationToken);
    }

    async Task EnforcePeriodLimitsAsync(
        long companyId,
        long employeeId,
        string type,
        DateOnly start,
        DateOnly end,
        JsonElement limits,
        JsonElement duration,
        string policyName,
        CancellationToken cancellationToken)
    {
        var monthStart = new DateOnly(start.Year, start.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var monthRows = await db.AttendanceRegularizations.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.EmployeeId == employeeId
                && row.AttendanceDate >= monthStart
                && row.AttendanceDate <= monthEnd
                && (row.Status == "Pending" || row.Status == "Approved" || row.Status == "Verified"))
            .ToListAsync(cancellationToken);
        var existing = monthRows
            .Where(row => AttendanceSubmissionTypes.Normalize(row.RegularizationType) == type)
            .ToList();

        if (type == "Regularization")
        {
            var maxWeek = Int(limits, "maxRequestsPerWeek", 0);
            var maxMonth = Int(limits, "maxRequestsPerMonth", 0);
            if (maxMonth > 0 && existing.Count >= maxMonth)
                throw new ProfileRuleException($"{policyName}: maximum {maxMonth} request(s) per month reached.");
            if (maxWeek > 0)
            {
                var weekStart = start.AddDays(-(int)start.DayOfWeek);
                var weekEnd = weekStart.AddDays(6);
                var weekCount = existing.Count(row => row.AttendanceDate >= weekStart && row.AttendanceDate <= weekEnd);
                if (weekCount >= maxWeek)
                    throw new ProfileRuleException($"{policyName}: maximum {maxWeek} request(s) per week reached.");
            }
        }

        if (type == "WorkFromHome")
        {
            var maxMonthDays = Int(limits, "maxDaysPerMonth", 0);
            if (maxMonthDays > 0)
            {
                var used = existing.Sum(row => (row.EndDate ?? row.AttendanceDate).DayNumber - row.AttendanceDate.DayNumber + 1);
                var adding = end.DayNumber - start.DayNumber + 1;
                if (used + adding > maxMonthDays)
                    throw new ProfileRuleException($"{policyName}: maximum {maxMonthDays} WFH day(s) per month reached.");
            }
        }

        if (type == "OnDuty")
        {
            var maxMonthDays = Int(duration, "maxDaysPerMonth", 0);
            if (maxMonthDays > 0)
            {
                var used = existing.Sum(row => (row.EndDate ?? row.AttendanceDate).DayNumber - row.AttendanceDate.DayNumber + 1);
                var adding = end.DayNumber - start.DayNumber + 1;
                if (used + adding > maxMonthDays)
                    throw new ProfileRuleException($"{policyName}: maximum {maxMonthDays} OD day(s) per month reached.");
            }
        }
    }

    async Task SeedDefaultsForCompanyAsync(long companyId, CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var from = new DateOnly(year, 1, 1);
        var to = new DateOnly(year, 12, 31);
        foreach (var type in RequestTypes)
        {
            var exists = await db.AttendanceRequestPolicies.AnyAsync(
                row => row.CompanyId == companyId && row.RequestType == type && row.IsDefault, cancellationToken);
            if (exists) continue;

            var meta = AttendanceRequestPolicyDefaults.Meta(type);
            var code = $"{meta.Code}-{year}";
            if (await db.AttendanceRequestPolicies.AnyAsync(row => row.CompanyId == companyId && row.RequestType == type && row.Code == code, cancellationToken))
                continue;

            var policy = new AttendanceRequestPolicy
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RequestType = type,
                Code = code,
                Name = meta.Name,
                Description = meta.Description,
                EffectiveFrom = from,
                EffectiveTo = to,
                IsDefault = true,
                IsActive = true,
                RulesJson = AttendanceRequestPolicyDefaults.Rules(type),
                ReminderJson = AttendanceRequestPolicyDefaults.Reminder(type),
                ApprovalJson = AttendanceRequestPolicyDefaults.Approval(),
                CreatedDate = DateTime.UtcNow
            };
            db.AttendanceRequestPolicies.Add(policy);
            await db.SaveChangesAsync(cancellationToken);

            db.AttendanceRequestPolicyAssignments.Add(new AttendanceRequestPolicyAssignment
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                AttendanceRequestPolicyId = policy.Id,
                TargetType = "Company",
                Priority = TargetPriority["Company"],
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    async Task EnsureNoConflictingAssignmentAsync(
        AttendanceRequestPolicy policy,
        string targetType,
        long? departmentId,
        long? designationId,
        long? employeeId,
        string? employmentType,
        CancellationToken cancellationToken)
    {
        var peers = await (
            from assignment in db.AttendanceRequestPolicyAssignments.AsNoTracking()
            join peer in db.AttendanceRequestPolicies.AsNoTracking() on assignment.AttendanceRequestPolicyId equals peer.Id
            where peer.CompanyId == CompanyId
                && peer.RequestType == policy.RequestType
                && peer.Id != policy.Id
                && peer.IsActive
                && assignment.IsActive
                && assignment.TargetType == targetType
                && assignment.DepartmentId == departmentId
                && assignment.DesignationId == designationId
                && assignment.EmployeeId == employeeId
                && assignment.EmploymentType == employmentType
                && peer.EffectiveFrom <= (policy.EffectiveTo ?? DateOnly.MaxValue)
                && (peer.EffectiveTo == null || peer.EffectiveTo >= policy.EffectiveFrom)
            select peer.Code).ToListAsync(cancellationToken);
        if (peers.Count > 0)
            throw new ProfileRuleException($"Conflicting active policy assignment exists ({string.Join(", ", peers)}).");
    }

    async Task<AttendanceRequestPolicyDetailDto> MapDetailAsync(AttendanceRequestPolicy row, CancellationToken cancellationToken)
    {
        var assignments = await db.AttendanceRequestPolicyAssignments.AsNoTracking()
            .Where(item => item.AttendanceRequestPolicyId == row.Id)
            .OrderBy(item => item.Priority)
            .ToListAsync(cancellationToken);
        var labels = new List<AttendanceRequestPolicyAssignmentDto>();
        foreach (var item in assignments)
            labels.Add(new AttendanceRequestPolicyAssignmentDto(item.PublicId, item.TargetType, await LabelAsync(item, cancellationToken), item.Priority));

        return new AttendanceRequestPolicyDetailDto(
            row.PublicId,
            row.RequestType,
            row.Code,
            row.Name,
            row.Description,
            row.EffectiveFrom,
            row.EffectiveTo,
            row.IsDefault,
            row.IsActive,
            AttendanceRequestPolicyJson.Parse(row.RulesJson),
            AttendanceRequestPolicyJson.Parse(row.ReminderJson),
            AttendanceRequestPolicyJson.Parse(row.ApprovalJson),
            labels);
    }

    async Task<string> LabelAsync(AttendanceRequestPolicyAssignment item, CancellationToken cancellationToken)
    {
        if (item.TargetType.Equals("Company", StringComparison.OrdinalIgnoreCase)) return "All Employees";
        if (item.DepartmentId is long departmentId)
        {
            var name = await db.Departments.AsNoTracking().Where(row => row.Id == departmentId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
            return "Department: " + (name ?? departmentId.ToString(CultureInfo.InvariantCulture));
        }
        if (item.DesignationId is long designationId)
        {
            var name = await db.Designations.AsNoTracking().Where(row => row.Id == designationId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
            return "Designation: " + (name ?? designationId.ToString(CultureInfo.InvariantCulture));
        }
        if (item.EmployeeId is long employeeId)
        {
            var name = await db.Employees.AsNoTracking().Where(row => row.Id == employeeId)
                .Select(row => row.FirstName + " " + row.LastName).FirstOrDefaultAsync(cancellationToken);
            return name ?? "Employee";
        }
        if (!string.IsNullOrWhiteSpace(item.EmploymentType)) return "Employment Type: " + item.EmploymentType;
        return item.TargetType;
    }

    async Task<AttendanceRequestPolicy> RequireAsync(Guid id, CancellationToken cancellationToken) =>
        await db.AttendanceRequestPolicies.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken)
        ?? throw new KeyNotFoundException("Attendance request policy was not found.");

    string UniqueCode(string source)
    {
        var baseCode = source.Length > 30 ? source[..30] : source;
        return baseCode + "-COPY-" + DateTime.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture);
    }

    static bool Matches(AttendanceRequestPolicyAssignment item, Employee employee) =>
        item.TargetType.ToLowerInvariant() switch
        {
            "employee" => item.EmployeeId == employee.Id,
            "department" => item.DepartmentId == employee.DepartmentId,
            "designation" => item.DesignationId == employee.DesignationId,
            "employmenttype" => string.Equals(item.EmploymentType, employee.EmploymentType, StringComparison.OrdinalIgnoreCase),
            "company" => true,
            _ => false
        };

    static DateTime? ComputeDeadline(AttendanceRequestPolicy policy, DateOnly asOf, string type)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(policy.RulesJson) ? "{}" : policy.RulesJson);
        var application = doc.RootElement.TryGetProperty("application", out var app) ? app : default;
        var deadlineTime = application.ValueKind == JsonValueKind.Object && application.TryGetProperty("deadlineTime", out var timeEl)
            ? timeEl.GetString()
            : null;
        if (!TimeOnly.TryParse(deadlineTime, CultureInfo.InvariantCulture, out var clock))
            clock = new TimeOnly(23, 59);

        var advanceDays = Math.Max(0, Int(application, "minAdvanceNoticeDays", 0));
        var extensionDays = Math.Max(0, Int(application, "deadlineExtensionDays", 0));
        return type switch
        {
            "Regularization" => asOf.AddDays(Int(application, "maxBackdatedDays", 7)).ToDateTime(clock),
            "WorkFromHome" => asOf.AddDays(-advanceDays + extensionDays).ToDateTime(clock),
            "OnDuty" => asOf.AddDays(-advanceDays).ToDateTime(clock),
            "HourlyPermission" => asOf.ToDateTime(clock),
            _ => asOf.ToDateTime(clock)
        };
    }

    static string Guidance(string type, string rulesJson, DateTime? deadline)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(rulesJson) ? "{}" : rulesJson);
        var application = doc.RootElement.TryGetProperty("application", out var app) ? app : default;
        var until = deadline?.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture);
        return type switch
        {
            "Regularization" => until is null
                ? $"Please submit within {Int(application, "maxBackdatedDays", 7)} day(s) from the attendance date."
                : $"Please submit regularization by {until}.",
            "WorkFromHome" => until is null
                ? $"Submit WFH at least {Int(application, "minAdvanceNoticeDays", 1)} day(s) before the planned date."
                : $"Your WFH request must be submitted before {until}.",
            "OnDuty" => until is null
                ? $"Submit On Duty at least {Int(application, "minAdvanceNoticeDays", 1)} day(s) before the duty date."
                : $"Submit this On Duty request before {until}.",
            "HourlyPermission" => until is null
                ? "Please submit before the requested permission start time."
                : $"Please submit hourly permission before {until}.",
            _ => "Follow the configured attendance request policy."
        };
    }

    static string AppliesToLabel(IReadOnlyList<AttendanceRequestPolicyAssignment> assigned, IReadOnlyDictionary<long, string> departments)
    {
        if (assigned.Count == 0) return "Unassigned";
        if (assigned.Any(row => row.TargetType.Equals("Company", StringComparison.OrdinalIgnoreCase))) return "All Employees";
        var dept = assigned.FirstOrDefault(row => row.DepartmentId is not null);
        if (dept?.DepartmentId is long id && departments.TryGetValue(id, out var name)) return "Department: " + name;
        var empType = assigned.FirstOrDefault(row => !string.IsNullOrWhiteSpace(row.EmploymentType));
        if (empType is not null) return "Employment Type: " + empType.EmploymentType;
        return assigned[0].TargetType;
    }

    static bool? ActiveOf(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null
        : status.Equals("Active", StringComparison.OrdinalIgnoreCase) ? true
        : status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? false
        : null;

    static string SerializeOrKeep(JsonElement? incoming, string? existing, string fallback)
    {
        var serialized = AttendanceRequestPolicyJson.Serialize(incoming);
        if (!string.IsNullOrWhiteSpace(serialized) && serialized != "{}") return serialized;
        return string.IsNullOrWhiteSpace(existing) ? fallback : existing;
    }

    static bool Bool(JsonElement element, string name, bool fallback) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : fallback;

    static int Int(JsonElement element, string name, int fallback) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
            ? number
            : fallback;

    void RequireWrite()
    {
        if (CanManage()) return;
        if (Has("attendance.write") || Has(Permissions.Attendance.Create) || Has(Permissions.Attendance.Edit) || Has(Permissions.Settings.Edit) || Has("settings.write"))
            return;
        throw new InvalidOperationException("You cannot change attendance request policies.");
    }

    void RequireDelete()
    {
        if (CanManage()) return;
        if (Has("attendance.write") || Has(Permissions.Attendance.Delete) || Has(Permissions.Settings.Delete) || Has("settings.write"))
            return;
        throw new InvalidOperationException("You cannot delete attendance request policies.");
    }

    bool CanManage() =>
        currentUser.IsSystemAdmin
        || currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));

    bool Has(string code) =>
        currentUser.Permissions.Contains(code)
        || currentUser.Permissions.Any(item => string.Equals(item, code, StringComparison.OrdinalIgnoreCase));
}
