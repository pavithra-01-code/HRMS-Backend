using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

public sealed class PayrollCompensationService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    PayrollCalculationCoordinator calculator) : IPayrollCompensationService
{
    public async Task<CompensationLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var scope = await CompanyScopeAsync(cancellationToken);
        var primaryCompanyId = RequireCompany();
        foreach (var companyId in scope)
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);

        var employees = await db.Employees.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new PayrollLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && !row.IsDeleted)
            .OrderBy(row => row.Code ?? row.Name).ThenBy(row => row.Name)
            .Select(row => new { row.PublicId, row.Name, row.Code })
            .ToListAsync(cancellationToken);
        var uniqueDepartments = departments
            .GroupBy(row => ((row.Code ?? "") + "|" + row.Name).ToLowerInvariant())
            .Select(group => group.First())
            .Select(row => new PayrollLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToList();
        var structures = await db.SalaryStructures.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.Code)
            .Select(row => new PayrollLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var components = await db.PayrollComponents.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.DisplayOrder).ThenBy(row => row.Code)
            .Select(row => new PayrollLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var employeeCategories = (await EmployeeCategoryCatalog.ListAsync(db, primaryCompanyId, cancellationToken))
            .Select(row => new CompensationCategoryOptionDto(row.Code, row.Name))
            .ToList();
        return new CompensationLookupsDto(
            employees,
            uniqueDepartments,
            structures,
            components,
            ["Draft", "Active", "Superseded"],
            ["Pending", "Approved", "Paid"],
            ["Active", "Closed", "Defaulted"],
            ["Pending", "Approved"],
            ["Adhoc", "Reimbursement", "Arrear", "Recovery"],
            PeoplePayrollRules.Currencies,
            employeeCategories,
            await CompanyCurrencyAsync(primaryCompanyId, cancellationToken));
    }

    public async Task<CompensationCategoryOptionDto> CreateEmployeeCategoryAsync(
        SaveEmployeeCategoryDto dto,
        CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var created = await EmployeeCategoryCatalog.CreateAsync(db, companyId, dto.Code, dto.Name, cancellationToken);
        return new CompensationCategoryOptionDto(created.Code, created.Name);
    }

    public async Task<PagedResult<EmployeeSalaryRowDto>> SearchSalariesAsync(SalaryRegisterFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        long? departmentPk = await DepartmentPkOrNullAsync(request.DepartmentId, cancellationToken);
        var query =
            from salary in db.EmployeeSalaries.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on salary.EmployeeId equals emp.Id
            where salary.CompanyId == companyId && !salary.IsDeleted
            select new { salary, emp };
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(row => row.salary.SalaryStatus == status);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.emp.EmployeeCode.Contains(term) || (row.emp.FirstName + " " + row.emp.LastName).Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.salary.EffectiveFrom).ThenBy(row => row.emp.EmployeeCode)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var basics = await BasicAmountsAsync(page.Select(row => row.salary.Id).ToList(), cancellationToken);
        var items = page.Select(row =>
        {
            var gross = Money(row.salary.EncryptedGrossSalary);
            return new EmployeeSalaryRowDto(
                row.salary.PublicId,
                row.emp.PublicId,
                Name(row.emp.FirstName, row.emp.LastName),
                row.emp.EmployeeCode,
                Dept(departments, row.emp.DepartmentId),
                basics.TryGetValue(row.salary.Id, out var basic) ? basic : gross is decimal value ? Math.Round(value * 0.5m, 2) : null,
                gross,
                Money(row.salary.EncryptedNetSalary),
                row.salary.EffectiveFrom,
                row.salary.SalaryStatus);
        }).ToList();
        return PagedResult<EmployeeSalaryRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<CompensationKpiDto> GetStructureKpisAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var rows = await db.SalaryStructures.AsNoTracking().Where(row => row.CompanyId == companyId).Select(row => row.IsActive).ToListAsync(cancellationToken);
        return new CompensationKpiDto(rows.Count, rows.Count(active => active));
    }

    public async Task<EmployeeSetupDto> GetEmployeeSetupAsync(CancellationToken cancellationToken)
    {
        var scope = await CompanyScopeAsync(cancellationToken);
        foreach (var companyId in scope)
            await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);

        var companies = await db.Companies.AsNoTracking()
            .Where(row => scope.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Name })
            .ToListAsync(cancellationToken);
        var companyById = companies.ToDictionary(row => row.Id);

        var structures = await db.SalaryStructures.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && !row.IsDeleted)
            .OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        var structureIds = structures.Select(row => row.Id).ToList();
        var links = structureIds.Count == 0
            ? []
            : await (
            from link in db.SalaryStructureComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on link.PayrollComponentId equals component.Id
                where structureIds.Contains(link.SalaryStructureId) && link.IsActive && !link.IsDeleted && !component.IsDeleted
            orderby link.DisplayOrder, component.Code
            select new { link.SalaryStructureId, component.PublicId, component.Name }).ToListAsync(cancellationToken);
        var people = await db.Employees.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.EmployeeCode)
            .Select(row => new { row.Id, row.PublicId, row.CompanyId, row.EmployeeCode, row.FirstName, row.LastName, row.DepartmentId })
            .ToListAsync(cancellationToken);
        var salaries = await db.EmployeeSalaries.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && !row.IsDeleted && row.SalaryStatus == "Active")
            .Select(row => new { row.Id, row.PublicId, row.EmployeeId, row.SalaryStructureId, row.EncryptedGrossSalary, row.EffectiveFrom, row.SalaryStatus })
            .ToListAsync(cancellationToken);
        var latest = salaries
            .GroupBy(row => row.EmployeeId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.EffectiveFrom).First());
        var basics = await BasicAmountsAsync(latest.Values.Select(row => row.Id).ToList(), cancellationToken);
        var departmentIds = structures.Select(row => row.DepartmentId)
            .Concat(people.Select(row => row.DepartmentId))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var departmentRows = await db.Departments.AsNoTracking()
            .Where(row => scope.Contains(row.CompanyId) && !row.IsDeleted && departmentIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Name })
            .ToListAsync(cancellationToken);
        var departments = departmentRows.ToDictionary(row => row.Id);
        var structureCards = structures.Select(row =>
        {
            var parts = links.Where(link => link.SalaryStructureId == row.Id).ToList();
            departments.TryGetValue(row.DepartmentId ?? 0, out var department);
            companyById.TryGetValue(row.CompanyId, out var company);
            return new EmployeeSetupStructureDto(
                row.PublicId,
                row.Code,
                row.Name,
                department?.PublicId,
                department?.Name,
                row.IsActive,
                row.GrossSalary,
                row.EffectiveFrom,
                parts.Select(part => part.PublicId).ToList(),
                parts.Select(part => part.Name).ToList(),
                latest.Values.Count(salary => salary.SalaryStructureId == row.Id),
                company?.PublicId,
                company?.Name);
        }).ToList();
        var structureById = structures.ToDictionary(row => row.Id);
        var roster = people.Select(row =>
        {
            latest.TryGetValue(row.Id, out var salary);
            structureById.TryGetValue(salary?.SalaryStructureId ?? 0, out var structure);
            departments.TryGetValue(row.DepartmentId ?? 0, out var department);
            companyById.TryGetValue(row.CompanyId, out var company);
            var gross = salary is null ? null : Money(salary.EncryptedGrossSalary);
            var basic = salary is not null && basics.TryGetValue(salary.Id, out var amount)
                ? amount
                : gross is decimal value ? Math.Round(value * 0.5m, 2) : (decimal?)null;
            return new EmployeeSetupPersonDto(
                row.PublicId,
                row.EmployeeCode,
                Name(row.FirstName, row.LastName),
                department?.PublicId,
                department?.Name,
                salary?.PublicId,
                structure?.PublicId,
                structure?.Code,
                structure?.Name,
                gross,
                basic,
                salary?.SalaryStatus ?? "None",
                structure is not null,
                company?.PublicId,
                company?.Name);
        }).ToList();
        return new EmployeeSetupDto(
            structureCards.Count,
            roster.Count,
            roster.Count(row => row.Mapped),
            roster.Count(row => row.SalaryStatus == "Active"),
            structureCards,
            roster);
    }

    public async Task<PagedResult<SalaryStructureRowDto>> SearchStructuresAsync(StructureFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var query = db.SalaryStructures.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (request.IsActive is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.Code)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = page.Select(row => row.Id).ToList();
        var links = await (
            from link in db.SalaryStructureComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on link.PayrollComponentId equals component.Id
            where ids.Contains(link.SalaryStructureId) && link.IsActive && !link.IsDeleted
            select new { link.SalaryStructureId, component.PublicId }).ToListAsync(cancellationToken);
        var map = links.GroupBy(row => row.SalaryStructureId).ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)group.Select(row => row.PublicId).ToList());
        var deptNames = await DepartmentNamesAsync(page.Select(row => row.DepartmentId).ToList(), cancellationToken);
        var items = page.Select(row => MapStructure(row, map.GetValueOrDefault(row.Id) ?? [], deptNames)).ToList();
        return PagedResult<SalaryStructureRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<SalaryStructureRowDto> GetStructureAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireStructureAsync(id, cancellationToken);
        var components = await (
            from link in db.SalaryStructureComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on link.PayrollComponentId equals component.Id
            where link.SalaryStructureId == row.Id && link.IsActive && !link.IsDeleted
            select component.PublicId).ToListAsync(cancellationToken);
        var deptNames = await DepartmentNamesAsync([row.DepartmentId], cancellationToken);
        return MapStructure(row, components, deptNames);
    }

    public async Task<SalaryStructureRowDto> CreateStructureAsync(SaveSalaryStructureDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var code = NormalizeCode(dto.Code);
        var name = RequireName(dto.Name);
        if (dto.GrossSalary <= 0) throw new InvalidOperationException("Gross salary must be greater than zero.");
        if (dto.EffectiveTo is DateOnly end && end < dto.EffectiveFrom) throw new InvalidOperationException("Effective to cannot be before effective from.");
        if (await db.SalaryStructures.AnyAsync(row => row.CompanyId == companyId && row.Code == code, cancellationToken))
            throw new InvalidOperationException($"Structure code {code} already exists.");
        var row = new SalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = code,
            Name = name,
            CurrencyCode = await ResolveCurrencyAsync(companyId, dto.CurrencyCode, cancellationToken),
            ScopeType = "Company",
            GrossSalary = dto.GrossSalary,
            PayStyle = string.IsNullOrWhiteSpace(dto.PayStyle) ? null : dto.PayStyle.Trim(),
            DepartmentId = dto.SetDepartment ? await DepartmentInCompanyAsync(dto.DepartmentId, companyId, cancellationToken) : null,
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.SalaryStructures.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await SyncComponentsAsync(row, dto.ComponentIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetStructureAsync(row.PublicId, cancellationToken);
    }

    public async Task<SalaryStructureRowDto> UpdateStructureAsync(Guid id, SaveSalaryStructureDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var scope = await CompanyScopeAsync(cancellationToken);
        var row = await db.SalaryStructures.FirstOrDefaultAsync(
                item => item.PublicId == id && scope.Contains(item.CompanyId) && !item.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Salary structure was not found.");
        var code = NormalizeCode(dto.Code);
        if (await db.SalaryStructures.AnyAsync(item => item.CompanyId == row.CompanyId && item.Code == code && item.Id != row.Id && !item.IsDeleted, cancellationToken))
            throw new InvalidOperationException($"Structure code {code} already exists.");
        if (dto.GrossSalary <= 0) throw new InvalidOperationException("Gross salary must be greater than zero.");
        if (dto.EffectiveTo is DateOnly end && end < dto.EffectiveFrom) throw new InvalidOperationException("Effective to cannot be before effective from.");
        row.Code = code;
        row.Name = RequireName(dto.Name);
        row.CurrencyCode = await ResolveCurrencyAsync(row.CompanyId, dto.CurrencyCode, cancellationToken);
        row.GrossSalary = dto.GrossSalary;
        row.PayStyle = string.IsNullOrWhiteSpace(dto.PayStyle) ? null : dto.PayStyle.Trim();
        if (dto.SetDepartment)
            row.DepartmentId = await DepartmentInCompanyAsync(dto.DepartmentId, row.CompanyId, cancellationToken);
        row.EffectiveFrom = dto.EffectiveFrom;
        row.EffectiveTo = dto.EffectiveTo;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await SyncComponentsAsync(row, dto.ComponentIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetStructureAsync(row.PublicId, cancellationToken);
    }

    public async Task<IReadOnlyList<TaxSlabRowDto>> ListTaxSlabsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        return await db.TaxSlabs.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.FinancialYear)
            .ThenBy(row => row.RegimeType)
            .ThenBy(row => row.SlabFrom)
            .Select(row => new TaxSlabRowDto(
                row.PublicId,
                row.FinancialYear,
                row.RegimeType,
                row.SlabFrom,
                row.SlabTo,
                row.TaxRate,
                row.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<SalaryMappingRowDto>> SearchMappingsAsync(SalaryMappingFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        long? departmentPk = await DepartmentPkOrNullAsync(request.DepartmentId, cancellationToken);
        var query =
            from salary in db.EmployeeSalaries.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on salary.EmployeeId equals emp.Id
            where salary.CompanyId == companyId
            select new { salary, emp };
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (request.IsActive is bool active) query = query.Where(row => active ? row.salary.SalaryStatus == "Active" : row.salary.SalaryStatus != "Active");
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.emp.EmployeeCode.Contains(term) || (row.emp.FirstName + " " + row.emp.LastName).Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.salary.EffectiveFrom)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var structureIds = page.Where(row => row.salary.SalaryStructureId.HasValue).Select(row => row.salary.SalaryStructureId!.Value).Distinct().ToList();
        var structures = await db.SalaryStructures.AsNoTracking().Where(row => structureIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Name, row.Code }).ToListAsync(cancellationToken);
        var structureMap = structures.ToDictionary(row => row.Id);
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var basics = await BasicAmountsAsync(page.Select(row => row.salary.Id).ToList(), cancellationToken);
        var items = page.Select(row =>
        {
            structureMap.TryGetValue(row.salary.SalaryStructureId ?? 0, out var structure);
            return new SalaryMappingRowDto(
                row.salary.PublicId,
                row.emp.PublicId,
                Name(row.emp.FirstName, row.emp.LastName),
                row.emp.EmployeeCode,
                Dept(departments, row.emp.DepartmentId),
                structure?.PublicId,
                structure is null ? null : $"{structure.Code} — {structure.Name}",
                basics.TryGetValue(row.salary.Id, out var basic) ? basic : 0,
                row.salary.EffectiveFrom,
                row.salary.SalaryStatus == "Active",
                row.salary.RevisionNotes,
                row.salary.CreatedDate);
        }).ToList();
        return PagedResult<SalaryMappingRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<SalaryMappingRowDto> GetMappingAsync(Guid id, CancellationToken cancellationToken)
    {
        var page = await SearchMappingsAsync(new SalaryMappingFilter { PageNumber = 1, PageSize = 1000 }, cancellationToken);
        return page.Items.FirstOrDefault(row => row.Id == id) ?? throw new KeyNotFoundException("Salary mapping was not found.");
    }

    public async Task<SalaryMappingRowDto> CreateMappingAsync(SaveSalaryMappingDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        if (dto.EmployeeId == Guid.Empty || dto.SalaryStructureId == Guid.Empty)
            throw new InvalidOperationException("Employee and salary structure are required.");
        if (dto.EffectiveDate == default) throw new InvalidOperationException("Effective date is required.");
        var companyId = RequireCompany();
        var employeeId = await EmployeePkAsync(dto.EmployeeId, cancellationToken);
        var structure = await db.SalaryStructures.FirstOrDefaultAsync(
            row => row.PublicId == dto.SalaryStructureId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("Salary structure not found.");
        var gross = structure.GrossSalary ?? 0;
        if (gross <= 0)
            throw new InvalidOperationException("The salary structure has no gross salary.");
        var structureId = structure.Id;
        if (dto.IsActive)
        {
            var current = await db.EmployeeSalaries.Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && row.SalaryStatus == "Active").ToListAsync(cancellationToken);
            foreach (var item in current)
            {
                item.SalaryStatus = "Superseded";
                var end = dto.EffectiveDate.AddDays(-1);
                item.EffectiveTo = end < item.EffectiveFrom ? item.EffectiveFrom : end;
                item.ModifiedDate = DateTime.UtcNow;
                item.ModifiedBy = currentUser.UserId;
            }
        }
        var person = await EmployeeSheetAsync(dto.EmployeeId, cancellationToken);
        var sheet = await BuildSheetAsync(
            person, null, structure.PublicId, structure.Id, gross, dto.EffectiveDate,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase), cancellationToken);
        if (!sheet.EarningsMatchGross)
            throw new InvalidOperationException("Structure earnings do not match the structure gross. Fix the structure components before mapping.");
        var row = new EmployeeSalary
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            SalaryStructureId = structureId,
            CurrencyCode = await ResolveCurrencyAsync(companyId, structure.CurrencyCode, cancellationToken),
            EffectiveFrom = dto.EffectiveDate,
            SalaryStatus = dto.IsActive ? "Active" : "Superseded",
            EncryptedGrossSalary = MoneyText(gross),
            EncryptedTotalDeduction = MoneyText(sheet.TotalDeductions),
            EncryptedNetSalary = MoneyText(sheet.NetPay),
            EncryptedAnnualCtc = MoneyText(RoundMoney(gross * 12m)),
            RevisionNotes = Trim(dto.RevisionNotes, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.EmployeeSalaries.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceSalaryLinesAsync(row, sheet.Lines, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetMappingAsync(row.PublicId, cancellationToken);
    }

    public async Task<SalaryMappingRowDto> UpdateMappingAsync(Guid id, SaveSalaryMappingDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        if (dto.EmployeeId == Guid.Empty || dto.SalaryStructureId == Guid.Empty)
            throw new InvalidOperationException("Employee and salary structure are required.");
        if (dto.EffectiveDate == default) throw new InvalidOperationException("Effective date is required.");
        var companyId = RequireCompany();
        var row = await db.EmployeeSalaries.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Salary mapping was not found.");
        var structure = await db.SalaryStructures.FirstOrDefaultAsync(
            item => item.PublicId == dto.SalaryStructureId && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("Salary structure not found.");
        var gross = structure.GrossSalary ?? 0;
        if (gross <= 0)
            throw new InvalidOperationException("The salary structure has no gross salary.");
        var person = await EmployeeSheetAsync(dto.EmployeeId, cancellationToken);
        var sheet = await BuildSheetAsync(
            person, row.PublicId, structure.PublicId, structure.Id, gross, dto.EffectiveDate,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase), cancellationToken);
        if (!sheet.EarningsMatchGross)
            throw new InvalidOperationException("Structure earnings do not match the structure gross. Fix the structure components before mapping.");
        row.EmployeeId = person.Id;
        row.SalaryStructureId = structure.Id;
        row.CurrencyCode = await ResolveCurrencyAsync(companyId, structure.CurrencyCode, cancellationToken);
        row.EffectiveFrom = dto.EffectiveDate;
        row.SalaryStatus = dto.IsActive ? "Active" : "Superseded";
        row.EncryptedGrossSalary = MoneyText(gross);
        row.EncryptedTotalDeduction = MoneyText(sheet.TotalDeductions);
        row.EncryptedNetSalary = MoneyText(sheet.NetPay);
        row.EncryptedAnnualCtc = MoneyText(RoundMoney(gross * 12m));
        row.RevisionNotes = Trim(dto.RevisionNotes, 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await ReplaceSalaryLinesAsync(row, sheet.Lines, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetMappingAsync(row.PublicId, cancellationToken);
    }

    public async Task<EmployeeSalarySheetDto> GetEmployeeSalarySheetAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var person = await EmployeeSheetAsync(employeeId, cancellationToken);
        var companyId = person.CompanyId;
        var salary = await ActiveSalaryAsync(companyId, person.Id, cancellationToken);
        if (salary?.SalaryStructureId is not long structurePk)
            return BlankSheet(person, salary?.PublicId, null, Money(salary?.EncryptedGrossSalary), salary?.EffectiveFrom);

        var structure = await db.SalaryStructures.AsNoTracking()
            .Where(row => row.Id == structurePk && row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => new { row.Id, row.PublicId })
            .FirstOrDefaultAsync(cancellationToken);
        var gross = Money(salary.EncryptedGrossSalary);
        if (structure is null || gross is not decimal amount || amount <= 0)
            return BlankSheet(person, salary.PublicId, structure?.PublicId, gross, salary.EffectiveFrom);

        var stored = await ReadStoredLinesAsync(companyId, salary.Id, cancellationToken);
        if (stored.Any(row => row.IsManualOverride == false))
            return await SheetFromStoredAsync(person, salary.PublicId, structure.PublicId, structure.Id, amount, salary.EffectiveFrom, stored, cancellationToken);

        var overrides = stored
            .Where(row => row.Amount >= 0)
            .GroupBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Amount, StringComparer.OrdinalIgnoreCase);
        return await BuildSheetAsync(person, salary.PublicId, structure.PublicId, structure.Id, amount, salary.EffectiveFrom, overrides, cancellationToken);
    }

    public async Task<EmployeeSalarySheetDto> PreviewEmployeeSalaryAsync(PreviewEmployeeSalaryDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        if (dto.EmployeeId == Guid.Empty || dto.SalaryStructureId == Guid.Empty)
            throw new InvalidOperationException("Employee and salary structure are required.");
        var person = await EmployeeSheetAsync(dto.EmployeeId, cancellationToken);
        var structureId = await StructurePkAsync(dto.SalaryStructureId, person.CompanyId, cancellationToken);
        var effective = dto.EffectiveDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.EffectiveDate;
        var overrides = await ResolveOverridesAsync(dto.Overrides, cancellationToken);
        return await BuildSheetAsync(person, null, dto.SalaryStructureId, structureId, dto.GrossSalary, effective, overrides, cancellationToken);
    }

    public async Task<EmployeeSalarySheetDto> SaveEmployeeSalaryAsync(SaveEmployeeSalaryDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        if (dto.EmployeeId == Guid.Empty || dto.SalaryStructureId == Guid.Empty)
            throw new InvalidOperationException("Employee and salary structure are required.");
        if (dto.GrossSalary <= 0) throw new InvalidOperationException("Enter the employee's gross salary.");
        if (dto.EffectiveDate == default) throw new InvalidOperationException("Effective date is required.");
        var person = await EmployeeSheetAsync(dto.EmployeeId, cancellationToken);
        if (!person.IsActive) throw new InvalidOperationException("Employee not found.");
        var companyId = person.CompanyId;
        var structure = await db.SalaryStructures.FirstOrDefaultAsync(row => row.PublicId == dto.SalaryStructureId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("Salary structure not found for this employee's company.");
        var current = await ActiveSalaryAsync(companyId, person.Id, cancellationToken);
        if (!structure.IsActive && current?.SalaryStructureId != structure.Id)
            throw new InvalidOperationException("Choose an active salary structure.");

        var overrides = await ResolveOverridesAsync(dto.Overrides, cancellationToken);
        var sheet = await BuildSheetAsync(person, current?.PublicId, structure.PublicId, structure.Id, dto.GrossSalary, dto.EffectiveDate, overrides, cancellationToken);
        if (!sheet.EarningsMatchGross)
            throw new InvalidOperationException("Total earnings must equal the employee's gross salary. Clear the manual overrides or choose Reset.");

        var row = current;
        if (row is null)
        {
            row = new EmployeeSalary
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = person.Id,
                CurrencyCode = await ResolveCurrencyAsync(companyId, structure.CurrencyCode, cancellationToken),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.EmployeeSalaries.Add(row);
        }
        row.SalaryStructureId = structure.Id;
        row.CurrencyCode = await ResolveCurrencyAsync(companyId, structure.CurrencyCode, cancellationToken);
        row.EffectiveFrom = dto.EffectiveDate;
        row.EffectiveTo = null;
        row.SalaryStatus = "Active";
        row.EncryptedGrossSalary = MoneyText(dto.GrossSalary);
        row.EncryptedTotalDeduction = MoneyText(sheet.TotalDeductions);
        row.EncryptedNetSalary = MoneyText(sheet.NetPay);
        row.EncryptedAnnualCtc = MoneyText(RoundMoney(dto.GrossSalary * 12m));
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceSalaryLinesAsync(row, sheet.Lines, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return sheet with { SalaryId = row.PublicId, EffectiveFrom = row.EffectiveFrom };
    }

    public async Task<PagedResult<BonusRowDto>> SearchBonusesAsync(BonusLoanFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        long? departmentPk = await DepartmentPkOrNullAsync(request.DepartmentId, cancellationToken);
        var query =
            from bonus in db.Bonus.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on bonus.EmployeeId equals emp.Id
            where bonus.CompanyId == companyId
            select new { bonus, emp };
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(row => row.bonus.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.emp.EmployeeCode.Contains(term) || row.bonus.BonusType.Contains(term) || (row.emp.FirstName + " " + row.emp.LastName).Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.bonus.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var items = page.Select(row => new BonusRowDto(
            row.bonus.PublicId, Name(row.emp.FirstName, row.emp.LastName), row.emp.EmployeeCode, Dept(departments, row.emp.DepartmentId),
            row.bonus.BonusType, row.bonus.Amount, row.bonus.Status, row.bonus.BonusDate, row.bonus.CreatedDate)).ToList();
        return PagedResult<BonusRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<PagedResult<LoanRowDto>> SearchLoansAsync(BonusLoanFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        long? departmentPk = await DepartmentPkOrNullAsync(request.DepartmentId, cancellationToken);
        var query =
            from loan in db.Loans.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on loan.EmployeeId equals emp.Id
            where loan.CompanyId == companyId
            select new { loan, emp };
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(row => row.loan.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.emp.EmployeeCode.Contains(term) || row.loan.LoanType.Contains(term) || (row.emp.FirstName + " " + row.emp.LastName).Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.loan.StartDate)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var items = page.Select(row => new LoanRowDto(
            row.loan.PublicId, Name(row.emp.FirstName, row.emp.LastName), row.emp.EmployeeCode, Dept(departments, row.emp.DepartmentId),
            row.loan.LoanType, row.loan.PrincipalAmount, row.loan.MonthlyInstallment, row.loan.OutstandingBalance, row.loan.Status, row.loan.StartDate)).ToList();
        return PagedResult<LoanRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<PagedResult<AdjustmentRowDto>> SearchAdjustmentsAsync(AdjustmentFilter request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        long? departmentPk = await DepartmentPkOrNullAsync(request.DepartmentId, cancellationToken);
        var query =
            from adjustment in db.PayrollAdjustments.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on adjustment.EmployeeId equals emp.Id
            where adjustment.CompanyId == companyId
            select new { adjustment, emp };
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(row => row.adjustment.Status == status);
        }
        if (request.TargetYear is int year && request.TargetMonth is int month)
            query = query.Where(row => row.adjustment.Reason.StartsWith($"{year:0000}-{month:00}|"));
        else if (request.TargetYear is int onlyYear)
            query = query.Where(row => row.adjustment.Reason.StartsWith($"{onlyYear:0000}-"));
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.emp.EmployeeCode.Contains(term) || row.adjustment.Reason.Contains(term) || (row.emp.FirstName + " " + row.emp.LastName).Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.adjustment.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        if (request.TargetMonth is int monthOnly && request.TargetYear is null)
            page = page.Where(row => Unpack(row.adjustment.Reason).Month == monthOnly).ToList();
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var components = await db.PayrollComponents.AsNoTracking().Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Code, row.Name }).ToListAsync(cancellationToken);
        var componentNames = components.GroupBy(row => row.Code).ToDictionary(group => group.Key, group => group.First().Name, StringComparer.OrdinalIgnoreCase);
        var items = page.Select(row =>
        {
            var packed = Unpack(row.adjustment.Reason);
            componentNames.TryGetValue(packed.Code, out var componentName);
            return new AdjustmentRowDto(
                row.adjustment.PublicId, row.emp.PublicId, Name(row.emp.FirstName, row.emp.LastName), row.emp.EmployeeCode,
                Dept(departments, row.emp.DepartmentId), string.IsNullOrWhiteSpace(packed.Code) ? null : componentName ?? packed.Code,
                row.adjustment.AdjustmentType, packed.Description, row.adjustment.Amount, packed.Month, packed.Year, row.adjustment.Status);
        }).ToList();
        return PagedResult<AdjustmentRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<AdjustmentRowDto> CreateAdjustmentAsync(SaveAdjustmentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        if (dto.Amount == 0) throw new InvalidOperationException("Amount is required.");
        if (string.IsNullOrWhiteSpace(dto.Description)) throw new InvalidOperationException("Description is required.");
        if (dto.TargetMonth is < 1 or > 12) throw new InvalidOperationException("Target month is invalid.");
        var companyId = RequireCompany();
        var component = dto.PayrollComponentId is Guid componentId
            ? await db.PayrollComponents.AsNoTracking().Where(row => row.PublicId == componentId && row.CompanyId == companyId).Select(row => row.Code).FirstOrDefaultAsync(cancellationToken)
            : null;
        var type = (dto.AdjustmentType ?? "Adhoc").Trim();
        if (type.Length is 0 or > 30) throw new InvalidOperationException("Adjustment type is invalid.");
        var row = new PayrollAdjustment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = await EmployeePkAsync(dto.EmployeeId, cancellationToken),
            AdjustmentType = type,
            Amount = dto.Amount,
            CurrencyCode = await CompanyCurrencyAsync(companyId, cancellationToken),
            Reason = Pack(dto.TargetYear, dto.TargetMonth, component, dto.Description, dto.Remarks),
            Status = "Pending",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.PayrollAdjustments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        var page = await SearchAdjustmentsAsync(new AdjustmentFilter { PageNumber = 1, PageSize = 1000 }, cancellationToken);
        return page.Items.First(item => item.Id == row.PublicId);
    }

    public async Task<AdjustmentRowDto> ApproveAdjustmentAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireApprove();
        var row = await db.PayrollAdjustments.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == RequireCompany(), cancellationToken)
            ?? throw new KeyNotFoundException("Adjustment was not found.");
        if (!row.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only pending adjustments can be approved.");
        row.Status = "Approved";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        var page = await SearchAdjustmentsAsync(new AdjustmentFilter { PageNumber = 1, PageSize = 1000 }, cancellationToken);
        return page.Items.First(item => item.Id == row.PublicId);
    }

    public async Task<IReadOnlyList<PayrollComponentRowDto>> ListComponentsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var rows = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderBy(row => row.DisplayOrder).ThenBy(row => row.Code)
            .ToListAsync(cancellationToken);
        return await MapComponentsAsync(companyId, rows, cancellationToken);
    }

    public async Task<PayrollComponentRowDto> CreateComponentAsync(SavePayrollComponentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var code = NormalizeCode(dto.Code);
        if (await db.PayrollComponents.AnyAsync(row => row.CompanyId == companyId && row.Code == code && !row.IsDeleted, cancellationToken))
            throw new InvalidOperationException("A component with this code already exists.");
        var row = new PayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        ApplyComponent(row, dto, code);
        var catalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var categoryKeys = EmployeeCategoryCatalog.NormalizeSelection(dto.CategoryKeys, catalog);
        var targets = await ResolveTargetsAsync(companyId, row.Applicability, dto.TargetIds, cancellationToken);
        db.PayrollComponents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceTargetsAsync(companyId, row.Id, row.Applicability, targets, categoryKeys, cancellationToken);
        return (await MapComponentsAsync(companyId, [row], cancellationToken))[0];
    }

    public async Task<PayrollComponentRowDto> UpdateComponentAsync(Guid id, SavePayrollComponentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var row = await db.PayrollComponents.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Component was not found.");
        var code = NormalizeCode(dto.Code);
        if (await db.PayrollComponents.AnyAsync(item => item.CompanyId == companyId && item.Code == code && item.Id != row.Id && !item.IsDeleted, cancellationToken))
            throw new InvalidOperationException("A component with this code already exists.");
        ApplyComponent(row, dto, code);
        var catalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var categoryKeys = EmployeeCategoryCatalog.NormalizeSelection(dto.CategoryKeys, catalog);
        var targets = await ResolveTargetsAsync(companyId, row.Applicability, dto.TargetIds, cancellationToken);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceTargetsAsync(companyId, row.Id, row.Applicability, targets, categoryKeys, cancellationToken);
        return (await MapComponentsAsync(companyId, [row], cancellationToken))[0];
    }

    public async Task<IReadOnlyList<EmployeeGroupRowDto>> ListEmployeeGroupsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var groups = await db.EmployeeGroups.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .ToListAsync(cancellationToken);
        return await MapGroupsAsync(companyId, groups, cancellationToken);
    }

    public async Task<EmployeeGroupRowDto> CreateEmployeeGroupAsync(SaveEmployeeGroupDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var name = RequireName(dto.Name);
        if (await db.EmployeeGroups.AnyAsync(row => row.CompanyId == companyId && row.Name == name && !row.IsDeleted, cancellationToken))
            throw new InvalidOperationException("An employee group with this name already exists.");
        var employeeIds = await ResolveEmployeesAsync(companyId, dto.EmployeeIds, cancellationToken);
        if (employeeIds.Count == 0)
            throw new InvalidOperationException("Select at least one employee for the group.");
        var row = new EmployeeGroup
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Name = name,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.EmployeeGroups.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var employeeId in employeeIds)
        {
            db.EmployeeGroupMembers.Add(new EmployeeGroupMember
            {
                CompanyId = companyId,
                EmployeeGroupId = row.Id,
                EmployeeId = employeeId,
                CreatedDate = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        return (await MapGroupsAsync(companyId, [row], cancellationToken))[0];
    }

    public async Task<IReadOnlyList<StatutorySetupRowDto>> ListStatutorySetupAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var rows = await db.PayrollStatutoryRules.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderBy(row => row.RuleCode)
            .ToListAsync(cancellationToken);
        return await MapStatutesAsync(companyId, rows, cancellationToken);
    }

    public async Task<StatutorySetupRowDto> CreateStatutorySetupAsync(SaveStatutorySetupDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var code = NormalizeRuleCode(dto.RuleCode);
        var type = NormalizeRuleType(dto.RuleType);
        ValidateStatutory(dto, type);
        if (await db.PayrollStatutoryRules.AnyAsync(row => row.CompanyId == companyId && row.RuleCode == code && !row.IsDeleted, cancellationToken))
            throw new InvalidOperationException($"Rule code {code} already exists.");
        await EnsureNoOverlappingActiveAsync(companyId, type, dto, null, cancellationToken);
        var row = new PayrollStatutoryRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EffectiveFrom = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        ApplyStatutory(row, dto, code, type);
        var catalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var categoryKeys = EmployeeCategoryCatalog.NormalizeSelection(dto.CategoryKeys, catalog);
        var targets = await ResolveTargetsAsync(companyId, row.Applicability, dto.TargetIds, cancellationToken);
        var structureFilter = await ResolveOptionalStructureFilterAsync(companyId, dto.StructureIds, cancellationToken);
        db.PayrollStatutoryRules.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceStatutoryTargetsAsync(companyId, row.Id, row.Applicability, targets, categoryKeys, structureFilter, cancellationToken);
        return (await MapStatutesAsync(companyId, [row], cancellationToken))[0];
    }

    public async Task<StatutorySetupRowDto> UpdateStatutorySetupAsync(Guid id, SaveStatutorySetupDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var row = await db.PayrollStatutoryRules.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Statutory rule was not found.");
        var code = NormalizeRuleCode(dto.RuleCode);
        var type = NormalizeRuleType(dto.RuleType);
        ValidateStatutory(dto, type);
        if (await db.PayrollStatutoryRules.AnyAsync(item => item.CompanyId == companyId && item.RuleCode == code && item.Id != row.Id && !item.IsDeleted, cancellationToken))
            throw new InvalidOperationException($"Rule code {code} already exists.");
        await EnsureNoOverlappingActiveAsync(companyId, type, dto, row.Id, cancellationToken);
        ApplyStatutory(row, dto, code, type);
        var catalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var categoryKeys = EmployeeCategoryCatalog.NormalizeSelection(dto.CategoryKeys, catalog);
        var targets = await ResolveTargetsAsync(companyId, row.Applicability, dto.TargetIds, cancellationToken);
        var structureFilter = await ResolveOptionalStructureFilterAsync(companyId, dto.StructureIds, cancellationToken);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceStatutoryTargetsAsync(companyId, row.Id, row.Applicability, targets, categoryKeys, structureFilter, cancellationToken);
        return (await MapStatutesAsync(companyId, [row], cancellationToken))[0];
    }

    async Task<List<long>> ResolveOptionalStructureFilterAsync(long companyId, IReadOnlyList<Guid>? publicIds, CancellationToken cancellationToken)
    {
        var requested = (publicIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (requested.Count == 0) return [];
        return await ResolveTargetsAsync(companyId, ComponentApplicability.Structures, requested, cancellationToken);
    }

    public async Task<EmployeeTdsSummaryDto?> GetEmployeeTdsSummaryAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var fy = string.IsNullOrWhiteSpace(financialYear) ? CurrentFinancialYearLabel() : financialYear.Trim();
        var account = await db.EmployeeTdsAnnualAccounts.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employee.Id
                && row.FinancialYear == fy && !row.IsDeleted, cancellationToken);
        if (account is null) return null;
        return MapTdsSummary(account, employee.PublicId, warning: null);
    }

    public async Task<IReadOnlyList<EmployeeTdsHistoryRowDto>> ListEmployeeTdsHistoryAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var fy = string.IsNullOrWhiteSpace(financialYear) ? null : financialYear.Trim();
        var query = db.EmployeeTdsCalculationHistories.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employee.Id && !row.IsDeleted);
        if (fy is not null) query = query.Where(row => row.FinancialYear == fy);
        var rows = await query.OrderByDescending(row => row.CreatedDate).Take(100).ToListAsync(cancellationToken);
        var runIds = rows.Where(row => row.PayrollRunId.HasValue).Select(row => row.PayrollRunId!.Value).Distinct().ToList();
        var runs = runIds.Count == 0
            ? new Dictionary<long, Guid>()
            : await db.PayrollRuns.AsNoTracking()
                .Where(row => row.CompanyId == companyId && runIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        return rows.Select(row => new EmployeeTdsHistoryRowDto(
            row.PublicId,
            row.PayrollRunId is long runId && runs.TryGetValue(runId, out var runPublic) ? runPublic : null,
            row.FinancialYear,
            row.CalculationMode,
            row.MonthlyTaxableIncome,
            row.EstimatedAnnualTaxableIncome,
            row.AnnualTaxLiability,
            row.PreviousTdsDeducted,
            row.CurrentTds,
            row.RemainingTax,
            row.RemainingSalaryPayments,
            row.CalculationVersion,
            row.CreatedDate)).ToList();
    }

    public async Task<EmployeeTdsSummaryDto> HoldEmployeeTdsAsync(Guid employeeId, EmployeeTdsHoldDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var fy = CurrentFinancialYearLabel();
        var account = await EnsureTdsAccountAsync(companyId, employee.Id, fy, cancellationToken);
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new InvalidOperationException("Hold reason is required.");
        account.TdsStatus = "OnHold";
        account.HoldReason = dto.Reason.Trim();
        account.HoldEffectiveFrom = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
        account.HoldBy = currentUser.UserId;
        account.ExpectedRejoinDate = dto.ExpectedRejoinDate;
        account.ModifiedDate = DateTime.UtcNow;
        account.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapTdsSummary(account, employee.PublicId, "TDS deduction is on hold. Previously deducted TDS is preserved.");
    }

    public async Task<EmployeeTdsSummaryDto> ResumeEmployeeTdsAsync(Guid employeeId, EmployeeTdsResumeDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var fy = CurrentFinancialYearLabel();
        var account = await EnsureTdsAccountAsync(companyId, employee.Id, fy, cancellationToken);
        account.TdsStatus = "RecalculationRequired";
        account.ActualRejoinDate = dto.ActualRejoinDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        account.HoldReason = string.IsNullOrWhiteSpace(dto.Remarks) ? account.HoldReason : dto.Remarks.Trim();
        account.ModifiedDate = DateTime.UtcNow;
        account.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapTdsSummary(account, employee.PublicId, "TDS resumed. Next payroll will recalculate remaining liability for this financial year.");
    }

    public async Task<EmployeeTdsSummaryDto> RecalculateEmployeeTdsAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var fy = string.IsNullOrWhiteSpace(financialYear) ? CurrentFinancialYearLabel() : financialYear.Trim();
        if (fy.StartsWith("FY", StringComparison.OrdinalIgnoreCase))
            fy = fy[2..].Trim();
        var existing = await db.EmployeeTdsAnnualAccounts.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employee.Id
                && row.FinancialYear == fy && !row.IsDeleted, cancellationToken);
        if (existing is not null && existing.TdsStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resume TDS hold before recalculating.");
        var snapshot = await calculator.RefreshEmployeeTdsAsync(companyId, employee.Id, fy, cancellationToken)
            ?? throw new InvalidOperationException("TDS could not be calculated. Check the statutory rule, tax slabs, and employee salary.");
        var account = await db.EmployeeTdsAnnualAccounts.AsNoTracking()
            .FirstAsync(row => row.CompanyId == companyId && row.EmployeeId == employee.Id
                && row.FinancialYear == fy && !row.IsDeleted, cancellationToken);
        return MapTdsSummary(account, employee.PublicId, snapshot.UnsupportedFlags);
    }

    async Task<EmployeeTdsAnnualAccount> EnsureTdsAccountAsync(long companyId, long employeeId, string financialYear, CancellationToken cancellationToken)
    {
        var account = await db.EmployeeTdsAnnualAccounts
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId
                && row.FinancialYear == financialYear && !row.IsDeleted, cancellationToken);
        if (account is not null) return account;
        account = new EmployeeTdsAnnualAccount
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            FinancialYear = financialYear,
            CalculationMode = "Yearly",
            TdsStatus = "Active",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.EmployeeTdsAnnualAccounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);
        return account;
    }

    static EmployeeTdsSummaryDto MapTdsSummary(EmployeeTdsAnnualAccount account, Guid employeePublicId, string? warning) =>
        new(
            account.PublicId,
            employeePublicId,
            account.FinancialYear,
            account.TaxRegime,
            account.CalculationMode,
            account.EstimatedAnnualTaxableIncome,
            account.YtdTaxableIncome,
            account.AnnualTaxLiability,
            account.YtdTdsDeducted,
            account.RemainingTax,
            account.RemainingSalaryPayments,
            account.TdsStatus,
            account.HoldReason,
            account.HoldEffectiveFrom,
            account.ApplicableRulePublicId,
            account.ApplicableRuleCode,
            account.LastCalculatedAt,
            warning);

    static string CurrentFinancialYearLabel()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fyStartYear = today.Month >= 4 ? today.Year : today.Year - 1;
        // Match pay.TaxSlab / TaxDeclaration / statutory TDS: YYYY-YY (no "FY " prefix).
        return $"{fyStartYear}-{(fyStartYear + 1) % 100:00}";
    }

    async Task EnsureNoOverlappingActiveAsync(
        long companyId,
        string type,
        SaveStatutorySetupDto dto,
        long? currentId,
        CancellationToken cancellationToken)
    {
        if (!dto.IsActive) return;
        var from = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var to = dto.EffectiveTo;
        var state = string.IsNullOrWhiteSpace(dto.State) ? null : dto.State.Trim().ToUpperInvariant();
        var others = await db.PayrollStatutoryRules
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && row.RuleType == type)
            .Where(row => currentId == null || row.Id != currentId)
            .ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            var otherState = string.IsNullOrWhiteSpace(other.State) ? null : other.State.Trim().ToUpperInvariant();
            if (!string.Equals(state, otherState, StringComparison.Ordinal))
                continue;
            // Same state/jurisdiction: reject overlapping effective ranges.
            var otherTo = other.EffectiveTo ?? DateOnly.MaxValue;
            var selfTo = to ?? DateOnly.MaxValue;
            if (from <= otherTo && other.EffectiveFrom <= selfTo)
                throw new InvalidOperationException(
                    $"An active {type} rule ({other.RuleCode}) already overlaps this effective period for the same jurisdiction. Create a new version with non-overlapping dates.");
        }
    }

    static void ValidateStatutory(SaveStatutorySetupDto dto, string type)
    {
        if (dto.EmployeeRate is < 0 or > 1)
            throw new InvalidOperationException("Employee rate must be between 0 and 1. Enter 12% as 0.12.");
        if (dto.EmployerRate is < 0 or > 1)
            throw new InvalidOperationException("Employer rate must be between 0 and 1. Enter 12% as 0.12.");
        if (dto.MinSalary is < 0 || dto.MaxSalary is < 0 || dto.FixedAmount is < 0)
            throw new InvalidOperationException("Amounts cannot be negative.");
        if (type.Length is < 2 or > 30)
            throw new InvalidOperationException("Rule type is invalid.");
        if (dto.EffectiveFrom is DateOnly from && dto.EffectiveTo is DateOnly until && until < from)
            throw new InvalidOperationException("Effective to cannot be before effective from.");
        if (type.Equals("PT", StringComparison.OrdinalIgnoreCase))
            ValidatePtBandsAndPolicy(dto);
    }

    static void ValidatePtBandsAndPolicy(SaveStatutorySetupDto dto)
    {
        var policy = PtPolicy.Parse(dto.ConditionsJson);
        if (policy.IsHalfYearly)
        {
            if (policy.MonthlyAdvanceAmount < 0)
                throw new InvalidOperationException("Monthly advance amount cannot be negative.");
            if (policy.AdvanceDeductionMonths.Count == 0)
                throw new InvalidOperationException("Configure at least one advance deduction month for half-yearly PT.");
            if (policy.FinalAdjustmentMonths.Count == 0)
                throw new InvalidOperationException("Configure at least one final adjustment month for half-yearly PT.");
            if (string.IsNullOrWhiteSpace(dto.BandsCsv) && dto.FixedAmount is null)
                throw new InvalidOperationException("Half-yearly PT requires salary bands or a fixed liability amount.");
        }

        if (string.IsNullOrWhiteSpace(dto.BandsCsv)) return;
        var bands = new List<(decimal Min, decimal? Max, decimal Amount)>();
        foreach (var part in dto.BandsCsv.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split(':');
            if (bits.Length < 3)
                throw new InvalidOperationException($"Invalid PT band '{part}'. Use min:max:amount.");
            if (!decimal.TryParse(bits[0], out var min))
                throw new InvalidOperationException($"Invalid PT band minimum in '{part}'.");
            decimal? max = string.IsNullOrWhiteSpace(bits[1]) ? null : decimal.Parse(bits[1]);
            if (!decimal.TryParse(bits[2], out var amount) || amount < 0)
                throw new InvalidOperationException($"Invalid PT band amount in '{part}'.");
            if (max is decimal upper && upper < min)
                throw new InvalidOperationException($"PT band maximum cannot be less than minimum ({part}).");
            bands.Add((min, max, amount));
        }

        bands = bands.OrderBy(row => row.Min).ToList();
        for (var i = 1; i < bands.Count; i++)
        {
            var prev = bands[i - 1];
            var curr = bands[i];
            if (prev.Max is null)
                throw new InvalidOperationException("Only the last PT band may have an open maximum.");
            // Inclusive bands may share a boundary (0-21000 then 21000-30000). The engine uses
            // first-match, so that is contiguous — not an overlap. Only reject interior overlap.
            if (curr.Min < prev.Max)
                throw new InvalidOperationException($"PT bands overlap between {prev.Min}-{prev.Max} and {curr.Min}-{curr.Max?.ToString() ?? "∞"}.");
            // Allow curr.Min == prev.Max (shared boundary) or curr.Min == prev.Max + 1 (21001 after 21000).
            if (curr.Min > prev.Max + 1)
                throw new InvalidOperationException($"PT bands have a gap between {prev.Max} and {curr.Min}.");
        }
    }

    static string NormalizeRuleCode(string? code)
    {
        var value = (code ?? "").Trim().ToUpperInvariant();
        if (value.Length is < 2 or > 50)
            throw new InvalidOperationException("Code is required and must be 50 characters or fewer.");
        return value;
    }

    static string NormalizeRuleType(string? type)
    {
        var value = (type ?? "").Trim().ToUpperInvariant();
        return value.Length == 0 ? "PF" : value;
    }

    static void ApplyStatutory(PayrollStatutoryRule row, SaveStatutorySetupDto dto, string code, string type)
    {
        row.RuleCode = code;
        row.Name = RequireName(dto.Name);
        row.RuleType = type;
        row.EmployeeRate = dto.EmployeeRate;
        row.EmployerRate = dto.EmployerRate;
        row.MinSalary = dto.MinSalary;
        row.MaxSalary = dto.MaxSalary;
        row.FixedAmount = dto.FixedAmount;
        row.State = string.IsNullOrWhiteSpace(dto.State) ? null : dto.State.Trim().ToUpperInvariant();
        row.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        row.DeductionMonths = string.IsNullOrWhiteSpace(dto.DeductionMonths) ? null : dto.DeductionMonths.Trim();
        row.BandsCsv = string.IsNullOrWhiteSpace(dto.BandsCsv) ? null : dto.BandsCsv.Trim();
        row.SourceReference = string.IsNullOrWhiteSpace(dto.SourceReference) ? null : dto.SourceReference.Trim();
        row.ConfigStatus = string.IsNullOrWhiteSpace(dto.ConfigStatus) ? "Approved" : dto.ConfigStatus.Trim();
        if (dto.EffectiveFrom is DateOnly from) row.EffectiveFrom = from;
        row.EffectiveTo = dto.EffectiveTo;
        row.IsActive = dto.IsActive;
        row.Applicability = ComponentApplicability.Normalize(dto.Applicability);
        row.WageBaseType = StatutoryWageBases.Normalize(dto.WageBaseType, type);
        row.WageComponentCodes = StatutoryWageBases.JoinComponentCodes(dto.WageComponentCodes);
        row.ContributionType = string.IsNullOrWhiteSpace(dto.ContributionType) ? null : dto.ContributionType.Trim();
        row.EmployerFixedAmount = dto.EmployerFixedAmount;
        row.TaxRegime = string.IsNullOrWhiteSpace(dto.TaxRegime) ? null : dto.TaxRegime.Trim();
        row.FinancialYear = string.IsNullOrWhiteSpace(dto.FinancialYear) ? null : dto.FinancialYear.Trim();
        row.ConditionsJson = string.IsNullOrWhiteSpace(dto.ConditionsJson) ? null : dto.ConditionsJson.Trim();
        if (row.WageBaseType == StatutoryWageBases.Selected
            && string.IsNullOrWhiteSpace(row.WageComponentCodes))
            throw new InvalidOperationException("Select at least one salary component for the wage base.");
    }

    async Task ReplaceStatutoryTargetsAsync(
        long companyId,
        long ruleId,
        string applicability,
        IReadOnlyList<long> targetIds,
        IReadOnlyList<string> categoryKeys,
        IReadOnlyList<long> structureFilterIds,
        CancellationToken cancellationToken)
    {
        var existing = await db.PayrollStatutoryRuleTargets
            .Where(row => row.CompanyId == companyId && row.PayrollStatutoryRuleId == ruleId)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0) db.PayrollStatutoryRuleTargets.RemoveRange(existing);
        if (applicability != ComponentApplicability.All)
        {
        foreach (var targetId in targetIds.Distinct())
        {
            db.PayrollStatutoryRuleTargets.Add(new PayrollStatutoryRuleTarget
            {
                CompanyId = companyId,
                PayrollStatutoryRuleId = ruleId,
                TargetType = applicability,
                TargetId = targetId,
                    TargetKey = null,
                CreatedDate = DateTime.UtcNow
            });
        }
        }

        foreach (var key in categoryKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            db.PayrollStatutoryRuleTargets.Add(new PayrollStatutoryRuleTarget
            {
                CompanyId = companyId,
                PayrollStatutoryRuleId = ruleId,
                TargetType = EmployeeCategoryCatalog.TargetType,
                TargetId = 0,
                TargetKey = key,
                CreatedDate = DateTime.UtcNow
            });
        }

        foreach (var structureId in structureFilterIds.Distinct())
        {
            db.PayrollStatutoryRuleTargets.Add(new PayrollStatutoryRuleTarget
            {
                CompanyId = companyId,
                PayrollStatutoryRuleId = ruleId,
                TargetType = ComponentApplicability.SalaryStructureFilter,
                TargetId = structureId,
                TargetKey = null,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<IReadOnlyList<StatutorySetupRowDto>> MapStatutesAsync(long companyId, IReadOnlyList<PayrollStatutoryRule> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var targets = ids.Count == 0
            ? []
            : await db.PayrollStatutoryRuleTargets.AsNoTracking()
                .Where(row => row.CompanyId == companyId && ids.Contains(row.PayrollStatutoryRuleId))
                .ToListAsync(cancellationToken);
        var employeeIds = targets.Where(row => row.TargetType == ComponentApplicability.Employees).Select(row => row.TargetId).Distinct().ToList();
        var departmentIds = targets.Where(row => row.TargetType == ComponentApplicability.Departments).Select(row => row.TargetId).Distinct().ToList();
        var structureIds = targets.Where(row => row.TargetType == ComponentApplicability.Structures).Select(row => row.TargetId).Distinct().ToList();
        var structureFilterIds = targets.Where(row => row.TargetType == ComponentApplicability.SalaryStructureFilter).Select(row => row.TargetId).Distinct().ToList();
        var groupIds = targets.Where(row => row.TargetType == ComponentApplicability.Groups).Select(row => row.TargetId).Distinct().ToList();
        var employees = employeeIds.Count == 0 ? new Dictionary<long, Guid>() : await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && employeeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var departments = departmentIds.Count == 0 ? new Dictionary<long, Guid>() : await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && departmentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var allStructurePks = structureIds.Concat(structureFilterIds).Distinct().ToList();
        var structures = allStructurePks.Count == 0 ? new Dictionary<long, Guid>() : await db.SalaryStructures.AsNoTracking()
            .Where(row => row.CompanyId == companyId && allStructurePks.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var groups = groupIds.Count == 0 ? new Dictionary<long, Guid>() : await db.EmployeeGroups.AsNoTracking()
            .Where(row => row.CompanyId == companyId && groupIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);

        return rows.Select(row =>
        {
            var mode = string.IsNullOrWhiteSpace(row.Applicability) ? ComponentApplicability.All : row.Applicability;
            var publicIds = targets
                .Where(item => item.PayrollStatutoryRuleId == row.Id && item.TargetType == mode)
                .Select(item => mode switch
                {
                    ComponentApplicability.Employees => employees.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Departments => departments.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Structures => structures.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Groups => groups.GetValueOrDefault(item.TargetId),
                    _ => Guid.Empty
                })
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            var categoryKeys = targets
                .Where(item => item.PayrollStatutoryRuleId == row.Id
                    && item.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(item.TargetKey))
                .Select(item => item.TargetKey!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var structurePublicIds = targets
                .Where(item => item.PayrollStatutoryRuleId == row.Id && item.TargetType == ComponentApplicability.SalaryStructureFilter)
                .Select(item => structures.GetValueOrDefault(item.TargetId))
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            return new StatutorySetupRowDto(
                row.PublicId,
                row.RuleCode,
                row.Name,
                row.RuleType,
                row.EmployeeRate,
                row.EmployerRate,
                row.MinSalary,
                row.MaxSalary,
                row.FixedAmount,
                row.State,
                row.Notes,
                row.DeductionMonths,
                row.BandsCsv,
                row.SourceReference,
                string.IsNullOrWhiteSpace(row.ConfigStatus) ? "Approved" : row.ConfigStatus,
                row.IsActive,
                row.EffectiveFrom,
                row.EffectiveTo,
                mode,
                publicIds,
                categoryKeys,
                structurePublicIds,
                StatutoryWageBases.Normalize(row.WageBaseType, row.RuleType),
                StatutoryWageBases.ParseComponentCodes(row.WageComponentCodes),
                row.ContributionType,
                row.EmployerFixedAmount,
                row.TaxRegime,
                row.FinancialYear,
                row.ConditionsJson,
                row.CreatedDate,
                row.ModifiedDate,
                row.CreatedBy,
                row.ModifiedBy);
        }).ToList();
    }

    static void ApplyComponent(PayrollComponent row, SavePayrollComponentDto dto, string code)
    {
        var type = (dto.ComponentType ?? "Earning").Trim();
        if (type is not ("Earning" or "Deduction" or "Employer" or "Reimbursement"))
            throw new InvalidOperationException("Component type is invalid.");
        var formula = (dto.FormulaType ?? "FixedAmount").Trim();
        if (formula is not ("FixedAmount" or "PercentOf" or "Balance" or "Statutory"))
            throw new InvalidOperationException("Formula type is invalid.");
        row.Code = code;
        row.Name = RequireName(dto.Name);
        row.ComponentType = type;
        row.FormulaType = formula;
        row.Percentage = dto.Percentage;
        row.PercentageOf = string.IsNullOrWhiteSpace(dto.PercentageOf) ? null : dto.PercentageOf.Trim().ToUpperInvariant();
        row.DefaultAmount = dto.DefaultAmount;
        row.CapAmount = dto.CapAmount;
        row.IsTaxable = dto.IsTaxable;
        row.IsPfEligible = dto.IsPfEligible;
        row.IsEsiEligible = dto.IsEsiEligible;
        row.IsPtEligible = dto.IsPtEligible;
        row.IsLwfEligible = dto.IsLwfEligible;
        row.IsProratable = dto.IsProratable;
        row.IsActive = dto.IsActive;
        row.DisplayOrder = dto.DisplayOrder;
        row.Applicability = ComponentApplicability.Normalize(dto.Applicability);
        ComponentApplicability.EnsureGrossFlag(type, dto.IncludeInGross);
        row.IncludeInGross = ComponentApplicability.IsEarning(type) && (dto.IncludeInGross ?? true);
        if (row.Applicability != ComponentApplicability.All && (dto.TargetIds is null || dto.TargetIds.Count == 0))
            throw new InvalidOperationException("Select at least one applicability target.");
    }

    async Task<List<long>> ResolveTargetsAsync(long companyId, string applicability, IReadOnlyList<Guid>? publicIds, CancellationToken cancellationToken)
    {
        if (applicability == ComponentApplicability.All) return [];
        var requested = (publicIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (requested.Count == 0)
            throw new InvalidOperationException("Select at least one applicability target.");
        List<long> found = applicability switch
        {
            ComponentApplicability.Employees => await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && requested.Contains(row.PublicId))
                .Select(row => row.Id).ToListAsync(cancellationToken),
            ComponentApplicability.Departments => await db.Departments.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && requested.Contains(row.PublicId))
                .Select(row => row.Id).ToListAsync(cancellationToken),
            ComponentApplicability.Structures => await db.SalaryStructures.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && requested.Contains(row.PublicId))
                .Select(row => row.Id).ToListAsync(cancellationToken),
            ComponentApplicability.Groups => await db.EmployeeGroups.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && requested.Contains(row.PublicId))
                .Select(row => row.Id).ToListAsync(cancellationToken),
            _ => throw new InvalidOperationException("Applicability must be All, Employees, Departments, Structures, or Groups.")
        };
        ComponentApplicability.EnsureResolved(requested.Count, found.Count);
        return found;
    }

    async Task<List<long>> ResolveEmployeesAsync(long companyId, IReadOnlyList<Guid>? publicIds, CancellationToken cancellationToken)
    {
        var requested = (publicIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (requested.Count == 0) return [];
        var found = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && requested.Contains(row.PublicId))
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        ComponentApplicability.EnsureResolved(requested.Count, found.Count);
        return found;
    }

    async Task ReplaceTargetsAsync(
        long companyId,
        long componentId,
        string applicability,
        IReadOnlyList<long> targetIds,
        IReadOnlyList<string> categoryKeys,
        CancellationToken cancellationToken)
    {
        var existing = await db.PayrollComponentTargets
            .Where(row => row.CompanyId == companyId && row.PayrollComponentId == componentId)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0) db.PayrollComponentTargets.RemoveRange(existing);
        if (applicability != ComponentApplicability.All)
        {
        foreach (var targetId in targetIds.Distinct())
        {
            db.PayrollComponentTargets.Add(new PayrollComponentTarget
            {
                CompanyId = companyId,
                PayrollComponentId = componentId,
                TargetType = applicability,
                TargetId = targetId,
                    TargetKey = null,
                CreatedDate = DateTime.UtcNow
            });
        }
        }

        foreach (var key in categoryKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            db.PayrollComponentTargets.Add(new PayrollComponentTarget
            {
                CompanyId = companyId,
                PayrollComponentId = componentId,
                TargetType = EmployeeCategoryCatalog.TargetType,
                TargetId = 0,
                TargetKey = key,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<IReadOnlyList<PayrollComponentRowDto>> MapComponentsAsync(long companyId, IReadOnlyList<PayrollComponent> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var targets = ids.Count == 0
            ? []
            : await db.PayrollComponentTargets.AsNoTracking()
                .Where(row => row.CompanyId == companyId && ids.Contains(row.PayrollComponentId))
                .ToListAsync(cancellationToken);
        var employeeIds = targets.Where(row => row.TargetType == ComponentApplicability.Employees).Select(row => row.TargetId).Distinct().ToList();
        var departmentIds = targets.Where(row => row.TargetType == ComponentApplicability.Departments).Select(row => row.TargetId).Distinct().ToList();
        var structureIds = targets.Where(row => row.TargetType == ComponentApplicability.Structures).Select(row => row.TargetId).Distinct().ToList();
        var groupIds = targets.Where(row => row.TargetType == ComponentApplicability.Groups).Select(row => row.TargetId).Distinct().ToList();
        var employees = employeeIds.Count == 0 ? new Dictionary<long, Guid>() : await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && employeeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var departments = departmentIds.Count == 0 ? new Dictionary<long, Guid>() : await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && departmentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var structures = structureIds.Count == 0 ? new Dictionary<long, Guid>() : await db.SalaryStructures.AsNoTracking()
            .Where(row => row.CompanyId == companyId && structureIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var groups = groupIds.Count == 0 ? new Dictionary<long, Guid>() : await db.EmployeeGroups.AsNoTracking()
            .Where(row => row.CompanyId == companyId && groupIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);

        return rows.Select(row =>
        {
            var mode = string.IsNullOrWhiteSpace(row.Applicability) ? ComponentApplicability.All : row.Applicability;
            var publicIds = targets
                .Where(item => item.PayrollComponentId == row.Id && item.TargetType == mode)
                .Select(item => mode switch
                {
                    ComponentApplicability.Employees => employees.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Departments => departments.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Structures => structures.GetValueOrDefault(item.TargetId),
                    ComponentApplicability.Groups => groups.GetValueOrDefault(item.TargetId),
                    _ => Guid.Empty
                })
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            var categoryKeys = targets
                .Where(item => item.PayrollComponentId == row.Id
                    && item.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(item.TargetKey))
                .Select(item => item.TargetKey!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new PayrollComponentRowDto(
        row.PublicId, row.Code, row.Name, row.ComponentType, row.FormulaType, row.Percentage, row.PercentageOf,
        row.DefaultAmount, row.CapAmount, row.IsTaxable, row.IsPfEligible, row.IsEsiEligible, row.IsPtEligible, row.IsLwfEligible, row.IsProratable,
                row.IsActive, row.DisplayOrder, row.IncludeInGross, mode, publicIds, categoryKeys);
        }).ToList();
    }

    async Task<IReadOnlyList<EmployeeGroupRowDto>> MapGroupsAsync(long companyId, IReadOnlyList<EmployeeGroup> groups, CancellationToken cancellationToken)
    {
        var ids = groups.Select(row => row.Id).ToList();
        var members = ids.Count == 0
            ? []
            : await db.EmployeeGroupMembers.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && ids.Contains(row.EmployeeGroupId))
                .ToListAsync(cancellationToken);
        var employeeIds = members.Select(row => row.EmployeeId).Distinct().ToList();
        var people = employeeIds.Count == 0 ? new Dictionary<long, Guid>() : await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && employeeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        return groups.Select(row => new EmployeeGroupRowDto(
            row.PublicId,
            row.Name,
            members.Where(item => item.EmployeeGroupId == row.Id)
                .Select(item => people.GetValueOrDefault(item.EmployeeId))
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList())).ToList();
    }

    public async Task<PayslipTemplateDto> GetPayslipTemplateAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        return await MapTemplateAsync(companyId, null, cancellationToken);
    }

    public async Task<PayslipTemplateDto> GetPayslipTemplateByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        return await MapTemplateAsync(companyId, id, cancellationToken);
    }

    public async Task<IReadOnlyList<PayslipTemplateCardDto>> ListPayslipTemplatesAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        return await db.PayslipTemplates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Name)
            .Select(row => new PayslipTemplateCardDto(
                row.PublicId,
                row.Code,
                row.Name,
                row.Description,
                row.LayoutStyle,
                row.IsDefault,
                row.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PayslipTemplateCardDto>> SetDefaultPayslipTemplateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var target = await db.PayslipTemplates
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip template was not found.");
        if (!target.IsActive)
            throw new InvalidOperationException("Activate the template before setting it as default.");

        var rows = await db.PayslipTemplates
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.IsDefault = row.Id == target.Id;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }

        db.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            UserId = currentUser.UserId,
            EntityName = "PayslipTemplate",
            EntityKey = target.PublicId.ToString(),
            Action = "SetDefault",
            NewValues = $"{{\"code\":\"{target.Code}\",\"layout\":\"{target.LayoutStyle}\"}}",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
        });
        await db.SaveChangesAsync(cancellationToken);
        return await ListPayslipTemplatesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PayslipTemplateCardDto>> SetPayslipTemplateActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var target = await db.PayslipTemplates
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip template was not found.");
        if (!isActive && target.IsDefault)
            throw new InvalidOperationException("Set another template as default before deactivating this one.");

        target.IsActive = isActive;
        target.ModifiedDate = DateTime.UtcNow;
        target.ModifiedBy = currentUser.UserId;
        db.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            UserId = currentUser.UserId,
            EntityName = "PayslipTemplate",
            EntityKey = target.PublicId.ToString(),
            Action = isActive ? "Activate" : "Deactivate",
            NewValues = $"{{\"code\":\"{target.Code}\",\"isActive\":{isActive.ToString().ToLowerInvariant()}}}",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
        });
        await db.SaveChangesAsync(cancellationToken);
        return await ListPayslipTemplatesAsync(cancellationToken);
    }

    public async Task<byte[]> PreviewPayslipTemplatePdfAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var template = await db.PayslipTemplates.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip template was not found.");
        var mapped = await MapTemplateAsync(companyId, id, cancellationToken);
        var look = PayslipAppearance.Parse(
            template.HeaderJson,
            mapped.Brand,
            mapped.Address,
            mapped.Phone,
            mapped.CountryCode,
            mapped.CurrencyCode,
            mapped.Locale);
        var sampleLines = new List<PayComponentResult>
        {
            new("BASIC", "Basic Salary", "Earning", 14200, 1),
            new("HRA", "House Rent Allowance (HRA)", "Earning", 505, 2),
            new("BONUS", "Statutory Bonus", "Earning", 1183, 3),
            new("SPECIAL", "Special Allowance", "Earning", 0, 4),
            new("OTHER_EARN", "Other Allowance", "Earning", 0, 5),
            new("PF", "Provident Fund (PF)", "Deduction", 1846, 6),
            new("ESI", "Employee State Insurance (ESI)", "Deduction", 120, 7),
            new("PT", "Professional Tax", "Deduction", 208, 8),
            new("VPF", "Voluntary PF (VPF)", "Deduction", 0, 9),
            new("TDS", "Tax Deducted at Source (TDS)", "Deduction", 0, 10),
            new("OTHER_DED", "Other Deductions", "Deduction", 0, 11),
        };
        var employerLines = new List<PayComponentResult>
        {
            new("EPF_ER", "Employer Provident Fund", "Employer", 1846, 1),
            new("ESI_ER", "Employer ESI", "Employer", 473, 2),
        };
        var attendance = new AttendanceInput(31, 29, 2, 0, 1, 0, OtherApprovedPaidDays: 0, UnpaidDays: 1, ExplicitLopDays: 1);
        var pay = new PayLineResult(15888, attendance, sampleLines, 15888, 2174, 13714, employerLines);
        var identity = new PayslipIdentity(
            mapped.Brand.Length > 0 ? mapped.Brand : "Company",
            look.Address,
            look.Phone,
            look.Brand,
            look.Footer,
            "ATM-SAMPLE",
            "Sample Employee",
            "Software Engineer",
            "Chennai",
            "ABCDE1234F",
            "100000000000",
            "0000000000",
            new DateOnly(2024, 1, 15),
            DateTime.UtcNow.Year,
            DateTime.UtcNow.Month,
            DecodeLogo(look.LogoBase64),
            look.Details ?? [],
            look.Locale,
            look.CurrencyCode,
            look.CountryCode,
            look.DocumentTitle,
            "IT – GENERAL",
            DateTime.UtcNow.ToString("dd MMM yyyy"),
            "HDFC Bank",
            "**** 4821",
            (look.IdentityFields ?? []).Where(field => field.Enabled)
                .Select(field =>
                {
                    var sample = field.Key.ToUpperInvariant() switch
                    {
                        "PAN" => "ABCDE1234F",
                        "UAN" => "100000000000",
                        "ESI" => "0000000000",
                        _ => "—",
                    };
                    return new PayslipResolvedIdentityField(field.Key, field.Label, sample);
                })
                .ToList(),
            look.Sections);
        return PayslipPdfBuilder.Build(new PayslipPdfRequest(
            identity,
            pay,
            null,
            PayslipLayoutStyles.Normalize(template.LayoutStyle),
            "PS-PREVIEW-001"));
    }

    public async Task<PayslipTemplateDto> SavePayslipTemplateAsync(SavePayslipTemplateDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = RequireCompany();
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        PayslipTemplate? row = null;
        if (dto.TemplateId is Guid templateId && templateId != Guid.Empty)
        {
            row = await db.PayslipTemplates
                .FirstOrDefaultAsync(item => item.PublicId == templateId && item.CompanyId == companyId && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Payslip template was not found.");
        }
        row ??= await db.PayslipTemplates
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .OrderByDescending(item => item.IsDefault)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            row = new PayslipTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = "DEFAULT",
                Name = "Classic",
                Description = "Original bordered office salary slip (default).",
                LayoutStyle = PayslipLayoutStyles.Classic,
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                IsDefault = true,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.PayslipTemplates.Add(row);
        }
        var previous = PayslipAppearance.Parse(row.HeaderJson, "", "", "");
        var logo = dto.LogoBase64 is null
            ? previous.LogoBase64
            : string.IsNullOrWhiteSpace(dto.LogoBase64) ? null : dto.LogoBase64.Trim();
        if (logo is { Length: > 400000 })
            throw new InvalidOperationException("The payslip logo is too large.");
        var brand = (dto.Brand ?? "").Trim();
        var address = (dto.Address ?? "").Trim();
        var phone = (dto.Phone ?? "").Trim();
        var footer = string.IsNullOrWhiteSpace(dto.Footer) ? PayslipAppearance.DefaultFooter : dto.Footer.Trim();
        var countryCode = PayslipAppearance.NormalizeCountryCode(dto.CountryCode ?? previous.CountryCode);
        var currencyCode = PayslipAppearance.NormalizeCurrencyCode(dto.CurrencyCode ?? previous.CurrencyCode, countryCode);
        var locale = PayslipAppearance.NormalizeLocale(dto.Locale ?? previous.Locale, countryCode);
        var documentTitle = string.IsNullOrWhiteSpace(dto.DocumentTitle)
            ? previous.DocumentTitle ?? PayslipAppearance.DefaultDocumentTitle
            : dto.DocumentTitle.Trim();
        PayslipAppearance.EnsureTextLengths(brand, address, phone, footer, documentTitle);
        var details = dto.Details is null
            ? previous.Details ?? []
            : PayslipAppearance.NormalizeDetails(dto.Details.Select(item => new PayslipDetail(item.Label, item.Value)));
        var identityFields = dto.IdentityFields is null
            ? previous.IdentityFields ?? PayslipAppearance.DefaultIdentityFields(countryCode)
            : PayslipAppearance.NormalizeIdentityFields(
                dto.IdentityFields.Select(item => new PayslipIdentityField(item.Key, item.Label, item.Enabled)),
                countryCode);
        var sections = dto.Sections is null
            ? previous.Sections ?? new PayslipSectionFlags()
            : new PayslipSectionFlags(
                dto.Sections.ShowMasterSalaryColumn,
                dto.Sections.ShowAttendanceBlock,
                dto.Sections.ShowLopRow,
                dto.Sections.ShowEmployerContributions,
                dto.Sections.ShowRuleVersions,
                dto.Sections.ShowAmountInWords,
                dto.Sections.ShowBankDetails,
                dto.Sections.ShowSignatureBlock);
        var look = new PayslipLook(
            brand,
            address,
            phone,
            footer,
            logo,
            details,
            countryCode,
            currencyCode,
            locale,
            documentTitle,
            identityFields,
            sections);
        row.PasswordType = PayslipAppearance.NormalizePasswordType(dto.PasswordType);
        row.HeaderJson = PayslipAppearance.Serialize(look);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await MapTemplateAsync(companyId, row.PublicId, cancellationToken);
    }

    async Task<PayslipTemplateDto> MapTemplateAsync(long companyId, Guid? templateId, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking().FirstAsync(row => row.Id == companyId, cancellationToken);
        var defaultLegal = await db.PayrollLegalEntities.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Id)
            .Select(row => new { row.CountryCode, row.CurrencyCode, row.Locale })
            .FirstOrDefaultAsync(cancellationToken);
        var address = string.Join(", ", new[]
        {
            company.AddressLine1, company.AddressLine2, company.City, company.State, company.PostalCode
        }.Where(part => !string.IsNullOrWhiteSpace(part)));
        PayslipTemplate? row = null;
        if (templateId is Guid id && id != Guid.Empty)
        {
            row = await db.PayslipTemplates.AsNoTracking()
                .FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken);
        }
        row ??= await db.PayslipTemplates.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .OrderByDescending(item => item.IsDefault)
            .FirstOrDefaultAsync(cancellationToken);
        var look = PayslipAppearance.Parse(
            row?.HeaderJson,
            company.LegalName ?? company.Name,
            address,
            company.Phone ?? "",
            defaultLegal?.CountryCode,
            defaultLegal?.CurrencyCode ?? company.CurrencyCode,
            defaultLegal?.Locale);
        var sections = look.Sections ?? new PayslipSectionFlags();
        return new PayslipTemplateDto(
            row?.PublicId ?? Guid.Empty,
            look.Brand,
            look.Address,
            look.Phone,
            look.Footer,
            PayslipAppearance.NormalizePasswordType(row?.PasswordType),
            look.LogoBase64,
            (look.Details ?? []).Select(item => new PayslipDetailDto(item.Label, item.Value)).ToList(),
            look.CountryCode,
            look.CurrencyCode,
            look.Locale,
            look.DocumentTitle,
            (look.IdentityFields ?? PayslipAppearance.DefaultIdentityFields(look.CountryCode))
                .Select(item => new PayslipIdentityFieldDto(item.Key, item.Label, item.Enabled))
                .ToList(),
            new PayslipSectionFlagsDto(
                sections.ShowMasterSalaryColumn,
                sections.ShowAttendanceBlock,
                sections.ShowLopRow,
                sections.ShowEmployerContributions,
                sections.ShowRuleVersions,
                sections.ShowAmountInWords,
                sections.ShowBankDetails,
                sections.ShowSignatureBlock),
            row?.Code ?? "DEFAULT",
            row?.Name ?? "Classic",
            row?.Description,
            PayslipLayoutStyles.Normalize(row?.LayoutStyle),
            row?.IsDefault ?? true,
            row?.IsActive ?? true);
    }

    static byte[]? DecodeLogo(string? logoBase64)
    {
        if (string.IsNullOrWhiteSpace(logoBase64)) return null;
        var value = logoBase64.Trim();
        var marker = "base64,";
        var index = value.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0) value = value[(index + marker.Length)..];
        try { return Convert.FromBase64String(value); }
        catch (FormatException) { return null; }
    }

    async Task SyncComponentsAsync(SalaryStructure structure, IReadOnlyList<Guid> publicIds, CancellationToken cancellationToken)
    {
        var requested = publicIds.Where(id => id != Guid.Empty).Distinct().ToList();
        await AetramPayrollCatalog.EnsureAsync(db, structure.CompanyId, cancellationToken);

        // Resolve into this structure's company catalog. Copy/create often sends PublicIds from
        // another company in admin scope — remap those by component Code.
        var wanted = await ResolveComponentIdsForCompanyAsync(structure.CompanyId, requested, cancellationToken);
        var existing = await db.SalaryStructureComponents.IgnoreQueryFilters()
            .Where(row => row.SalaryStructureId == structure.Id).ToListAsync(cancellationToken);
        var wantedSet = wanted.ToHashSet();
        foreach (var link in existing)
        {
            var keep = wantedSet.Contains(link.PayrollComponentId);
            link.IsDeleted = !keep;
            link.IsActive = keep;
            link.ModifiedDate = DateTime.UtcNow;
            link.ModifiedBy = currentUser.UserId;
        }
        var have = existing.Select(row => row.PayrollComponentId).ToHashSet();
        var order = 1;
        foreach (var componentId in wanted)
        {
            if (!have.Add(componentId)) continue;
            db.SalaryStructureComponents.Add(new SalaryStructureComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = structure.CompanyId,
                SalaryStructureId = structure.Id,
                PayrollComponentId = componentId,
                DisplayOrder = order++,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
    }

    /// <summary>
    /// Maps requested component PublicIds onto payroll components that belong to <paramref name="companyId"/>.
    /// Same-company PublicIds win; otherwise match by Code from any company in the caller's scope.
    /// </summary>
    async Task<List<long>> ResolveComponentIdsForCompanyAsync(
        long companyId,
        IReadOnlyList<Guid> requestedPublicIds,
        CancellationToken cancellationToken)
    {
        if (requestedPublicIds.Count == 0) return [];

        var localByPublicId = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && requestedPublicIds.Contains(row.PublicId))
            .Select(row => new { row.Id, row.PublicId, row.Code })
            .ToListAsync(cancellationToken);
        var localMap = localByPublicId.ToDictionary(row => row.PublicId, row => row.Id);

        var missing = requestedPublicIds.Where(id => !localMap.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            var scope = await CompanyScopeAsync(cancellationToken);
            var foreign = await db.PayrollComponents.AsNoTracking()
                .Where(row => scope.Contains(row.CompanyId) && !row.IsDeleted && missing.Contains(row.PublicId))
                .Select(row => new { row.PublicId, row.Code })
                .ToListAsync(cancellationToken);
            var codes = foreign.Select(row => row.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var localByCode = codes.Count == 0
                ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
                : (await db.PayrollComponents.AsNoTracking()
                    .Where(row => row.CompanyId == companyId && !row.IsDeleted && codes.Contains(row.Code))
                    .Select(row => new { row.Id, row.Code })
                    .ToListAsync(cancellationToken))
                .GroupBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);

            var unresolved = new List<string>();
            foreach (var item in foreign)
            {
                if (localByCode.TryGetValue(item.Code, out var localId))
                    localMap[item.PublicId] = localId;
                else
                    unresolved.Add(item.Code);
            }

            var unknownIds = missing.Where(id => foreign.All(row => row.PublicId != id)).ToList();
            if (unresolved.Count > 0 || unknownIds.Count > 0)
            {
                var detail = unresolved.Count > 0
                    ? $"Missing local codes: {string.Join(", ", unresolved.Distinct(StringComparer.OrdinalIgnoreCase))}."
                    : "Selected component ids are not in your company catalog.";
                throw new InvalidOperationException(
                    $"One or more salary components could not be mapped into this organization. {detail}");
            }
        }

        // Preserve selection order; collapse remapped duplicates.
        var ordered = new List<long>();
        var seen = new HashSet<long>();
        foreach (var publicId in requestedPublicIds)
        {
            if (!localMap.TryGetValue(publicId, out var id)) continue;
            if (seen.Add(id)) ordered.Add(id);
        }
        return ordered;
    }

    async Task<Dictionary<long, decimal>> BasicAmountsAsync(IReadOnlyList<long> salaryIds, CancellationToken cancellationToken)
    {
        if (salaryIds.Count == 0) return [];
        var rows = await (
            from line in db.EmployeeSalaryComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on line.PayrollComponentId equals component.Id
            where salaryIds.Contains(line.EmployeeSalaryId) && component.Code == "BASIC" && !line.IsDeleted
            select new { line.EmployeeSalaryId, line.EncryptedAmount }).ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.EmployeeSalaryId)
            .ToDictionary(group => group.Key, group => Money(group.First().EncryptedAmount) ?? 0);
    }

    async Task<SalaryStructure> RequireStructureAsync(Guid id, CancellationToken cancellationToken)
    {
        var scope = await CompanyScopeAsync(cancellationToken);
        return await db.SalaryStructures.AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == id && scope.Contains(row.CompanyId) && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Salary structure was not found.");
    }

    async Task<long> EmployeePkAsync(Guid publicId, CancellationToken cancellationToken) =>
        (await EmployeeSheetAsync(publicId, cancellationToken)).Id;

    async Task<long> StructurePkAsync(Guid publicId, CancellationToken cancellationToken) =>
        await StructurePkAsync(publicId, null, cancellationToken);

    async Task<long> StructurePkAsync(Guid publicId, long? companyId, CancellationToken cancellationToken)
    {
        var scope = companyId is long id
            ? new List<long> { id }
            : await CompanyScopeAsync(cancellationToken);
        return await db.SalaryStructures.AsNoTracking()
            .Where(row => row.PublicId == publicId && scope.Contains(row.CompanyId) && !row.IsDeleted)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new InvalidOperationException("Salary structure not found.");
    }

    async Task<long?> DepartmentInCompanyAsync(Guid? publicId, CancellationToken cancellationToken) =>
        await DepartmentInCompanyAsync(publicId, RequireCompany(), cancellationToken);

    async Task<long?> DepartmentInCompanyAsync(Guid? publicId, long companyId, CancellationToken cancellationToken)
    {
        if (publicId is not Guid id || id == Guid.Empty) return null;
        var local = await db.Departments.AsNoTracking()
            .Where(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (local is not null) return local;

        // Copy/create may send a department PublicId from another company in admin scope.
        var scope = await CompanyScopeAsync(cancellationToken);
        var foreign = await db.Departments.AsNoTracking()
            .Where(row => row.PublicId == id && scope.Contains(row.CompanyId) && !row.IsDeleted)
            .Select(row => new { row.Code, row.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Department not found.");

        var mapped = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted
                && ((row.Code != null && foreign.Code != null && row.Code == foreign.Code)
                    || row.Name == foreign.Name))
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (mapped is not null) return mapped;

        throw new InvalidOperationException(
            $"Department '{foreign.Name}' is not available in this organization. Choose All Departments or a local department.");
    }

    async Task<long?> DepartmentPkOrNullAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        if (publicId is not Guid id) return null;
        return await db.Departments.AsNoTracking().Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Department not found.");
    }

    async Task<Dictionary<long, string>> DepartmentNamesAsync(IReadOnlyCollection<long?> ids, CancellationToken cancellationToken)
    {
        var keys = ids.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (keys.Count == 0) return [];
        var rows = await db.Departments.AsNoTracking().Where(row => keys.Contains(row.Id)).Select(row => new { row.Id, row.Code, row.Name }).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => string.IsNullOrWhiteSpace(row.Code) ? row.Name : $"{row.Code} - {row.Name}");
    }

    static SalaryStructureRowDto MapStructure(
        SalaryStructure row,
        IReadOnlyList<Guid> components,
        IReadOnlyDictionary<long, string>? departmentNames = null)
    {
        Guid? departmentPublicId = null;
        string? departmentName = null;
        if (row.DepartmentId is long deptId)
        {
            departmentName = departmentNames?.GetValueOrDefault(deptId);
            // Structure list only needs the label; public id is optional for display.
            departmentPublicId = null;
        }
        return new(
            row.PublicId,
            row.Code,
            row.Name,
            row.CurrencyCode,
            row.GrossSalary,
            row.EffectiveFrom,
            row.EffectiveTo,
            row.IsActive,
            row.CreatedDate,
            components,
            departmentPublicId,
            departmentName,
            row.PayStyle);
    }

    static (int Year, int Month, string Code, string Description) Unpack(string reason)
    {
        var parts = (reason ?? "").Split('|', 3);
        if (parts.Length == 3 && parts[0].Length == 7 && parts[0][4] == '-'
            && int.TryParse(parts[0][..4], out var year) && int.TryParse(parts[0][5..], out var month))
            return (year, month, parts[1], parts[2]);
        return (0, 0, "", reason ?? "");
    }

    static string Pack(int year, int month, string? code, string description, string? remarks)
    {
        var text = description.Trim();
        if (!string.IsNullOrWhiteSpace(remarks)) text += " — " + remarks.Trim();
        if (text.Length > 480) text = text[..480];
        return $"{year:0000}-{month:00}|{code ?? ""}|{text}";
    }

    async Task<string> CompanyCurrencyAsync(long companyId, CancellationToken cancellationToken)
    {
        var code = await db.Companies.AsNoTracking()
            .Where(row => row.Id == companyId)
            .Select(row => row.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken);
        return PeoplePayrollRules.NormalizeCurrency(code);
    }

    async Task<string> ResolveCurrencyAsync(long companyId, string? requested, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(requested)
            ? await CompanyCurrencyAsync(companyId, cancellationToken)
            : PeoplePayrollRules.NormalizeCurrency(requested);

    static decimal? Money(string? value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    static string Name(string first, string last) => (first + " " + last).Trim();
    static string? Dept(IReadOnlyDictionary<long, string> names, long? id) => id is long key && names.TryGetValue(key, out var name) ? name : null;

    static string NormalizeCode(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        if (code.Length is < 2 or > 50) throw new InvalidOperationException("Code is required and must be 50 characters or fewer.");
        return code;
    }

    static string RequireName(string? value)
    {
        var name = (value ?? "").Trim();
        if (name.Length is < 2 or > 150) throw new InvalidOperationException("Name is required.");
        return name;
    }

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= max ? text : text[..max];
    }

    async Task<EmployeeSalarySheetDto> BuildSheetAsync(
        SalaryPerson person,
        Guid? salaryId,
        Guid structurePublicId,
        long structureId,
        decimal grossSalary,
        DateOnly effective,
        IReadOnlyDictionary<string, decimal> overrides,
        CancellationToken cancellationToken)
    {
        var companyId = person.CompanyId;
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var pure = await calculator.PreviewAssignmentAsync(companyId, person.Id, structureId, grossSalary, null, effective, cancellationToken);
        var known = pure.Lines.Select(row => row.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (overrides.Keys.Any(code => !known.Contains(code)))
            throw new InvalidOperationException("One or more components are outside this salary structure.");
        var final = overrides.Count == 0
            ? pure
            : await calculator.PreviewAssignmentAsync(companyId, person.Id, structureId, grossSalary, overrides, effective, cancellationToken);
        var lines = final.Lines.Select(line =>
        {
            var calculated = pure.Lines.First(row => row.Code.Equals(line.Code, StringComparison.OrdinalIgnoreCase)).Amount;
            var manual = overrides.ContainsKey(line.Code) && calculated != line.Amount;
            return new EmployeeSalaryLineDto(
                line.ComponentId, line.Code, line.Name, line.ComponentType, line.FormulaType,
                line.Amount, calculated, manual, line.IncludeInGross);
        }).ToList();
        return new EmployeeSalarySheetDto(
            person.PublicId, person.Code, person.Name, person.DepartmentId, person.DepartmentName, person.DesignationName,
            salaryId, structurePublicId, grossSalary <= 0 ? null : grossSalary, effective,
            final.EarningsMatchGross, final.TotalEarnings, final.TotalDeductions, final.NetPay, lines, final.Warning);
    }

    static EmployeeSalarySheetDto BlankSheet(SalaryPerson person, Guid? salaryId, Guid? structureId, decimal? gross, DateOnly? effective) =>
        new(person.PublicId, person.Code, person.Name, person.DepartmentId, person.DepartmentName, person.DesignationName,
            salaryId, structureId, gross, effective, false, 0, 0, 0, [], null);

    async Task<EmployeeSalary?> ActiveSalaryAsync(long companyId, long employeeId, CancellationToken cancellationToken) =>
        await db.EmployeeSalaries
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted && row.SalaryStatus == "Active")
            .OrderByDescending(row => row.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

    async Task<EmployeeSalarySheetDto> SheetFromStoredAsync(
        SalaryPerson person,
        Guid salaryId,
        Guid structurePublicId,
        long structureId,
        decimal grossSalary,
        DateOnly effective,
        IReadOnlyList<StoredSalaryLine> stored,
        CancellationToken cancellationToken)
    {
        var companyId = person.CompanyId;
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var pure = await calculator.PreviewAssignmentAsync(companyId, person.Id, structureId, grossSalary, null, effective, cancellationToken);
        var savedByCode = stored.GroupBy(row => row.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var lines = pure.Lines.Select(line =>
        {
            savedByCode.TryGetValue(line.Code, out var saved);
            var amount = saved?.Amount ?? line.Amount;
            return new EmployeeSalaryLineDto(
                line.ComponentId, line.Code, line.Name, line.ComponentType, line.FormulaType,
                amount, line.Amount, saved?.IsManualOverride == true, line.IncludeInGross);
        }).ToList();
        var earnings = RoundMoney(lines.Where(row => IsPayEarning(row.ComponentType)).Sum(row => row.Amount));
        var deductions = RoundMoney(lines.Where(row => !IsPayEarning(row.ComponentType)).Sum(row => row.Amount));
        return new EmployeeSalarySheetDto(
            person.PublicId, person.Code, person.Name, person.DepartmentId, person.DepartmentName, person.DesignationName,
            salaryId, structurePublicId, grossSalary, effective,
            earnings == RoundMoney(grossSalary), earnings, deductions, RoundMoney(earnings - deductions), lines, pure.Warning);
    }

    async Task<List<StoredSalaryLine>> ReadStoredLinesAsync(long companyId, long salaryId, CancellationToken cancellationToken)
    {
        var rows = await (
            from line in db.EmployeeSalaryComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on line.PayrollComponentId equals component.Id
            where line.CompanyId == companyId && component.CompanyId == companyId
                && line.EmployeeSalaryId == salaryId && !line.IsDeleted
            select new { component.Code, component.ComponentType, line.EncryptedAmount, line.IsManualOverride }
        ).ToListAsync(cancellationToken);
        return rows.Select(row => new StoredSalaryLine(
            row.Code,
            row.ComponentType,
            Money(row.EncryptedAmount) ?? 0,
            row.IsManualOverride)).ToList();
    }

    static bool IsPayEarning(string type) =>
        type.Equals("Earning", StringComparison.OrdinalIgnoreCase) || type.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase);

    sealed record StoredSalaryLine(string Code, string ComponentType, decimal Amount, bool? IsManualOverride);

    async Task<Dictionary<string, decimal>> ResolveOverridesAsync(IReadOnlyList<EmployeeSalaryOverrideDto>? requested, CancellationToken cancellationToken)
    {
        var items = requested ?? [];
        if (items.Any(row => row.Amount < 0)) throw new InvalidOperationException("Component amounts cannot be negative.");
        var ids = items.Select(row => row.ComponentId).Where(id => id != Guid.Empty).ToList();
        if (ids.Distinct().Count() != ids.Count) throw new InvalidOperationException("Each component can be overridden once.");
        if (ids.Count == 0) return new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var companyId = RequireCompany();
        var rows = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && ids.Contains(row.PublicId))
            .Select(row => new { row.PublicId, row.Code })
            .ToListAsync(cancellationToken);
        if (rows.Count != ids.Count) throw new InvalidOperationException("One or more components are outside this organization.");
        var map = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (item.ComponentId == Guid.Empty) continue;
            map[rows.First(row => row.PublicId == item.ComponentId).Code] = RoundMoney(item.Amount);
        }
        return map;
    }

    async Task ReplaceSalaryLinesAsync(EmployeeSalary salary, IReadOnlyList<EmployeeSalaryLineDto> lines, CancellationToken cancellationToken)
    {
        var wanted = lines.Where(row => row.ComponentId != Guid.Empty).ToList();
        var ids = wanted.Select(row => row.ComponentId).Distinct().ToList();
        var components = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == salary.CompanyId && !row.IsDeleted && ids.Contains(row.PublicId))
            .Select(row => new { row.Id, row.PublicId })
            .ToListAsync(cancellationToken);
        if (components.Count != ids.Count) throw new InvalidOperationException("One or more components are outside this organization.");
        var componentIds = components.ToDictionary(row => row.PublicId, row => row.Id);
        var existing = await db.EmployeeSalaryComponents.IgnoreQueryFilters()
            .Where(row => row.EmployeeSalaryId == salary.Id && row.CompanyId == salary.CompanyId)
            .ToListAsync(cancellationToken);
        var keep = new HashSet<long>();
        foreach (var line in wanted)
        {
            var componentId = componentIds[line.ComponentId];
            keep.Add(componentId);
            var stored = existing.FirstOrDefault(item => item.PayrollComponentId == componentId);
            if (stored is null)
            {
                db.EmployeeSalaryComponents.Add(new EmployeeSalaryComponent
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = salary.CompanyId,
                    EmployeeSalaryId = salary.Id,
                    PayrollComponentId = componentId,
                    EncryptedAmount = MoneyText(line.Amount),
                    IsManualOverride = line.IsManualOverride,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
                continue;
            }
            stored.IsDeleted = false;
            stored.DeletedDate = null;
            stored.DeletedBy = null;
            stored.EncryptedAmount = MoneyText(line.Amount);
            stored.IsManualOverride = line.IsManualOverride;
            stored.ModifiedDate = DateTime.UtcNow;
            stored.ModifiedBy = currentUser.UserId;
        }
        foreach (var stored in existing.Where(item => !item.IsDeleted && !keep.Contains(item.PayrollComponentId)))
        {
            stored.IsDeleted = true;
            stored.DeletedDate = DateTime.UtcNow;
            stored.DeletedBy = currentUser.UserId;
        }
    }

    async Task<SalaryPerson> EmployeeSheetAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var scope = await CompanyScopeAsync(cancellationToken);
        var row = await db.Employees.AsNoTracking()
            .Where(item => item.PublicId == publicId && scope.Contains(item.CompanyId) && !item.IsDeleted)
            .Select(item => new { item.Id, item.PublicId, item.CompanyId, item.EmployeeCode, item.FirstName, item.LastName, item.DepartmentId, item.DesignationId, item.IsActive })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Employee not found.");
        Guid? departmentId = null;
        string? departmentName = null;
        if (row.DepartmentId is long departmentPk)
        {
            var department = await db.Departments.AsNoTracking()
                .Where(item => item.Id == departmentPk && item.CompanyId == row.CompanyId && !item.IsDeleted)
                .Select(item => new { item.PublicId, item.Name })
                .FirstOrDefaultAsync(cancellationToken);
            departmentId = department?.PublicId;
            departmentName = department?.Name;
        }
        string? designation = null;
        if (row.DesignationId is long designationPk)
        {
            designation = await db.Designations.AsNoTracking()
                .Where(item => item.Id == designationPk && item.CompanyId == row.CompanyId && !item.IsDeleted)
                .Select(item => item.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }
        return new SalaryPerson(row.Id, row.PublicId, row.CompanyId, row.EmployeeCode, Name(row.FirstName, row.LastName), departmentId, departmentName, designation, row.IsActive);
    }

    sealed record SalaryPerson(
        long Id,
        Guid PublicId,
        long CompanyId,
        string Code,
        string Name,
        Guid? DepartmentId,
        string? DepartmentName,
        string? DesignationName,
        bool IsActive);

    async Task<IReadOnlyList<long>> CompanyScopeAsync(CancellationToken cancellationToken)
    {
        if (!currentUser.IsSystemAdmin)
            return [RequireCompany()];
        var ids = await db.Companies.AsNoTracking()
            .Where(row => row.IsActive)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        return ids.Count > 0 ? ids : [RequireCompany()];
    }

    static string MoneyText(decimal amount) => RoundMoney(amount).ToString("0.00", CultureInfo.InvariantCulture);
    static decimal RoundMoney(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    void RequireWrite()
    {
        if (!PeoplePayrollRules.CanWrite(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            throw new InvalidOperationException("You cannot change payroll setup.");
    }

    void RequireApprove()
    {
        if (!PeoplePayrollRules.CanApprove(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            throw new InvalidOperationException("You cannot approve this adjustment.");
    }

    long RequireCompany() => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
}
