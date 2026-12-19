using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    static readonly string[] AtsJobTitleNames =
    [
        "System Administrator", "Analyst", "Manager", "Developer", "Executive", "Officer",
        "Coordinator", "Intern", "Lead", "Associate", "Software Engineer", "Senior Software Engineer",
        "QA Engineer", "DevOps Engineer", "Product Manager", "Business Analyst", "HR Business Partner",
        "Talent Acquisition Specialist", "UX Designer", "Data Analyst", "Finance Manager",
        "Technical Architect", "Frontend Developer", "Backend Developer"
    ];

    static readonly (string Name, string Code)[] AtsDepartments =
    [
        ("Finance", "FIN"),
        ("Operations", "OPS"),
        ("Engineering", "ENG"),
        ("Sales", "SAL"),
        ("Compliance", "CMP"),
        ("HR", "HR")
    ];

    async Task EnsureAtsDemoAsync(CancellationToken cancellationToken)
    {
        var companies = await db.Companies.IgnoreQueryFilters()
            .Where(row => !row.IsDeleted)
            .ToListAsync(cancellationToken);
        if (companies.Count == 0) return;

        foreach (var company in companies)
            await EnsureAtsMastersForCompanyAsync(company, cancellationToken);

        var target = companies.FirstOrDefault(row => row.Code == "ABS")
            ?? companies.FirstOrDefault(row => row.Code == "AETRAM")
            ?? companies[0];

        var admin = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == LocalAdminId && !row.IsDeleted, cancellationToken)
            ?? await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.CompanyId == target.Id && !row.IsDeleted, cancellationToken);

        var priya = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == PriyaId && !row.IsDeleted, cancellationToken);

        await EnsureAtsConfigAsync(target, admin?.Id, cancellationToken);

        var departments = await db.Departments.IgnoreQueryFilters()
            .Where(row => row.CompanyId == target.Id && !row.IsDeleted)
            .ToDictionaryAsync(row => row.Name, row => row.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var designations = await db.Designations.IgnoreQueryFilters()
            .Where(row => row.CompanyId == target.Id && !row.IsDeleted)
            .ToDictionaryAsync(row => row.Name, row => row.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var jobs = await EnsureAtsJobsAsync(target, admin, priya, departments, designations, cancellationToken);
        await EnsureAtsApplicantsAsync(target, admin, jobs, designations, cancellationToken);
        await EnsureAtsDocumentsAsync(target, admin, cancellationToken);
        await EnsureAtsOffersDemoAsync(target, admin, cancellationToken);
        // Isolated Internal Careers sample postings only — never mutates ATS demo jobs above.
        await EnsureInternalCareersDemoAsync(target, admin, departments, designations, cancellationToken);
    }

    /// <summary>
    /// Seeds dedicated Internal Careers requisitions/postings (IC-2026-xxx).
    /// Does not update existing ATS demo Job IDs, applicants, offers, or postings.
    /// </summary>
    async Task EnsureInternalCareersDemoAsync(
        Company company,
        Employee? admin,
        Dictionary<string, long> departments,
        Dictionary<string, long> designations,
        CancellationToken cancellationToken)
    {
        var branches = await db.Branches.IgnoreQueryFilters()
            .Where(row => row.CompanyId == company.Id && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .ToListAsync(cancellationToken);
        var chennai = branches.FirstOrDefault(row =>
            (row.City ?? "").Contains("Chennai", StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains("Chennai", StringComparison.OrdinalIgnoreCase));
        var bangalore = branches.FirstOrDefault(row =>
            (row.City ?? "").Contains("Bangalore", StringComparison.OrdinalIgnoreCase)
            || (row.City ?? "").Contains("Bengaluru", StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains("Bangalore", StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains("Bengaluru", StringComparison.OrdinalIgnoreCase));
        chennai ??= branches.FirstOrDefault();
        bangalore ??= branches.Skip(1).FirstOrDefault() ?? chennai;

        long? Dept(string name) => departments.TryGetValue(name, out var id) ? id : null;
        long? Desig(string name) => designations.TryGetValue(name, out var id) ? id : null;

        var specs = new (
            string Key, string Code, string Title, string Department, string Designation,
            string PostingType, string WorkMode, decimal Min, decimal? Max, long? BranchId,
            int Openings, int PostedDaysAgo, string Skills, string Description)[]
        {
            ("careers.se", "IC-2026-001", "Software Engineer", "Engineering", "Software Engineer",
                "Internal", "Hybrid", 3m, 6m, chennai?.Id, 3, 2,
                "C#, .NET, React, SQL",
                "Internal mobility role for Software Engineer. Grow your career at AETRAM."),
            ("careers.sse", "IC-2026-002", "Senior Developer", "Engineering", "Senior Software Engineer",
                "Both", "Onsite", 5m, null, chennai?.Id, 2, 12,
                "Architecture, .NET, Azure",
                "Senior Developer internal opening for experienced engineers."),
            ("careers.ux", "IC-2026-003", "UI/UX Designer", "Engineering", "UX Designer",
                "Internal", "Hybrid", 3m, 5m, chennai?.Id, 1, 20,
                "Figma, user research, prototyping",
                "UI/UX Designer opportunity for internal applicants."),
            ("careers.hr", "IC-2026-004", "HR Executive", "HR", "HR Business Partner",
                "Internal", "Onsite", 2m, 4m, bangalore?.Id, 1, 18,
                "Employee relations, HR operations",
                "HR Executive role open to eligible AETRAM employees."),
            ("careers.qa", "IC-2026-005", "QA Engineer", "Engineering", "QA Engineer",
                "Both", "Hybrid", 3m, 6m, chennai?.Id, 2, 25,
                "Selenium, Playwright, API testing",
                "QA Engineer internal career opportunity."),
            ("careers.devops", "IC-2026-006", "DevOps Engineer", "Engineering", "DevOps Engineer",
                "Internal", "Hybrid", 4m, 7m, bangalore?.Id, 1, 30,
                "Azure DevOps, Docker, Kubernetes",
                "DevOps Engineer role for internal applicants and referrals."),
        };

        foreach (var spec in specs)
        {
            var reqPublicId = Stable($"{company.Code}.internal-careers.req.{spec.Key}");
            var postingPublicId = Stable($"{company.Code}.internal-careers.posting.{spec.Key}");

            var requisition = await db.JobRequisitions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == reqPublicId
                    || (row.CompanyId == company.Id && row.JobCode == spec.Code && !row.IsDeleted), cancellationToken);
            if (requisition is null)
            {
                requisition = new JobRequisition
                {
                    PublicId = reqPublicId,
                    CompanyId = company.Id,
                    JobCode = spec.Code,
                    Title = spec.Title,
                    HiringType = "New",
                    Openings = spec.Openings,
                    Filled = 0,
                    DepartmentId = Dept(spec.Department),
                    DesignationId = Desig(spec.Designation),
                    BranchId = spec.BranchId,
                    HiringManagerEmployeeId = admin?.Id,
                    EmploymentType = "FullTime",
                    WorkMode = spec.WorkMode,
                    MinExperienceYears = spec.Min,
                    MaxExperienceYears = spec.Max,
                    Skills = spec.Skills,
                    Description = spec.Description,
                    Status = "Open",
                    ApprovalStatus = "Approved",
                    ApprovedDate = DateTime.UtcNow.AddDays(-spec.PostedDaysAgo - 1),
                    PostJob = true,
                    CreatedDate = DateTime.UtcNow.AddDays(-spec.PostedDaysAgo - 2),
                    CreatedBy = admin?.Id
                };
                db.JobRequisitions.Add(requisition);
                await db.SaveChangesAsync(cancellationToken);
            }

            var posting = await db.JobPostings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == postingPublicId
                    || (row.CompanyId == company.Id && row.JobCode == spec.Code && !row.IsDeleted), cancellationToken);
            if (posting is null)
            {
                posting = new JobPosting
                {
                    PublicId = postingPublicId,
                    CompanyId = company.Id,
                    JobCode = spec.Code,
                    Title = spec.Title,
                    CreatedDate = DateTime.UtcNow.AddDays(-spec.PostedDaysAgo),
                    CreatedBy = admin?.Id,
                    Status = "Draft"
                };
                db.JobPostings.Add(posting);
                await db.SaveChangesAsync(cancellationToken);
            }

            // Only touch careers-owned rows (matched by stable public id / IC job code).
            if (requisition.PublicId != reqPublicId && requisition.JobCode != spec.Code)
                continue;
            if (posting.PublicId != postingPublicId && posting.JobCode != spec.Code)
                continue;

            posting.DepartmentId = requisition.DepartmentId;
            posting.DesignationId = requisition.DesignationId;
            posting.BranchId = spec.BranchId;
            posting.EmploymentType = "FullTime";
            posting.Openings = spec.Openings;
            posting.MinExperienceYears = spec.Min;
            posting.MaxExperienceYears = spec.Max;
            posting.Description = spec.Description;
            posting.Requirements = spec.Skills;
            posting.PostingType = spec.PostingType;
            posting.AudienceLabel = "Eligible Employees";
            posting.AllowInternalApplications = true;
            posting.AllowEmployeeReferrals = true;
            posting.NotifyInApp = true;
            posting.InternalConfigJson = """{"audienceType":"All","newJobDays":7}""";
            posting.Status = "Published";
            posting.PostedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-spec.PostedDaysAgo));
            posting.ClosingDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45));
            posting.ModifiedDate = DateTime.UtcNow;

            if (requisition.JobPostingId != posting.Id)
            {
                requisition.JobPostingId = posting.Id;
                requisition.ModifiedDate = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureAtsMastersForCompanyAsync(Company company, CancellationToken cancellationToken)
    {
        foreach (var department in AtsDepartments)
        {
            if (await db.Departments.IgnoreQueryFilters()
                    .AnyAsync(row => row.CompanyId == company.Id && row.Name == department.Name && !row.IsDeleted, cancellationToken))
                continue;

            db.Departments.Add(new Department
            {
                PublicId = Stable($"ats.dept.{company.Code}.{department.Code}"),
                CompanyId = company.Id,
                Code = department.Code,
                Name = department.Name,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        foreach (var title in AtsJobTitleNames)
        {
            if (await db.Designations.IgnoreQueryFilters()
                    .AnyAsync(row => row.CompanyId == company.Id && row.Name == title && !row.IsDeleted, cancellationToken))
                continue;

            db.Designations.Add(new Designation
            {
                PublicId = Stable($"ats.desig.{company.Code}.{title}"),
                CompanyId = company.Id,
                Code = title.Length <= 30 ? title[..Math.Min(12, title.Length)].Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant() : null,
                Name = title,
                IsLead = title is "Manager" or "Lead" or "System Administrator" or "Product Manager" or "Technical Architect" or "Finance Manager",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureAtsConfigAsync(Company company, long? createdBy, CancellationToken cancellationToken)
    {
        if (await db.AtsConfigItems.IgnoreQueryFilters()
                .AnyAsync(row => row.CompanyId == company.Id && !row.IsDeleted, cancellationToken))
            return;

        var seeds = new (string Category, string Code, string Name, string Payload, int Order)[]
        {
            ("JobFormat", "JOB_FMT_01", "Default Job ID Format", """{"prefix":"JOB","digits":3,"year":"YYYY"}""", 1),
            ("HiringType", "NEW", "New", "{}", 1),
            ("HiringType", "REPLACEMENT", "Replacement", "{}", 2),
            ("Source", "RECRUITER", "Recruiter Upload", """{"requiresReferral":false}""", 1),
            ("Source", "REFERRAL", "Employee Referral", """{"requiresReferral":true}""", 2),
            ("Source", "CAREER", "Career Page", """{"requiresReferral":false}""", 3),
            ("Source", "INTERNAL", "Internal Employee Application", """{"requiresReferral":false}""", 4),
            ("Stage", "APPLIED", "Applied", """{"sequence":1}""", 1),
            ("Stage", "SCREENING", "Screening", """{"sequence":2}""", 2),
            ("Stage", "L1", "L1 Interview", """{"sequence":3}""", 3),
            ("Stage", "L2", "L2 Interview", """{"sequence":4}""", 4),
            ("Stage", "HR", "HR Interview", """{"sequence":5}""", 5),
            ("Stage", "DOCS", "Documents", """{"sequence":6}""", 6),
            ("Stage", "OFFER", "Offer", """{"sequence":7}""", 7),
            ("Stage", "HIRED", "Hired", """{"sequence":8}""", 8),
            ("InterviewSetup", "VIRTUAL", "Virtual", """{"mode":"Virtual"}""", 1),
            ("InterviewSetup", "ONSITE", "Onsite", """{"mode":"Onsite"}""", 2),
            ("InterviewSetup", "L1_REMINDER", "L1 feedback reminder", """{"hours":24}""", 3),
            ("DocumentRequirement", "ID", "Identity Proof", """{"required":true,"formats":"pdf,jpg","maxMb":5}""", 1),
            ("DocumentRequirement", "EDU", "Education Certificate", """{"required":true}""", 2),
            ("DocumentRequirement", "EXP", "Experience Letter", """{"required":false}""", 3),
            ("DocumentRequirement", "RESUME", "Resume", """{"requiredBeforeScreeningFeedback":true}""", 4),
            ("DocumentRequirement", "PAYSLIPS", "Previous Payslips", """{"required":true,"formats":"pdf","maxMb":5}""", 5),
            ("OfferRule", "DEFAULT", "Default offer approval", """{"steps":["HR Approval"],"validityDays":7}""", 1),
            ("Notification", "L1", "L1 feedback reminder", """{"hours":24,"preventDuplicates":true}""", 1),
            ("CareerPage", "PUBLIC", "Public career page", """{"enabled":false}""", 1)
        };

        foreach (var seed in seeds)
        {
            db.AtsConfigItems.Add(new AtsConfigItem
            {
                PublicId = Stable($"ats.cfg.{company.Code}.{seed.Category}.{seed.Code}"),
                CompanyId = company.Id,
                Category = seed.Category,
                Code = seed.Code,
                Name = seed.Name,
                PayloadJson = seed.Payload,
                IsActive = true,
                SortOrder = seed.Order,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = createdBy
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<Dictionary<string, JobRequisition>> EnsureAtsJobsAsync(
        Company company,
        Employee? admin,
        Employee? priya,
        Dictionary<string, long> departments,
        Dictionary<string, long> designations,
        CancellationToken cancellationToken)
    {
        var specs = new (string Key, string Code, string Title, string Designation, string Department, string HiringType, string Status, string Approval, int Openings, int Filled, string Skills)[]
        {
            ("ats.job.sse", "JOB-2026-001", "Senior Software Engineer", "Senior Software Engineer", "Engineering", "New", "Open", "Approved", 3, 1, "C#, .NET, SQL, Azure"),
            ("ats.job.fe", "JOB-2026-002", "Frontend Developer", "Frontend Developer", "Engineering", "New", "Open", "Approved", 2, 0, "React, TypeScript, CSS"),
            ("ats.job.be", "JOB-2026-003", "Backend Developer", "Backend Developer", "Engineering", "New", "Open", "Approved", 2, 0, "ASP.NET Core, EF Core, Redis"),
            ("ats.job.qa", "JOB-2026-004", "QA Engineer", "QA Engineer", "Engineering", "New", "Open", "Approved", 2, 0, "Selenium, Playwright, API testing"),
            ("ats.job.devops", "JOB-2026-005", "DevOps Engineer", "DevOps Engineer", "Engineering", "Replacement", "Open", "Approved", 1, 0, "Azure DevOps, Docker, Kubernetes"),
            ("ats.job.pm", "JOB-2026-006", "Product Manager", "Product Manager", "Operations", "New", "Open", "Approved", 1, 0, "Roadmaps, stakeholder management"),
            ("ats.job.ba", "JOB-2026-007", "Business Analyst", "Business Analyst", "Operations", "New", "Open", "Approved", 1, 0, "Requirements, process mapping"),
            ("ats.job.hrbp", "JOB-2026-008", "HR Business Partner", "HR Business Partner", "HR", "New", "Open", "Approved", 1, 0, "Employee relations, HRBP"),
            ("ats.job.ta", "JOB-2026-009", "Talent Acquisition Specialist", "Talent Acquisition Specialist", "HR", "New", "Pending Approval", "Pending Approval", 1, 0, "Sourcing, screening, ATS"),
            ("ats.job.ux", "JOB-2026-010", "UX Designer", "UX Designer", "Engineering", "New", "Open", "Approved", 1, 0, "Figma, user research, prototyping"),
            ("ats.job.data", "JOB-2026-011", "Data Analyst", "Data Analyst", "Finance", "New", "Open", "Approved", 1, 0, "SQL, Power BI, Excel"),
            ("ats.job.finmgr", "JOB-2026-012", "Finance Manager", "Finance Manager", "Finance", "Replacement", "Closed", "Approved", 1, 1, "Accounting, budgeting, MIS"),
            ("ats.job.arch", "JOB-2026-013", "Technical Architect", "Technical Architect", "Engineering", "New", "Open", "Approved", 1, 0, "Solution design, cloud architecture"),
            ("ats.job.se", "JOB-2026-014", "Software Engineer", "Software Engineer", "Engineering", "New", "Open", "Approved", 4, 0, "Full stack, APIs, testing")
        };

        var result = new Dictionary<string, JobRequisition>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in specs)
        {
            var publicId = Stable($"{company.Code}.{spec.Key}");
            var existing = await db.JobRequisitions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == publicId
                    || (row.CompanyId == company.Id && row.JobCode == spec.Code && !row.IsDeleted), cancellationToken);
            if (existing is null)
            {
                existing = new JobRequisition
                {
                    PublicId = publicId,
                    CompanyId = company.Id,
                    JobCode = spec.Code,
                    Title = spec.Title,
                    HiringType = spec.HiringType,
                    Openings = spec.Openings,
                    Filled = spec.Filled,
                    DepartmentId = departments.TryGetValue(spec.Department, out var departmentId) ? departmentId : null,
                    DesignationId = designations.TryGetValue(spec.Designation, out var designationId) ? designationId : null,
                    HiringManagerEmployeeId = admin?.Id,
                    ReportingManagerEmployeeId = priya?.Id ?? admin?.Id,
                    Skills = spec.Skills,
                    Description = $"Demo requisition for {spec.Title}.",
                    Status = spec.Status,
                    ApprovalStatus = spec.Approval,
                    CreatedDate = DateTime.UtcNow.AddDays(-30),
                    CreatedBy = admin?.Id
                };
                db.JobRequisitions.Add(existing);
                await db.SaveChangesAsync(cancellationToken);
            }

            result[spec.Key] = existing;
        }

        return result;
    }

    async Task EnsureAtsApplicantsAsync(
        Company company,
        Employee? admin,
        Dictionary<string, JobRequisition> jobs,
        Dictionary<string, long> designations,
        CancellationToken cancellationToken)
    {
        var applicants = new (string Key, string First, string Last, string Email, string Phone, string JobKey, string Stage, string Source, string? Referral, string Gender, string Location, decimal ExpYears, decimal? CurrentCtc, decimal? ExpectedCtc, string Skills, string? Employer)[]
        {
            ("ats.app.01", "Aisha", "Khan", "aisha.khan@example.com", "9000000001", "ats.job.sse", "Applied", "Career Page", null, "Female", "Chennai", 5.0m, 1200000m, 1500000m, "C#, Azure", "Infosys"),
            ("ats.app.02", "Rohan", "Mehta", "rohan.mehta@example.com", "9000000002", "ats.job.sse", "Screening", "Recruiter Upload", null, "Male", "Bengaluru", 6.5m, 1400000m, 1700000m, ".NET, SQL", "TCS"),
            ("ats.app.03", "Priya", "Sharma", "priya.sharma.ats@example.com", "9000000003", "ats.job.sse", "L1 Interview", "Employee Referral", "ABS-001", "Female", "Hyderabad", 7.0m, 1600000m, 1900000m, "Microservices", "Accenture"),
            ("ats.app.04", "Vikram", "Singh", "vikram.singh.ats@example.com", "9000000004", "ats.job.sse", "Hired", "Recruiter Upload", null, "Male", "Pune", 8.0m, 1800000m, 2100000m, "Architecture", "Wipro"),
            ("ats.app.05", "Neha", "Verma", "neha.verma.ats@example.com", "9000000005", "ats.job.fe", "Applied", "Career Page", null, "Female", "Mumbai", 3.0m, 800000m, 1000000m, "React, CSS", "Freshworks"),
            ("ats.app.06", "Arjun", "Nair", "arjun.nair.ats@example.com", "9000000006", "ats.job.fe", "L2 Interview", "Recruiter Upload", null, "Male", "Kochi", 4.5m, 950000m, 1200000m, "TypeScript, Next.js", "Zoho"),
            ("ats.app.07", "Sana", "Iqbal", "sana.iqbal@example.com", "9000000007", "ats.job.be", "Screening", "Employee Referral", "ABS-030", "Female", "Chennai", 4.0m, 900000m, 1100000m, "ASP.NET, Redis", "Cognizant"),
            ("ats.app.08", "Karan", "Patel", "karan.patel.ats@example.com", "9000000008", "ats.job.be", "HR Interview", "Recruiter Upload", null, "Male", "Ahmedabad", 5.5m, 1100000m, 1350000m, "EF Core, APIs", "L&T"),
            ("ats.app.09", "Meera", "Das", "meera.das.ats@example.com", "9000000009", "ats.job.qa", "Applied", "Career Page", null, "Female", "Bengaluru", 2.5m, 600000m, 750000m, "Selenium", "Capgemini"),
            ("ats.app.10", "Imran", "Hussain", "imran.hussain@example.com", "9000000010", "ats.job.qa", "Documents", "Recruiter Upload", null, "Male", "Hyderabad", 3.5m, 700000m, 900000m, "Playwright, API", "IBM"),
            ("ats.app.11", "Divya", "Rao", "divya.rao.ats@example.com", "9000000011", "ats.job.devops", "L1 Interview", "Recruiter Upload", null, "Female", "Chennai", 5.0m, 1300000m, 1600000m, "Azure DevOps, K8s", "Microsoft"),
            ("ats.app.12", "Suresh", "Pillai", "suresh.pillai@example.com", "9000000012", "ats.job.pm", "Offer", "Employee Referral", "ABS-001", "Male", "Mumbai", 9.0m, 2200000m, 2600000m, "Product strategy", "Amazon"),
            ("ats.app.13", "Anitha", "Joseph", "anitha.joseph@example.com", "9000000013", "ats.job.ba", "Screening", "Career Page", null, "Female", "Kochi", 4.0m, 850000m, 1050000m, "BRD, process maps", "Deloitte"),
            ("ats.app.14", "Farah", "Ali", "farah.ali.ats@example.com", "9000000014", "ats.job.hrbp", "L2 Interview", "Recruiter Upload", null, "Female", "Dubai", 6.0m, 1500000m, 1800000m, "HRBP, ER", "Emirates"),
            ("ats.app.15", "Nikhil", "Joshi", "nikhil.joshi@example.com", "9000000015", "ats.job.ta", "Applied", "Career Page", null, "Male", "Pune", 3.0m, 650000m, 800000m, "Sourcing, LinkedIn", "Randstad"),
            ("ats.app.16", "Lakshmi", "Iyer", "lakshmi.iyer.ats@example.com", "9000000016", "ats.job.ux", "On Hold", "Recruiter Upload", null, "Female", "Bengaluru", 4.0m, 1000000m, 1250000m, "Figma, research", "Flipkart"),
            ("ats.app.17", "Omar", "Siddiqui", "omar.siddiqui@example.com", "9000000017", "ats.job.data", "Rejected", "Career Page", null, "Male", "Hyderabad", 2.0m, 550000m, 700000m, "SQL, Excel", "Mu Sigma"),
            ("ats.app.18", "Geetha", "Menon", "geetha.menon@example.com", "9000000018", "ats.job.finmgr", "Hired", "Recruiter Upload", null, "Female", "Chennai", 10.0m, 2500000m, 2800000m, "MIS, budgeting", "EY"),
            ("ats.app.19", "Hari", "Krishnan", "hari.krishnan@example.com", "9000000019", "ats.job.arch", "L1 Interview", "Employee Referral", "ABS-001", "Male", "Singapore", 11.0m, 3200000m, 3800000m, "Cloud, solution design", "Google"),
            ("ats.app.20", "Pooja", "Reddy", "pooja.reddy.ats@example.com", "9000000020", "ats.job.se", "Applied", "Career Page", null, "Female", "Hyderabad", 1.5m, 450000m, 600000m, "Java, Spring", "Fresh graduate"),
            ("ats.app.21", "Aditya", "Bose", "aditya.bose.ats@example.com", "9000000021", "ats.job.se", "Screening", "Recruiter Upload", null, "Male", "Kolkata", 2.0m, 500000m, 650000m, "Python, Django", "Startup"),
            ("ats.app.22", "Ritu", "Malhotra", "ritu.malhotra@example.com", "9000000022", "ats.job.fe", "Rejected", "Career Page", null, "Female", "Delhi", 3.0m, 750000m, 950000m, "Angular, RxJS", "HCL"),
            ("ats.app.23", "Sanjay", "Gupta", "sanjay.gupta.ats@example.com", "9000000023", "ats.job.be", "Offer", "Recruiter Upload", null, "Male", "Noida", 6.0m, 1400000m, 1700000m, ".NET, messaging", "Oracle"),
            ("ats.app.24", "Kavya", "Nair", "kavya.nair.ats@example.com", "9000000024", "ats.job.qa", "HR Interview", "Employee Referral", "ABS-030", "Female", "Chennai", 4.0m, 850000m, 1050000m, "Automation, CI", "Thoughtworks")
        };

        foreach (var item in applicants)
        {
            if (!jobs.TryGetValue(item.JobKey, out var job))
                continue;

            var candidateId = Stable($"{company.Code}.{item.Key}.cand");
            var applicationId = Stable($"{company.Code}.{item.Key}.app");

            var candidate = await db.Candidates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == candidateId
                    || (row.CompanyId == company.Id && row.Email == item.Email && !row.IsDeleted), cancellationToken);
            if (candidate is null)
            {
                candidate = new Candidate
                {
                    PublicId = candidateId,
                    CompanyId = company.Id,
                    FirstName = item.First,
                    LastName = item.Last,
                    Email = item.Email,
                    Phone = item.Phone,
                    ExperienceYears = item.ExpYears,
                    CurrentEmployer = item.Employer,
                    ExpectedSalary = item.ExpectedCtc,
                    Source = item.Source,
                    Status = item.Stage == "Hired" ? "Hired" : "Active",
                    Notes = $"ATS demo candidate for {job.Title}",
                    CreatedDate = DateTime.UtcNow.AddDays(-20),
                    CreatedBy = admin?.Id
                };
                db.Candidates.Add(candidate);
                await db.SaveChangesAsync(cancellationToken);
            }

            if (await db.JobApplications.IgnoreQueryFilters()
                    .AnyAsync(row => row.PublicId == applicationId
                        || (row.CompanyId == company.Id && row.CandidateId == candidate.Id && row.JobRequisitionId == job.Id && !row.IsDeleted),
                        cancellationToken))
                continue;

            var application = new JobApplication
            {
                PublicId = applicationId,
                CompanyId = company.Id,
                CandidateId = candidate.Id,
                JobRequisitionId = job.Id,
                Stage = item.Stage,
                Source = item.Source,
                ReferringEmployeeCode = item.Referral,
                Gender = item.Gender,
                Location = item.Location,
                ExperienceYears = item.ExpYears,
                ExperienceMonths = (int)Math.Round((item.ExpYears % 1m) * 12m),
                CurrentCtc = item.CurrentCtc,
                ExpectedCtc = item.ExpectedCtc,
                Skills = item.Skills,
                Remarks = $"Demo pipeline stage: {item.Stage}",
                CreatedDate = DateTime.UtcNow.AddDays(-18),
                CreatedBy = admin?.Id
            };
            db.JobApplications.Add(application);
            await db.SaveChangesAsync(cancellationToken);

            db.ApplicationStageHistories.Add(new ApplicationStageHistory
            {
                PublicId = Stable($"{company.Code}.{item.Key}.hist.applied"),
                CompanyId = company.Id,
                JobApplicationId = application.Id,
                ToStage = "Applied",
                Reason = "Created",
                CreatedDate = application.CreatedDate,
                CreatedBy = admin?.Id
            });
            if (!string.Equals(item.Stage, "Applied", StringComparison.OrdinalIgnoreCase))
            {
                db.ApplicationStageHistories.Add(new ApplicationStageHistory
                {
                    PublicId = Stable($"{company.Code}.{item.Key}.hist.current"),
                    CompanyId = company.Id,
                    JobApplicationId = application.Id,
                    FromStage = "Applied",
                    ToStage = item.Stage,
                    Reason = item.Stage is "Rejected" ? "Not a fit for role" : item.Stage is "On Hold" ? "Position temporarily paused" : "Advanced in pipeline",
                    CreatedDate = application.CreatedDate.AddDays(2),
                    CreatedBy = admin?.Id
                });
            }

            if (item.Stage is "L1 Interview" or "L2 Interview" or "HR Interview" or "Documents" or "Offer" or "Hired")
            {
                var stageName = item.Stage is "Documents" or "Offer" or "Hired" ? "L1 Interview" : item.Stage;
                var interviewKey = $"{company.Code}.{item.Key}.int";
                if (!await db.Interviews.IgnoreQueryFilters().AnyAsync(row => row.PublicId == Stable(interviewKey), cancellationToken))
                {
                    var sequence = Math.Abs(item.Key.GetHashCode()) % 4;
                    var when = sequence switch
                    {
                        1 => DateTime.UtcNow.AddHours(-30),
                        2 => DateTime.UtcNow.AddDays(-2),
                        3 => DateTime.UtcNow.AddHours(6),
                        _ => DateTime.UtcNow.AddDays(1)
                    };
                    var completed = sequence == 2;
                    db.Interviews.Add(new Interview
                    {
                        PublicId = Stable(interviewKey),
                        CompanyId = company.Id,
                        CandidateId = candidate.Id,
                        JobApplicationId = application.Id,
                        InterviewRound = stageName.StartsWith("L2", StringComparison.OrdinalIgnoreCase) ? 2 : stageName.StartsWith("HR", StringComparison.OrdinalIgnoreCase) ? 3 : 1,
                        ScheduledDate = when,
                        InterviewType = sequence % 2 == 0 ? "Onsite" : "Virtual",
                        Status = "Scheduled",
                        StageName = stageName,
                        PanelNames = sequence % 3 == 0 ? "Karthik M, Priya S" : sequence % 3 == 1 ? "Referral Manager, Hiring Panel" : "Divya Rao, Panel Lead",
                        MeetingLink = sequence % 2 == 1 ? "https://meet.example.com/ats-demo" : null,
                        Instructions = "Technical round - Focus on core skills and problem solving.",
                        FeedbackDueAt = completed ? when.AddHours(24) : when.AddHours(24),
                        FeedbackSubmittedAt = completed ? when.AddHours(20) : null,
                        Rating = completed ? (byte)4 : null,
                        Feedback = completed ? "Solid fundamentals and clear communication." : null,
                        Strengths = completed ? "Problem solving, ownership" : null,
                        Weaknesses = completed ? "Needs deeper system design" : null,
                        Recommendation = completed ? "Proceed" : null,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = admin?.Id
                    });
                }
            }

            if (item.Stage is "Offer" or "Hired")
            {
                var offerKey = $"{company.Code}.{item.Key}.offer";
                if (!await db.OfferLetters.IgnoreQueryFilters().AnyAsync(row => row.PublicId == Stable(offerKey), cancellationToken))
                {
                    db.OfferLetters.Add(new OfferLetter
                    {
                        PublicId = Stable(offerKey),
                        CompanyId = company.Id,
                        CandidateId = candidate.Id,
                        JobApplicationId = application.Id,
                        OfferNumber = $"OFF-ATS-{item.Key[^2..]}",
                        OfferDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
                        JoinDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                        DesignationId = job.DesignationId
                            ?? (designations.TryGetValue(job.Title, out var offerDesigId) ? offerDesigId : null),
                        DepartmentId = job.DepartmentId,
                        OfferedSalary = item.ExpectedCtc ?? 1000000m,
                        Status = item.Stage == "Hired" ? "Accepted" : "Released",
                        CandidateResponse = item.Stage == "Hired" ? "Accepted" : null,
                        ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                        RevisionNumber = 1,
                        BreakupJson = """{"basic":60,"hra":20,"special":20}""",
                        CreatedDate = DateTime.UtcNow.AddDays(-5),
                        CreatedBy = admin?.Id
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    async Task EnsureAtsDocumentsAsync(Company company, Employee? admin, CancellationToken cancellationToken)
    {
        var packs = new (string Email, string Stage, (string Type, string Name, string Status)[] Docs)[]
        {
            ("imran.hussain@example.com", "Documents",
            [
                ("Identity Proof", "Imran_Aadhaar.pdf", "Verified"),
                ("Education Certificate", "Imran_Degree.pdf", "Verified"),
                ("Experience Letter", "Imran_Experience.pdf", "Pending"),
                ("Resume", "Imran_Hussain_Resume.pdf", "Verified"),
            ]),
            ("vikram.singh.ats@example.com", "Hired",
            [
                ("Identity Proof", "Vikram_PAN.pdf", "Verified"),
                ("Education Certificate", "Vikram_Degree.pdf", "Verified"),
                ("Experience Letter", "Vikram_Relieving.pdf", "Verified"),
                ("Resume", "Vikram_Singh_Resume.pdf", "Verified"),
                ("Previous Payslips", "Vikram_Payslips.pdf", "Verified"),
            ]),
            ("geetha.menon@example.com", "Hired",
            [
                ("Identity Proof", "Geetha_Passport.pdf", "Verified"),
                ("Education Certificate", "Geetha_MBA.pdf", "Verified"),
                ("Experience Letter", "Geetha_Experience.pdf", "Verified"),
                ("Resume", "Geetha_Menon_Resume.pdf", "Verified"),
                ("Previous Payslips", "Geetha_Payslips.pdf", "Verified"),
            ]),
            ("suresh.pillai@example.com", "Offer",
            [
                ("Identity Proof", "Suresh_Aadhaar.pdf", "Verified"),
                ("Education Certificate", "Suresh_Degree.pdf", "Correction"),
                ("Experience Letter", "Suresh_Experience.pdf", "Pending"),
                ("Resume", "Suresh_Pillai_Resume.pdf", "Verified"),
            ]),
            ("sanjay.gupta.ats@example.com", "Offer",
            [
                ("Identity Proof", "Sanjay_PAN.pdf", "Pending"),
                ("Education Certificate", "Sanjay_Degree.pdf", "Verified"),
                ("Experience Letter", "Sanjay_Experience.pdf", "Verified"),
                ("Resume", "Sanjay_Gupta_Resume.pdf", "Verified"),
            ]),
            ("karan.patel.ats@example.com", "Documents",
            [
                ("Identity Proof", "Karan_Aadhaar.pdf", "Pending"),
                ("Resume", "Karan_Patel_Resume.pdf", "Verified"),
            ]),
            ("kavya.nair.ats@example.com", "Documents",
            [
                ("Identity Proof", "Kavya_Aadhaar.pdf", "Verified"),
                ("Education Certificate", "Kavya_Degree.pdf", "Verified"),
                ("Experience Letter", "Kavya_Experience.pdf", "Verified"),
                ("Resume", "Kavya_Nair_Resume.pdf", "Verified"),
                ("Previous Payslips", "Kavya_Payslips.pdf", "Verified"),
            ]),
            ("arjun.nair.ats@example.com", "Documents",
            [
                ("Identity Proof", "Arjun_PAN.pdf", "Correction"),
                ("Education Certificate", "Arjun_Degree.pdf", "Pending"),
                ("Resume", "Arjun_Nair_Resume.pdf", "Verified"),
            ]),
            ("priya.sharma.ats@example.com", "Documents",
            [
                ("Identity Proof", "Priya_Aadhaar.pdf", "Pending"),
                ("Education Certificate", "Priya_Degree.pdf", "Pending"),
                ("Experience Letter", "Priya_Experience.pdf", "Pending"),
                ("Resume", "Priya_Sharma_Resume.pdf", "Verified"),
            ]),
            ("farah.ali.ats@example.com", "Offer",
            [
                ("Identity Proof", "Farah_Passport.pdf", "Verified"),
                ("Education Certificate", "Farah_Degree.pdf", "Verified"),
                ("Experience Letter", "Farah_Experience.pdf", "Verified"),
                ("Resume", "Farah_Ali_Resume.pdf", "Verified"),
                ("Previous Payslips", "Farah_Payslips.pdf", "Correction"),
            ]),
        };

        foreach (var pack in packs)
        {
            var candidate = await db.Candidates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.CompanyId == company.Id && row.Email == pack.Email && !row.IsDeleted, cancellationToken);
            if (candidate is null) continue;

            var app = await db.JobApplications.IgnoreQueryFilters()
                .Where(row => row.CompanyId == company.Id && row.CandidateId == candidate.Id && !row.IsDeleted)
                .OrderByDescending(row => row.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (app is not null && !string.Equals(app.Stage, pack.Stage, StringComparison.OrdinalIgnoreCase)
                && pack.Stage is "Documents" or "Offer")
            {
                app.Stage = pack.Stage;
                app.ModifiedDate = DateTime.UtcNow;
                app.ModifiedBy = admin?.Id;
            }

            foreach (var doc in pack.Docs)
            {
                var publicId = Stable($"{company.Code}.ats.doc.{pack.Email}.{doc.Type}");
                if (await db.CandidateDocuments.IgnoreQueryFilters().AnyAsync(row => row.PublicId == publicId, cancellationToken))
                    continue;
                db.CandidateDocuments.Add(new CandidateDocument
                {
                    PublicId = publicId,
                    CompanyId = company.Id,
                    CandidateId = candidate.Id,
                    DocumentType = doc.Type,
                    DocumentName = doc.Name,
                    Status = doc.Status,
                    Notes = doc.Status == "Correction" ? "Please re-upload a clearer scan." : null,
                    CreatedDate = DateTime.UtcNow.AddDays(-3),
                    CreatedBy = admin?.Id
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureAtsOffersDemoAsync(Company company, Employee? admin, CancellationToken cancellationToken)
    {
        var packs = new (string Email, string Status, string? Response, decimal Ctc, string Breakup)[]
        {
            ("priya.sharma.ats@example.com", "Draft", null, 1900000m, """{"basic":60,"hra":20,"special":20}"""),
            ("karan.patel.ats@example.com", "Draft", null, 1350000m, """{"basic":55,"hra":25,"special":20}"""),
            ("arjun.nair.ats@example.com", "Approval Pending", null, 1200000m, """{"basic":50,"hra":30,"special":20}"""),
            ("kavya.nair.ats@example.com", "Approval Pending", null, 1050000m, """{"basic":55,"hra":25,"special":20}"""),
            ("farah.ali.ats@example.com", "Approval Pending", null, 1800000m, """{"basic":60,"hra":20,"special":20}"""),
            ("suresh.pillai@example.com", "Released", null, 2600000m, """{"basic":60,"hra":20,"special":20}"""),
            ("sanjay.gupta.ats@example.com", "Released", null, 1700000m, """{"basic":55,"hra":25,"special":20}"""),
            ("divya.rao.ats@example.com", "Released", null, 1600000m, """{"basic":50,"hra":30,"special":20}"""),
            ("vikram.singh.ats@example.com", "Accepted", "Accepted", 2100000m, """{"basic":60,"hra":20,"special":20}"""),
            ("geetha.menon@example.com", "Accepted", "Accepted", 2800000m, """{"basic":55,"hra":25,"special":20}"""),
            ("hari.krishnan@example.com", "Accepted", "Accepted", 3800000m, """{"basic":50,"hra":30,"special":20}"""),
            ("meera.das.ats@example.com", "Declined", "Declined", 750000m, """{"basic":60,"hra":20,"special":20}"""),
            ("ritu.malhotra@example.com", "Declined", "Declined", 950000m, """{"basic":55,"hra":25,"special":20}"""),
        };

        foreach (var pack in packs)
        {
            var candidate = await db.Candidates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.CompanyId == company.Id && row.Email == pack.Email && !row.IsDeleted, cancellationToken);
            if (candidate is null) continue;

            var app = await db.JobApplications.IgnoreQueryFilters()
                .Where(row => row.CompanyId == company.Id && row.CandidateId == candidate.Id && !row.IsDeleted)
                .OrderByDescending(row => row.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (app is null) continue;

            var job = await db.JobRequisitions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
            if (job is null) continue;

            if (pack.Status is "Draft" or "Approval Pending" or "Released" or "Accepted" or "Declined")
            {
                app.Stage = pack.Status is "Accepted" ? "Hired" : pack.Status is "Declined" ? "Rejected" : "Offer";
                app.ModifiedDate = DateTime.UtcNow;
                app.ModifiedBy = admin?.Id;
            }

            var publicId = Stable($"{company.Code}.ats.offer.{pack.Email}");
            var offer = await db.OfferLetters.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == publicId
                    || (row.CompanyId == company.Id && row.JobApplicationId == app.Id && !row.IsDeleted), cancellationToken);

            if (offer is null)
            {
                offer = new OfferLetter
                {
                    PublicId = publicId,
                    CompanyId = company.Id,
                    CandidateId = candidate.Id,
                    JobApplicationId = app.Id,
                    OfferNumber = $"OFF-{job.JobCode}-{Math.Abs(pack.Email.GetHashCode()) % 90 + 10}",
                    OfferDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-4)),
                    JoinDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                    DesignationId = job.DesignationId,
                    DepartmentId = job.DepartmentId,
                    OfferedSalary = pack.Ctc,
                    Status = pack.Status,
                    CandidateResponse = pack.Response,
                    ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                    RevisionNumber = 1,
                    BreakupJson = pack.Breakup,
                    CreatedDate = DateTime.UtcNow.AddDays(-4),
                    CreatedBy = admin?.Id
                };
                db.OfferLetters.Add(offer);
            }
            else
            {
                offer.Status = pack.Status;
                offer.CandidateResponse = pack.Response;
                offer.OfferedSalary = pack.Ctc;
                offer.BreakupJson = pack.Breakup;
                offer.ExpiryDate ??= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
                offer.ModifiedDate = DateTime.UtcNow;
                offer.ModifiedBy = admin?.Id;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
