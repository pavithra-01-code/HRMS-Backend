using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Organization;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Organization;

public sealed class OrganizationMasterService(HrmsDbContext db, ICurrentUserService currentUser) : IOrganizationMasterService
{
    static readonly string[] Currencies = ["INR", "USD", "AED", "LKR", "EUR", "GBP"];
    static readonly string[] TimeZones = ["India Standard Time", "UTC", "Asia/Kolkata", "Asia/Dubai", "Asia/Singapore"];
    static readonly string[] Months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    static readonly string[] LeadTitles = ["Manager", "Lead", "System Administrator"];

    public async Task<OrgLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companies = await db.Companies.AsNoTracking()
            .OrderBy(row => row.Code)
            .Select(row => new OrgLookupDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        return new OrgLookupsDto(companies, Currencies, TimeZones, Months);
    }

    public async Task<PagedResult<CompanyProfileDto>> SearchCompaniesAsync(OrgListFilter request, CancellationToken cancellationToken)
    {
        var query = db.Companies.AsNoTracking();
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term) || (row.City ?? "").Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.Code)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return PagedResult<CompanyProfileDto>.Create(page.Select(MapCompany).ToList(), total, request.PageNumber, request.PageSize);
    }

    public async Task<CompanyProfileDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken) =>
        MapCompany(await RequireCompanyAsync(id, cancellationToken));

    public async Task<CompanyProfileDto> SaveCompanyAsync(Guid? id, SaveCompanyProfileDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null);
        var code = Required(dto.Code, "Company code").ToUpperInvariant();
        var name = Required(dto.Name, "Company name");
        if (code.Length > 30) throw new InvalidOperationException("Company code cannot exceed 30 characters.");
        if (dto.FiscalYearStartMonth is < 1 or > 12) throw new InvalidOperationException("Fiscal year start month must be between 1 and 12.");
        if (!Currencies.Contains(dto.CurrencyCode)) throw new InvalidOperationException("Currency is not allowed.");

        var duplicate = await db.Companies.AnyAsync(row => row.Code == code && (id == null || row.PublicId != id), cancellationToken);
        if (duplicate) throw new InvalidOperationException("A company with this code already exists.");

        Company row;
        if (id is Guid publicId)
        {
            row = await RequireCompanyTrackedAsync(publicId, cancellationToken);
        }
        else
        {
            row = new Company { PublicId = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Companies.Add(row);
        }

        row.Code = code;
        row.Name = name;
        row.LegalName = Blank(dto.LegalName);
        row.RegistrationNo = Blank(dto.RegistrationNo);
        row.TaxNo = Blank(dto.TaxNo);
        row.Email = Blank(dto.Email);
        row.Phone = Blank(dto.Phone);
        row.Website = Blank(dto.Website);
        row.AddressLine1 = Blank(dto.AddressLine1);
        row.AddressLine2 = Blank(dto.AddressLine2);
        row.City = Blank(dto.City);
        row.State = Blank(dto.State);
        row.PostalCode = Blank(dto.PostalCode);
        row.Country = Blank(dto.Country);
        row.TimeZoneId = string.IsNullOrWhiteSpace(dto.TimeZoneId) ? "India Standard Time" : dto.TimeZoneId.Trim();
        row.CurrencyCode = dto.CurrencyCode.Trim().ToUpperInvariant();
        row.FiscalYearStartMonth = (byte)dto.FiscalYearStartMonth;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapCompany(row);
    }

    public async Task DeleteCompanyAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete();
        var row = await RequireCompanyTrackedAsync(id, cancellationToken);
        if (row.Id == currentUser.CompanyId)
            throw new InvalidOperationException("The signed-in company cannot be deleted.");
        if (await db.Employees.AnyAsync(item => item.CompanyId == row.Id, cancellationToken))
            throw new InvalidOperationException("Company still has employees.");
        SoftDelete(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<DepartmentRowDto>> SearchDepartmentsAsync(OrgListFilter request, CancellationToken cancellationToken)
    {
        var companyPk = await CompanyPkOrNullAsync(request.CompanyId, cancellationToken);
        var query =
            from department in db.Departments.AsNoTracking()
            join company in db.Companies.AsNoTracking() on department.CompanyId equals company.Id
            select new { department, company };
        if (companyPk is long id) query = query.Where(row => row.department.CompanyId == id);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.department.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.department.Name.Contains(term) || (row.department.Code ?? "").Contains(term) || row.company.Name.Contains(term) || row.company.Code.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.company.Code).ThenBy(row => row.department.Name)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.Select(row => MapDepartment(row.department, row.company)).ToList();
        return PagedResult<DepartmentRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<DepartmentRowDto> GetDepartmentAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await (
            from department in db.Departments.AsNoTracking()
            join company in db.Companies.AsNoTracking() on department.CompanyId equals company.Id
            where department.PublicId == id
            select new { department, company }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found.");
        return MapDepartment(row.department, row.company);
    }

    public async Task<DepartmentRowDto> SaveDepartmentAsync(Guid? id, SaveDepartmentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null);
        var name = Required(dto.Name, "Department name");
        var company = await RequireCompanyTrackedAsync(dto.CompanyId, cancellationToken);
        var duplicate = await db.Departments.AnyAsync(row => row.CompanyId == company.Id && row.Name == name && (id == null || row.PublicId != id), cancellationToken);
        if (duplicate) throw new InvalidOperationException("A department with this name already exists for the organization.");

        Department row;
        if (id is Guid publicId)
            row = await db.Departments.FirstOrDefaultAsync(item => item.PublicId == publicId, cancellationToken) ?? throw new KeyNotFoundException("Department was not found.");
        else
        {
            row = new Department { PublicId = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Departments.Add(row);
        }

        row.CompanyId = company.Id;
        row.Name = name;
        row.Code = await UniqueCodeAsync(company.Id, string.IsNullOrWhiteSpace(dto.Code) ? CodeFrom(name) : dto.Code.Trim().ToUpperInvariant(), id, cancellationToken);
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapDepartment(row, company);
    }

    public async Task DeleteDepartmentAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete();
        var row = await db.Departments.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found.");
        if (await db.Employees.AnyAsync(item => item.DepartmentId == row.Id, cancellationToken))
            throw new InvalidOperationException("Department is assigned to employees.");
        SoftDelete(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<DesignationRowDto>> SearchDesignationsAsync(OrgListFilter request, CancellationToken cancellationToken)
    {
        var companyPk = await CompanyPkOrNullAsync(request.CompanyId, cancellationToken);
        var query =
            from designation in db.Designations.AsNoTracking()
            join company in db.Companies.AsNoTracking() on designation.CompanyId equals company.Id
            select new { designation, company };
        if (companyPk is long id) query = query.Where(row => row.designation.CompanyId == id);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.designation.IsActive == active);
        if (bool.TryParse(request.IsLead, out var lead)) query = query.Where(row => row.designation.IsLead == lead);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.designation.Name.Contains(term) || row.company.Name.Contains(term) || row.company.Code.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.designation.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.Select(row => MapDesignation(row.designation, row.company)).ToList();
        return PagedResult<DesignationRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<DesignationRowDto> GetDesignationAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await (
            from designation in db.Designations.AsNoTracking()
            join company in db.Companies.AsNoTracking() on designation.CompanyId equals company.Id
            where designation.PublicId == id
            select new { designation, company }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Designation was not found.");
        return MapDesignation(row.designation, row.company);
    }

    public async Task<DesignationRowDto> SaveDesignationAsync(Guid? id, SaveDesignationDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null);
        var name = Required(dto.Name, "Designation");
        var companyId = dto.CompanyId is Guid selected && selected != Guid.Empty ? selected : await CurrentCompanyPublicIdAsync(cancellationToken);
        var company = await RequireCompanyTrackedAsync(companyId, cancellationToken);
        var duplicate = await db.Designations.AnyAsync(row => row.CompanyId == company.Id && row.Name == name && (id == null || row.PublicId != id), cancellationToken);
        if (duplicate) throw new InvalidOperationException("A designation with this name already exists for the organization.");

        Designation row;
        if (id is Guid publicId)
            row = await db.Designations.FirstOrDefaultAsync(item => item.PublicId == publicId, cancellationToken) ?? throw new KeyNotFoundException("Designation was not found.");
        else
        {
            row = new Designation { PublicId = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Designations.Add(row);
        }

        row.CompanyId = company.Id;
        row.Name = name;
        row.Code = Blank(dto.Code)?.ToUpperInvariant();
        row.IsLead = dto.IsLead || LeadTitles.Contains(name);
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapDesignation(row, company);
    }

    public async Task DeleteDesignationAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete();
        var row = await db.Designations.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Designation was not found.");
        if (await db.Employees.AnyAsync(item => item.DesignationId == row.Id, cancellationToken))
            throw new InvalidOperationException("Designation is assigned to employees.");
        SoftDelete(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<string> UniqueCodeAsync(long companyId, string code, Guid? except, CancellationToken cancellationToken)
    {
        var candidate = code.Length <= 30 ? code : code[..30];
        var suffix = 1;
        while (await db.Departments.AnyAsync(row => row.CompanyId == companyId && row.Code == candidate && (except == null || row.PublicId != except), cancellationToken))
        {
            suffix++;
            var tail = suffix.ToString();
            candidate = (code.Length + tail.Length <= 30 ? code : code[..(30 - tail.Length)]) + tail;
        }
        return candidate;
    }

    async Task<long?> CompanyPkOrNullAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        if (publicId is not Guid id || id == Guid.Empty) return null;
        return await db.Companies.AsNoTracking().Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Organization was not found.");
    }

    async Task<Guid> CurrentCompanyPublicIdAsync(CancellationToken cancellationToken)
    {
        var id = currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");
        return await db.Companies.AsNoTracking().Where(row => row.Id == id).Select(row => row.PublicId).FirstAsync(cancellationToken);
    }

    async Task<Company> RequireCompanyAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
        ?? throw new KeyNotFoundException("Company was not found.");

    async Task<Company> RequireCompanyTrackedAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Companies.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
        ?? throw new KeyNotFoundException("Company was not found.");

    public async Task<PagedResult<BranchRowDto>> SearchBranchesAsync(OrgListFilter request, CancellationToken cancellationToken)
    {
        var companyPk = await CompanyPkOrNullAsync(request.CompanyId, cancellationToken)
            ?? currentUser.CompanyId;
        var query =
            from branch in db.Branches.AsNoTracking()
            join company in db.Companies.AsNoTracking() on branch.CompanyId equals company.Id
            select new { branch, company };
        if (companyPk is long id) query = query.Where(row => row.branch.CompanyId == id);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.branch.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row =>
                row.branch.Name.Contains(term)
                || (row.branch.Code ?? "").Contains(term)
                || (row.branch.City ?? "").Contains(term)
                || row.company.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.branch.Name)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return PagedResult<BranchRowDto>.Create(page.Select(row => MapBranch(row.branch, row.company)).ToList(), total, request.PageNumber, request.PageSize);
    }

    public async Task<BranchRowDto> GetBranchAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await (
            from branch in db.Branches.AsNoTracking()
            join company in db.Companies.AsNoTracking() on branch.CompanyId equals company.Id
            where branch.PublicId == id
            select new { branch, company }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Location was not found.");
        return MapBranch(row.branch, row.company);
    }

    public async Task<BranchRowDto> SaveBranchAsync(Guid? id, SaveBranchDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null);
        var name = Required(dto.Name, "Location name");
        var companyPublicId = dto.CompanyId is Guid cid && cid != Guid.Empty
            ? cid
            : await CurrentCompanyPublicIdAsync(cancellationToken);
        var company = await RequireCompanyTrackedAsync(companyPublicId, cancellationToken);
        var code = string.IsNullOrWhiteSpace(dto.Code) ? CodeFrom(name) : dto.Code.Trim().ToUpperInvariant();
        var duplicate = await db.Branches.AnyAsync(
            row => row.CompanyId == company.Id && row.Code == code && (id == null || row.PublicId != id),
            cancellationToken);
        if (duplicate) throw new InvalidOperationException("A location with this code already exists for the organization.");

        Branch row;
        if (id is Guid publicId)
            row = await db.Branches.FirstOrDefaultAsync(item => item.PublicId == publicId, cancellationToken)
                ?? throw new KeyNotFoundException("Location was not found.");
        else
        {
            row = new Branch { PublicId = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Branches.Add(row);
        }

        row.CompanyId = company.Id;
        row.Name = name;
        row.Code = code.Length <= 30 ? code : code[..30];
        row.AddressLine1 = Blank(dto.AddressLine1);
        row.AddressLine2 = Blank(dto.AddressLine2);
        row.City = Blank(dto.City);
        row.State = Blank(dto.State);
        row.PostalCode = Blank(dto.PostalCode);
        row.Country = Blank(dto.Country);
        row.TimeZoneId = Blank(dto.TimeZoneId) ?? "India Standard Time";
        row.Latitude = dto.Latitude;
        row.Longitude = dto.Longitude;
        row.IsHeadOffice = dto.IsHeadOffice;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapBranch(row, company);
    }

    public async Task DeleteBranchAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete();
        var row = await db.Branches.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Location was not found.");
        if (await db.Employees.AnyAsync(item => item.BranchId == row.Id, cancellationToken))
            throw new InvalidOperationException("Location is assigned to employees and cannot be deleted. Deactivate it instead.");
        SoftDelete(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    void SoftDelete(Company row) => MarkDeleted(row);
    void SoftDelete(Department row) => MarkDeleted(row);
    void SoftDelete(Designation row) => MarkDeleted(row);
    void SoftDelete(Branch row) => MarkDeleted(row);

    void MarkDeleted(dynamic row)
    {
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
    }

    void RequireWrite(bool create)
    {
        var permission = create ? Permissions.Organization.Create : Permissions.Organization.Edit;
        if (!currentUser.IsSystemAdmin && !currentUser.Permissions.Contains(permission) && !currentUser.Permissions.Contains(Permissions.Settings.Edit))
            throw new InvalidOperationException("You cannot change organization records.");
    }

    void RequireDelete()
    {
        if (!currentUser.IsSystemAdmin && !currentUser.Permissions.Contains(Permissions.Organization.Delete) && !currentUser.Permissions.Contains(Permissions.Settings.Delete))
            throw new InvalidOperationException("You cannot delete organization records.");
    }

    static CompanyProfileDto MapCompany(Company row) => new(
        row.PublicId, row.Code, row.Name, row.LegalName, row.RegistrationNo, row.TaxNo, row.Email, row.Phone, row.Website,
        row.AddressLine1, row.AddressLine2, row.City, row.State, row.PostalCode, row.Country, row.TimeZoneId, row.CurrencyCode,
        row.FiscalYearStartMonth, row.IsActive, row.CreatedDate);

    static DepartmentRowDto MapDepartment(Department row, Company company) => new(
        row.PublicId, company.PublicId, company.Code, company.Name, row.Code, row.Name, row.IsActive, row.CreatedDate);

    static DesignationRowDto MapDesignation(Designation row, Company company) => new(
        row.PublicId, company.PublicId, company.Code, company.Name, row.Code, row.Name, row.IsLead, row.IsActive, row.CreatedDate);

    static BranchRowDto MapBranch(Branch row, Company company) => new(
        row.PublicId,
        company.PublicId,
        company.Code,
        company.Name,
        row.Code,
        row.Name,
        row.AddressLine1,
        row.AddressLine2,
        row.City,
        row.State,
        row.PostalCode,
        row.Country,
        row.TimeZoneId,
        row.Latitude,
        row.Longitude,
        row.IsHeadOffice,
        row.IsActive,
        row.CreatedDate);

    static bool? ActiveOf(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null : status.Equals("Active", StringComparison.OrdinalIgnoreCase) ? true : status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? false : null;

    static string Required(string? value, string label)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0) throw new InvalidOperationException($"{label} is required.");
        return text;
    }

    static string? Blank(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    static string CodeFrom(string name)
    {
        var letters = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (letters.Length == 0) return "DEPT";
        return letters.Length <= 6 ? letters : letters[..6];
    }
}
