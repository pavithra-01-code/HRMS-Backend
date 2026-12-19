using System.Security.Cryptography;
using System.Text;
using Hrms.DBContext;
using Hrms.Entities;
using AttRow = Hrms.Entities.Attendance;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.Induction;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Inserts the ESS sample rows into existing uatHRMS tables only. Idempotent by PublicId / business key.
/// </summary>
public sealed partial class DemoDataSeeder(HrmsDbContext db, ILogger logger)
{
    static readonly Guid AbsId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    static readonly Guid AcspId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    static readonly Guid AitId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    static readonly Guid AtId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    static readonly Guid FsId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    static readonly Guid NcnId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    static readonly Guid LocalAdminId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
    static readonly Guid PriyaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0002");
    static readonly Guid RahulId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0003");
    static readonly Guid AnanyaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0004");
    static readonly Guid KarthikId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0005");
    static readonly Guid MeeraId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0006");
    static readonly Guid JosephId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0007");
    static readonly Guid DivyaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0008");
    static readonly Guid FarhanId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0009");
    static readonly Guid SnehaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0010");
    static readonly Guid ArunId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0011");
    static readonly Guid LakshmiId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0012");
    static readonly Guid CasualId = Guid.Parse("b1111111-1111-1111-1111-111111111111");
    static readonly Guid EarnedId = Guid.Parse("b2222222-2222-2222-2222-222222222222");
    static readonly Guid SickId = Guid.Parse("b3333333-3333-3333-3333-333333333333");
    static readonly Guid OptionalId = Guid.Parse("b4444444-4444-4444-4444-444444444444");
    static readonly Guid GeneralShiftId = Guid.Parse("51111111-1111-1111-1111-111111111111");

    static readonly (Guid Id, string Code, string Name)[] Companies =
    [
        (AbsId, "ABS", "Aetram Business Solutions"),
        (AcspId, "ACSP", "Aetram Corporate Services Provider"),
        (AitId, "AIT", "Aetram Infotech"),
        (AtId, "AT", "Aetram Trades"),
        (FsId, "FS", "Finserv"),
        (NcnId, "NCN", "New Company Name")
    ];

    static readonly (Guid AbsPublicId, string Name)[] Departments =
    [
        (Guid.Parse("d1111111-1111-1111-1111-111111111111"), "Finance"),
        (Guid.Parse("d2222222-2222-2222-2222-222222222222"), "Operations"),
        (Guid.Parse("d3333333-3333-3333-3333-333333333333"), "Engineering"),
        (Guid.Parse("d4444444-4444-4444-4444-444444444444"), "Sales"),
        (Guid.Parse("d5555555-5555-5555-5555-555555555555"), "Compliance"),
        (Guid.Parse("d6666666-6666-6666-6666-666666666666"), "HR")
    ];

    static readonly (Guid AbsPublicId, string Name)[] Designations =
    [
        (Guid.Parse("e1111111-1111-1111-1111-111111111111"), "System Administrator"),
        (Guid.Parse("e2222222-2222-2222-2222-222222222222"), "Analyst"),
        (Guid.Parse("e3333333-3333-3333-3333-333333333333"), "Manager"),
        (Guid.Parse("e4444444-4444-4444-4444-444444444444"), "Developer"),
        (Guid.Parse("e5555555-5555-5555-5555-555555555555"), "Executive"),
        (Guid.Parse("e6666666-6666-6666-6666-666666666666"), "Officer"),
        (Guid.Parse("e7777777-7777-7777-7777-777777777777"), "Coordinator"),
        (Guid.Parse("e8888888-8888-8888-8888-888888888888"), "Intern"),
        (Guid.Parse("e9999999-9999-9999-9999-999999999999"), "Lead"),
        (Guid.Parse("eaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "Associate"),
        (Guid.Parse("ebbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "Software Engineer"),
        (Guid.Parse("eccccccc-cccc-cccc-cccc-cccccccccccc"), "Senior Software Engineer"),
        (Guid.Parse("eddddddd-dddd-dddd-dddd-dddddddddddd"), "QA Engineer"),
        (Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), "DevOps Engineer"),
        (Guid.Parse("efffffff-ffff-ffff-ffff-ffffffffffff"), "Product Manager"),
        (Guid.Parse("e1010101-1010-1010-1010-101010101010"), "Business Analyst"),
        (Guid.Parse("e1212121-1212-1212-1212-121212121212"), "HR Business Partner"),
        (Guid.Parse("e1313131-1313-1313-1313-131313131313"), "Talent Acquisition Specialist"),
        (Guid.Parse("e1414141-1414-1414-1414-141414141414"), "UX Designer"),
        (Guid.Parse("e1515151-1515-1515-1515-151515151515"), "Data Analyst"),
        (Guid.Parse("e1616161-1616-1616-1616-161616161616"), "Finance Manager"),
        (Guid.Parse("e1717171-1717-1717-1717-171717171717"), "Technical Architect"),
        (Guid.Parse("e1818181-1818-1818-1818-181818181818"), "Frontend Developer"),
        (Guid.Parse("e1919191-1919-1919-1919-191919191919"), "Backend Developer")
    ];

    static readonly (Guid AbsPublicId, string Name, string Country, bool Remote)[] Places =
    [
        (Guid.Parse("f1111111-1111-1111-1111-111111111111"), "Chennai", "India", false),
        (Guid.Parse("f2222222-2222-2222-2222-222222222222"), "Mumbai", "India", false),
        (Guid.Parse("f3333333-3333-3333-3333-333333333333"), "Bengaluru", "India", false),
        (Guid.Parse("f4444444-4444-4444-4444-444444444444"), "Hyderabad", "India", false),
        (Guid.Parse("f5555555-5555-5555-5555-555555555555"), "Kochi", "India", false),
        (Guid.Parse("f6666666-6666-6666-6666-666666666666"), "Dubai", "UAE", false),
        (Guid.Parse("f7777777-7777-7777-7777-777777777777"), "Singapore", "Singapore", false),
        (Guid.Parse("f8888888-8888-8888-8888-888888888888"), "Remote", "India", true)
    ];

    static readonly (Guid AbsPublicId, string Code, string Name, TimeOnly Start, TimeOnly End)[] Shifts =
    [
        (GeneralShiftId, "GEN", "General", new TimeOnly(9, 15), new TimeOnly(18, 15)),
        (Guid.Parse("52222222-2222-2222-2222-222222222222"), "MOR", "Morning", new TimeOnly(8, 0), new TimeOnly(16, 0)),
        (Guid.Parse("53333333-3333-3333-3333-333333333333"), "NGT", "Night", new TimeOnly(20, 0), new TimeOnly(5, 0))
    ];

    public async Task SeedAsync(User admin, CancellationToken cancellationToken)
    {
        var existingAdmin = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == LocalAdminId, cancellationToken);
        var absExisting = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        if (absExisting is null)
        {
            // Bootstrapped tenants (e.g. AETRAM) keep their own company; seed ATS masters + pipeline only.
            await EnsureAtsDemoAsync(cancellationToken);
            logger.LogInformation("ATS demo rows ensured for existing non-ABS tenant(s) for {Email}.", admin.Email);
            return;
        }
        if (existingAdmin is not null && absExisting is not null)
        {
            if (admin.CompanyId != absExisting.Id || admin.EmployeeId != existingAdmin.Id)
            {
                admin.CompanyId = absExisting.Id;
                admin.EmployeeId = existingAdmin.Id;
                await db.SaveChangesAsync(cancellationToken);
            }
            if (await db.Payslips.IgnoreQueryFilters().AnyAsync(row => row.PublicId == Guid.Parse("c1111111-1111-1111-1111-111111111101"), cancellationToken))
            {
                await EnsureInductionAsync(absExisting, existingAdmin, admin.Id, cancellationToken);
                var priyaExisting = await db.Employees.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(row => row.PublicId == PriyaId, cancellationToken);
                var divyaExisting = await db.Employees.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(row => row.PublicId == DivyaId, cancellationToken);
                await EnsureAssetsAsync(absExisting, existingAdmin, priyaExisting, admin.Id, cancellationToken);
                await EnsureTeamApprovalsAsync(absExisting, existingAdmin, priyaExisting, divyaExisting, cancellationToken);
                await EnsureOrgChartAsync(cancellationToken);
                await EnsureOnboardingAsync(cancellationToken);
                await EnsureDirectoryInsightsAsync(cancellationToken);
                await EnsurePeopleOffboardingAsync(cancellationToken);
                await EnsureCandidateOnboardingAsync(cancellationToken);
                await EnsurePeopleInductionAsync(cancellationToken);
                await EnsureTimeOperationsAsync(absExisting, cancellationToken);
                await EnsurePeoplePayrollAsync(absExisting, cancellationToken);
                await EnsurePayrollCompensationAsync(absExisting, cancellationToken);
                await EnsureOrganizationDetailsAsync(cancellationToken);
                await EnsureTimeMastersAsync(absExisting, cancellationToken);
                await EnsureAccessAccountsAsync(absExisting, admin, cancellationToken);
                await EnsureWorkspaceAsync(absExisting, admin, cancellationToken);
                await EnsureAtsDemoAsync(cancellationToken);
                logger.LogInformation("Demo rows are present in existing uatHRMS tables for {Email}.", admin.Email);
                return;
            }
        }

        foreach (var company in Companies)
            await EnsureCompanyAsync(company.Id, company.Code, company.Name, cancellationToken);

        var companies = await db.Companies.IgnoreQueryFilters()
            .Where(row => Companies.Select(item => item.Code).Contains(row.Code) && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var companyByCode = companies.ToDictionary(row => row.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var company in companies)
            await EnsureOrgUnitsAsync(company, cancellationToken);

        var abs = companyByCode["ABS"];
        var people = People();
        Employee? localAdmin = null;
        foreach (var person in people)
        {
            var company = companyByCode[person.OrgCode];
            var employee = await EnsureEmployeeAsync(company, person, cancellationToken);
            if (person.PublicId == LocalAdminId)
                localAdmin = employee;
        }

        if (localAdmin is null)
            throw new InvalidOperationException("Local Admin employee was not created.");

        var priya = await db.Employees.IgnoreQueryFilters().FirstAsync(row => row.PublicId == PriyaId, cancellationToken);
        var divya = await db.Employees.IgnoreQueryFilters().FirstAsync(row => row.PublicId == DivyaId, cancellationToken);
        priya.ReportingManagerId = localAdmin.Id;
        divya.ReportingManagerId = localAdmin.Id;

        if (admin.CompanyId != abs.Id || admin.EmployeeId != localAdmin.Id)
        {
            admin.CompanyId = abs.Id;
            admin.EmployeeId = localAdmin.Id;
        }

        await db.SaveChangesAsync(cancellationToken);

        await EnsureAbsCatalogAsync(abs, localAdmin, priya, cancellationToken);
        await EnsureAttendanceAsync(abs, localAdmin, priya, divya, cancellationToken);
        await EnsurePayslipsAsync(abs, localAdmin, cancellationToken);
        await EnsureInductionAsync(abs, localAdmin, admin.Id, cancellationToken);
        await EnsureAssetsAsync(abs, localAdmin, priya, admin.Id, cancellationToken);
        await EnsureTeamApprovalsAsync(abs, localAdmin, priya, divya, cancellationToken);
        await EnsureOrgChartAsync(cancellationToken);
        await EnsureOnboardingAsync(cancellationToken);
        await EnsureDirectoryInsightsAsync(cancellationToken);
        await EnsurePeopleOffboardingAsync(cancellationToken);
        await EnsureCandidateOnboardingAsync(cancellationToken);
        await EnsurePeopleInductionAsync(cancellationToken);
        await EnsureTimeOperationsAsync(abs, cancellationToken);
        await EnsurePeoplePayrollAsync(abs, cancellationToken);
        await EnsurePayrollCompensationAsync(abs, cancellationToken);
        await EnsureOrganizationDetailsAsync(cancellationToken);
        await EnsureTimeMastersAsync(abs, cancellationToken);
        await EnsureAccessAccountsAsync(abs, admin, cancellationToken);
        await EnsureWorkspaceAsync(abs, admin, cancellationToken);
        await EnsureAtsDemoAsync(cancellationToken);
        logger.LogInformation("Demo rows are present in existing uatHRMS tables for {Email}.", admin.Email);
    }

    async Task EnsureCompanyAsync(Guid publicId, string code, string name, CancellationToken cancellationToken)
    {
        var row = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Code == code && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            db.Companies.Add(new Company
            {
                PublicId = publicId,
                Code = code,
                Name = name,
                LegalName = name,
                TimeZoneId = "India Standard Time",
                CurrencyCode = "INR",
                FiscalYearStartMonth = 4,
                City = "Chennai",
                Country = "India",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (row.PublicId != publicId) row.PublicId = publicId;
        row.Name = name;
        row.IsActive = true;
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureOrganizationDetailsAsync(CancellationToken cancellationToken)
    {
        var companies = await db.Companies.IgnoreQueryFilters().Where(row => !row.IsDeleted && row.RegistrationNo == null).ToListAsync(cancellationToken);
        foreach (var company in companies)
        {
            company.LegalName ??= company.Name;
            company.RegistrationNo = $"U72900TN{company.Code}PTC1000";
            company.TaxNo ??= $"33{company.Code}0000A1Z5";
            company.Email ??= $"hr@{company.Code.ToLowerInvariant()}.example";
            company.Phone ??= "+91 44 4000 1000";
            company.Website ??= $"https://{company.Code.ToLowerInvariant()}.example";
            company.AddressLine1 ??= "12 Cathedral Road";
            company.City ??= "Chennai";
            company.State ??= "Tamil Nadu";
            company.PostalCode ??= "600086";
            company.Country ??= "India";
            if (string.IsNullOrWhiteSpace(company.TimeZoneId)) company.TimeZoneId = "India Standard Time";
            if (string.IsNullOrWhiteSpace(company.CurrencyCode)) company.CurrencyCode = "INR";
            if (company.FiscalYearStartMonth is < 1 or > 12) company.FiscalYearStartMonth = 4;
        }

        var leadNames = new[] { "Manager", "Lead", "System Administrator", "Product Manager", "Technical Architect", "Finance Manager" };
        var leads = await db.Designations.IgnoreQueryFilters()
            .Where(row => !row.IsDeleted && !row.IsLead && leadNames.Contains(row.Name))
            .ToListAsync(cancellationToken);
        foreach (var lead in leads)
            lead.IsLead = true;

        if (companies.Count > 0 || leads.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureOrgUnitsAsync(Company company, CancellationToken cancellationToken)
    {
        var isAbs = company.Code == "ABS";
        foreach (var department in Departments)
        {
            var publicId = isAbs ? department.AbsPublicId : Stable($"{company.Code}:dept:{department.Name}");
            if (!await db.Departments.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == company.Id && row.Name == department.Name && !row.IsDeleted, cancellationToken))
            {
                db.Departments.Add(new Department
                {
                    PublicId = publicId,
                    CompanyId = company.Id,
                    Code = department.Name[..Math.Min(3, department.Name.Length)].ToUpperInvariant(),
                    Name = department.Name,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        foreach (var designation in Designations)
        {
            if (!await db.Designations.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == company.Id && row.Name == designation.Name && !row.IsDeleted, cancellationToken))
            {
                db.Designations.Add(new Designation
                {
                    PublicId = isAbs ? designation.AbsPublicId : Stable($"{company.Code}:desig:{designation.Name}"),
                    CompanyId = company.Id,
                    Name = designation.Name,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        foreach (var place in Places)
        {
            if (!await db.Branches.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == company.Id && row.Name == place.Name && !row.IsDeleted, cancellationToken))
            {
                db.Branches.Add(new Branch
                {
                    PublicId = isAbs ? place.AbsPublicId : Stable($"{company.Code}:branch:{place.Name}"),
                    CompanyId = company.Id,
                    Code = place.Name[..Math.Min(6, place.Name.Length)].ToUpperInvariant(),
                    Name = place.Name,
                    City = place.Remote ? "Chennai" : place.Name,
                    Country = place.Country,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        foreach (var shift in Shifts)
        {
            if (!await db.Shifts.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == company.Id && row.Code == shift.Code && !row.IsDeleted, cancellationToken))
            {
                db.Shifts.Add(new Shift
                {
                    PublicId = isAbs ? shift.AbsPublicId : Stable($"{company.Code}:shift:{shift.Code}"),
                    CompanyId = company.Id,
                    Code = shift.Code,
                    Name = shift.Name,
                    StartTime = shift.Start,
                    EndTime = shift.End,
                    GraceMinutes = 10,
                    BreakMinutes = 45,
                    IsNightShift = shift.Code == "NGT",
                    WeekOffDays = "Saturday,Sunday",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<Employee> EnsureEmployeeAsync(Company company, Person person, CancellationToken cancellationToken)
    {
        var existing = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == person.PublicId, cancellationToken);
        if (existing is not null)
            return existing;

        var departmentId = await db.Departments.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && row.Name == person.Department && !row.IsDeleted)
            .Select(row => row.Id)
            .FirstAsync(cancellationToken);
        var designationId = await db.Designations.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && row.Name == person.Title && !row.IsDeleted)
            .Select(row => row.Id)
            .FirstAsync(cancellationToken);
        var branchId = await db.Branches.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && row.Name == person.Place && !row.IsDeleted)
            .Select(row => row.Id)
            .FirstAsync(cancellationToken);
        var shiftId = await db.Shifts.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && row.Code == "GEN" && !row.IsDeleted)
            .Select(row => row.Id)
            .FirstAsync(cancellationToken);

        var employee = new Employee
        {
            PublicId = person.PublicId,
            CompanyId = company.Id,
            EmployeeCode = person.Code,
            FirstName = person.First,
            LastName = person.Last,
            WorkEmail = person.Email,
            PersonalEmail = person.Email.Equals("admin@localhost", StringComparison.OrdinalIgnoreCase)
                ? "local.admin@aetram.com"
                : person.Email,
            Phone = "9840011122",
            Gender = person.Gender,
            Nationality = "Indian",
            MaritalStatus = "Single",
            DepartmentId = departmentId,
            DesignationId = designationId,
            BranchId = branchId,
            ShiftId = shiftId,
            WorkLocation = person.Place,
            JoinDate = person.Join,
            EmploymentType = person.Type,
            EmploymentStatus = person.Status,
            IsActive = person.Active,
            IsTeamLead = person.Title is "Manager" or "Lead" or "System Administrator",
            CreatedDate = DateTime.UtcNow
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync(cancellationToken);
        return employee;
    }

    async Task EnsureAbsCatalogAsync(Company abs, Employee localAdmin, Employee priya, CancellationToken cancellationToken)
    {
        await EnsureLeaveTypeAsync(abs.Id, CasualId, "CL", "Casual Leave", 9, false, cancellationToken);
        await EnsureLeaveTypeAsync(abs.Id, EarnedId, "EL", "Earned Leave", 12, false, cancellationToken);
        await EnsureLeaveTypeAsync(abs.Id, SickId, "SL", "Sick Leave", 6, true, cancellationToken);
        await EnsureLeaveTypeAsync(abs.Id, OptionalId, "OH", "Optional Holiday", 2, false, cancellationToken);

        var types = await db.LeaveTypes.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var type in types)
        {
            var entitled = type.Code == "CL" ? 9m : type.Code == "EL" ? 12m : type.Code == "OH" ? 2m : 6m;
            var used = type.Code == "CL" || type.Code == "EL" ? 1m : 0m;
            if (!await db.LeaveBalances.IgnoreQueryFilters().AnyAsync(row =>
                    row.EmployeeId == localAdmin.Id && row.LeaveTypeId == type.Id && row.BalanceYear == 2026, cancellationToken))
            {
                db.LeaveBalances.Add(new LeaveBalance
                {
                    PublicId = Stable($"bal:{localAdmin.PublicId}:{type.Code}:2026"),
                    CompanyId = abs.Id,
                    EmployeeId = localAdmin.Id,
                    LeaveTypeId = type.Id,
                    BalanceYear = 2026,
                    EntitledDays = entitled,
                    CarriedForwardDays = 0,
                    UsedDays = used,
                    RemainingDays = entitled - used,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        await EnsureHolidayAsync(abs.Id, new DateOnly(2026, 9, 18), "Vinayagar Chaturthi", false, cancellationToken);
        await EnsureHolidayAsync(abs.Id, new DateOnly(2026, 10, 2), "Gandhi Jayanti (Optional)", true, cancellationToken);
        await EnsureHolidayAsync(abs.Id, new DateOnly(2026, 11, 1), "Diwali (Optional)", true, cancellationToken);
        await EnsureHolidayAsync(abs.Id, new DateOnly(2026, 12, 25), "Christmas (Optional)", true, cancellationToken);

        var casual = types.First(row => row.PublicId == CasualId);
        var earned = types.First(row => row.PublicId == EarnedId);
        var march = await EnsureLeaveRequestAsync(
            Guid.Parse("d1111111-1111-1111-1111-111111111111"),
            abs.Id, localAdmin.Id, casual.Id,
            new DateOnly(2026, 3, 12), new DateOnly(2026, 3, 12),
            "Family function in Chennai.", "Approved", new DateTime(2026, 3, 8, 10, 0, 0, DateTimeKind.Utc),
            cancellationToken);
        await EnsureLeaveRequestAsync(
            Guid.Parse("d2222222-2222-2222-2222-222222222222"),
            abs.Id, localAdmin.Id, casual.Id,
            new DateOnly(2026, 9, 9), new DateOnly(2026, 9, 9),
            "Personal work that cannot be moved.", "Pending", new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc),
            cancellationToken);
        var travel = await EnsureLeaveRequestAsync(
            Guid.Parse("d3333333-3333-3333-3333-333333333333"),
            abs.Id, localAdmin.Id, earned.Id,
            new DateOnly(2026, 8, 10), new DateOnly(2026, 8, 10),
            "Travel for a family commitment.", "Approved", new DateTime(2026, 8, 1, 10, 0, 0, DateTimeKind.Utc),
            cancellationToken);
        if (travel is not null
            && !await db.LeaveHandovers.IgnoreQueryFilters().AnyAsync(row => row.LeaveRequestId == travel.Id, cancellationToken))
        {
            db.LeaveHandovers.Add(new LeaveHandover
            {
                PublicId = Stable($"handover:{travel.PublicId}"),
                CompanyId = abs.Id,
                LeaveRequestId = travel.Id,
                HandoverToEmployeeId = priya.Id,
                Summary = "Priya will cover finance approvals.",
                Status = "Accepted",
                SubmittedDate = new DateTime(2026, 8, 1, 10, 0, 0, DateTimeKind.Utc),
                CreatedDate = DateTime.UtcNow
            });
        }
        _ = march;

        if (!await db.EmployeeAddresses.IgnoreQueryFilters().AnyAsync(row => row.EmployeeId == localAdmin.Id, cancellationToken))
        {
            foreach (var type in new[] { "Present", "Permanent" })
            {
                db.EmployeeAddresses.Add(new EmployeeAddress
                {
                    PublicId = Stable($"addr:{localAdmin.PublicId}:{type}"),
                    CompanyId = abs.Id,
                    EmployeeId = localAdmin.Id,
                    AddressType = type,
                    AddressLine1 = "12 Cathedral Road",
                    City = "Chennai",
                    State = "Tamil Nadu",
                    PostalCode = "600001",
                    Country = "India",
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        localAdmin.DateOfBirth = new DateOnly(1990, 3, 15);
        localAdmin.BloodGroup = "O+";
        localAdmin.FatherOrSpouseName = "R. Admin";

        if (!await db.EmployeeEducations.IgnoreQueryFilters().AnyAsync(row => row.EmployeeId == localAdmin.Id, cancellationToken))
        {
            db.EmployeeEducations.Add(new EmployeeEducation
            {
                PublicId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0002"),
                CompanyId = abs.Id,
                EmployeeId = localAdmin.Id,
                Qualification = "B.Com",
                Institution = "University of Madras",
                FieldOfStudy = "Commerce",
                StartYear = 2008,
                EndYear = 2011,
                GradeOrScore = "First class",
                CreatedDate = DateTime.UtcNow
            });
        }

        if (!await db.EmployeeDependents.IgnoreQueryFilters().AnyAsync(row => row.EmployeeId == localAdmin.Id, cancellationToken))
        {
            db.EmployeeDependents.Add(new EmployeeDependent
            {
                PublicId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001"),
                CompanyId = abs.Id,
                EmployeeId = localAdmin.Id,
                DependentName = "Anita Admin",
                Relationship = "Spouse",
                DateOfBirth = new DateOnly(1992, 7, 8),
                Gender = "Female",
                ContactPhone = "9840011100",
                IsNominee = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        foreach (var role in new (Guid Id, string Name)[]
        {
            (Guid.Parse("a1111111-1111-1111-1111-111111111111"), "Employee"),
            (Guid.Parse("a2222222-2222-2222-2222-222222222222"), "Manager"),
            (Guid.Parse("a3333333-3333-3333-3333-333333333333"), "HR Administrator"),
            (Guid.Parse("a4444444-4444-4444-4444-444444444444"), "System Administrator")
        })
        {
            if (!await db.Roles.IgnoreQueryFilters().AnyAsync(row => row.PublicId == role.Id, cancellationToken))
            {
                db.Roles.Add(new Role
                {
                    PublicId = role.Id,
                    CompanyId = abs.Id,
                    Name = role.Name,
                    NormalizedName = role.Name.ToUpperInvariant(),
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        await EnsureRegularizationAsync(
            Guid.Parse("c1111111-1111-1111-1111-111111111111"), abs.Id, localAdmin.Id,
            new DateOnly(2026, 9, 4), null, "MissingPunch", "Pending",
            "Biometric reader did not record the morning punch.",
            new TimeOnly(9, 15), new TimeOnly(13, 0), cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c2222222-2222-2222-2222-222222222222"), abs.Id, localAdmin.Id,
            new DateOnly(2026, 8, 21), null, "AttendanceCorrection", "Approved",
            "Client visit; checkout was recorded late.",
            new TimeOnly(9, 0), new TimeOnly(18, 30), cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c3333333-3333-3333-3333-333333333333"), abs.Id, localAdmin.Id,
            new DateOnly(2026, 9, 8), null, "OnDuty", "Pending",
            "On site with the Chennai client for the full shift.",
            new TimeOnly(9, 15), new TimeOnly(18, 15), cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c4444444-4444-4444-4444-444444444444"), abs.Id, localAdmin.Id,
            new DateOnly(2026, 9, 22), new DateOnly(2026, 9, 23), "WorkFromHome", "Pending",
            "Working from home for the release window.",
            null, null, cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c5555555-5555-5555-5555-555555555555"), abs.Id, localAdmin.Id,
            new DateOnly(2026, 9, 16), null, "HourlyPermission", "Approved",
            "Personal errand in the afternoon.",
            new TimeOnly(15, 0), new TimeOnly(16, 0), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureAttendanceAsync(Company abs, Employee localAdmin, Employee priya, Employee divya, CancellationToken cancellationToken)
    {
        var shiftId = await db.Shifts.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && row.Code == "GEN")
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var existing = await db.Attendances.IgnoreQueryFilters()
            .Where(row => (row.EmployeeId == localAdmin.Id || row.EmployeeId == priya.Id || row.EmployeeId == divya.Id)
                && row.AttendanceDate.Year == 2026 && !row.IsDeleted)
            .Select(row => new { row.EmployeeId, row.AttendanceDate })
            .ToListAsync(cancellationToken);
        var seen = existing.Select(row => (row.EmployeeId, row.AttendanceDate)).ToHashSet();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var pending = new List<(AttRow Row, int Minutes, DateTime? First, DateTime? Last)>();
        for (var date = new DateOnly(2026, 1, 1); date <= new DateOnly(2026, 12, 31); date = date.AddDays(1))
        {
            AddDay(pending, seen, abs.Id, localAdmin.Id, shiftId, date, today, "admin");
            AddDay(pending, seen, abs.Id, priya.Id, shiftId, date, today, "priya");
            AddDay(pending, seen, abs.Id, divya.Id, shiftId, date, today, "divya");
        }
        if (pending.Count == 0) return;
        db.Attendances.AddRange(pending.Select(item => item.Row));
        await db.SaveChangesAsync(cancellationToken);
        foreach (var item in pending.Where(row => row.First is not null))
        {
            db.AttendanceLogs.Add(new AttendanceLog
            {
                PublicId = Stable($"log:{item.Row.EmployeeId}:{item.Row.AttendanceDate:yyyyMMdd}"),
                CompanyId = abs.Id,
                AttendanceId = item.Row.Id,
                CheckInTime = item.First!.Value,
                CheckOutTime = item.Last,
                CheckInNote = "Biometric",
                WorkedMinutes = item.Minutes,
                CreatedDate = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    static void AddDay(
        List<(AttRow Row, int Minutes, DateTime? First, DateTime? Last)> pending,
        HashSet<(long EmployeeId, DateOnly AttendanceDate)> seen,
        long companyId, long employeeId, long? shiftId, DateOnly date, DateOnly today, string who)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return;
        if (date > today) return;
        if (!seen.Add((employeeId, date))) return;

        string status;
        TimeOnly? checkIn = new TimeOnly(9, 15);
        TimeOnly? checkOut = new TimeOnly(17, 45);
        var minutes = 8 * 60 + (date.Day % 5) * 6;
        var late = 0;
        if (who == "admin" && date.Month == 9 && date.Day == 4)
        {
            status = "Absent";
            checkIn = checkOut = null;
            minutes = 0;
        }
        else if (who == "admin" && date.Month == 9 && date.Day == 9)
        {
            status = "OnLeave";
            checkIn = checkOut = null;
            minutes = 0;
        }
        else if (who == "admin" && date.Month == 9 && date.Day == 18)
        {
            status = "Holiday";
            checkIn = checkOut = null;
            minutes = 0;
        }
        else if (who == "admin" && date.Day == 15)
        {
            status = "Late";
            checkIn = new TimeOnly(10, 22);
            checkOut = new TimeOnly(18, 5);
            minutes = 463;
            late = 67;
        }
        else if (who == "admin" && date == today)
        {
            status = "Present";
            checkIn = new TimeOnly(9, 18);
            checkOut = new TimeOnly(17, 0);
            minutes = 462;
            late = 3;
        }
        else if (who == "priya")
        {
            status = "Present";
            checkIn = new TimeOnly(9, 12);
            checkOut = new TimeOnly(18, 2);
            minutes = 530;
        }
        else if (who == "divya")
        {
            status = "Present";
            checkIn = new TimeOnly(9, 30);
            checkOut = null;
            minutes = 435;
        }
        else status = "Present";

        var first = checkIn is null ? (DateTime?)null : date.ToDateTime(checkIn.Value);
        var last = checkOut is null ? (DateTime?)null : date.ToDateTime(checkOut.Value);
        pending.Add((new AttRow
        {
            PublicId = Stable($"att:{employeeId}:{date:yyyyMMdd}"),
            CompanyId = companyId,
            EmployeeId = employeeId,
            AttendanceDate = date,
            ShiftId = shiftId,
            FirstCheckIn = first,
            LastCheckOut = last,
            Status = status,
            WorkHours = minutes == 0 ? 0 : Math.Round(minutes / 60m, 2),
            LateMinutes = late,
            Source = "Biometric",
            CreatedDate = DateTime.UtcNow
        }, minutes, first, last));
    }

    async Task EnsureInductionAsync(Company abs, Employee localAdmin, long userId, CancellationToken cancellationToken)
    {
        if (await db.InductionChecklists.IgnoreQueryFilters()
            .AnyAsync(row => row.EmployeeId == localAdmin.Id && row.EventType == MyInductionRules.EventNewJoiner && !row.IsDeleted, cancellationToken))
            return;

        var start = localAdmin.JoinDate;
        var checklist = new InductionChecklist
        {
            PublicId = Stable("ind:local-admin:newjoiner"),
            CompanyId = abs.Id,
            ChecklistNumber = "IND-2026-0001",
            EmployeeId = localAdmin.Id,
            OwnerUserId = userId,
            EventType = MyInductionRules.EventNewJoiner,
            StartDate = start,
            DueDate = start.AddDays(90),
            Status = "InProgress",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklists.Add(checklist);
        await db.SaveChangesAsync(cancellationToken);

        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ONB-OFFER", "ONB-CIBIL", "ONB-COMPLIANCE", "ONB-BGV", "ONB-JOIN", "ONB-RECORD",
            "ONB-DOCLINK", "ONB-EMAIL-REQ", "ONB-EMAIL", "ONB-EMAIL-COMM", "ONB-ID-INIT",
            "ONB-BIO-REQ", "ONB-ASSET-REQ", "ONB-NET-REQ", "ONB-DEPT"
        };

        foreach (var item in MyInductionRules.NewJoinerItems())
        {
            var completed = done.Contains(item.ItemCode);
            db.InductionChecklistItems.Add(new InductionChecklistItem
            {
                PublicId = Stable($"ind-item:local-admin:{item.ItemCode}"),
                CompanyId = abs.Id,
                InductionChecklistId = checklist.Id,
                ItemCode = item.ItemCode,
                TaskName = item.TaskName,
                Description = item.Description,
                Stage = item.Stage,
                TaskType = item.TaskType,
                Category = item.Category,
                AssignedRole = item.AssignedRole,
                AssignedToUserId = string.Equals(item.AssignedRole, "Employee", StringComparison.OrdinalIgnoreCase) ? userId : null,
                DueDate = start.AddDays(item.DueOffsetDays),
                SortOrder = item.SortOrder,
                Priority = "Medium",
                Status = completed ? "Completed" : "Pending",
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                VerificationStatus = "NotRequired",
                EvidenceType = item.EvidenceType,
                LinkedModule = item.LinkedModule,
                DueDateBasis = "EmployeeJoiningDate",
                CompletedDate = completed ? DateTime.UtcNow : null,
                CompletedByUserId = completed ? userId : null,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        db.InductionChecklistHistories.Add(new InductionChecklistHistory
        {
            CompanyId = abs.Id,
            InductionChecklistId = checklist.Id,
            Action = "Created",
            NewStatus = "InProgress",
            Remarks = "New joiner program created for Local Admin.",
            ActionByUserId = userId,
            ActorType = "User",
            ActionDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsurePayslipsAsync(Company abs, Employee localAdmin, CancellationToken cancellationToken)
    {
        var slips = new (Guid Id, int Month, decimal Gross, decimal Deduct, decimal Net)[]
        {
            (Guid.Parse("c1111111-1111-1111-1111-111111111101"), 3, 85000, 12500, 72500),
            (Guid.Parse("c1111111-1111-1111-1111-111111111102"), 2, 85000, 11800, 73200),
            (Guid.Parse("c1111111-1111-1111-1111-111111111103"), 1, 82000, 11200, 70800)
        };
        foreach (var slip in slips)
        {
            if (await db.Payslips.IgnoreQueryFilters().AnyAsync(row => row.PublicId == slip.Id, cancellationToken))
                continue;
            var runCode = $"PAY-2026-{slip.Month:00}";
            var run = await db.PayrollRuns.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.CompanyId == abs.Id && row.RunCode == runCode, cancellationToken);
            if (run is null)
            {
                var start = new DateOnly(2026, slip.Month, 1);
                var end = start.AddMonths(1).AddDays(-1);
                run = new PayrollRun
                {
                    PublicId = Stable($"run:{runCode}"),
                    CompanyId = abs.Id,
                    RunCode = runCode,
                    PeriodStart = start,
                    PeriodEnd = end,
                    PayDate = end,
                    CurrencyCode = "INR",
                    Status = "Released",
                    PayrollMonth = slip.Month,
                    PayrollYear = 2026,
                    TotalGross = slip.Gross,
                    TotalDeductions = slip.Deduct,
                    TotalNet = slip.Net,
                    ReleasedDate = end.ToDateTime(new TimeOnly(12, 0)),
                    CreatedDate = DateTime.UtcNow
                };
                db.PayrollRuns.Add(run);
                await db.SaveChangesAsync(cancellationToken);
            }

            var line = await db.PayrollLines.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PayrollRunId == run.Id && row.EmployeeId == localAdmin.Id, cancellationToken);
            if (line is null)
            {
                line = new PayrollLine
                {
                    PublicId = Stable($"line:{localAdmin.PublicId}:{runCode}"),
                    CompanyId = abs.Id,
                    PayrollRunId = run.Id,
                    EmployeeId = localAdmin.Id,
                    PayableDays = 30,
                    GrossAmount = slip.Gross,
                    TotalDeductions = slip.Deduct,
                    NetAmount = slip.Net,
                    Status = "Released",
                    CreatedDate = DateTime.UtcNow
                };
                db.PayrollLines.Add(line);
                await db.SaveChangesAsync(cancellationToken);
            }
            db.Payslips.Add(new Payslip
            {
                PublicId = slip.Id,
                CompanyId = abs.Id,
                PayrollLineId = line.Id,
                PayslipNumber = $"PS-2026-{slip.Month:00}-ABS001",
                Status = "Published",
                PublishedDate = new DateOnly(2026, slip.Month, DateTime.DaysInMonth(2026, slip.Month)).ToDateTime(new TimeOnly(12, 0)),
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    async Task EnsureLeaveTypeAsync(long companyId, Guid publicId, string code, string name, decimal max, bool medical, CancellationToken cancellationToken)
    {
        if (await db.LeaveTypes.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == companyId && row.Code == code && !row.IsDeleted, cancellationToken))
            return;
        db.LeaveTypes.Add(new LeaveType
        {
            PublicId = publicId,
            CompanyId = companyId,
            Code = code,
            Name = name,
            MaxDaysPerYear = max,
            IsPaid = true,
            RequiresApproval = true,
            AccrualFrequency = "Yearly",
            HoursPerDay = 8,
            RequiresMedicalCertificate = medical,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureHolidayAsync(long companyId, DateOnly date, string name, bool optional, CancellationToken cancellationToken)
    {
        if (await db.Holidays.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == companyId && row.HolidayDate == date && !row.IsDeleted, cancellationToken))
            return;
        db.Holidays.Add(new Holiday
        {
            PublicId = Stable($"hol:{companyId}:{date:yyyyMMdd}"),
            CompanyId = companyId,
            Name = name,
            HolidayDate = date,
            IsOptional = optional,
            AppliesToAllDepartments = true,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        });
    }

    async Task<LeaveRequest?> EnsureLeaveRequestAsync(
        Guid publicId, long companyId, long employeeId, long leaveTypeId,
        DateOnly start, DateOnly end, string reason, string status, DateTime submitted,
        CancellationToken cancellationToken)
    {
        var existing = await db.LeaveRequests.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
        if (existing is not null) return existing;
        var row = new LeaveRequest
        {
            PublicId = publicId,
            CompanyId = companyId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            StartDate = start,
            EndDate = end,
            TotalDays = 1,
            Reason = reason,
            Status = status,
            CreatedDate = submitted
        };
        db.LeaveRequests.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task EnsureRegularizationAsync(
        Guid publicId, long companyId, long employeeId, DateOnly date, DateOnly? end,
        string type, string status, string reason, TimeOnly? from, TimeOnly? to,
        CancellationToken cancellationToken,
        bool allowWebPunch = false)
    {
        var existing = await db.AttendanceRegularizations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
        if (existing is not null)
        {
            existing.Status = status;
            existing.AllowWebPunch = allowWebPunch;
            existing.AttendanceDate = date;
            existing.EndDate = end;
            existing.ModifiedDate = DateTime.UtcNow;
            return;
        }

        db.AttendanceRegularizations.Add(new AttendanceRegularization
        {
            PublicId = publicId,
            CompanyId = companyId,
            EmployeeId = employeeId,
            AttendanceDate = date,
            EndDate = end,
            RegularizationType = type,
            Unit = type == "HourlyPermission" ? "Hour" : "Day",
            ExpectedCheckIn = from is null ? null : date.ToDateTime(from.Value),
            ExpectedCheckOut = to is null ? null : date.ToDateTime(to.Value),
            Reason = reason,
            Status = status,
            AllowWebPunch = allowWebPunch,
            CreatedDate = DateTime.UtcNow
        });
    }

    async Task EnsureTeamApprovalsAsync(Company abs, Employee localAdmin, Employee? priya, Employee? divya, CancellationToken cancellationToken)
    {
        if (priya is null) return;
        if (priya.ReportingManagerId != localAdmin.Id)
            priya.ReportingManagerId = localAdmin.Id;
        if (divya is not null && divya.ReportingManagerId != localAdmin.Id)
            divya.ReportingManagerId = localAdmin.Id;

        var types = await db.LeaveTypes.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var casual = types.FirstOrDefault(row => row.PublicId == CasualId);
        var earned = types.FirstOrDefault(row => row.PublicId == EarnedId);
        var sick = types.FirstOrDefault(row => row.PublicId == SickId);

        if (casual is not null)
        {
            await EnsureLeaveRequestAsync(
                Guid.Parse("d4444444-4444-4444-4444-444444444444"),
                abs.Id, priya.Id, casual.Id,
                new DateOnly(2026, 10, 8), new DateOnly(2026, 10, 8),
                "Personal appointment that cannot be moved.", "Pending",
                new DateTime(2026, 10, 1, 9, 30, 0, DateTimeKind.Utc),
                cancellationToken);
            await EnsureLeaveRequestAsync(
                Guid.Parse("d5555555-5555-5555-5555-555555555555"),
                abs.Id, priya.Id, casual.Id,
                new DateOnly(2026, 7, 14), new DateOnly(2026, 7, 14),
                "Family visit in Chennai.", "Approved",
                new DateTime(2026, 7, 8, 10, 0, 0, DateTimeKind.Utc),
                cancellationToken);
        }

        if (sick is not null)
        {
            await EnsureLeaveRequestAsync(
                Guid.Parse("d6666666-6666-6666-6666-666666666666"),
                abs.Id, priya.Id, sick.Id,
                new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 3),
                "Fever and rest advised.", "Rejected",
                new DateTime(2026, 6, 2, 8, 0, 0, DateTimeKind.Utc),
                cancellationToken);
        }

        if (earned is not null)
        {
            var travel = await EnsureLeaveRequestAsync(
                Guid.Parse("d7777777-7777-7777-7777-777777777777"),
                abs.Id, priya.Id, earned.Id,
                new DateOnly(2026, 10, 15), new DateOnly(2026, 10, 16),
                "Travel for a family commitment.", "Pending",
                new DateTime(2026, 9, 28, 11, 0, 0, DateTimeKind.Utc),
                cancellationToken);
            if (travel is not null)
                travel.TotalDays = 2;
            if (travel is not null && divya is not null
                && !await db.LeaveHandovers.IgnoreQueryFilters().AnyAsync(row => row.LeaveRequestId == travel.Id, cancellationToken))
            {
                db.LeaveHandovers.Add(new LeaveHandover
                {
                    PublicId = Stable($"handover:{travel.PublicId}"),
                    CompanyId = abs.Id,
                    LeaveRequestId = travel.Id,
                    HandoverToEmployeeId = divya.Id,
                    Summary = "Divya will cover finance follow-ups.",
                    Status = "Pending",
                    SubmittedDate = new DateTime(2026, 9, 28, 11, 0, 0, DateTimeKind.Utc),
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        await EnsureRegularizationAsync(
            Guid.Parse("c6666666-6666-6666-6666-666666666666"), abs.Id, priya.Id,
            new DateOnly(2026, 9, 25), null, "MissingPunch", "Pending",
            "Biometric reader missed the morning punch.",
            new TimeOnly(9, 15), new TimeOnly(13, 0), cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c7777777-7777-7777-7777-777777777777"), abs.Id, priya.Id,
            new DateOnly(2026, 9, 26), null, "AttendanceCorrection", "Pending",
            "Client visit; checkout was recorded late.",
            new TimeOnly(9, 0), new TimeOnly(18, 30), cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("c8888888-8888-8888-8888-888888888888"), abs.Id, priya.Id,
            new DateOnly(2026, 9, 11), null, "OnDuty", "Approved",
            "On site with the Chennai client for the full shift.",
            new TimeOnly(9, 15), new TimeOnly(18, 15), cancellationToken);
        var companyToday = AttendanceLocalCalendar.TodayForCompany(abs.TimeZoneId);
        await EnsureRegularizationAsync(
            Guid.Parse("c9999999-9999-9999-9999-999999999999"), abs.Id, priya.Id,
            companyToday, companyToday, "WorkFromHome", "Pending",
            "Working from home for the release window.",
            null, null, cancellationToken);
        await EnsureRegularizationAsync(
            Guid.Parse("cb111111-1111-1111-1111-111111111111"), abs.Id, priya.Id,
            companyToday, companyToday, "WorkFromHome", "Approved",
            "Approved WFH with web check-in for validation.",
            null, null, cancellationToken,
            allowWebPunch: true);
        await EnsureRegularizationAsync(
            Guid.Parse("caaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), abs.Id, priya.Id,
            new DateOnly(2026, 9, 29), null, "HourlyPermission", "Pending",
            "Personal errand in the afternoon.",
            new TimeOnly(15, 0), new TimeOnly(16, 0), cancellationToken);

        var exitId = Guid.Parse("e1111111-1111-1111-1111-111111111001");
        if (!await db.Offboardings.IgnoreQueryFilters().AnyAsync(row => row.PublicId == exitId, cancellationToken))
        {
            var row = new OffboardingRow
            {
                PublicId = exitId,
                CompanyId = abs.Id,
                CaseNumber = "RES-2026-0001",
                EmployeeId = priya.Id,
                SeparationType = "Resignation",
                Status = "PendingManagerReview",
                ResignationDate = new DateOnly(2026, 9, 15),
                EffectiveDate = new DateOnly(2026, 10, 31),
                NoticePeriodStartDate = new DateOnly(2026, 9, 15),
                NoticePeriodDays = 46,
                ProposedLastWorkingDate = new DateOnly(2026, 10, 31),
                LastWorkingDate = new DateOnly(2026, 10, 31),
                Reason = "Better Growth",
                Details = "Moving closer to family in Hyderabad.",
                PersonalEmail = priya.PersonalEmail,
                CreatedDate = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
                CreatedBy = localAdmin.CreatedBy
            };
            db.Offboardings.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = abs.Id,
                OffboardingId = row.Id,
                Action = "Submitted",
                ToStatus = "PendingManagerReview",
                Remarks = "Resignation submitted for manager review.",
                CreatedDate = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc)
            });
        }

        var hrExitId = Guid.Parse("e1111111-1111-1111-1111-111111111002");
        if (divya is not null && !await db.Offboardings.IgnoreQueryFilters().AnyAsync(row => row.PublicId == hrExitId, cancellationToken))
        {
            var row = new OffboardingRow
            {
                PublicId = hrExitId,
                CompanyId = abs.Id,
                CaseNumber = "RES-2026-0002",
                EmployeeId = divya.Id,
                SeparationType = "Resignation",
                Status = "PendingHrApproval",
                ResignationDate = new DateOnly(2026, 9, 1),
                EffectiveDate = new DateOnly(2026, 10, 15),
                NoticePeriodStartDate = new DateOnly(2026, 9, 1),
                NoticePeriodDays = 44,
                ProposedLastWorkingDate = new DateOnly(2026, 10, 15),
                LastWorkingDate = new DateOnly(2026, 10, 15),
                Reason = "Higher Education",
                Details = "Internship ending; joining a full-time programme.",
                PersonalEmail = divya.PersonalEmail,
                ManagerReviewedByUserId = null,
                ManagerReviewedDate = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc),
                ManagerRemarks = "Notice period agreed.",
                CreatedDate = new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc),
                CreatedBy = localAdmin.CreatedBy
            };
            db.Offboardings.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = abs.Id,
                OffboardingId = row.Id,
                Action = "ManagerApproved",
                FromStatus = "PendingManagerReview",
                ToStatus = "PendingHrApproval",
                Remarks = "Notice period agreed.",
                CreatedDate = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureOrgChartAsync(CancellationToken cancellationToken)
    {
        Guid[] ids =
        [
            LocalAdminId, PriyaId, RahulId, AnanyaId, KarthikId, MeeraId,
            JosephId, DivyaId, FarhanId, SnehaId, ArunId, LakshmiId
        ];
        var people = await db.Employees.IgnoreQueryFilters()
            .Where(row => ids.Contains(row.PublicId) && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        Employee? Find(Guid publicId) => people.FirstOrDefault(row => row.PublicId == publicId);

        void Map(Guid reportId, Guid managerId)
        {
            var report = Find(reportId);
            var manager = Find(managerId);
            if (report is null || manager is null) return;
            if (report.ReportingManagerId != manager.Id)
                report.ReportingManagerId = manager.Id;
        }

        Map(PriyaId, LocalAdminId);
        Map(DivyaId, LocalAdminId);
        Map(FarhanId, RahulId);
        Map(AnanyaId, SnehaId);
        Map(ArunId, KarthikId);
        Map(LakshmiId, MeeraId);

        var joseph = Find(JosephId);
        if (joseph is not null && joseph.ReportingManagerId is not null)
            joseph.ReportingManagerId = null;

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureOnboardingAsync(CancellationToken cancellationToken)
    {
        async Task Seed(Guid employeePublicId, Guid onboardingId, string status, DateTime? completed)
        {
            var employee = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && !row.IsDeleted, cancellationToken);
            if (employee is null) return;
            if (await db.Onboardings.IgnoreQueryFilters().AnyAsync(row => row.PublicId == onboardingId, cancellationToken))
                return;
            db.Onboardings.Add(new Onboarding
            {
                PublicId = onboardingId,
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                StartDate = employee.JoinDate,
                Status = status,
                CompletedDate = completed,
                CreatedDate = employee.JoinDate.ToDateTime(TimeOnly.MinValue)
            });
        }

        await Seed(AnanyaId, Stable("onboarding.ananya"), "InProgress", null);
        await Seed(DivyaId, Stable("onboarding.divya"), "InProgress", null);
        await Seed(ArunId, Stable("onboarding.arun"), "Completed", new DateTime(2026, 1, 15, 9, 0, 0, DateTimeKind.Utc));
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureDirectoryInsightsAsync(CancellationToken cancellationToken)
    {
        var geo = new Dictionary<string, (decimal Lat, decimal Lng)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Chennai"] = (13.082700m, 80.270700m),
            ["Mumbai"] = (19.076000m, 72.877700m),
            ["Bengaluru"] = (12.971600m, 77.594600m),
            ["Hyderabad"] = (17.385000m, 78.486700m),
            ["Kochi"] = (9.931200m, 76.267300m),
            ["Dubai"] = (25.204800m, 55.270800m),
            ["Singapore"] = (1.352100m, 103.819800m),
            ["Remote"] = (20.000000m, 0.000000m)
        };

        var branches = await db.Branches.IgnoreQueryFilters().Where(row => !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var branch in branches)
        {
            if (geo.TryGetValue(branch.Name, out var coords) && (branch.Latitude is null || branch.Longitude is null))
            {
                branch.Latitude = coords.Lat;
                branch.Longitude = coords.Lng;
            }
        }

        var abs = await db.Companies.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        if (abs is not null)
        {
            async Task SeedOffer(string key, string number, string status, decimal salary)
            {
                var id = Stable(key);
                if (await db.OfferLetters.IgnoreQueryFilters().AnyAsync(row => row.PublicId == id, cancellationToken))
                    return;
                db.OfferLetters.Add(new OfferLetter
                {
                    PublicId = id,
                    CompanyId = abs.Id,
                    OfferNumber = number,
                    OfferDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-12)),
                    JoinDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(21)),
                    OfferedSalary = salary,
                    Status = status,
                    CreatedDate = DateTime.UtcNow
                });
            }

            await SeedOffer("offer.pending.sent", "OFF-2026-0001", "Sent", 850000m);
            await SeedOffer("offer.pending.draft", "OFF-2026-0002", "Draft", 620000m);
            await SeedOffer("offer.accepted", "OFF-2026-0003", "Accepted", 910000m);
        }

        async Task SeedVerification(Guid employeePublicId, string key, string status)
        {
            var employee = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && !row.IsDeleted, cancellationToken);
            if (employee is null) return;
            var id = Stable(key);
            if (await db.EmployeeBackgroundVerifications.IgnoreQueryFilters().AnyAsync(row => row.PublicId == id, cancellationToken))
                return;
            db.EmployeeBackgroundVerifications.Add(new EmployeeBackgroundVerification
            {
                PublicId = id,
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                VerificationType = "Employment",
                VendorName = "AuthBridge",
                Status = status,
                InitiatedDate = DateTime.UtcNow.AddDays(-20),
                CompletedDate = status == "Completed" ? DateTime.UtcNow.AddDays(-4) : null,
                ResultSummary = status == "Completed" ? "Clear" : null,
                CreatedDate = DateTime.UtcNow
            });
        }

        await SeedVerification(PriyaId, "bgv.priya", "Completed");
        await SeedVerification(RahulId, "bgv.rahul", "Completed");
        await SeedVerification(SnehaId, "bgv.sneha", "Completed");
        await SeedVerification(MeeraId, "bgv.meera", "Completed");
        await SeedVerification(KarthikId, "bgv.karthik", "Completed");
        await SeedVerification(FarhanId, "bgv.farhan", "Completed");
        await SeedVerification(LakshmiId, "bgv.lakshmi", "Completed");
        await SeedVerification(LocalAdminId, "bgv.admin", "Completed");
        await SeedVerification(AnanyaId, "bgv.ananya", "Pending");
        await SeedVerification(DivyaId, "bgv.divya", "InProgress");
        await SeedVerification(ArunId, "bgv.arun", "Pending");
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureTimeMastersAsync(Company company, CancellationToken cancellationToken)
    {
        var categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CL"] = "Casual",
            ["EL"] = "Earned",
            ["SL"] = "Sick",
            ["OH"] = "RestrictedHoliday"
        };
        var types = await db.LeaveTypes.IgnoreQueryFilters().Where(row => row.CompanyId == company.Id && !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var type in types)
        {
            if (categories.TryGetValue(type.Code, out var category) && string.IsNullOrWhiteSpace(type.Category))
                type.Category = category;
            if (type.Code == "EL" && !type.IsCarryForward)
            {
                type.IsCarryForward = true;
                type.MaxCarryForwardDays ??= 6;
            }
            if (type.Code == "SL")
                type.RequiresMedicalCertificate = true;
        }

        var holidays = await db.Holidays.IgnoreQueryFilters().Where(row => row.CompanyId == company.Id && !row.IsDeleted && row.HolidayEndDate == null).ToListAsync(cancellationToken);
        foreach (var holiday in holidays)
            holiday.HolidayEndDate = holiday.HolidayDate;

        var shift = await db.Shifts.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.CompanyId == company.Id && row.Code == "GEN" && !row.IsDeleted, cancellationToken);
        if (shift is not null)
        {
            var calendar = await db.WorkCalendars.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.ShiftId == shift.Id && !row.IsDeleted, cancellationToken);
            if (calendar is null)
            {
                calendar = new WorkCalendar
                {
                    PublicId = Stable($"cal:{company.Code}:GEN"),
                    CompanyId = company.Id,
                    Name = "General",
                    ShiftId = shift.Id,
                    EffectiveFrom = new DateOnly(2026, 1, 1),
                    EffectiveTo = new DateOnly(2026, 12, 31),
                    TimeZoneId = "India Standard Time",
                    Location = "Chennai",
                    Description = "Monday to Friday general shift.",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                db.WorkCalendars.Add(calendar);
                await db.SaveChangesAsync(cancellationToken);
            }
            if (!await db.WorkCalendarDays.IgnoreQueryFilters().AnyAsync(row => row.WorkCalendarId == calendar.Id && !row.IsDeleted, cancellationToken))
            {
                for (var day = 0; day < 7; day++)
                {
                    var weekOff = day is 0 or 6;
                    db.WorkCalendarDays.Add(new WorkCalendarDay
                    {
                        PublicId = Stable($"calday:{company.Code}:GEN:{day}"),
                        CompanyId = company.Id,
                        WorkCalendarId = calendar.Id,
                        Weekday = (byte)day,
                        DayType = weekOff ? "WeekOff" : "Working",
                        StartTime = weekOff ? null : shift.StartTime,
                        EndTime = weekOff ? null : shift.EndTime,
                        ShiftId = shift.Id,
                        CreatedDate = DateTime.UtcNow
                    });
                }
            }
            if (!await db.WorkCalendarWeeks.IgnoreQueryFilters().AnyAsync(row => row.WorkCalendarId == calendar.Id && !row.IsDeleted, cancellationToken))
            {
                db.WorkCalendarWeeks.Add(new WorkCalendarWeek
                {
                    PublicId = Stable($"calweek:{company.Code}:GEN:1:6"),
                    CompanyId = company.Id,
                    WorkCalendarId = calendar.Id,
                    WeekNumber = 1,
                    Weekday = 6,
                    DayType = "Working",
                    StartTime = shift.StartTime,
                    EndTime = shift.EndTime,
                    ShiftId = shift.Id,
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        if (types.Count > 0 && !await db.LeavePolicies.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == company.Id && row.Code == "STAFF" && row.PolicyYear == 2026 && !row.IsDeleted, cancellationToken))
        {
            var policy = new LeavePolicy
            {
                PublicId = Stable($"policy:{company.Code}:STAFF:2026"),
                CompanyId = company.Id,
                Code = "STAFF",
                Name = "Staff Leave Pack",
                Description = "Standard full-time leave entitlements.",
                PolicyYear = 2026,
                IsDefault = true,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var type in types)
            {
                db.LeavePolicyItems.Add(new LeavePolicyItem
                {
                    PublicId = Stable($"policyitem:{company.Code}:{type.Code}:2026"),
                    CompanyId = company.Id,
                    LeavePolicyId = policy.Id,
                    LeaveTypeId = type.Id,
                    EntitledDays = type.MaxDaysPerYear,
                    AccrualFrequency = "Yearly",
                    IsCarryForward = type.IsCarryForward,
                    MaxCarryForwardDays = type.MaxCarryForwardDays,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
            }
            db.LeavePolicyAssignments.Add(new LeavePolicyAssignment
            {
                PublicId = Stable($"policyassign:{company.Code}:STAFF:fulltime"),
                CompanyId = company.Id,
                LeavePolicyId = policy.Id,
                TargetType = "EmploymentType",
                EmploymentType = "Full-time",
                Priority = 1,
                PolicyYear = 2026,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        if (types.Count > 0 || holidays.Count > 0 || shift is not null)
            await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureAccessAccountsAsync(Company company, User admin, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        Role? RoleNamed(string name) => roles.FirstOrDefault(row => row.NormalizedName == name.ToUpperInvariant());
        var permissions = await db.Permissions.IgnoreQueryFilters().Where(row => row.IsActive && !row.IsDeleted).ToListAsync(cancellationToken);

        async Task GrantIfEmptyAsync(Role? role, IEnumerable<Permission> grant)
        {
            if (role is null || permissions.Count == 0) return;
            if (await db.RolePermissions.IgnoreQueryFilters().AnyAsync(row => row.RoleId == role.Id && !row.IsDeleted, cancellationToken)) return;
            foreach (var permission in grant)
            {
                db.RolePermissions.Add(new RolePermission
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = role.CompanyId,
                    RoleId = role.Id,
                    PermissionId = permission.Id,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = admin.Id
                });
            }
        }

        var all = permissions;
        var hrModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Employee", "Attendance", "Leave", "Organization", "Onboarding", "Offboarding", "Asset" };
        var approveModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Employee", "Attendance", "Leave" };
        var hr = permissions.Where(row => hrModules.Contains(row.Module ?? "") || row.Code == "Settings.View");
        var approve = permissions.Where(row => approveModules.Contains(row.Module ?? "") && (row.Code.EndsWith(".View") || row.Code.EndsWith(".Approve")));
        var self = permissions.Where(row => row.Code is "Employee.View" or "Attendance.View" or "Leave.View");
        await GrantIfEmptyAsync(RoleNamed("SUPER ADMIN"), all);
        await GrantIfEmptyAsync(RoleNamed("SYSTEM ADMINISTRATOR"), all);
        await GrantIfEmptyAsync(RoleNamed("HR ADMIN"), hr);
        await GrantIfEmptyAsync(RoleNamed("HR ADMINISTRATOR"), hr);
        await GrantIfEmptyAsync(RoleNamed("HR EXECUTIVE"), permissions.Where(row => approveModules.Contains(row.Module ?? "") && (row.Code.EndsWith(".View") || row.Code.EndsWith(".Create") || row.Code.EndsWith(".Edit"))));
        await GrantIfEmptyAsync(RoleNamed("PAYROLL ADMIN"), permissions.Where(row => row.Module == "Payroll"));
        await GrantIfEmptyAsync(RoleNamed("FINANCE"), permissions.Where(row => row.Module == "Expense"));
        await GrantIfEmptyAsync(RoleNamed("IT ADMIN"), permissions.Where(row => row.Module == "Asset" || row.Module == "HelpDesk"));
        await GrantIfEmptyAsync(RoleNamed("DEPARTMENT HEAD"), approve);
        await GrantIfEmptyAsync(RoleNamed("TEAM LEAD"), approve);
        await GrantIfEmptyAsync(RoleNamed("MANAGER"), approve);
        await GrantIfEmptyAsync(RoleNamed("EMPLOYEE"), self);

        var people = new (Guid EmployeeId, Guid UserId, string[] Roles)[]
        {
            (PriyaId, Guid.Parse("aaaaaaaa-bbbb-bbbb-bbbb-bbbbbbbb0002"), ["HR ADMINISTRATOR", "HR ADMIN"]),
            (DivyaId, Guid.Parse("aaaaaaaa-bbbb-bbbb-bbbb-bbbbbbbb0008"), ["EMPLOYEE"])
        };
        foreach (var person in people)
            await EnsurePersonLoginAsync(person.EmployeeId, person.UserId, person.Roles, admin, hr, cancellationToken);

        if (!await db.UserRoles.IgnoreQueryFilters().AnyAsync(row => row.UserId == admin.Id && row.CompanyId == company.Id && !row.IsDeleted, cancellationToken))
        {
            var fallback = RoleNamed("SYSTEM ADMINISTRATOR") ?? RoleNamed("SUPER ADMIN");
            if (fallback is not null)
            {
                db.UserRoles.Add(new UserRole
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = company.Id,
                    UserId = admin.Id,
                    RoleId = fallback.Id,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = admin.Id
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureKnownRoleLoginsAsync(User actor, CancellationToken cancellationToken)
    {
        var abs = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        if (abs is not null)
        {
            await EnsureAccessAccountsAsync(abs, actor, cancellationToken);
            return;
        }

        var priya = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == PriyaId && !row.IsDeleted, cancellationToken);
        if (priya is null) return;
        var company = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Id == priya.CompanyId && !row.IsDeleted, cancellationToken);
        if (company is not null)
            await EnsureAccessAccountsAsync(company, actor, cancellationToken);
    }

    async Task EnsurePersonLoginAsync(
        Guid employeePublicId,
        Guid preferredUserId,
        IReadOnlyList<string> roleNames,
        User admin,
        IEnumerable<Permission> hrPermissions,
        CancellationToken cancellationToken)
    {
        const string defaultPassword = "atm@123";
        var employee = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && !row.IsDeleted, cancellationToken);
        if (employee is null) return;
        var email = employee.WorkEmail ?? employee.PersonalEmail;
        if (string.IsNullOrWhiteSpace(email)) return;

        var companyRoles = await db.Roles.IgnoreQueryFilters()
            .Where(row => row.CompanyId == employee.CompanyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var role = roleNames
            .Select(name => companyRoles.FirstOrDefault(row => row.NormalizedName == name.ToUpperInvariant()))
            .FirstOrDefault(row => row is not null);
        if (role is null)
        {
            var createdName = roleNames[0].Equals("HR ADMINISTRATOR", StringComparison.OrdinalIgnoreCase)
                ? "HR Admin"
                : roleNames[0];
            role = new Role
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                Name = createdName,
                NormalizedName = createdName.ToUpperInvariant(),
                Description = createdName.Equals("HR Admin", StringComparison.OrdinalIgnoreCase)
                    ? "Manage all HR processes"
                    : null,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            };
            db.Roles.Add(role);
            await db.SaveChangesAsync(cancellationToken);
            if (role.NormalizedName is "HR ADMIN" or "HR ADMINISTRATOR")
            {
                foreach (var permission in hrPermissions)
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = role.CompanyId,
                        RoleId = role.Id,
                        PermissionId = permission.Id,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = admin.Id
                    });
                }
            }
        }

        var normalized = email.ToUpperInvariant();
        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.NormalizedEmail == normalized, cancellationToken)
            ?? await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == preferredUserId, cancellationToken);

        var restore = user is not { IsDeleted: false, IsActive: true };
        if (user is null)
        {
            user = new User
            {
                PublicId = preferredUserId,
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                Email = email,
                NormalizedEmail = normalized,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(defaultPassword),
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                Phone = employee.Phone,
                EmailConfirmed = true,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            };
            db.Users.Add(user);
        }
        else
        {
            user.CompanyId = employee.CompanyId;
            user.EmployeeId = employee.Id;
            user.Email = email;
            user.NormalizedEmail = normalized;
            user.FirstName = employee.FirstName;
            user.LastName = employee.LastName;
            user.Phone = employee.Phone;
            user.IsDeleted = false;
            user.DeletedDate = null;
            user.DeletedBy = null;
            user.IsActive = true;
            user.EmailConfirmed = true;
            user.FailedAccessCount = 0;
            user.LockoutEndDate = null;
            user.MustChangePassword = false;
            user.ModifiedDate = DateTime.UtcNow;
            user.ModifiedBy = admin.Id;
            if (restore || string.IsNullOrWhiteSpace(user.PasswordHash))
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(defaultPassword);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (!await db.UserRoles.IgnoreQueryFilters().AnyAsync(
                row => row.UserId == user.Id && row.RoleId == role.Id && row.CompanyId == employee.CompanyId && !row.IsDeleted,
                cancellationToken))
        {
            db.UserRoles.Add(new UserRole
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                UserId = user.Id,
                RoleId = role.Id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            });
        }
    }

    async Task EnsureWorkspaceAsync(Company company, User admin, CancellationToken cancellationToken)
    {
        var templateId = Guid.Parse("d0d0d0d0-d0d0-d0d0-d0d0-d0d0d0d0d001");
        var template = await db.EmailTemplates.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.PublicId == templateId, cancellationToken);
        if (template is null)
        {
            template = new EmailTemplate
            {
                PublicId = templateId,
                CompanyId = company.Id,
                Code = "LATE_CHECKIN",
                Name = "Late Check-In Alert",
                Subject = "Late Check-In Alert - {{EmployeeName}}",
                BodyHtml = "<p>Dear {{EmployeeName}},</p><p>You checked in late on <strong>{{AttendanceDate}}</strong> at <strong>{{CheckInTime}}</strong>.</p><p>Late by {{LateMinutes}} minute(s). Shift: {{ShiftName}}. Department: {{DepartmentName}}.</p>",
                Module = "Attendance",
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            };
            db.EmailTemplates.Add(template);
            await db.SaveChangesAsync(cancellationToken);
        }

        var ruleId = Guid.Parse("d0d0d0d0-d0d0-d0d0-d0d0-d0d0d0d0d002");
        var rule = await db.NotificationRules.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.PublicId == ruleId, cancellationToken);
        if (rule is null)
        {
            rule = new NotificationRule
            {
                PublicId = ruleId,
                CompanyId = company.Id,
                Name = "Late check-in to manager",
                TriggerCode = "LateCheckIn",
                EmailTemplateId = template.Id,
                MinLateMinutes = 10,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            };
            db.NotificationRules.Add(rule);
            await db.SaveChangesAsync(cancellationToken);
        }

        var recipientId = Guid.Parse("d0d0d0d0-d0d0-d0d0-d0d0-d0d0d0d0d003");
        if (!await db.NotificationRuleRecipients.IgnoreQueryFilters().AnyAsync(row => row.PublicId == recipientId, cancellationToken))
        {
            db.NotificationRuleRecipients.Add(new NotificationRuleRecipient
            {
                PublicId = recipientId,
                CompanyId = company.Id,
                NotificationRuleId = rule.Id,
                RecipientType = "Manager",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.Id
            });
        }

        if (!await db.AuditLogs.AnyAsync(row => row.CompanyId == company.Id && row.EntityKey == "seed.workspace", cancellationToken))
        {
            db.AuditLogs.AddRange(
                new AuditLog { CompanyId = company.Id, UserId = admin.Id, EntityName = "EmailTemplate", EntityKey = "seed.workspace", Action = "Insert", NewValues = "{\"summary\":\"Late Check-In Alert template added.\"}", CreatedDate = DateTime.UtcNow.AddDays(-2), CreatedBy = admin.Id },
                new AuditLog { CompanyId = company.Id, UserId = admin.Id, EntityName = "NotificationRule", EntityKey = "seed.workspace.rule", Action = "Insert", NewValues = "{\"summary\":\"Late check-in to manager rule added.\"}", CreatedDate = DateTime.UtcNow.AddDays(-1), CreatedBy = admin.Id },
                new AuditLog { CompanyId = company.Id, UserId = admin.Id, EntityName = "Employee", EntityKey = "ABS-001", Action = "Update", NewValues = "{\"summary\":\"Local Admin profile reviewed.\"}", CreatedDate = DateTime.UtcNow.AddHours(-6), CreatedBy = admin.Id });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    static List<Person> People()
    {
        var monthStart = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, Math.Min(4, DateTime.DaysInMonth(DateTime.UtcNow.Year, DateTime.UtcNow.Month)));
        return
        [
            new(LocalAdminId, "ABS-001", "Local", "Admin", "admin@localhost", "ABS", "Finance", "System Administrator", "Chennai", "Active", "Full-time", true, "Male", new DateOnly(2021, 4, 12)),
            new(PriyaId, "ABS-014", "Priya", "Shah", "priya.shah@aetram.com", "ABS", "Finance", "Analyst", "Chennai", "Active", "Full-time", true, "Female", new DateOnly(2022, 6, 1)),
            new(RahulId, "ACSP-008", "Rahul", "Menon", "rahul.menon@aetram.com", "ACSP", "Operations", "Manager", "Mumbai", "Active", "Full-time", true, "Male", new DateOnly(2022, 11, 18)),
            new(AnanyaId, "AIT-021", "Ananya", "Iyer", "ananya.iyer@aetram.com", "AIT", "Engineering", "Developer", "Bengaluru", "Probation", "Full-time", true, "Female", new DateOnly(2026, 8, 1)),
            new(KarthikId, "AT-004", "Karthik", "Rao", "karthik.rao@aetram.com", "AT", "Sales", "Executive", "Hyderabad", "Active", "Full-time", true, "Male", new DateOnly(2023, 2, 14)),
            new(MeeraId, "FS-011", "Meera", "Nair", "meera.nair@finserv.com", "FS", "Compliance", "Officer", "Chennai", "Active", "Full-time", true, "Female", new DateOnly(2023, 9, 9)),
            new(JosephId, "NCN-002", "Joseph", "Mathew", "joseph.mathew@aetram.com", "NCN", "HR", "Coordinator", "Remote", "Inactive", "Full-time", false, "Male", new DateOnly(2021, 1, 20)),
            new(DivyaId, "ABS-030", "Divya", "Krishnan", "divya.k@aetram.com", "ABS", "Engineering", "Intern", "Chennai", "Active", "Intern", true, "Female", monthStart),
            new(FarhanId, "ACSP-019", "Farhan", "Ali", "farhan.ali@aetram.com", "ACSP", "Finance", "Analyst", "Dubai", "Active", "Full-time", true, "Male", new DateOnly(2024, 3, 3)),
            new(SnehaId, "AIT-017", "Sneha", "Patel", "sneha.patel@aetram.com", "AIT", "Engineering", "Lead", "Singapore", "Confirmed", "Full-time", true, "Female", new DateOnly(2024, 7, 22)),
            new(ArunId, "AT-015", "Arun", "Das", "arun.das@aetram.com", "AT", "Sales", "Executive", "Mumbai", "Probation", "Full-time", true, "Male", new DateOnly(2025, 12, 1)),
            new(LakshmiId, "FS-006", "Lakshmi", "Venkat", "lakshmi.v@finserv.com", "FS", "Operations", "Associate", "Chennai", "Active", "Full-time", true, "Female", new DateOnly(2025, 5, 16))
        ];
    }

    static Guid Stable(string key)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("hrms.demo." + key));
        hash[6] = (byte)((hash[6] & 0x0f) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
        return new Guid(hash);
    }

    sealed record Person(
        Guid PublicId, string Code, string First, string Last, string Email,
        string OrgCode, string Department, string Title, string Place,
        string Status, string Type, bool Active, string Gender, DateOnly Join);
}
