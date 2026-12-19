using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hrms.Access;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Reports;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Reports;

public sealed class ReportsService(HrmsDbContext db, ICurrentUserService currentUser) : IReportsService
{
    const int TrendMonths = 12;
    const string FilingSettingPrefix = "report.filing.";
    const string CustomSettingPrefix = "report.custom.";
    const string LastRunSettingPrefix = "report.lastRun.";
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    static readonly (string Key, string Title, string Description, string Category, string? Href)[] Library =
    [
        ("employee-master", "Employee master", "Every active employee with department, role, type and joining date.", "WORKFORCE", null),
        ("headcount-by-department", "Headcount by department", "Current headcount and attrition per department.", "WORKFORCE", null),
        ("joiners-and-leavers", "Joiners & leavers", "Monthly hires, exits and closing headcount for the last year.", "WORKFORCE", null),
        ("probation-due", "Probation ending", "People still in probation with confirmation dates.", "WORKFORCE", null),
        ("payroll-register", "Payroll register", "Gross, deductions and net pay for the latest payroll run.", "PAYROLL", null),
        ("statutory-deductions", "Statutory deductions", "PF / ESI / PT / TDS lines from the latest payroll run when available.", "PAYROLL", null),
        ("payroll-monthly", "Payroll monthly summary", "Period totals and status for the current year.", "PAYROLL", "/ops/payroll/reports"),
        ("helpdesk-status", "Help desk status", "Ticket counts by status.", "TIME", "/ops/workplace/helpdesk-reports"),
        ("induction-progress", "Induction progress", "In-progress and delayed inductions.", "WORKFORCE", "/ops/induction/reports"),
        ("offboarding-cases", "Offboarding cases", "Open and recent separation cases.", "WORKFORCE", "/ops/offboarding/reports"),
        ("filing-register", "Statutory filing register", "Deposit and return calendar with due dates.", "COMPLIANCE", null),
    ];

    public async Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireViewer();
        var employees = await LoadEmployeesAsync(companyId, cancellationToken);
        var trend = BuildTrend(employees);
        var departments = BuildDepartments(employees);
        var filings = await BuildFilingsAsync(companyId, employees.Count(row => row.IsActive), cancellationToken);
        var lastRuns = await LoadLastRunsAsync(companyId, cancellationToken);
        var reports = Library.Select(item => new ReportDefinitionDto
        {
            Key = item.Key,
            Title = item.Title,
            Description = item.Description,
            Category = item.Category,
            LastRunAt = lastRuns.GetValueOrDefault(item.Key),
            Href = item.Href,
        }).ToList();

        return new ReportsOverviewDto
        {
            Trend = trend,
            Departments = departments,
            Filings = filings,
            Reports = reports,
            Ops = await OpsAsync(companyId, cancellationToken),
        };
    }

    public async Task<FilingDto> FileAsync(Guid filingId, FileFilingRequestDto dto, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireViewer();
        if (string.IsNullOrWhiteSpace(dto.Reference)) throw new ProfileRuleException("Reference is required.");
        if (!DateOnly.TryParse(dto.FiledOn, CultureInfo.InvariantCulture, DateTimeStyles.None, out var filedOn))
            throw new ProfileRuleException("Filed on date is invalid.");

        var filings = await BuildFilingsAsync(companyId, 0, cancellationToken);
        var filing = filings.FirstOrDefault(row => Guid.TryParse(row.Id, out var id) && id == filingId)
            ?? throw new KeyNotFoundException("Filing was not found.");

        var payload = JsonSerializer.Serialize(new FilingState(filedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dto.Reference.Trim(), "HR"), JsonOpts);
        await UpsertSettingAsync(companyId, FilingSettingPrefix + filingId.ToString("D"), payload, cancellationToken);

        return new FilingDto
        {
            Id = filing.Id,
            Type = filing.Type,
            Period = filing.Period,
            DueDate = filing.DueDate,
            Amount = filing.Amount,
            FiledOn = filedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Reference = dto.Reference.Trim(),
            FiledBy = "HR",
        };
    }

    public async Task<ReportResultDto> RunLibraryAsync(string reportKey, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireViewer();
        var key = (reportKey ?? "").Trim().ToLowerInvariant();
        var def = Library.FirstOrDefault(item => item.Key == key);
        if (def.Key is null) throw new KeyNotFoundException("Report was not found.");

        var result = key switch
        {
            "employee-master" => await EmployeeMasterAsync(companyId, def.Title, cancellationToken),
            "headcount-by-department" => await HeadcountByDepartmentAsync(companyId, def.Title, cancellationToken),
            "joiners-and-leavers" => await JoinersLeaversAsync(companyId, def.Title, cancellationToken),
            "probation-due" => await ProbationDueAsync(companyId, def.Title, cancellationToken),
            "payroll-register" => await PayrollRegisterAsync(companyId, def.Title, cancellationToken),
            "statutory-deductions" => await StatutoryDeductionsAsync(companyId, def.Title, cancellationToken),
            "payroll-monthly" => await PayrollMonthlyAsync(companyId, def.Title, cancellationToken),
            "helpdesk-status" => await HelpdeskStatusAsync(companyId, def.Title, cancellationToken),
            "induction-progress" => await InductionProgressAsync(companyId, def.Title, cancellationToken),
            "offboarding-cases" => await OffboardingCasesAsync(companyId, def.Title, cancellationToken),
            "filing-register" => await FilingRegisterAsync(companyId, def.Title, cancellationToken),
            _ => throw new KeyNotFoundException("Report was not found."),
        };

        await UpsertSettingAsync(companyId, LastRunSettingPrefix + key, DateTime.UtcNow.ToString("O"), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<BuilderSourceInfoDto>> BuilderSourcesAsync(CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        var count = await db.Employees.AsNoTracking().CountAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        return
        [
            new BuilderSourceInfoDto
            {
                Source = "EMPLOYEES",
                RowCount = count,
                DefaultColumns = ["code", "name", "department", "status", "joined"],
                Fields =
                [
                    new ReportFieldDto { Key = "code", Label = "Code", Type = "TEXT" },
                    new ReportFieldDto { Key = "name", Label = "Name", Type = "TEXT" },
                    new ReportFieldDto { Key = "department", Label = "Department", Type = "TEXT" },
                    new ReportFieldDto { Key = "designation", Label = "Designation", Type = "TEXT" },
                    new ReportFieldDto { Key = "type", Label = "Employment type", Type = "TEXT" },
                    new ReportFieldDto { Key = "status", Label = "Status", Type = "TEXT" },
                    new ReportFieldDto { Key = "joined", Label = "Joined", Type = "DATE" },
                ],
            },
        ];
    }

    public async Task<BuilderResultDto> PreviewBuilderAsync(BuilderConfigDto config, CancellationToken cancellationToken) =>
        await RunBuilderCoreAsync(config, take: 50, cancellationToken);

    public async Task<BuilderResultDto> RunBuilderAsync(BuilderConfigDto config, CancellationToken cancellationToken) =>
        await RunBuilderCoreAsync(config, take: null, cancellationToken);

    public async Task<IReadOnlyList<CustomReportDto>> CustomReportsAsync(CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        var rows = await db.Settings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.SettingKey.StartsWith(CustomSettingPrefix))
            .ToListAsync(cancellationToken);
        return rows.Select(ParseCustom).Where(row => row is not null).Cast<CustomReportDto>().OrderBy(row => row.Name).ToList();
    }

    public async Task<CustomReportDto> SaveCustomReportAsync(SaveCustomReportDto dto, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Name is required.");
        if (dto.Config.Columns.Count == 0) throw new ProfileRuleException("Pick at least one column.");
        var id = Guid.TryParse(dto.Id, out var existing) ? existing : Guid.NewGuid();
        var report = new CustomReportDto
        {
            Id = id.ToString("D"),
            Name = dto.Name.Trim(),
            Source = dto.Config.Source,
            Schedule = string.IsNullOrWhiteSpace(dto.Schedule) ? "NONE" : dto.Schedule.Trim().ToUpperInvariant(),
            SharedWith = dto.SharedWith ?? [],
            Config = dto.Config,
        };
        await UpsertSettingAsync(companyId, CustomSettingPrefix + id.ToString("D"), JsonSerializer.Serialize(report, JsonOpts), cancellationToken);
        return report;
    }

    public async Task DeleteCustomReportAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        var key = CustomSettingPrefix + reportId.ToString("D");
        var row = await db.Settings.FirstOrDefaultAsync(item => item.CompanyId == companyId && item.SettingKey == key && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Custom report was not found.");
        row.IsDeleted = true;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CustomReportRunDto> RunCustomReportAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        var key = CustomSettingPrefix + reportId.ToString("D");
        var row = await db.Settings.AsNoTracking().FirstOrDefaultAsync(item => item.CompanyId == companyId && item.SettingKey == key && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Custom report was not found.");
        var report = ParseCustom(row) ?? throw new KeyNotFoundException("Custom report was not found.");
        var result = await RunBuilderCoreAsync(report.Config, take: null, cancellationToken);
        var updated = new CustomReportDto
        {
            Id = report.Id,
            Name = report.Name,
            Source = report.Source,
            Schedule = report.Schedule,
            SharedWith = report.SharedWith,
            LastRunAt = DateTime.UtcNow.ToString("O"),
            Config = report.Config,
        };
        await UpsertSettingAsync(companyId, key, JsonSerializer.Serialize(updated, JsonOpts), cancellationToken);
        return new CustomReportRunDto { Name = report.Name, Result = result };
    }

    async Task<BuilderResultDto> RunBuilderCoreAsync(BuilderConfigDto config, int? take, CancellationToken cancellationToken)
    {
        var companyId = await CompanyIdAsync(cancellationToken);
        RequireBuilder();
        if (!string.Equals(config.Source, "EMPLOYEES", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Unknown data source.");
        if (config.Columns.Count == 0) throw new ProfileRuleException("Pick at least one column.");

        var employees = await EmployeeMasterAsync(companyId, "Employees", cancellationToken);
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["code"] = 0, ["name"] = 1, ["department"] = 2, ["designation"] = 3, ["type"] = 4, ["status"] = 5, ["joined"] = 6,
        };
        var columns = config.Columns.Where(map.ContainsKey).Select(key => new BuilderColumnDto
        {
            Key = key,
            Label = key switch
            {
                "code" => "Code",
                "name" => "Name",
                "department" => "Department",
                "designation" => "Designation",
                "type" => "Employment type",
                "status" => "Status",
                "joined" => "Joined",
                _ => key,
            },
        }).ToList();
        if (columns.Count == 0) throw new ProfileRuleException("Pick at least one valid column.");

        IEnumerable<IReadOnlyList<object?>> rows = employees.Rows;
        foreach (var filter in config.Filters ?? [])
        {
            if (!map.TryGetValue(filter.Field, out var index)) continue;
            rows = rows.Where(row => Match(row.ElementAtOrDefault(index)?.ToString() ?? "", filter.Operator, filter.Value));
        }

        if (config.Sort is { Count: > 0 } sorts)
        {
            var first = sorts[0];
            if (map.TryGetValue(first.Field, out var index))
            {
                rows = string.Equals(first.Direction, "DESC", StringComparison.OrdinalIgnoreCase)
                    ? rows.OrderByDescending(row => row.ElementAtOrDefault(index)?.ToString() ?? "")
                    : rows.OrderBy(row => row.ElementAtOrDefault(index)?.ToString() ?? "");
            }
        }

        var materialised = rows.Select(row =>
        {
            var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns)
                dict[column.Key] = row.ElementAtOrDefault(map[column.Key]);
            return dict;
        }).ToList();

        if (take is int limit) materialised = materialised.Take(limit).ToList();
        return new BuilderResultDto { Columns = columns, Rows = materialised, Total = materialised.Count };
    }

    static bool Match(string value, string op, string expected) => op.ToUpperInvariant() switch
    {
        "EQ" => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase),
        "NE" => !string.Equals(value, expected, StringComparison.OrdinalIgnoreCase),
        "CONTAINS" => value.Contains(expected, StringComparison.OrdinalIgnoreCase),
        "STARTS" => value.StartsWith(expected, StringComparison.OrdinalIgnoreCase),
        _ => true,
    };

    async Task<ReportResultDto> EmployeeMasterAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var rows = await (
            from emp in db.Employees.AsNoTracking()
            where emp.CompanyId == companyId && !emp.IsDeleted && emp.IsActive
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            join des in db.Designations.AsNoTracking() on emp.DesignationId equals des.Id into desJoin
            from des in desJoin.DefaultIfEmpty()
            orderby emp.EmployeeCode
            select new
            {
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                Department = dept != null ? dept.Name : "",
                Designation = des != null ? des.Name : "",
                emp.EmploymentType,
                emp.EmploymentStatus,
                Joined = emp.JoinDate,
            }).ToListAsync(cancellationToken);

        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Department", "Designation", "Type", "Status", "Joined"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.EmployeeCode,
                row.Name,
                row.Department,
                row.Designation,
                row.EmploymentType,
                row.EmploymentStatus,
                row.Joined.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> HeadcountByDepartmentAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var employees = await LoadEmployeesAsync(companyId, cancellationToken);
        var departments = BuildDepartments(employees);
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Department", "Headcount", "Leavers (12 months)", "Attrition %"],
            Rows = departments.Select(IReadOnlyList<object?> (row) => [row.Department, row.Headcount, row.Leavers, row.Attrition]).ToList(),
        };
    }

    async Task<ReportResultDto> JoinersLeaversAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var trend = BuildTrend(await LoadEmployeesAsync(companyId, cancellationToken));
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Month", "Joiners", "Leavers", "Closing headcount"],
            Rows = trend.Select(IReadOnlyList<object?> (row) => [row.Month, row.Joiners, row.Leavers, row.Headcount]).ToList(),
        };
    }

    async Task<ReportResultDto> ProbationDueAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var rows = await (
            from emp in db.Employees.AsNoTracking()
            where emp.CompanyId == companyId && !emp.IsDeleted && emp.IsActive
                  && (emp.ProbationEndDate == null || emp.ProbationEndDate >= today)
                  && emp.ConfirmationDate == null
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            orderby emp.ProbationEndDate ?? emp.JoinDate.AddMonths(6)
            select new
            {
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                Department = dept != null ? dept.Name : "",
                Joined = emp.JoinDate,
                Due = emp.ProbationEndDate ?? emp.JoinDate.AddMonths(6),
            }).ToListAsync(cancellationToken);

        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Department", "Joined", "Confirmation due"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.EmployeeCode,
                row.Name,
                row.Department,
                row.Joined.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.Due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> PayrollRegisterAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var run = await LatestPayrollRunAsync(companyId, cancellationToken);
        if (run is null)
            return new ReportResultDto { Title = title, Columns = ["Code", "Name", "Department", "Pay days", "Gross", "Deductions", "Net pay"], Rows = [] };

        var rows = await (
            from line in db.PayrollLines.AsNoTracking()
            where line.CompanyId == companyId && line.PayrollRunId == run.Id && !line.IsDeleted
            join emp in db.Employees.AsNoTracking() on line.EmployeeId equals emp.Id
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            orderby emp.EmployeeCode
            select new
            {
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                Department = dept != null ? dept.Name : "",
                line.PayableDays,
                line.GrossAmount,
                line.TotalDeductions,
                line.NetAmount,
            }).ToListAsync(cancellationToken);

        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Department", "Pay days", "Gross", "Deductions", "Net pay"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.EmployeeCode,
                row.Name,
                row.Department,
                row.PayableDays ?? 0,
                row.GrossAmount,
                row.TotalDeductions,
                row.NetAmount,
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> StatutoryDeductionsAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var run = await LatestPayrollRunAsync(companyId, cancellationToken);
        if (run is null)
            return new ReportResultDto { Title = title, Columns = ["Code", "Name", "PF", "ESI", "Professional tax", "TDS"], Rows = [] };

        var lines = await db.PayrollLines.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.PayrollRunId == run.Id && !row.IsDeleted)
            .Select(row => new { row.Id, row.EmployeeId, row.TotalDeductions })
            .ToListAsync(cancellationToken);
        var employeeIds = lines.Select(row => row.EmployeeId).Distinct().ToList();
        var employees = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.EmployeeCode, Name = row.FirstName + " " + row.LastName })
            .ToDictionaryAsync(row => row.Id, cancellationToken);

        // Component-level split is not always present; export total deductions with blank statutory columns.
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Total deductions", "PF", "ESI", "Professional tax", "TDS"],
            Rows = lines.Select(IReadOnlyList<object?> (row) =>
            {
                employees.TryGetValue(row.EmployeeId, out var emp);
                return (IReadOnlyList<object?>)[emp?.EmployeeCode ?? "", emp?.Name ?? "", row.TotalDeductions, "", "", "", ""];
            }).ToList(),
        };
    }

    async Task<ReportResultDto> PayrollMonthlyAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var year = DateTime.Today.Year;
        var rows = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.PayrollYear == year && !row.IsDeleted)
            .OrderBy(row => row.PayrollMonth)
            .Select(row => new
            {
                row.Id,
                row.PayrollMonth,
                row.PayrollYear,
                row.Status,
                row.TotalGross,
                row.TotalNet,
                Employees = db.PayrollLines.Count(line => line.PayrollRunId == row.Id && !line.IsDeleted),
            })
            .ToListAsync(cancellationToken);
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Period", "Employees", "Gross", "Net", "Status"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.PayrollMonth is int month && row.PayrollYear is int yr
                    ? $"{CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month)} {yr}"
                    : "—",
                row.Employees,
                row.TotalGross,
                row.TotalNet,
                row.Status,
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> HelpdeskStatusAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var rows = await db.HelpDeskTickets.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .GroupBy(row => row.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .OrderBy(row => row.Status)
            .ToListAsync(cancellationToken);
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Status", "Tickets"],
            Rows = rows.Select(IReadOnlyList<object?> (row) => [row.Status, row.Count]).ToList(),
        };
    }

    async Task<ReportResultDto> InductionProgressAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var rows = await (
            from induction in db.InductionChecklists.AsNoTracking()
            where induction.CompanyId == companyId && !induction.IsDeleted
            join emp in db.Employees.AsNoTracking() on induction.EmployeeId equals emp.Id
            orderby induction.Status, emp.EmployeeCode
            select new
            {
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                induction.ChecklistNumber,
                induction.Status,
                Started = induction.StartDate,
                Due = induction.DueDate,
                Total = induction.InductionChecklistItems.Count(item => !item.IsDeleted),
                Done = induction.InductionChecklistItems.Count(item =>
                    !item.IsDeleted && (item.Status == "Completed" || item.VerificationStatus == "Verified" || item.Status == "NotApplicable" || item.Status == "Waived")),
            }).Take(500).ToListAsync(cancellationToken);

        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Checklist", "Status", "Progress %", "Started", "Due"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.EmployeeCode,
                row.Name,
                row.ChecklistNumber,
                row.Status,
                row.Total == 0 ? 0 : (int)Math.Round(row.Done * 100d / row.Total),
                row.Started.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.Due.HasValue ? row.Due.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "",
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> OffboardingCasesAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var rows = await (
            from off in db.Offboardings.AsNoTracking()
            where off.CompanyId == companyId && !off.IsDeleted
            join emp in db.Employees.AsNoTracking() on off.EmployeeId equals emp.Id
            orderby off.LastWorkingDate ?? off.ProposedLastWorkingDate descending
            select new
            {
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                off.SeparationType,
                off.Status,
                LastWorking = off.LastWorkingDate ?? off.ProposedLastWorkingDate,
            }).Take(500).ToListAsync(cancellationToken);

        return new ReportResultDto
        {
            Title = title,
            Columns = ["Code", "Name", "Separation", "Status", "Last working day"],
            Rows = rows.Select(IReadOnlyList<object?> (row) =>
            [
                row.EmployeeCode,
                row.Name,
                row.SeparationType,
                row.Status,
                row.LastWorking.HasValue ? row.LastWorking.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "",
            ]).ToList(),
        };
    }

    async Task<ReportResultDto> FilingRegisterAsync(long companyId, string title, CancellationToken cancellationToken)
    {
        var filings = await BuildFilingsAsync(companyId, 0, cancellationToken);
        return new ReportResultDto
        {
            Title = title,
            Columns = ["Filing", "Period", "Due date", "Amount", "Filed on", "Reference", "Filed by"],
            Rows = filings.OrderBy(row => row.DueDate).Select(IReadOnlyList<object?> (row) =>
            [
                row.Type,
                row.Period,
                row.DueDate,
                row.Amount ?? (object)"",
                row.FiledOn ?? "",
                row.Reference ?? "",
                row.FiledBy ?? "",
            ]).ToList(),
        };
    }

    async Task<ReportsOpsSnapshotDto> OpsAsync(long companyId, CancellationToken cancellationToken) => new()
    {
        Employees = await db.Employees.CountAsync(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted, cancellationToken),
        PendingExpenses = await db.ExpenseClaims.CountAsync(row => row.CompanyId == companyId && row.Status == "Pending" && !row.IsDeleted, cancellationToken),
        OpenTickets = await db.HelpDeskTickets.CountAsync(row => row.CompanyId == companyId && row.Status != "Closed" && !row.IsDeleted, cancellationToken),
        OpenJobs = await db.JobPostings.CountAsync(row => row.CompanyId == companyId && row.Status == "Open" && !row.IsDeleted, cancellationToken),
        ActiveSurveys = await db.Surveys.CountAsync(row => row.CompanyId == companyId && row.Status == "Open" && !row.IsDeleted, cancellationToken),
        TrainingPrograms = await db.TrainingPrograms.CountAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken),
    };

    async Task<PayrollRun?> LatestPayrollRunAsync(long companyId, CancellationToken cancellationToken) =>
        await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.PayrollYear).ThenByDescending(row => row.PayrollMonth)
            .FirstOrDefaultAsync(cancellationToken);

    async Task<List<EmpSnap>> LoadEmployeesAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await (
            from emp in db.Employees.AsNoTracking()
            where emp.CompanyId == companyId && !emp.IsDeleted
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            select new EmpSnap(emp.JoinDate, emp.TerminationDate, emp.IsActive, dept != null ? dept.Name : "—")).ToListAsync(cancellationToken);
        return rows;
    }

    static List<HeadcountMonthDto> BuildTrend(IReadOnlyList<EmpSnap> employees)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-(TrendMonths - 1));
        return Enumerable.Range(0, TrendMonths).Select(offset =>
        {
            var monthStart = start.AddMonths(offset);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var headcount = employees.Count(row =>
                row.JoinDate <= monthEnd
                && (row.TerminationDate is null || row.TerminationDate > monthEnd)
                && (row.IsActive || row.TerminationDate is not null));
            var joiners = employees.Count(row => row.JoinDate.Year == monthStart.Year && row.JoinDate.Month == monthStart.Month);
            var leavers = employees.Count(row => row.TerminationDate is DateOnly left && left.Year == monthStart.Year && left.Month == monthStart.Month);
            return new HeadcountMonthDto(monthStart.ToString("yyyy-MM", CultureInfo.InvariantCulture), headcount, joiners, leavers);
        }).ToList();
    }

    static List<DepartmentAttritionDto> BuildDepartments(IReadOnlyList<EmpSnap> employees)
    {
        var yearAgo = DateOnly.FromDateTime(DateTime.Today).AddYears(-1);
        return employees
            .GroupBy(row => string.IsNullOrWhiteSpace(row.Department) ? "—" : row.Department)
            .Select(group =>
            {
                var headcount = group.Count(row => row.IsActive);
                var leavers = group.Count(row => row.TerminationDate is DateOnly left && left >= yearAgo);
                var attrition = headcount == 0 ? (leavers > 0 ? 100d : 0d) : Math.Round(leavers * 1000d / (headcount + leavers / 2d)) / 10d;
                return new DepartmentAttritionDto(group.Key, headcount, leavers, attrition);
            })
            .OrderByDescending(row => row.Headcount)
            .ToList();
    }

    async Task<List<FilingDto>> BuildFilingsAsync(long companyId, int activeHeadcount, CancellationToken cancellationToken)
    {
        _ = activeHeadcount; // retained for callers; amounts now come from payroll ledgers when present
        var today = DateOnly.FromDateTime(DateTime.Today);
        var liabilityByMonth = await LoadStatutoryLiabilitiesAsync(companyId, cancellationToken);
        var templates = new List<(string Type, string Period, DateOnly Due, decimal? Amount)>();
        for (var offset = -2; offset <= 2; offset++)
        {
            var month = new DateOnly(today.Year, today.Month, 1).AddMonths(offset);
            var label = month.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            var key = $"{month.Year:0000}-{month.Month:00}";
            liabilityByMonth.TryGetValue(key, out var bag);
            templates.Add(("PF_ECR", label, new DateOnly(month.Year, month.Month, Math.Min(15, DateTime.DaysInMonth(month.Year, month.Month))).AddMonths(1), NullIfZero(bag.Pf)));
            templates.Add(("ESI", label, new DateOnly(month.Year, month.Month, Math.Min(15, DateTime.DaysInMonth(month.Year, month.Month))).AddMonths(1), NullIfZero(bag.Esi)));
            templates.Add(("TDS_CHALLAN", label, new DateOnly(month.Year, month.Month, 7).AddMonths(1), NullIfZero(bag.Tds)));
            templates.Add(("PT", label, new DateOnly(month.Year, month.Month, Math.Min(20, DateTime.DaysInMonth(month.Year, month.Month))).AddMonths(1), NullIfZero(bag.Pt)));
        }

        var quarterStartMonth = ((today.Month - 1) / 3) * 3 + 1;
        var qStart = new DateOnly(today.Year, quarterStartMonth, 1);
        templates.Add(("TDS_24Q", $"{qStart:MMM}-{qStart.AddMonths(2):MMM yyyy}", qStart.AddMonths(3).AddDays(30), null));
        templates.Add(("FORM_16", $"{today.Year - 1}-{today.Year}", new DateOnly(today.Year, 6, 15), null));
        var yearKey = $"{today.Year:0000}-06";
        liabilityByMonth.TryGetValue(yearKey, out var juneBag);
        templates.Add(("LWF", today.Year.ToString(CultureInfo.InvariantCulture), new DateOnly(today.Year, 6, 30), NullIfZero(juneBag.Lwf)));
        templates.Add(("SHOPS_RENEWAL", today.Year.ToString(CultureInfo.InvariantCulture), new DateOnly(today.Year, 12, 31), null));

        var states = await db.Settings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.SettingKey.StartsWith(FilingSettingPrefix))
            .ToDictionaryAsync(row => row.SettingKey, row => row.SettingValue ?? "", cancellationToken);

        return templates.Select(item =>
        {
            var id = StableGuid(item.Type + "|" + item.Period);
            states.TryGetValue(FilingSettingPrefix + id.ToString("D"), out var raw);
            FilingState? state = null;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try { state = JsonSerializer.Deserialize<FilingState>(raw, JsonOpts); }
                catch { /* ignore corrupt */ }
            }
            return new FilingDto
            {
                Id = id.ToString("D"),
                Type = item.Type,
                Period = item.Period,
                DueDate = item.Due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Amount = item.Amount,
                FiledOn = state?.FiledOn,
                Reference = state?.Reference,
                FiledBy = state?.FiledBy,
            };
        }).OrderBy(row => row.DueDate).ToList();
    }

    async Task<Dictionary<string, StatutoryBag>> LoadStatutoryLiabilitiesAsync(long companyId, CancellationToken cancellationToken)
    {
        var runs = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted
                && (row.Status == "Released" || row.Status == "Locked" || row.Status == "Approved" || row.Status == "Processed"))
            .Select(row => new { row.Id, row.PayrollYear, row.PayrollMonth })
            .ToListAsync(cancellationToken);
        if (runs.Count == 0) return new Dictionary<string, StatutoryBag>(StringComparer.OrdinalIgnoreCase);

        var runIds = runs.Select(row => row.Id).ToList();
        var lines = await db.PayrollLines.AsNoTracking()
            .Where(row => runIds.Contains(row.PayrollRunId) && !row.IsDeleted)
            .Select(row => new { row.Id, row.PayrollRunId })
            .ToListAsync(cancellationToken);
        var lineIds = lines.Select(row => row.Id).ToList();
        var components = lineIds.Count == 0
            ? []
            : await (
                from item in db.PayrollLineComponents.AsNoTracking()
                join component in db.PayrollComponents.AsNoTracking() on item.PayrollComponentId equals component.Id
                where lineIds.Contains(item.PayrollLineId) && !item.IsDeleted
                select new { item.PayrollLineId, component.Code, item.Amount, item.ComponentType }
            ).ToListAsync(cancellationToken);

        var lineToRun = lines.ToDictionary(row => row.Id, row => row.PayrollRunId);
        var runMeta = runs.ToDictionary(row => row.Id, row => $"{row.PayrollYear:0000}-{row.PayrollMonth:00}");
        var bags = new Dictionary<string, StatutoryBag>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in components)
        {
            if (!lineToRun.TryGetValue(item.PayrollLineId, out var runId)) continue;
            if (!runMeta.TryGetValue(runId, out var key)) continue;
            if (!bags.TryGetValue(key, out var bag)) bag = default;
            var code = item.Code.ToUpperInvariant();
            if (code is "PF" or "EMP_EPF" or "EMP_EPS") bag.Pf += item.Amount;
            else if (code is "ESI" or "EMP_ESI") bag.Esi += item.Amount;
            else if (code == "PT") bag.Pt += item.Amount;
            else if (code == "TDS") bag.Tds += item.Amount;
            else if (code is "LWF" or "EMP_LWF") bag.Lwf += item.Amount;
            bags[key] = bag;
        }
        return bags;
    }

    struct StatutoryBag
    {
        public decimal Pf;
        public decimal Esi;
        public decimal Pt;
        public decimal Tds;
        public decimal Lwf;
    }

    static decimal? NullIfZero(decimal amount) => amount == 0 ? null : amount;

    async Task<Dictionary<string, string>> LoadLastRunsAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await db.Settings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.SettingKey.StartsWith(LastRunSettingPrefix))
            .Select(row => new { row.SettingKey, row.SettingValue })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.SettingKey[LastRunSettingPrefix.Length..],
            row => row.SettingValue ?? "",
            StringComparer.OrdinalIgnoreCase);
    }

    async Task UpsertSettingAsync(long companyId, string key, string value, CancellationToken cancellationToken)
    {
        var row = await db.Settings.FirstOrDefaultAsync(item => item.CompanyId == companyId && item.SettingKey == key, cancellationToken);
        if (row is null)
        {
            db.Settings.Add(new Setting
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                SettingKey = key,
                SettingValue = value,
                ValueType = "json",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
            });
        }
        else
        {
            row.IsDeleted = false;
            row.DeletedDate = null;
            row.DeletedBy = null;
            row.SettingValue = value;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    static CustomReportDto? ParseCustom(Setting row)
    {
        if (string.IsNullOrWhiteSpace(row.SettingValue)) return null;
        try { return JsonSerializer.Deserialize<CustomReportDto>(row.SettingValue, JsonOpts); }
        catch { return null; }
    }

    static Guid StableGuid(string seed)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(seed));
        return new Guid(hash);
    }

    async Task<long> CompanyIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) throw new ProfileRuleException("Sign in again.");
        var companyId = await db.Users.AsNoTracking()
            .Where(row => row.Id == userId)
            .Select(row => (long?)row.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);
        if (companyId is null or 0) throw new ProfileRuleException("Company context is missing.");
        return companyId.Value;
    }

    void RequireViewer()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase))) return;
        if (currentUser.Permissions.Any(permission =>
                permission.Equals("Report.View", StringComparison.OrdinalIgnoreCase)
                || permission.Equals("Report.Export", StringComparison.OrdinalIgnoreCase)))
            return;
        throw new ProfileRuleException("You do not have access to reports.");
    }

    void RequireBuilder()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase))) return;
        if (currentUser.Permissions.Any(permission =>
                permission.Equals("Report.Create", StringComparison.OrdinalIgnoreCase)
                || permission.Equals("Report.Edit", StringComparison.OrdinalIgnoreCase)))
            return;
        throw new ProfileRuleException("You do not have access to the report builder.");
    }

    sealed record EmpSnap(DateOnly JoinDate, DateOnly? TerminationDate, bool IsActive, string Department);
    sealed record FilingState(string FiledOn, string Reference, string FiledBy);
}
