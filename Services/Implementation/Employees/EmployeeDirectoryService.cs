using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Common;
using Hrms.Models.Employees;
using Hrms.Services.Implementation.Identity;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed class EmployeeDirectoryService(HrmsDbContext db, ICurrentUserService currentUser) : IEmployeeDirectoryService
{
    static readonly string[] Statuses = ["Active", "Inactive", "Probation", "Confirmed"];
    static readonly string[] EmploymentTypes = ["Full-time", "Part-time", "Intern", "Contract"];
    static readonly string[] PendingOfferStatuses = ["Draft", "Pending", "Sent"];
    static readonly Dictionary<string, (double Lat, double Lng, string Country, bool Remote)> Geo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chennai"] = (13.0827, 80.2707, "India", false),
        ["Mumbai"] = (19.0760, 72.8777, "India", false),
        ["Bengaluru"] = (12.9716, 77.5946, "India", false),
        ["Bangalore"] = (12.9716, 77.5946, "India", false),
        ["Hyderabad"] = (17.3850, 78.4867, "India", false),
        ["Kochi"] = (9.9312, 76.2673, "India", false),
        ["Dubai"] = (25.2048, 55.2708, "UAE", false),
        ["Singapore"] = (1.3521, 103.8198, "Singapore", false),
        ["Remote"] = (20, 0, "Remote", true)
    };

    public async Task<PagedResult<EmployeeListItemDto>> SearchAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken)
    {
        var rows = await FilterAsync(query, cancellationToken);
        var page = Math.Max(1, query.PageNumber);
        var size = Math.Clamp(query.PageSize, 1, 50);
        var slice = rows.Skip((page - 1) * size).Take(size).ToList();
        var mapped = await MapListAsync(slice, cancellationToken);
        return PagedResult<EmployeeListItemDto>.Create(mapped, rows.Count, page, size);
    }

    public async Task<DirectoryInsightsDto> GetInsightsAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken)
    {
        var rows = await FilterAsync(query, cancellationToken);
        return await InsightsAsync(rows, cancellationToken);
    }

    public async Task<DirectoryLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var organizations = await db.Companies.AsNoTracking().Where(row => row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new DirectoryOptionDto(row.PublicId.ToString(), row.Name, null, row.Code))
            .ToListAsync(cancellationToken);
        var departments = await (
            from row in db.Departments.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new DirectoryOptionDto(row.PublicId.ToString(), row.Name, org.PublicId.ToString(), row.Code)
        ).ToListAsync(cancellationToken);
        var designations = await (
            from row in db.Designations.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new DirectoryOptionDto(row.PublicId.ToString(), row.Name, org.PublicId.ToString(), row.Code)
        ).ToListAsync(cancellationToken);
        var locations = await (
            from row in db.Branches.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new DirectoryOptionDto(row.PublicId.ToString(), row.Name, org.PublicId.ToString(), row.Code)
        ).ToListAsync(cancellationToken);
        var shifts = await (
            from row in db.Shifts.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new DirectoryOptionDto(row.PublicId.ToString(), row.Name, org.PublicId.ToString(), row.Code)
        ).ToListAsync(cancellationToken);
        var managerSource = db.Employees.AsNoTracking().Where(row => row.IsActive);
        if (currentUser.CompanyId is long managerCompanyId)
            managerSource = SessionEmployeeQuery.ForSession(managerSource, db, currentUser, managerCompanyId);
        var managers = await (
            from row in managerSource
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            orderby row.FirstName, row.LastName
            select new DirectoryOptionDto(row.PublicId.ToString(), (row.FirstName + " " + row.LastName).Trim(), org.PublicId.ToString(), row.EmployeeCode)
        ).ToListAsync(cancellationToken);
        var roles = await (
            from row in db.Roles.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new DirectoryOptionDto(row.PublicId.ToString(), row.Name, org.PublicId.ToString())
        ).ToListAsync(cancellationToken);

        var (countryRegions, legalEntities) = await LoadHierarchyLookupsAsync(cancellationToken);

        return new DirectoryLookupsDto(
            organizations, departments, designations, locations,
            Statuses.Select(item => new DirectoryOptionDto(item, item)).ToList(),
            shifts,
            EmploymentTypes.Select(item => new DirectoryOptionDto(item, item)).ToList(),
            managers, roles, countryRegions, legalEntities);
    }

    public async Task<EmployeeDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        if (currentUser.CompanyId is long companyId)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        return await ToDetailAsync(employee, cancellationToken);
    }

    public async Task<EmployeeDetailDto> CreateAsync(SaveEmployeeDto dto, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var employee = new Employee { PublicId = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, IsTeamLead = false };
        db.Employees.Add(employee);
        var (legalEntityId, countryRegionId) = await ResolveLegalEntitySelectionAsync(dto, cancellationToken);
        await ApplyAsync(employee, dto, isNew: true, legalEntityId, countryRegionId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await EnsureLegalEntityBindingAsync(employee, legalEntityId, countryRegionId, cancellationToken);
        await EnsureImportedUserAsync(employee, dto, legalEntityId, cancellationToken);
        AddHistory(employee, "Created", null, Snapshot(employee), "Employee record created");
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await ToDetailAsync(employee, cancellationToken);
    }

    public async Task<EmployeeDetailDto> UpdateAsync(Guid id, SaveEmployeeDto dto, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        if (currentUser.CompanyId is long companyId)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        var before = Snapshot(employee);
        var (legalEntityId, countryRegionId) = await ResolveLegalEntitySelectionAsync(dto, cancellationToken);
        await ApplyAsync(employee, dto, isNew: false, legalEntityId, countryRegionId, cancellationToken);
        await EnsureLegalEntityBindingAsync(employee, legalEntityId, countryRegionId, cancellationToken);
        await EnsureImportedUserAsync(employee, dto, legalEntityId, cancellationToken);
        AddHistory(employee, "Updated", before, Snapshot(employee), "Employee record updated by HR");
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await ToDetailAsync(employee, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        if (currentUser.CompanyId is long companyId)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        employee.IsDeleted = true;
        employee.IsActive = false;
        employee.EmploymentStatus = "Inactive";
        employee.ModifiedDate = DateTime.UtcNow;
        var tag = employee.PublicId.ToString("N");
        if (!string.IsNullOrWhiteSpace(employee.WorkEmail) &&
            !employee.WorkEmail.StartsWith("deleted.", StringComparison.OrdinalIgnoreCase))
            employee.WorkEmail = $"deleted.{tag}.{employee.WorkEmail}";
        if (!string.IsNullOrWhiteSpace(employee.PersonalEmail) &&
            !employee.PersonalEmail.StartsWith("deleted.", StringComparison.OrdinalIgnoreCase))
            employee.PersonalEmail = $"deleted.{tag}.{employee.PersonalEmail}";
        var users = await db.Users.Where(row => row.EmployeeId == employee.Id && !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var user in users)
        {
            user.IsActive = false;
            user.IsDeleted = true;
            if (!string.IsNullOrWhiteSpace(user.Email) &&
                !user.Email.StartsWith("deleted.", StringComparison.OrdinalIgnoreCase))
            {
                user.Email = $"deleted.{tag}.{user.Email}";
                user.NormalizedEmail = user.Email.ToUpperInvariant();
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        if (!employee.IsDeleted && employee.IsActive)
            return;

        var tag = employee.PublicId.ToString("N");
        var deletedPrefix = $"deleted.{tag}.";
        if (!string.IsNullOrWhiteSpace(employee.WorkEmail) &&
            employee.WorkEmail.StartsWith(deletedPrefix, StringComparison.OrdinalIgnoreCase))
            employee.WorkEmail = employee.WorkEmail[deletedPrefix.Length..];
        if (!string.IsNullOrWhiteSpace(employee.PersonalEmail) &&
            employee.PersonalEmail.StartsWith(deletedPrefix, StringComparison.OrdinalIgnoreCase))
            employee.PersonalEmail = employee.PersonalEmail[deletedPrefix.Length..];

        employee.IsDeleted = false;
        employee.IsActive = true;
        if (employee.EmploymentStatus.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
            employee.EmploymentStatus = "Active";
        employee.DeletedDate = null;
        employee.DeletedBy = null;
        employee.ModifiedDate = DateTime.UtcNow;

        var users = await db.Users.IgnoreQueryFilters()
            .Where(row => row.EmployeeId == employee.Id)
            .ToListAsync(cancellationToken);
        foreach (var user in users)
        {
            if (!string.IsNullOrWhiteSpace(user.Email) &&
                user.Email.StartsWith(deletedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                user.Email = user.Email[deletedPrefix.Length..];
                user.NormalizedEmail = user.Email.ToUpperInvariant();
            }
            user.IsDeleted = false;
            user.IsActive = true;
            user.DeletedDate = null;
            user.DeletedBy = null;
            user.ModifiedDate = DateTime.UtcNow;
        }

        AddHistory(employee, "Restored", "Deleted/Inactive", Snapshot(employee), "Employee restored by HR");
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<byte[]> ExportXlsxAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken)
    {
        var rows = await FilterAsync(query, cancellationToken);
        var names = await NamesAsync(rows, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var export = rows.Select(row =>
        {
            var org = names.Companies.GetValueOrDefault(row.CompanyId) ?? "";
            var dept = row.DepartmentId is long deptId ? names.Departments.GetValueOrDefault(deptId) ?? "" : "";
            var title = row.DesignationId is long titleId ? names.Designations.GetValueOrDefault(titleId) ?? "" : "";
            var place = row.BranchId is long placeId ? names.Branches.GetValueOrDefault(placeId) ?? row.WorkLocation ?? "" : row.WorkLocation ?? "";
            var shift = row.ShiftId is long shiftId ? names.Shifts.GetValueOrDefault(shiftId) ?? "" : "";
            var manager = row.ReportingManagerId is long managerId ? names.Managers.GetValueOrDefault(managerId) ?? "" : "";
            int? age = row.DateOfBirth is DateOnly dob
                ? today.Year - dob.Year - (today < dob.AddYears(today.Year - dob.Year) ? 1 : 0)
                : null;
            return new EmployeeExportRow(
                row.EmployeeCode, FullName(row), row.WorkEmail ?? "", row.Phone ?? "",
                dept, title, place, org, place, manager, shift,
                row.EmploymentType, row.EmploymentStatus, row.JoinDate, row.DateOfBirth, age, row.IsActive);
        }).ToList();
        return EmployeeWorkbook.BuildExport(export, DateTime.UtcNow);
    }

    public async Task<byte[]> BuildImportTemplateAsync(CancellationToken cancellationToken) =>
        EmployeeWorkbook.BuildTemplate(await GetLookupsAsync(cancellationToken));

    public async Task<ImportResultDto> BulkImportAsync(Stream fileStream, string fileName, CancellationToken cancellationToken)
    {
        IReadOnlyList<ParsedEmployeeImportRow> parsed;
        try
        {
            parsed = EmployeeWorkbook.Parse(fileStream, fileName);
        }
        catch (Exception ex) when (ex is not ProfileRuleException)
        {
            throw new ProfileRuleException(ex.Message);
        }

        if (parsed.Count == 0)
            throw new ProfileRuleException("Import file does not contain any employee rows.");

        var errors = new List<ImportRowErrorDto>();
        var fileCodes = new Dictionary<string, ParsedEmployeeImportRow>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in parsed.Where(item => !string.IsNullOrWhiteSpace(item.EmployeeId)))
        {
            if (!fileCodes.TryAdd(row.EmployeeId.Trim(), row))
                errors.Add(new ImportRowErrorDto(row.RowNumber, $"EmployeeID '{row.EmployeeId.Trim()}' is duplicated in this import file."));
        }

        foreach (var group in parsed.Where(item => !string.IsNullOrWhiteSpace(item.OfficialEmail))
                     .GroupBy(item => item.OfficialEmail.Trim(), StringComparer.OrdinalIgnoreCase)
                     .Where(group => group.Count() > 1))
        {
            foreach (var row in group.Skip(1))
                errors.Add(new ImportRowErrorDto(row.RowNumber, $"OfficialEmail '{group.Key}' is duplicated in this import file."));
        }

        var companies = await db.Companies.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var designations = await db.Designations.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var branches = await db.Branches.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var shifts = await db.Shifts.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var employees = await db.Employees.AsNoTracking().ToListAsync(cancellationToken);
        var roles = await db.Roles.AsNoTracking().Where(row => row.IsActive).ToListAsync(cancellationToken);
        var existingEmails = employees.Where(row => !string.IsNullOrWhiteSpace(row.WorkEmail))
            .Select(row => row.WorkEmail!.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingCodes = employees.Select(row => row.EmployeeCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var employeeByCode = employees.ToDictionary(row => row.EmployeeCode, row => row, StringComparer.OrdinalIgnoreCase);
        var employeeByPublicId = employees.ToDictionary(row => row.PublicId);

        var prepared = new List<PreparedImport>();
        var failed = errors.Select(item => item.RowNumber).ToHashSet();
        foreach (var row in parsed)
        {
            if (failed.Contains(row.RowNumber)) continue;
            try
            {
                prepared.Add(PrepareImport(row, companies, departments, designations, branches, shifts, roles,
                    existingEmails, existingCodes, employeeByCode, employeeByPublicId, fileCodes));
            }
            catch (Exception ex)
            {
                errors.Add(new ImportRowErrorDto(row.RowNumber, ex.Message));
            }
        }

        if (errors.Count > 0)
        {
            return new ImportResultDto(
                fileName,
                $"Import blocked. {errors.Count} row(s) failed validation; no employees were written.",
                parsed.Count, 0, errors.Count, errors);
        }

        var createdByEmail = new Dictionary<string, Employee>(StringComparer.OrdinalIgnoreCase);
        var createdByCode = new Dictionary<string, Employee>(StringComparer.OrdinalIgnoreCase);
        var nextByCompany = new Dictionary<long, int>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var item in prepared)
            {
                var employee = new Employee
                {
                    PublicId = Guid.NewGuid(),
                    CreatedDate = DateTime.UtcNow,
                    IsTeamLead = false,
                    Gender = "Other"
                };
                db.Employees.Add(employee);
                var (importLe, importRegion) = await ResolveLegalEntitySelectionAsync(item.Dto, cancellationToken, requireWhenHierarchyExists: false);
                await ApplyAsync(employee, item.Dto, isNew: true, importLe, importRegion, cancellationToken);
                if (!string.IsNullOrWhiteSpace(item.RequestedCode))
                    employee.EmployeeCode = item.RequestedCode;
                else
                {
                    var dash = employee.EmployeeCode.LastIndexOf('-');
                    var prefix = dash >= 0 ? employee.EmployeeCode[..(dash + 1)] : "";
                    var sequence = dash >= 0 && int.TryParse(employee.EmployeeCode[(dash + 1)..], out var n) ? n : 1;
                    if (nextByCompany.TryGetValue(employee.CompanyId, out var last))
                    {
                        sequence = last + 1;
                        employee.EmployeeCode = prefix + sequence.ToString("000", CultureInfo.InvariantCulture);
                    }
                    nextByCompany[employee.CompanyId] = sequence;
                }
                createdByEmail[item.Dto.OfficialEmail] = employee;
                createdByCode[employee.EmployeeCode] = employee;
            }

            await db.SaveChangesAsync(cancellationToken);

            foreach (var item in prepared)
            {
                var employee = createdByEmail[item.Dto.OfficialEmail];
                var (importLe, importRegion) = await ResolveLegalEntitySelectionAsync(item.Dto, cancellationToken, requireWhenHierarchyExists: false);
                if (importLe is Guid importLegalEntityId)
                    await EnsureLegalEntityBindingAsync(employee, importLegalEntityId, importRegion, cancellationToken);
                AddHistory(
                    employee,
                    "Created",
                    null,
                    Snapshot(employee),
                    "Employee record created by bulk import");
                if (!string.IsNullOrWhiteSpace(item.ManagerKey) && item.Dto.ReportingManagerId is null)
                {
                    var manager = ResolveImportedManager(item.ManagerKey, employeeByCode, employeeByPublicId, createdByCode);
                    employee.ReportingManagerId = manager?.Id
                        ?? throw new ProfileRuleException($"Reporting manager '{item.ManagerKey}' was not found.");
                }

                var (importLeForUser, _) = await ResolveLegalEntitySelectionAsync(item.Dto, cancellationToken, requireWhenHierarchyExists: false);
                await EnsureImportedUserAsync(employee, item.Dto, importLeForUser, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return new ImportResultDto(
            fileName,
            $"{prepared.Count} employee(s) imported.",
            parsed.Count, prepared.Count, 0, []);
    }

    async Task<(Guid? LegalEntityId, Guid? CountryRegionId)> ResolveLegalEntitySelectionAsync(
        SaveEmployeeDto dto,
        CancellationToken cancellationToken,
        bool requireWhenHierarchyExists = true)
    {
        Guid? legalEntityId = dto.LegalEntityId is Guid fromDto && fromDto != Guid.Empty ? fromDto : null;
        Guid? countryRegionId = dto.CountryRegionId is Guid fromRegion && fromRegion != Guid.Empty ? fromRegion : null;

        if (legalEntityId is null && currentUser.LegalEntityPublicId is Guid sessionLe && sessionLe != Guid.Empty)
            legalEntityId = sessionLe;

        if (legalEntityId is Guid lePublicId)
        {
            var le = await db.GpLegalEntities.AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == lePublicId && !row.IsDeleted && row.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("Legal entity was not found.");
            if (countryRegionId is null && le.CountryRegionId is long regionKey)
            {
                countryRegionId = await db.CountryRegions.AsNoTracking()
                    .Where(row => row.Id == regionKey && row.IsActive && !row.IsDeleted)
                    .Select(row => (Guid?)row.PublicId)
                    .FirstOrDefaultAsync(cancellationToken);
            }
            return (legalEntityId, countryRegionId);
        }

        if (!requireWhenHierarchyExists)
            return (null, countryRegionId);

        var companyId = currentUser.CompanyId;
        var hierarchyExists = await db.GpLegalEntities.AsNoTracking()
            .AnyAsync(
                row => row.IsActive && !row.IsDeleted && row.Status == "Active" && row.CountryRegionId != null
                    && (companyId == null || row.CompanyId == companyId),
                cancellationToken);
        if (hierarchyExists)
            throw new ProfileRuleException("Choose a legal entity.");

        return (null, countryRegionId);
    }

    async Task ApplyAsync(
        Employee employee,
        SaveEmployeeDto dto,
        bool isNew,
        Guid? legalEntityPublicId,
        Guid? countryRegionPublicId,
        CancellationToken cancellationToken)
    {
        employee.FirstName = ProfileRules.RequiredName(dto.FirstName, "First name", 100, 2);
        employee.LastName = ProfileRules.RequiredName(dto.LastName, "Last name", 100, 1);
        var email = RequiredEmail(dto.OfficialEmail);
        var duplicate = await db.Employees.AnyAsync(
            row => row.Id != employee.Id && !row.IsDeleted && row.WorkEmail == email, cancellationToken);
        if (duplicate) throw new ProfileRuleException("An employee with this official email already exists.");
        employee.WorkEmail = email;
        employee.PersonalEmail = ProfileRules.OptionalEmail(dto.PersonalEmail, 256, "Personal email");
        employee.Phone = ProfileRules.Optional(dto.Phone, 30, "Phone");
        employee.BloodGroup = ProfileRules.BloodGroup(dto.BloodGroup);

        Company company;
        if (legalEntityPublicId is Guid lePublicId && lePublicId != Guid.Empty)
        {
            var legalEntity = await db.GpLegalEntities.AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == lePublicId && !row.IsDeleted && row.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("Legal entity was not found.");
            if (countryRegionPublicId is Guid regionPublicId && regionPublicId != Guid.Empty)
            {
                var regionId = await db.CountryRegions.AsNoTracking()
                    .Where(row => row.PublicId == regionPublicId && row.IsActive && !row.IsDeleted)
                    .Select(row => (long?)row.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new KeyNotFoundException("Organization region was not found.");
                if (legalEntity.CountryRegionId != regionId)
                    throw new ProfileRuleException("Legal entity does not belong to the selected organization.");
            }
            company = await db.Companies.FirstOrDefaultAsync(row => row.Id == legalEntity.CompanyId, cancellationToken)
                ?? throw new KeyNotFoundException("Organization was not found.");
        }
        else
        {
            company = await db.Companies.FirstOrDefaultAsync(row => row.PublicId == dto.OrganizationId, cancellationToken)
                ?? throw new KeyNotFoundException("Organization was not found.");
        }

        if (currentUser.CompanyId is long sessionCompanyId && !currentUser.IsSystemAdmin && company.Id != sessionCompanyId)
            throw new UnauthorizedAccessException("Organization is outside the active company.");

        employee.CompanyId = company.Id;
        employee.DepartmentId = await ResolveNamedAsync(db.Departments, company.Id, dto.DepartmentId, "Department", cancellationToken);
        employee.DesignationId = await ResolveNamedAsync(db.Designations, company.Id, dto.DesignationId, "Designation", cancellationToken);
        employee.BranchId = dto.LocationId == Guid.Empty ? null : await ResolveNamedAsync(db.Branches, company.Id, dto.LocationId, "Location", cancellationToken);
        employee.ShiftId = await ResolveNamedAsync(db.Shifts, company.Id, dto.ShiftId, "Shift", cancellationToken);
        employee.ReportingManagerId = await ResolveEmployeeAsync(dto.ReportingManagerId, cancellationToken);
        employee.SecondaryManagerId = await ResolveEmployeeAsync(dto.SecondaryManagerId, cancellationToken);
        employee.JoinDate = dto.JoinDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.JoinDate;
        employee.ConfirmationDate = dto.ConfirmationDate;
        employee.ProbationEndDate = dto.ProbationEndDate;
        employee.EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType) ? "Full-time" : dto.EmploymentType.Trim();
        employee.EmploymentStatus = string.IsNullOrWhiteSpace(dto.EmploymentStatus) ? "Active" : dto.EmploymentStatus.Trim();
        employee.IsActive = dto.IsActive && !employee.EmploymentStatus.Equals("Inactive", StringComparison.OrdinalIgnoreCase);
        employee.WorkLocation = await db.Branches.AsNoTracking()
            .Where(row => row.Id == employee.BranchId)
            .Select(row => row.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(employee.Gender)) employee.Gender = "Other";
        if (isNew)
            employee.EmployeeCode = await NextCodeAsync(company.Code, company.Id, cancellationToken);
    }

    async Task<List<Employee>> FilterAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken)
    {
        IQueryable<Employee> source = db.Employees.AsNoTracking()
            .Where(row => !row.IsDeleted);
        if (currentUser.CompanyId is long companyId)
        {
            LegalEntityScope.EnsureSessionBound(currentUser);
            source = SessionEmployeeQuery.ForSession(source, db, currentUser, companyId);
        }
        source = source.OrderBy(row => row.EmployeeCode);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var digits = new string(term.Where(char.IsDigit).ToArray());
            source = source.Where(row =>
                row.FirstName.Contains(term) || row.LastName.Contains(term)
                || (row.FirstName + " " + row.LastName).Contains(term)
                || (row.LastName + " " + row.FirstName).Contains(term)
                || row.EmployeeCode.Contains(term)
                || (digits.Length >= 3 && row.EmployeeCode.Contains(digits))
                || (row.WorkEmail != null && row.WorkEmail.Contains(term))
                || (row.PersonalEmail != null && row.PersonalEmail.Contains(term))
                || (row.Phone != null && row.Phone.Contains(term)));
        }
        var orgIds = await KeysAsync(db.Companies, query.Organizations, cancellationToken);
        if (orgIds is not null) source = source.Where(row => orgIds.Contains(row.CompanyId));
        var deptIds = await KeysAsync(db.Departments, query.Departments, cancellationToken);
        if (deptIds is not null) source = source.Where(row => row.DepartmentId != null && deptIds.Contains(row.DepartmentId.Value));
        var titleIds = await KeysAsync(db.Designations, query.Designations, cancellationToken);
        if (titleIds is not null) source = source.Where(row => row.DesignationId != null && titleIds.Contains(row.DesignationId.Value));
        var placeIds = await KeysAsync(db.Branches, query.Locations, cancellationToken);
        if (placeIds is not null) source = source.Where(row => row.BranchId != null && placeIds.Contains(row.BranchId.Value));
        if (query.Statuses is { Count: > 0 })
        {
            var statuses = query.Statuses.Where(item => !string.IsNullOrWhiteSpace(item)).ToList();
            if (statuses.Count > 0) source = source.Where(row => statuses.Contains(row.EmploymentStatus));
        }
        return await source.ToListAsync(cancellationToken);
    }

    async Task<List<EmployeeListItemDto>> MapListAsync(List<Employee> rows, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(rows, cancellationToken);
        var employeeIds = rows.Select(row => row.Id).ToList();
        var legalEntityNames = new Dictionary<long, string>();
        if (employeeIds.Count > 0)
        {
            var bindings = await (
                from profile in db.GpEmployeePayrollProfiles.IgnoreQueryFilters().AsNoTracking()
                join le in db.GpLegalEntities.AsNoTracking() on profile.LegalEntityId equals le.Id
                where employeeIds.Contains(profile.EmployeeId) && !profile.IsDeleted
                      && profile.Status != "Superseded" && profile.Status != "Inactive"
                orderby profile.Id descending
                select new { profile.EmployeeId, le.Name }
            ).ToListAsync(cancellationToken);
            foreach (var item in bindings)
                legalEntityNames.TryAdd(item.EmployeeId, item.Name);
        }

        return rows.Select(row =>
        {
            var org = legalEntityNames.GetValueOrDefault(row.Id)
                ?? names.Companies.GetValueOrDefault(row.CompanyId);
            var dept = row.DepartmentId is long deptId ? names.Departments.GetValueOrDefault(deptId) : null;
            var title = row.DesignationId is long titleId ? names.Designations.GetValueOrDefault(titleId) : null;
            var place = row.BranchId is long placeId ? names.Branches.GetValueOrDefault(placeId) : null;
            return new EmployeeListItemDto(
                row.PublicId, row.EmployeeCode, FullName(row), Initials(row), row.WorkEmail ?? "",
                org ?? "", dept ?? "", title ?? "", place ?? row.WorkLocation ?? "",
                row.JoinDate, row.EmploymentType, row.EmploymentStatus, row.IsActive);
        }).ToList();
    }

    async Task<EmployeeDetailDto> ToDetailAsync(Employee row, CancellationToken cancellationToken)
    {
        var names = await NamesAsync([row], cancellationToken);
        var org = names.Companies.GetValueOrDefault(row.CompanyId);
        var dept = row.DepartmentId is long deptId ? names.Departments.GetValueOrDefault(deptId) : null;
        var title = row.DesignationId is long titleId ? names.Designations.GetValueOrDefault(titleId) : null;
        var place = row.BranchId is long placeId ? names.Branches.GetValueOrDefault(placeId) : null;
        var shift = row.ShiftId is long shiftId ? names.Shifts.GetValueOrDefault(shiftId) : null;
        string? Manager(long? id) => id is long key ? names.Managers.GetValueOrDefault(key) : null;
        Guid? PublicManager(long? id) => id is long key ? names.ManagerIds.GetValueOrDefault(key) : null;

        var binding = await (
            from profile in db.GpEmployeePayrollProfiles.IgnoreQueryFilters().AsNoTracking()
            join le in db.GpLegalEntities.IgnoreQueryFilters().AsNoTracking() on profile.LegalEntityId equals le.Id
            where profile.EmployeeId == row.Id && !profile.IsDeleted
                  && profile.Status != "Superseded" && profile.Status != "Inactive"
            orderby profile.Id descending
            select new
            {
                LegalEntityId = le.PublicId,
                LegalEntityName = le.Name,
                CountryRegionId = le.CountryRegionId
            }
        ).FirstOrDefaultAsync(cancellationToken);

        Guid? countryRegionPublicId = null;
        string? countryRegionName = null;
        if (binding?.CountryRegionId is long regionId)
        {
            var region = await db.CountryRegions.AsNoTracking()
                .Where(item => item.Id == regionId && !item.IsDeleted)
                .Select(item => new { item.PublicId, item.CountryName })
                .FirstOrDefaultAsync(cancellationToken);
            countryRegionPublicId = region?.PublicId;
            countryRegionName = region?.CountryName;
        }

        return new EmployeeDetailDto(
            row.PublicId, row.EmployeeCode, row.FirstName, row.LastName, FullName(row), Initials(row),
            row.WorkEmail ?? "", row.PersonalEmail, row.Phone,
            names.CompanyIds.GetValueOrDefault(row.CompanyId), org ?? "",
            dept is null ? Guid.Empty : names.DepartmentIds.GetValueOrDefault(row.DepartmentId ?? 0), dept ?? "",
            title is null ? Guid.Empty : names.DesignationIds.GetValueOrDefault(row.DesignationId ?? 0), title ?? "",
            place is null ? Guid.Empty : names.BranchIds.GetValueOrDefault(row.BranchId ?? 0), place ?? row.WorkLocation ?? "",
            PublicManager(row.ReportingManagerId), Manager(row.ReportingManagerId),
            PublicManager(row.SecondaryManagerId), Manager(row.SecondaryManagerId),
            shift is null ? Guid.Empty : names.ShiftIds.GetValueOrDefault(row.ShiftId ?? 0), shift ?? "",
            row.JoinDate, row.EmploymentType, row.EmploymentStatus, row.IsActive, row.Gender ?? "Other",
            row.ConfirmationDate, row.ProbationEndDate,
            binding?.LegalEntityId, binding?.LegalEntityName,
            countryRegionPublicId, countryRegionName,
            row.BloodGroup);
    }

    async Task<(List<DirectoryOptionDto> CountryRegions, List<DirectoryOptionDto> LegalEntities)> LoadHierarchyLookupsAsync(
        CancellationToken cancellationToken)
    {
        var leQuery = db.GpLegalEntities.AsNoTracking()
            .Where(row => row.IsActive && !row.IsDeleted && row.Status == "Active" && row.CountryRegionId != null);
        if (currentUser.CompanyId is long companyId)
            leQuery = leQuery.Where(row => row.CompanyId == companyId);

        if (!currentUser.IsSystemAdmin
            && currentUser.GlobalIdentityId is long globalIdentityId
            && currentUser.UserId is long userId)
        {
            var allowed = await UserEntityMembership.GetAuthorizedLegalEntityIdsAsync(
                db, globalIdentityId, userId, cancellationToken);
            if (allowed.Count > 0)
                leQuery = leQuery.Where(row => allowed.Contains(row.Id));
        }

        var legalEntities = await (
            from le in leQuery
            join company in db.Companies.AsNoTracking() on le.CompanyId equals company.Id
            join region in db.CountryRegions.AsNoTracking() on le.CountryRegionId equals region.Id
            where region.IsActive && !region.IsDeleted
            orderby region.CountryName, le.Name
            select new DirectoryOptionDto(
                le.PublicId.ToString(),
                le.Name,
                region.PublicId.ToString(),
                le.Code,
                company.PublicId.ToString())
        ).ToListAsync(cancellationToken);

        var regionIds = legalEntities
            .Select(item => item.OrganizationId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var countryRegions = await db.CountryRegions.AsNoTracking()
            .Where(row => row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.CountryName)
            .Select(row => new DirectoryOptionDto(row.PublicId.ToString(), row.CountryName, null, row.CountryCode))
            .ToListAsync(cancellationToken);

        if (regionIds.Count > 0)
            countryRegions = countryRegions.Where(row => regionIds.Contains(row.Id)).ToList();
        else if (legalEntities.Count == 0)
            countryRegions = [];

        return (countryRegions, legalEntities);
    }

    async Task EnsureLegalEntityBindingAsync(
        Employee employee,
        Guid? legalEntityPublicId,
        Guid? countryRegionPublicId,
        CancellationToken cancellationToken)
    {
        if (legalEntityPublicId is null || legalEntityPublicId == Guid.Empty)
            return;

        var legalEntity = await db.GpLegalEntities
            .FirstOrDefaultAsync(
                row => row.PublicId == legalEntityPublicId && !row.IsDeleted && row.IsActive,
                cancellationToken)
            ?? throw new KeyNotFoundException("Legal entity was not found.");

        if (legalEntity.CompanyId != employee.CompanyId)
            throw new ProfileRuleException("Legal entity does not belong to the employee organization.");

        if (countryRegionPublicId is Guid regionPublicId && regionPublicId != Guid.Empty)
        {
            var regionId = await db.CountryRegions.AsNoTracking()
                .Where(row => row.PublicId == regionPublicId && row.IsActive && !row.IsDeleted)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Organization region was not found.");
            if (legalEntity.CountryRegionId != regionId)
                throw new ProfileRuleException("Legal entity does not belong to the selected organization.");
        }

        if (!currentUser.IsSystemAdmin
            && currentUser.GlobalIdentityId is long globalIdentityId
            && currentUser.UserId is long userId)
        {
            await UserEntityMembership.EnsureAccessAsync(
                db, globalIdentityId, userId, legalEntity.Id, cancellationToken);
        }

        var profile = await db.GpEmployeePayrollProfiles.IgnoreQueryFilters()
            .Where(row => row.EmployeeId == employee.Id && !row.IsDeleted
                && row.Status != "Superseded" && row.Status != "Inactive")
            .OrderByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            db.GpEmployeePayrollProfiles.Add(new GpEmployeePayrollProfile
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                EmployeePublicId = employee.PublicId,
                EmployeeCode = employee.EmployeeCode,
                OrganizationId = legalEntity.OrganizationId,
                LegalEntityId = legalEntity.Id,
                CountryCode = legalEntity.CountryCode,
                CurrencyCode = string.IsNullOrWhiteSpace(legalEntity.CurrencyCode) ? "INR" : legalEntity.CurrencyCode,
                Status = "Draft",
                ReadinessStatus = "Incomplete",
                EffectiveFrom = employee.JoinDate,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            return;
        }

        profile.IsDeleted = false;
        profile.CompanyId = employee.CompanyId;
        profile.LegalEntityId = legalEntity.Id;
        profile.OrganizationId = legalEntity.OrganizationId;
        profile.CountryCode = legalEntity.CountryCode;
        if (!string.IsNullOrWhiteSpace(legalEntity.CurrencyCode))
            profile.CurrencyCode = legalEntity.CurrencyCode;
        profile.EmployeeCode = employee.EmployeeCode;
        profile.EmployeePublicId = employee.PublicId;
        profile.ModifiedDate = DateTime.UtcNow;
        profile.ModifiedBy = currentUser.UserId;
    }


    async Task<DirectoryInsightsDto> InsightsAsync(List<Employee> list, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var total = list.Count;
        var active = list.Count(row => row.IsActive);
        var inactive = list.Count(row => !row.IsActive);
        var probation = list.Count(row => row.EmploymentStatus.Equals("Probation", StringComparison.OrdinalIgnoreCase));
        var joined = list.Count(row => row.JoinDate.Year == today.Year && row.JoinDate.Month == today.Month);
        var interns = list.Count(row => row.EmploymentType.Equals("Intern", StringComparison.OrdinalIgnoreCase));
        var joinedYear = list.Count(row => row.JoinDate.Year == today.Year);
        var activePct = total == 0 ? 0 : (int)Math.Round(100d * active / total);
        var names = await NamesAsync(list, cancellationToken);
        var ids = list.Select(row => row.Id).ToList();
        var companyIds = list.Select(row => row.CompanyId).Distinct().ToList();
        var offers = companyIds.Count == 0
            ? 0
            : await db.OfferLetters.AsNoTracking()
                .CountAsync(row => companyIds.Contains(row.CompanyId) && PendingOfferStatuses.Contains(row.Status), cancellationToken);
        var verified = ids.Count == 0
            ? 0
            : await db.EmployeeBackgroundVerifications.AsNoTracking()
                .Where(row => ids.Contains(row.EmployeeId) && row.Status == "Completed")
                .Select(row => row.EmployeeId)
                .Distinct()
                .CountAsync(cancellationToken);
        var verificationPercent = total == 0 ? 0 : (int)Math.Round(100d * verified / total);
        var kpis = new EmployeeKpiDto[]
        {
            new("total", "Total Employees", total, $"+{joinedYear} this year", "gold", "ri-team-fill"),
            new("active", "Active Employees", active, $"{activePct}%", "green", "ri-user-follow-fill"),
            new("inactive", "Inactive Employees", inactive, inactive.ToString(CultureInfo.InvariantCulture), "red", "ri-user-unfollow-fill"),
            new("probation", "On Probation", probation, probation.ToString(CultureInfo.InvariantCulture), "amber", "ri-hourglass-fill"),
            new("joined", "Joined This Month", joined, $"+{joined}", "yellow", "ri-calendar-event-fill"),
            new("interns", "Total Interns", interns, interns.ToString(CultureInfo.InvariantCulture), "blue", "ri-graduation-cap-fill"),
            new("offers", "Offer Letter Pending", offers, offers == 0 ? "—" : $"{offers} pending", "violet", "ri-file-paper-2-fill")
        };
        var growth = Enumerable.Range(today.Year - 4, 5)
            .Select(year => new GrowthPointDto(year, list.Count(row => row.JoinDate.Year <= year)))
            .ToList();
        var departments = list
            .GroupBy(row => row.DepartmentId is long id ? names.Departments.GetValueOrDefault(id) ?? "—" : "—")
            .OrderByDescending(group => group.Count())
            .Select(group => new NamedCountDto(group.Key, group.Count()))
            .ToList();
        var placeIds = list.Where(row => row.BranchId.HasValue).Select(row => row.BranchId!.Value).Distinct().ToList();
        var branchRows = placeIds.Count == 0
            ? []
            : await db.Branches.AsNoTracking().Where(row => placeIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var branchById = branchRows.ToDictionary(row => row.Id);
        var pins = list.GroupBy(row =>
            {
                if (row.BranchId is long id && branchById.TryGetValue(id, out var branch)) return branch.Name;
                return string.IsNullOrWhiteSpace(row.WorkLocation) ? "Unassigned" : row.WorkLocation;
            })
            .Select(group =>
            {
                var sample = group.First();
                Branch? branch = sample.BranchId is long id ? branchById.GetValueOrDefault(id) : null;
                var geo = ResolveGeo(group.Key, branch?.Latitude, branch?.Longitude, branch?.Country);
                var (x, y) = Project(geo.Lat, geo.Lng);
                return new LocationPinDto(group.Key, geo.Country, group.Count(), x, y, geo.Lat, geo.Lng, geo.Remote);
            }).ToList();
        var remote = pins.Where(pin => pin.Remote).Sum(pin => pin.Count);
        var hubs = pins.Where(pin => !pin.Remote).OrderByDescending(pin => pin.Count).ToList();
        var countries = pins.Where(pin => !pin.Remote).Select(pin => pin.Country).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var international = total == 0 ? 0 : (int)Math.Round(100d * pins.Where(pin => !pin.Country.Equals("India", StringComparison.OrdinalIgnoreCase) && !pin.Remote).Sum(pin => pin.Count) / total);
        var coverage = new CoverageDto(countries, pins.Count, remote, hubs.FirstOrDefault()?.Name ?? "—", pins, hubs.Select(pin => new NamedCountDto(pin.Name, pin.Count)).ToList());
        var men = list.Count(row => row.IsActive && string.Equals(row.Gender, "Male", StringComparison.OrdinalIgnoreCase));
        var women = list.Count(row => row.IsActive && string.Equals(row.Gender, "Female", StringComparison.OrdinalIgnoreCase));
        var balance = men + women == 0 ? 0 : (int)Math.Round(100d * Math.Min(men, women) / Math.Max(men, women));
        var deptCount = departments.Count;
        var inclusion = (int)Math.Round((balance + Math.Min(100, deptCount * 16)) / 2d);
        var diversity = new DiversityDto(men, women, balance.ToString(CultureInfo.InvariantCulture), deptCount, $"{international}%", inclusion.ToString(CultureInfo.InvariantCulture));
        var leaveRows = ids.Count == 0
            ? []
            : await db.LeaveRequests.AsNoTracking()
                .Where(row => ids.Contains(row.EmployeeId) && row.Status != "Cancelled")
                .Select(row => new { row.Status, row.TotalDays, row.StartDate })
                .ToListAsync(cancellationToken);
        var pending = leaveRows.Count(row => row.Status == "Pending");
        var approved = leaveRows.Count(row => row.Status == "Approved");
        var rejected = leaveRows.Count(row => row.Status == "Rejected");
        var months = Enumerable.Range(0, 6).Select(offset => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(offset - 5))).ToList();
        var leaveMonths = months.Select(month =>
        {
            var inMonth = leaveRows.Where(row => row.StartDate.Year == month.Year && row.StartDate.Month == month.Month).ToList();
            return new LeaveMonthDto(
                month.ToString("MMM", CultureInfo.InvariantCulture),
                inMonth.Count(row => row.Status == "Pending"),
                inMonth.Count(row => row.Status == "Approved"),
                inMonth.Count(row => row.Status == "Rejected"));
        }).ToList();
        var leave = new LeaveSnapshotDto(pending, approved, rejected, (int)leaveRows.Where(row => row.Status == "Pending").Sum(row => row.TotalDays), leaveMonths);
        return new DirectoryInsightsDto(kpis, growth, departments, verificationPercent, coverage, diversity, leave);
    }

    async Task<NameMaps> NamesAsync(List<Employee> rows, CancellationToken cancellationToken)
    {
        var companyIds = rows.Select(row => row.CompanyId).Distinct().ToList();
        var deptIds = rows.Select(row => row.DepartmentId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var titleIds = rows.Select(row => row.DesignationId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var placeIds = rows.Select(row => row.BranchId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var shiftIds = rows.Select(row => row.ShiftId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var managerIds = rows.SelectMany(row => new[] { row.ReportingManagerId, row.SecondaryManagerId }).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var companies = await db.Companies.AsNoTracking().Where(row => companyIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var departments = deptIds.Count == 0 ? [] : await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var designations = titleIds.Count == 0 ? [] : await db.Designations.AsNoTracking().Where(row => titleIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var branches = placeIds.Count == 0 ? [] : await db.Branches.AsNoTracking().Where(row => placeIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var shifts = shiftIds.Count == 0 ? [] : await db.Shifts.AsNoTracking().Where(row => shiftIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var managers = managerIds.Count == 0 ? [] : await db.Employees.AsNoTracking().Where(row => managerIds.Contains(row.Id)).ToListAsync(cancellationToken);
        return new NameMaps(
            companies.ToDictionary(row => row.Id, row => row.Name),
            companies.ToDictionary(row => row.Id, row => row.PublicId),
            departments.ToDictionary(row => row.Id, row => row.Name),
            departments.ToDictionary(row => row.Id, row => row.PublicId),
            designations.ToDictionary(row => row.Id, row => row.Name),
            designations.ToDictionary(row => row.Id, row => row.PublicId),
            branches.ToDictionary(row => row.Id, row => row.Name),
            branches.ToDictionary(row => row.Id, row => row.PublicId),
            shifts.ToDictionary(row => row.Id, row => row.Name),
            shifts.ToDictionary(row => row.Id, row => row.PublicId),
            managers.ToDictionary(row => row.Id, row => FullName(row)),
            managers.ToDictionary(row => row.Id, row => row.PublicId));
    }

    async Task<List<long>?> KeysAsync<T>(DbSet<T> set, List<string>? selected, CancellationToken cancellationToken)
        where T : class
    {
        var ids = Parse(selected);
        if (ids is null) return null;
        return await set.AsNoTracking()
            .Where(row => ids.Contains(EF.Property<Guid>(row, "PublicId")))
            .Select(row => EF.Property<long>(row, "Id"))
            .ToListAsync(cancellationToken);
    }

    async Task<long> ResolveNamedAsync<T>(DbSet<T> set, long companyId, Guid publicId, string label, CancellationToken cancellationToken)
        where T : class
    {
        var match = await set.AsNoTracking()
            .Where(row => EF.Property<Guid>(row, "PublicId") == publicId)
            .Select(row => new { Id = EF.Property<long>(row, "Id"), CompanyId = EF.Property<long>(row, "CompanyId"), Name = EF.Property<string>(row, "Name") })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ProfileRuleException($"{label} is not available.");
        if (match.CompanyId == companyId) return match.Id;
        var same = await set.AsNoTracking()
            .Where(row => EF.Property<long>(row, "CompanyId") == companyId && EF.Property<string>(row, "Name") == match.Name)
            .Select(row => (long?)EF.Property<long>(row, "Id"))
            .FirstOrDefaultAsync(cancellationToken);
        return same ?? throw new ProfileRuleException($"{label} is not available.");
    }

    async Task<long?> ResolveEmployeeAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        if (publicId is null || publicId == Guid.Empty) return null;
        return await db.Employees.AsNoTracking()
            .Where(row => row.PublicId == publicId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ProfileRuleException("Reporting manager is not available.");
    }

    async Task<string> NextCodeAsync(string orgCode, long companyId, CancellationToken cancellationToken)
    {
        var prefix = orgCode + "-";
        var codes = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeCode.StartsWith(prefix))
            .Select(row => row.EmployeeCode)
            .ToListAsync(cancellationToken);
        var max = codes.Select(code => int.TryParse(code[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return prefix + (max + 1).ToString("000", CultureInfo.InvariantCulture);
    }

    static List<Guid>? Parse(List<string>? selected)
    {
        if (selected is null || selected.Count == 0) return null;
        var ids = selected.Select(item => Guid.TryParse(item, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToList();
        return ids.Count == 0 ? null : ids;
    }

    static string RequiredEmail(string? value)
    {
        var text = value?.Trim() ?? "";
        if (text.Length < 3 || text.Contains(' ') || !text.Contains('@'))
            throw new ProfileRuleException("Enter a valid official email.");
        return text;
    }

    static string FullName(Employee row) => string.Join(" ", new[] { row.FirstName, row.MiddleName, row.LastName }.Where(item => !string.IsNullOrWhiteSpace(item)));
    static string Initials(Employee row) => $"{First(row.FirstName)}{First(row.LastName)}".ToUpperInvariant();
    static string First(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[0].ToString();

    static (double Lat, double Lng, string Country, bool Remote) ResolveGeo(string name, decimal? latitude, decimal? longitude, string? country)
    {
        if (latitude is decimal lat && longitude is decimal lng)
            return ((double)lat, (double)lng, string.IsNullOrWhiteSpace(country) ? "India" : country, name.Contains("remote", StringComparison.OrdinalIgnoreCase));
        if (Geo.TryGetValue(name, out var known)) return known;
        var match = Geo.FirstOrDefault(item => name.Contains(item.Key, StringComparison.OrdinalIgnoreCase));
        if (match.Key is not null) return match.Value;
        return (20.5937, 78.9629, string.IsNullOrWhiteSpace(country) ? "India" : country, false);
    }

    static (double X, double Y) Project(double lat, double lng) =>
        ((lng + 180d) / 360d * 100d, (90d - lat) / 180d * 100d);

    static PreparedImport PrepareImport(
        ParsedEmployeeImportRow row,
        List<Company> companies,
        List<Department> departments,
        List<Designation> designations,
        List<Branch> branches,
        List<Shift> shifts,
        List<Role> roles,
        HashSet<string> existingEmails,
        HashSet<string> existingCodes,
        Dictionary<string, Employee> employeeByCode,
        Dictionary<Guid, Employee> employeeByPublicId,
        Dictionary<string, ParsedEmployeeImportRow> fileCodes)
    {
        var first = ProfileRules.RequiredName(row.FirstName, "First name", 100, 2);
        var last = ProfileRules.RequiredName(row.LastName, "Last name", 100, 1);
        if (string.IsNullOrWhiteSpace(row.OfficialEmail))
            throw new ProfileRuleException("Official email is required.");
        var email = RequiredEmail(row.OfficialEmail);
        if (existingEmails.Contains(email))
            throw new ProfileRuleException("An employee with this official email already exists.");
        var company = MatchNamed(companies, row.Organization, item => item.Name, item => item.Code)
            ?? throw new ProfileRuleException($"Organization '{row.Organization}' was not found.");
        var department = MatchInCompany(departments, company.Id, row.Department, item => item.CompanyId, item => item.Name, item => item.Code)
            ?? throw new ProfileRuleException($"Department '{row.Department}' was not found for {company.Name}.");
        var designation = MatchInCompany(designations, company.Id, row.Designation, item => item.CompanyId, item => item.Name, item => item.Code)
            ?? throw new ProfileRuleException($"Designation '{row.Designation}' was not found for {company.Name}.");
        var shift = MatchInCompany(shifts, company.Id, row.Shift, item => item.CompanyId, item => item.Name, item => item.Code)
            ?? throw new ProfileRuleException($"Shift '{row.Shift}' was not found for {company.Name}.");
        Guid locationId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(row.Location))
        {
            var branch = MatchInCompany(branches, company.Id, row.Location, item => item.CompanyId, item => item.Name, item => item.Code)
                ?? throw new ProfileRuleException($"Location '{row.Location}' was not found for {company.Name}.");
            locationId = branch.PublicId;
        }

        var joinDate = ParseJoinDate(row.JoinDate)
            ?? throw new ProfileRuleException("JoinDate must be dd/MM/yyyy.");
        if (joinDate > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ProfileRuleException("Join date cannot be in the future.");

        var requestedCode = string.IsNullOrWhiteSpace(row.EmployeeId) ? null : row.EmployeeId.Trim();
        if (requestedCode is not null && existingCodes.Contains(requestedCode))
            throw new ProfileRuleException($"EmployeeID '{requestedCode}' already exists.");

        Guid? managerId = null;
        var managerKey = row.ReportingManageId.Trim();
        if (managerKey.Length > 0)
        {
            if (string.Equals(managerKey, requestedCode, StringComparison.OrdinalIgnoreCase))
                throw new ProfileRuleException("An employee cannot be their own reporting manager.");
            var existing = ResolveImportedManager(managerKey, employeeByCode, employeeByPublicId, null);
            if (existing is not null)
                managerId = existing.PublicId;
            else if (!fileCodes.ContainsKey(managerKey))
                throw new ProfileRuleException($"Reporting manager '{managerKey}' was not found.");
        }

        var role = string.IsNullOrWhiteSpace(row.Role)
            ? roles.FirstOrDefault(item => item.CompanyId == company.Id && item.Name.Equals("Employee", StringComparison.OrdinalIgnoreCase))
              ?? roles.FirstOrDefault(item => item.Name.Equals("Employee", StringComparison.OrdinalIgnoreCase))
            : roles.FirstOrDefault(item => item.CompanyId == company.Id && item.Name.Equals(row.Role.Trim(), StringComparison.OrdinalIgnoreCase))
              ?? roles.FirstOrDefault(item => item.Name.Equals(row.Role.Trim(), StringComparison.OrdinalIgnoreCase));

        var dto = new SaveEmployeeDto(
            first, last, email, null, string.IsNullOrWhiteSpace(row.Phone) ? null : row.Phone.Trim(),
            company.PublicId, department.PublicId, designation.PublicId, locationId,
            managerId, null, shift.PublicId, joinDate,
            NormalizeType(row.EmploymentType),
            string.IsNullOrWhiteSpace(row.EmploymentStatus) ? "Active" : row.EmploymentStatus.Trim(),
            !string.Equals(row.EmploymentStatus, "Inactive", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(row.EmploymentStatus, "Terminated", StringComparison.OrdinalIgnoreCase),
            "atm@123",
            null, null,
            role?.PublicId.ToString());
        return new PreparedImport(dto, requestedCode, managerId is null ? managerKey : "", role?.Id);
    }

    static T? MatchNamed<T>(IEnumerable<T> source, string value, Func<T, string> name, Func<T, string?> code)
    {
        var text = value.Trim();
        return source.FirstOrDefault(item => name(item).Equals(text, StringComparison.OrdinalIgnoreCase)
            || (code(item) is string itemCode && itemCode.Equals(text, StringComparison.OrdinalIgnoreCase)));
    }

    static T? MatchInCompany<T>(IEnumerable<T> source, long companyId, string value, Func<T, long> company, Func<T, string> name, Func<T, string?> code) =>
        MatchNamed(source.Where(item => company(item) == companyId), value, name, code);

    static Employee? ResolveImportedManager(
        string key,
        Dictionary<string, Employee> employeeByCode,
        Dictionary<Guid, Employee> employeeByPublicId,
        Dictionary<string, Employee>? created)
    {
        if (created is not null && created.TryGetValue(key, out var imported)) return imported;
        if (employeeByCode.TryGetValue(key, out var byCode)) return byCode;
        return Guid.TryParse(key, out var id) && employeeByPublicId.TryGetValue(id, out var byId) ? byId : null;
    }

    async Task EnsureImportedUserAsync(
        Employee employee,
        SaveEmployeeDto dto,
        Guid? legalEntityPublicId,
        CancellationToken cancellationToken)
    {
        var email = employee.WorkEmail;
        if (string.IsNullOrWhiteSpace(email)) return;

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                row => row.NormalizedEmail == email.ToUpperInvariant() && !row.IsDeleted,
                cancellationToken);

        if (user is null)
        {
            user = new User
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                    string.IsNullOrWhiteSpace(dto.Password) ? "atm@123" : dto.Password),
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                Phone = employee.Phone,
                EmployeeId = employee.Id,
                EmailConfirmed = true,
                IsActive = employee.IsActive,
                CreatedDate = DateTime.UtcNow
            };
            db.Users.Add(user);
        }
        else
        {
            user.EmployeeId ??= employee.Id;
            user.CompanyId = employee.CompanyId;
            user.IsActive = employee.IsActive;
            user.FirstName = employee.FirstName;
            user.LastName = employee.LastName;
            if (!string.IsNullOrWhiteSpace(dto.Password))
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);
        }

        long? roleId = null;
        if (Guid.TryParse(dto.RoleId, out var rolePublicId))
        {
            roleId = await db.Roles.AsNoTracking()
                .Where(row => row.PublicId == rolePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (roleId is null)
        {
            var selfService = await db.Roles.AsNoTracking()
                .Where(row => row.IsActive && row.CompanyId == employee.CompanyId
                    && (row.NormalizedName == "MEMBER" || row.NormalizedName == "EMPLOYEE"
                        || row.Name == "Member" || row.Name == "Employee"))
                .Select(row => new { row.Id, row.NormalizedName, row.Name })
                .ToListAsync(cancellationToken);
            roleId = (selfService.FirstOrDefault(row => row.NormalizedName == "MEMBER" || row.Name == "Member")
                ?? selfService.FirstOrDefault())?.Id;
        }
        if (roleId is long id
            && !await db.UserRoles.IgnoreQueryFilters()
                .AnyAsync(row => row.UserId == user.Id && row.RoleId == id && !row.IsDeleted, cancellationToken))
        {
            db.UserRoles.Add(new UserRole
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                User = user,
                RoleId = id,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await EnsureMemberEntityAccessAsync(user, employee, legalEntityPublicId, cancellationToken);
    }

    async Task EnsureMemberEntityAccessAsync(
        User user,
        Employee employee,
        Guid? legalEntityPublicId,
        CancellationToken cancellationToken)
    {
        GpLegalEntity? legalEntity = null;
        if (legalEntityPublicId is Guid lePublicId && lePublicId != Guid.Empty)
        {
            legalEntity = await db.GpLegalEntities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    row => row.PublicId == lePublicId && !row.IsDeleted && row.IsActive,
                    cancellationToken);
        }
        if (legalEntity is null)
        {
            legalEntity = await (
                from profile in db.GpEmployeePayrollProfiles.IgnoreQueryFilters().AsNoTracking()
                join le in db.GpLegalEntities.IgnoreQueryFilters().AsNoTracking()
                    on profile.LegalEntityId equals le.Id
                where profile.EmployeeId == employee.Id && !profile.IsDeleted
                      && profile.Status != "Superseded" && profile.Status != "Inactive"
                      && le.IsActive && !le.IsDeleted
                orderby profile.Id descending
                select le
            ).FirstOrDefaultAsync(cancellationToken);
        }
        if (legalEntity is null && currentUser.LegalEntityId is long sessionLeId)
        {
            legalEntity = await db.GpLegalEntities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.Id == sessionLeId && !row.IsDeleted && row.IsActive, cancellationToken);
        }
        if (legalEntity is null || legalEntity.CompanyId != employee.CompanyId)
            return;

        var identity = await db.GlobalIdentities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.NormalizedEmail == user.NormalizedEmail && !g.IsDeleted, cancellationToken);
        if (identity is null)
        {
            identity = new GlobalIdentity
            {
                PublicId = Guid.NewGuid(),
                Email = user.Email,
                NormalizedEmail = user.NormalizedEmail,
                PasswordHash = user.PasswordHash,
                EmailVerified = true,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id
            };
            db.GlobalIdentities.Add(identity);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (!string.IsNullOrEmpty(user.PasswordHash) && identity.PasswordHash != user.PasswordHash)
        {
            identity.PasswordHash = user.PasswordHash;
            identity.IsActive = true;
            identity.IsDeleted = false;
        }

        var membership = await db.GlobalIdentityUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted, cancellationToken);
        if (membership is null)
        {
            db.GlobalIdentityUsers.Add(new GlobalIdentityUser
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow,
                LinkedBy = currentUser.UserId,
                LinkReason = "Employee directory provision"
            });
        }
        else
        {
            membership.GlobalIdentityId = identity.Id;
            membership.CompanyId = user.CompanyId;
            membership.LinkStatus = "Verified";
            membership.IsDeleted = false;
        }

        var employeeLink = await db.GlobalIdentityEmployees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                e => e.GlobalIdentityId == identity.Id && e.EmployeeId == employee.Id && !e.IsDeleted,
                cancellationToken);
        if (employeeLink is null)
        {
            db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                EmployeeId = employee.Id,
                CompanyId = employee.CompanyId,
                LegalEntityId = legalEntity.Id,
                CountryCode = legalEntity.CountryCode,
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow,
                LinkedBy = currentUser.UserId
            });
        }
        else
        {
            employeeLink.LegalEntityId = legalEntity.Id;
            employeeLink.CountryCode = legalEntity.CountryCode;
            employeeLink.CompanyId = employee.CompanyId;
            employeeLink.LinkStatus = "Verified";
            employeeLink.IsDeleted = false;
        }

        var access = await db.UserEntityAccesses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.UserId == user.Id && a.LegalEntityId == legalEntity.Id,
                cancellationToken);
        if (access is null)
        {
            db.UserEntityAccesses.Add(new UserEntityAccess
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LegalEntityId = legalEntity.Id,
                IsActive = true,
                LinkStatus = "Verified",
                GrantedAt = DateTime.UtcNow,
                GrantedBy = currentUser.UserId,
                GrantReason = "Employee directory provision"
            });
        }
        else
        {
            access.GlobalIdentityId = identity.Id;
            access.CompanyId = user.CompanyId;
            access.IsActive = true;
            access.IsDeleted = false;
            access.LinkStatus = "Verified";
            access.RevokedAt = null;
            access.GrantedAt = DateTime.UtcNow;
            access.GrantReason = "Employee directory provision";
        }
    }

    static DateOnly? ParseJoinDate(string value)
    {
        var text = value.Trim();
        if (text.Length == 0) return null;
        string[] formats = ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy"];
        if (DateOnly.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? DateOnly.FromDateTime(parsed)
            : null;
    }

    static string NormalizeType(string value) => value.Trim() switch
    {
        "FullTime" => "Full-time",
        "PartTime" => "Part-time",
        "" => "Full-time",
        _ => value.Trim()
    };

    static string Snapshot(Employee employee) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            employee.EmployeeCode,
            Name = FullName(employee),
            employee.DepartmentId,
            employee.DesignationId,
            employee.EmploymentStatus,
            employee.EmploymentType,
            employee.IsActive
        });

    void AddHistory(Employee employee, string changeType, string? oldValue, string? newValue, string remarks)
    {
        if (employee.CompanyId <= 0 || employee.Id <= 0)
            return;
        db.EmployeeHistories.Add(new EmployeeHistory
        {
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            ChangeType = changeType,
            EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow),
            OldValue = oldValue,
            NewValue = newValue,
            Remarks = remarks,
            CreatedDate = DateTime.UtcNow
        });
    }

    sealed record PreparedImport(SaveEmployeeDto Dto, string? RequestedCode, string ManagerKey, long? RoleId);

    sealed record NameMaps(
        Dictionary<long, string> Companies,
        Dictionary<long, Guid> CompanyIds,
        Dictionary<long, string> Departments,
        Dictionary<long, Guid> DepartmentIds,
        Dictionary<long, string> Designations,
        Dictionary<long, Guid> DesignationIds,
        Dictionary<long, string> Branches,
        Dictionary<long, Guid> BranchIds,
        Dictionary<long, string> Shifts,
        Dictionary<long, Guid> ShiftIds,
        Dictionary<long, string> Managers,
        Dictionary<long, Guid> ManagerIds);
}
