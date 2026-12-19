using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Offboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class OffboardingApproverConfigService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IOffboardingApproverConfigService
{
    static readonly HashSet<string> AllowedDhMethods = ["DepartmentWise", "ReportingManagersManager", "ManualPerRequest"];
    static readonly HashSet<string> AllowedCoverage = ["AllDepartments", "SpecificDepartment", "EmploymentEntity"];

    public async Task<OffboardingApproverSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await EnsureSettingsAsync(companyId, cancellationToken);
        return await MapSettingsAsync(row, cancellationToken);
    }

    public async Task<OffboardingApproverSettingsDto> SaveSettingsAsync(SaveOffboardingApproverSettingsDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var method = (dto.DepartmentHeadAssignmentMethod ?? "DepartmentWise").Trim();
        if (!AllowedDhMethods.Contains(method))
            throw new InvalidOperationException("Department Head assignment method is not supported.");

        var row = await EnsureSettingsAsync(companyId, cancellationToken);
        row.ParallelApprovalEnabled = dto.ParallelApprovalEnabled;
        row.ApprovalMode = "Parallel";
        row.DepartmentHeadAssignmentMethod = method;
        row.ReportingManagerMandatory = true;
        row.DepartmentHeadMandatory = true;
        row.HrApprovalMandatory = true;
        row.OverallApprovalRule = "AllMustApprove";
        row.RejectionRule = "AnyRejectionRejects";
        row.ReturnRule = "ReturnForCorrection";
        row.DuplicateApproverPolicy = "RequireDistinctViaReassignment";
        row.EnableApprovalReminders = dto.EnableApprovalReminders;
        row.FirstReminderAfterHours = Math.Clamp(dto.FirstReminderAfterHours, 1, 720);
        row.RepeatReminderIntervalHours = Math.Clamp(dto.RepeatReminderIntervalHours, 1, 720);
        row.MaximumReminderCount = Math.Clamp(dto.MaximumReminderCount, 0, 20);
        row.EscalateToBackup = dto.EscalateToBackup;
        row.EscalateToHrOrSuperAdmin = dto.EscalateToHrOrSuperAdmin;
        row.NotifyInApp = dto.NotifyInApp;
        row.NotifyEmail = dto.NotifyEmail;
        row.ConfigurationVersion += 1;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await MapSettingsAsync(row, cancellationToken);
    }

    public async Task<IReadOnlyList<ApproverRoleCardDto>> GetRoleCardsAsync(CancellationToken cancellationToken)
    {
        var settings = await EnsureSettingsAsync(RequireCompany(), cancellationToken);
        return
        [
            new ApproverRoleCardDto(
                "ReportingManager",
                "Reporting Manager",
                "Employee reporting hierarchy",
                "SystemDerived",
                "Default: employee's configured Reporting Manager. Super Admin may override per case."),
            new ApproverRoleCardDto(
                "DepartmentHead",
                "Department Head",
                "Department Head Mapping",
                settings.DepartmentHeadAssignmentMethod,
                "Default: active Department Head mapped to the employee's department."),
            new ApproverRoleCardDto(
                "HrApprover",
                "HR Approver",
                "HR Approver Mapping",
                "Mapped",
                "Default: active HR approver mapped to the applicable department or entity.")
        ];
    }

    public async Task<ApproverConfigLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new ApproverLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var employees = await (
            from emp in db.Employees.AsNoTracking()
            join desig in db.Designations.AsNoTracking() on emp.DesignationId equals desig.Id into dj
            from desig in dj.DefaultIfEmpty()
            where emp.CompanyId == companyId && emp.IsActive && !emp.IsDeleted
            orderby emp.FirstName, emp.LastName
            select new ApproverMappingEmployeeDto(
                emp.PublicId,
                emp.EmployeeCode,
                ((emp.FirstName ?? "") + " " + (emp.LastName ?? "")).Trim(),
                desig != null ? desig.Name : null)
        ).ToListAsync(cancellationToken);
        var companies = await db.Companies.AsNoTracking()
            .Where(row => row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new ApproverLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        return new ApproverConfigLookupsDto(departments, employees, companies);
    }

    public async Task<IReadOnlyList<DeptHeadMappingDto>> ListDeptHeadMappingsAsync(string? search, string? status, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query =
            from map in db.OffboardingDeptHeadMappings.AsNoTracking()
            join dept in db.Departments.AsNoTracking() on map.DepartmentId equals dept.Id
            join primary in db.Employees.AsNoTracking() on map.PrimaryApproverEmployeeId equals primary.Id
            join pDesig in db.Designations.AsNoTracking() on primary.DesignationId equals pDesig.Id into pdj
            from pDesig in pdj.DefaultIfEmpty()
            join backup in db.Employees.AsNoTracking() on map.BackupApproverEmployeeId equals backup.Id into bj
            from backup in bj.DefaultIfEmpty()
            where map.CompanyId == companyId && !map.IsDeleted
            select new { map, dept, primary, pDesig, backup };

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(row => row.map.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(row =>
                row.dept.Name.Contains(term)
                || row.primary.FirstName.Contains(term)
                || row.primary.LastName.Contains(term)
                || row.primary.EmployeeCode.Contains(term));
        }

        var rows = await query.OrderBy(row => row.dept.Name).ThenByDescending(row => row.map.EffectiveFrom).ToListAsync(cancellationToken);
        return rows.Select(row => new DeptHeadMappingDto(
            row.map.PublicId,
            row.dept.PublicId,
            row.dept.Name,
            row.primary.PublicId,
            $"{row.primary.FirstName} {row.primary.LastName}".Trim(),
            row.primary.EmployeeCode,
            row.pDesig?.Name,
            row.backup?.PublicId,
            row.backup is null ? null : $"{row.backup.FirstName} {row.backup.LastName}".Trim(),
            row.backup?.EmployeeCode,
            row.map.EffectiveFrom,
            row.map.EffectiveTo,
            EffectiveStatus(row.map.Status, row.map.EffectiveFrom, row.map.EffectiveTo, today),
            row.map.Remarks)).ToList();
    }

    public async Task<DeptHeadMappingDto> SaveDeptHeadMappingAsync(Guid? id, SaveDeptHeadMappingDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        ValidateDates(dto.EffectiveFrom, dto.EffectiveTo);
        var department = await db.Departments.FirstOrDefaultAsync(row => row.PublicId == dto.DepartmentId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Department not found.");
        var primary = await RequireActiveEmployeeAsync(companyId, dto.PrimaryApproverId, cancellationToken);
        Employee? backup = null;
        if (dto.BackupApproverId is Guid backupId)
            backup = await RequireActiveEmployeeAsync(companyId, backupId, cancellationToken);
        if (backup is not null && backup.Id == primary.Id)
            throw new InvalidOperationException("Backup Department Head must be different from the primary.");

        var status = NormalizeStatus(dto.Status);
        if (status == "Active")
            await EnsureNoOverlappingDeptHeadAsync(companyId, department.Id, dto.EffectiveFrom, dto.EffectiveTo, id, cancellationToken);

        OffboardingDeptHeadMapping row;
        if (id is Guid existingId)
        {
            row = await db.OffboardingDeptHeadMappings.FirstOrDefaultAsync(item => item.PublicId == existingId && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Department Head mapping not found.");
            // Preserve history: close previous active mapping window when replacing primary.
            if (row.PrimaryApproverEmployeeId != primary.Id && row.Status == "Active" && row.EffectiveTo is null)
                row.EffectiveTo = dto.EffectiveFrom.AddDays(-1);
        }
        else
        {
            row = new OffboardingDeptHeadMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.OffboardingDeptHeadMappings.Add(row);
        }

        row.DepartmentId = department.Id;
        row.PrimaryApproverEmployeeId = primary.Id;
        row.BackupApproverEmployeeId = backup?.Id;
        row.EffectiveFrom = dto.EffectiveFrom;
        row.EffectiveTo = dto.EffectiveTo;
        row.Status = status;
        row.Remarks = EmptyToNull(dto.Remarks);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;

        if (status == "Active" && IsEffectiveToday(row.EffectiveFrom, row.EffectiveTo))
            department.HeadEmployeeId = primary.Id;

        await db.SaveChangesAsync(cancellationToken);
        return (await ListDeptHeadMappingsAsync(null, null, cancellationToken)).First(item => item.Id == row.PublicId);
    }

    public async Task<DeptHeadMappingDto> DeactivateDeptHeadMappingAsync(Guid id, string? remarks, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await db.OffboardingDeptHeadMappings.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Department Head mapping not found.");
        row.Status = "Inactive";
        row.EffectiveTo ??= DateOnly.FromDateTime(DateTime.UtcNow);
        row.Remarks = EmptyToNull(remarks) ?? row.Remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await ListDeptHeadMappingsAsync(null, null, cancellationToken)).First(item => item.Id == row.PublicId);
    }

    public async Task<IReadOnlyList<HrApproverMappingDto>> ListHrMappingsAsync(string? search, string? status, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query =
            from map in db.OffboardingHrApproverMappings.AsNoTracking()
            join primary in db.Employees.AsNoTracking() on map.PrimaryApproverEmployeeId equals primary.Id
            join pDesig in db.Designations.AsNoTracking() on primary.DesignationId equals pDesig.Id into pdj
            from pDesig in pdj.DefaultIfEmpty()
            join backup in db.Employees.AsNoTracking() on map.BackupApproverEmployeeId equals backup.Id into bj
            from backup in bj.DefaultIfEmpty()
            join dept in db.Departments.AsNoTracking() on map.DepartmentId equals dept.Id into dj
            from dept in dj.DefaultIfEmpty()
            join entity in db.Companies.AsNoTracking() on map.EntityCompanyId equals entity.Id into ej
            from entity in ej.DefaultIfEmpty()
            where map.CompanyId == companyId && !map.IsDeleted
            select new { map, primary, pDesig, backup, dept, entity };

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(row => row.map.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(row =>
                row.primary.FirstName.Contains(term)
                || row.primary.LastName.Contains(term)
                || row.primary.EmployeeCode.Contains(term)
                || (row.dept != null && row.dept.Name.Contains(term))
                || (row.entity != null && row.entity.Name.Contains(term)));
        }

        var rows = await query.OrderBy(row => row.map.CoverageType).ThenByDescending(row => row.map.EffectiveFrom).ToListAsync(cancellationToken);
        return rows.Select(row => new HrApproverMappingDto(
            row.map.PublicId,
            row.map.CoverageType,
            row.dept?.PublicId,
            row.dept?.Name,
            row.entity?.PublicId,
            row.entity?.Name,
            row.primary.PublicId,
            $"{row.primary.FirstName} {row.primary.LastName}".Trim(),
            row.primary.EmployeeCode,
            row.pDesig?.Name,
            row.backup?.PublicId,
            row.backup is null ? null : $"{row.backup.FirstName} {row.backup.LastName}".Trim(),
            row.backup?.EmployeeCode,
            row.map.EffectiveFrom,
            row.map.EffectiveTo,
            EffectiveStatus(row.map.Status, row.map.EffectiveFrom, row.map.EffectiveTo, today),
            row.map.Remarks)).ToList();
    }

    public async Task<HrApproverMappingDto> SaveHrMappingAsync(Guid? id, SaveHrApproverMappingDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        ValidateDates(dto.EffectiveFrom, dto.EffectiveTo);
        var coverage = (dto.CoverageType ?? "AllDepartments").Trim();
        if (!AllowedCoverage.Contains(coverage))
            throw new InvalidOperationException("Coverage type is not supported.");

        long? departmentId = null;
        long? entityId = null;
        if (coverage == "SpecificDepartment")
        {
            if (dto.DepartmentId is not Guid deptPublicId)
                throw new InvalidOperationException("Department is required for Specific Department coverage.");
            var department = await db.Departments.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == deptPublicId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Department not found.");
            departmentId = department.Id;
        }
        else if (coverage == "EmploymentEntity")
        {
            if (dto.EntityId is not Guid entityPublicId)
                throw new InvalidOperationException("Entity is required for Employment Entity coverage.");
            var entity = await db.Companies.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == entityPublicId && !row.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Entity not found.");
            entityId = entity.Id;
        }

        var primary = await RequireActiveEmployeeAsync(companyId, dto.PrimaryApproverId, cancellationToken);
        Employee? backup = null;
        if (dto.BackupApproverId is Guid backupId)
            backup = await RequireActiveEmployeeAsync(companyId, backupId, cancellationToken);
        if (backup is not null && backup.Id == primary.Id)
            throw new InvalidOperationException("Backup HR Approver must be different from the primary.");

        var status = NormalizeStatus(dto.Status);
        if (status == "Active")
            await EnsureNoOverlappingHrAsync(companyId, coverage, departmentId, entityId, dto.EffectiveFrom, dto.EffectiveTo, id, cancellationToken);

        OffboardingHrApproverMapping row;
        if (id is Guid existingId)
        {
            row = await db.OffboardingHrApproverMappings.FirstOrDefaultAsync(item => item.PublicId == existingId && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("HR Approver mapping not found.");
        }
        else
        {
            row = new OffboardingHrApproverMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.OffboardingHrApproverMappings.Add(row);
        }

        row.CoverageType = coverage;
        row.DepartmentId = departmentId;
        row.EntityCompanyId = entityId;
        row.PrimaryApproverEmployeeId = primary.Id;
        row.BackupApproverEmployeeId = backup?.Id;
        row.EffectiveFrom = dto.EffectiveFrom;
        row.EffectiveTo = dto.EffectiveTo;
        row.Status = status;
        row.Remarks = EmptyToNull(dto.Remarks);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await ListHrMappingsAsync(null, null, cancellationToken)).First(item => item.Id == row.PublicId);
    }

    public async Task<HrApproverMappingDto> DeactivateHrMappingAsync(Guid id, string? remarks, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await db.OffboardingHrApproverMappings.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("HR Approver mapping not found.");
        row.Status = "Inactive";
        row.EffectiveTo ??= DateOnly.FromDateTime(DateTime.UtcNow);
        row.Remarks = EmptyToNull(remarks) ?? row.Remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await ListHrMappingsAsync(null, null, cancellationToken)).First(item => item.Id == row.PublicId);
    }

    public async Task<ApproverValidationSummaryDto> ValidateConfigurationAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var issues = new List<ApproverValidationIssueDto>();
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted)
            .Select(row => new { row.Id, row.PublicId, row.Name, row.HeadEmployeeId })
            .ToListAsync(cancellationToken);

        var dhMaps = await db.OffboardingDeptHeadMappings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var hrMaps = await db.OffboardingHrApproverMappings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);

        var employeeIds = dhMaps.Select(row => row.PrimaryApproverEmployeeId)
            .Concat(dhMaps.Where(row => row.BackupApproverEmployeeId != null).Select(row => row.BackupApproverEmployeeId!.Value))
            .Concat(hrMaps.Select(row => row.PrimaryApproverEmployeeId))
            .Concat(hrMaps.Where(row => row.BackupApproverEmployeeId != null).Select(row => row.BackupApproverEmployeeId!.Value))
            .Distinct()
            .ToList();
        var employees = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);

        var fully = 0;
        foreach (var dept in departments)
        {
            var active = dhMaps.FirstOrDefault(row =>
                row.DepartmentId == dept.Id
                && row.Status == "Active"
                && row.EffectiveFrom <= today
                && (row.EffectiveTo == null || row.EffectiveTo >= today));
            if (active is null && dept.HeadEmployeeId is null)
            {
                issues.Add(new ApproverValidationIssueDto("DepartmentHead", "Error", "MissingDepartmentHead",
                    $"Department '{dept.Name}' has no active Department Head mapping.", dept.Name, dept.PublicId));
                continue;
            }

            if (active is not null)
            {
                if (!employees.TryGetValue(active.PrimaryApproverEmployeeId, out var head) || !head.IsActive || head.IsDeleted)
                {
                    issues.Add(new ApproverValidationIssueDto("DepartmentHead", "Error", "InactiveDepartmentHead",
                        $"Department Head for '{dept.Name}' is inactive.", dept.Name, dept.PublicId));
                    continue;
                }
            }

            fully++;
        }

        var activeAllHr = hrMaps.Any(row =>
            row.CoverageType == "AllDepartments"
            && row.Status == "Active"
            && row.EffectiveFrom <= today
            && (row.EffectiveTo == null || row.EffectiveTo >= today));
        if (!activeAllHr)
        {
            foreach (var dept in departments)
            {
                var specific = hrMaps.Any(row =>
                    row.CoverageType == "SpecificDepartment"
                    && row.DepartmentId == dept.Id
                    && row.Status == "Active"
                    && row.EffectiveFrom <= today
                    && (row.EffectiveTo == null || row.EffectiveTo >= today));
                if (!specific)
                {
                    issues.Add(new ApproverValidationIssueDto("HR", "Error", "MissingHrApprover",
                        $"No active HR Approver covers department '{dept.Name}'.", dept.Name, dept.PublicId));
                }
            }
        }

        foreach (var map in dhMaps.Where(row => row.Status == "Active" && row.EffectiveTo is not null && row.EffectiveTo < today))
        {
            var deptName = departments.FirstOrDefault(d => d.Id == map.DepartmentId)?.Name ?? "Department";
            issues.Add(new ApproverValidationIssueDto("DepartmentHead", "Warning", "ExpiredDepartmentHeadMapping",
                $"Department Head mapping for '{deptName}' has expired.", deptName));
        }

        foreach (var map in hrMaps.Where(row => row.Status == "Active" && row.EffectiveTo is not null && row.EffectiveTo < today))
        {
            issues.Add(new ApproverValidationIssueDto("HR", "Warning", "ExpiredHrMapping",
                "An HR Approver mapping has expired."));
        }

        var conflicts = issues.Count(item => item.Severity == "Error");
        var eligible = dhMaps.Count(row => row.Status == "Active" && row.EffectiveFrom <= today && (row.EffectiveTo == null || row.EffectiveTo >= today))
            + hrMaps.Count(row => row.Status == "Active" && row.EffectiveFrom <= today && (row.EffectiveTo == null || row.EffectiveTo >= today));

        return new ApproverValidationSummaryDto(
            departments.Count,
            fully,
            Math.Max(0, departments.Count - fully),
            conflicts,
            eligible,
            issues);
    }

    public async Task<long?> ResolveDepartmentHeadEmployeeIdAsync(
        long companyId,
        long employeeId,
        long? departmentId,
        long? reportingManagerId,
        long? secondaryManagerId,
        CancellationToken cancellationToken)
    {
        var settings = await EnsureSettingsAsync(companyId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (settings.DepartmentHeadAssignmentMethod == "ReportingManagersManager" && reportingManagerId is long rmId)
        {
            var rmManager = await db.Employees.AsNoTracking()
                .Where(row => row.Id == rmId)
                .Select(row => row.ReportingManagerId)
                .FirstOrDefaultAsync(cancellationToken);
            if (rmManager is long resolved && resolved != employeeId)
                return resolved;
        }

        if (settings.DepartmentHeadAssignmentMethod == "ManualPerRequest")
            return null;

        if (departmentId is long deptId)
        {
            var mapped = await db.OffboardingDeptHeadMappings.AsNoTracking()
                .Where(row =>
                    row.CompanyId == companyId
                    && row.DepartmentId == deptId
                    && !row.IsDeleted
                    && row.Status == "Active"
                    && row.EffectiveFrom <= today
                    && (row.EffectiveTo == null || row.EffectiveTo >= today))
                .OrderByDescending(row => row.EffectiveFrom)
                .Select(row => new { row.PrimaryApproverEmployeeId, row.BackupApproverEmployeeId })
                .FirstOrDefaultAsync(cancellationToken);
            if (mapped is not null)
            {
                if (mapped.PrimaryApproverEmployeeId != employeeId)
                    return mapped.PrimaryApproverEmployeeId;
                if (mapped.BackupApproverEmployeeId is long backup && backup != employeeId)
                    return backup;
            }

            var head = await db.Departments.AsNoTracking()
                .Where(row => row.Id == deptId)
                .Select(row => row.HeadEmployeeId)
                .FirstOrDefaultAsync(cancellationToken);
            if (head is long headId && headId != employeeId)
                return headId;
        }

        return secondaryManagerId is long secondary && secondary != employeeId ? secondary : null;
    }

    public async Task<long?> ResolveHrApproverEmployeeIdAsync(long companyId, long? departmentId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var maps = await db.OffboardingHrApproverMappings.AsNoTracking()
            .Where(row =>
                row.CompanyId == companyId
                && !row.IsDeleted
                && row.Status == "Active"
                && row.EffectiveFrom <= today
                && (row.EffectiveTo == null || row.EffectiveTo >= today))
            .OrderByDescending(row => row.EffectiveFrom)
            .ToListAsync(cancellationToken);

        OffboardingHrApproverMapping? match = null;
        if (departmentId is long deptId)
            match = maps.FirstOrDefault(row => row.CoverageType == "SpecificDepartment" && row.DepartmentId == deptId);
        match ??= maps.FirstOrDefault(row => row.CoverageType == "EmploymentEntity" && row.EntityCompanyId == companyId);
        match ??= maps.FirstOrDefault(row => row.CoverageType == "AllDepartments");
        if (match is not null)
            return match.PrimaryApproverEmployeeId;

        // Legacy fallback: first HR / Super Admin employee.
        return await (
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join employee in db.Employees.AsNoTracking() on user.EmployeeId equals employee.Id
            where user.EmployeeId != null
                  && employee.CompanyId == companyId
                  && employee.IsActive
                  && !employee.IsDeleted
                  && user.IsActive
                  && (role.Name.Contains("HR") || role.Name.Contains("Super Admin"))
            orderby role.Name.Contains("HR") ? 0 : 1, employee.Id
            select (long?)employee.Id
        ).FirstOrDefaultAsync(cancellationToken);
    }

    async Task<OffboardingApproverSettings> EnsureSettingsAsync(long companyId, CancellationToken cancellationToken)
    {
        var row = await db.OffboardingApproverSettings
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && !item.IsDeleted, cancellationToken);
        if (row is not null) return row;
        row = new OffboardingApproverSettings
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.OffboardingApproverSettings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task<OffboardingApproverSettingsDto> MapSettingsAsync(OffboardingApproverSettings row, CancellationToken cancellationToken)
    {
        string? modifiedBy = null;
        if (row.ModifiedBy is long userId)
        {
            modifiedBy = await db.Users.AsNoTracking()
                .Where(item => item.Id == userId)
                .Select(item => item.Email)
                .FirstOrDefaultAsync(cancellationToken);
        }
        return new OffboardingApproverSettingsDto(
            row.PublicId,
            row.ParallelApprovalEnabled,
            row.ApprovalMode,
            row.DepartmentHeadAssignmentMethod,
            row.ReportingManagerMandatory,
            row.DepartmentHeadMandatory,
            row.HrApprovalMandatory,
            row.OverallApprovalRule,
            row.RejectionRule,
            row.ReturnRule,
            row.DuplicateApproverPolicy,
            row.EnableApprovalReminders,
            row.FirstReminderAfterHours,
            row.RepeatReminderIntervalHours,
            row.MaximumReminderCount,
            row.EscalateToBackup,
            row.EscalateToHrOrSuperAdmin,
            row.NotifyInApp,
            row.NotifyEmail,
            row.ConfigurationVersion,
            row.ModifiedDate,
            modifiedBy);
    }

    async Task EnsureNoOverlappingDeptHeadAsync(long companyId, long departmentId, DateOnly from, DateOnly? to, Guid? excludeId, CancellationToken cancellationToken)
    {
        var rows = await db.OffboardingDeptHeadMappings.AsNoTracking()
            .Where(row =>
                row.CompanyId == companyId
                && row.DepartmentId == departmentId
                && !row.IsDeleted
                && row.Status == "Active"
                && (excludeId == null || row.PublicId != excludeId))
            .ToListAsync(cancellationToken);
        if (rows.Any(row => RangesOverlap(from, to, row.EffectiveFrom, row.EffectiveTo)))
            throw new InvalidOperationException("An active Department Head mapping already overlaps this effective period for the department.");
    }

    async Task EnsureNoOverlappingHrAsync(long companyId, string coverage, long? departmentId, long? entityId, DateOnly from, DateOnly? to, Guid? excludeId, CancellationToken cancellationToken)
    {
        var rows = await db.OffboardingHrApproverMappings.AsNoTracking()
            .Where(row =>
                row.CompanyId == companyId
                && row.CoverageType == coverage
                && !row.IsDeleted
                && row.Status == "Active"
                && (excludeId == null || row.PublicId != excludeId)
                && row.DepartmentId == departmentId
                && row.EntityCompanyId == entityId)
            .ToListAsync(cancellationToken);
        if (rows.Any(row => RangesOverlap(from, to, row.EffectiveFrom, row.EffectiveTo)))
            throw new InvalidOperationException("An active HR Approver mapping already overlaps this coverage and effective period.");
    }

    async Task<Employee> RequireActiveEmployeeAsync(long companyId, Guid publicId, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee not found.");
        if (!employee.IsActive)
            throw new InvalidOperationException("Only active employees can be assigned as approvers.");
        return employee;
    }

    long RequireCompany() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");

    static void ValidateDates(DateOnly from, DateOnly? to)
    {
        if (to is DateOnly end && end < from)
            throw new InvalidOperationException("Effective To cannot be earlier than Effective From.");
    }

    static string NormalizeStatus(string? status) =>
        string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase) ? "Inactive" : "Active";

    static bool IsEffectiveToday(DateOnly from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return from <= today && (to == null || to >= today);
    }

    static string EffectiveStatus(string status, DateOnly from, DateOnly? to, DateOnly today)
    {
        if (status != "Active") return status;
        if (from > today) return "Scheduled";
        if (to is DateOnly end && end < today) return "Expired";
        return "Active";
    }

    static bool RangesOverlap(DateOnly aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var aEnd = aTo ?? DateOnly.MaxValue;
        var bEnd = bTo ?? DateOnly.MaxValue;
        return aFrom <= bEnd && bFrom <= aEnd;
    }

    static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
