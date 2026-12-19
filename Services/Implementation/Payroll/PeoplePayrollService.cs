using System.Globalization;
using System.Text;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Payroll;
using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Hrms.Services.Implementation.Payroll.CountryPacks;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

public sealed class PeoplePayrollService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    PayrollCalculationCoordinator calculator,
    IPayrollGlobalStructureService globalStructure,
    PayrollCountryPackRegistry countryPacks,
    ILoanPayrollRecoveryService loanRecovery) : IPeoplePayrollService
{
    public Task<PeoplePayrollAccessDto> GetAccessContextAsync(CancellationToken cancellationToken)
    {
        var admin = currentUser.IsSystemAdmin;
        var roles = currentUser.Roles;
        var permissions = currentUser.Permissions;
        return Task.FromResult(new PeoplePayrollAccessDto(
            PeoplePayrollRules.CanCreate(admin, roles, permissions),
            PeoplePayrollRules.CanProcess(admin, roles, permissions),
            PeoplePayrollRules.CanApprove(admin, roles, permissions),
            PeoplePayrollRules.CanExport(admin, roles, permissions),
            PeoplePayrollRules.CanViewAmounts(admin, roles, permissions)));
    }

    public async Task<PayrollLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new PayrollLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Code ?? row.Name).ThenBy(row => row.Name)
            .Select(row => new { row.PublicId, row.Name, row.Code })
            .ToListAsync(cancellationToken);
        var unique = departments
            .GroupBy(row => ((row.Code ?? "") + "|" + row.Name).ToLowerInvariant())
            .Select(group => group.First())
            .Select(row => new PayrollLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToList();
        var companyCurrency = await db.Companies.AsNoTracking()
            .Where(row => row.Id == companyId)
            .Select(row => row.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken);
        await EmployeeCategoryCatalog.EnsureLookupsAsync(db, companyId, cancellationToken);
        var categories = (await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken))
            .Select(row => new PayrollLookupItemDto(Guid.Empty, row.Name, row.Code))
            .ToList();
        return new PayrollLookupsDto(
            employees,
            unique,
            PeoplePayrollRules.FilterStatuses,
            PeoplePayrollRules.Currencies,
            PeoplePayrollRules.PayslipStatuses,
            await MyDepartmentNameAsync(companyId, cancellationToken),
            string.IsNullOrWhiteSpace(companyCurrency) ? null : companyCurrency.Trim().ToUpperInvariant(),
            categories);
    }

    public async Task<PayrollDashboardDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        var configured = await db.EmployeeSalaries.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.SalaryStatus == "Active")
            .Select(row => row.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var configuredSet = configured.ToHashSet();
        var withSalary = employees.Count(id => configuredSet.Contains(id));
        var monthRuns = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.PayrollMonth == today.Month && row.PayrollYear == today.Year)
            .Select(row => new { row.Status, row.TotalGross, row.TotalNet })
            .ToListAsync(cancellationToken);
        var monthStatus = monthRuns.Count == 0
            ? "Not Started"
            : monthRuns.Any(row => row.Status == PeoplePayrollRules.Released)
                ? PeoplePayrollRules.Released
                : monthRuns.OrderByDescending(row => Array.IndexOf(PeoplePayrollRules.Workflow, row.Status)).First().Status;
        var pending = await db.PayrollRuns.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && PeoplePayrollRules.PendingApproval.Contains(row.Status), cancellationToken);
        var access = await GetAccessContextAsync(cancellationToken);
        var activities = await db.PayrollAuditLogs.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderByDescending(row => row.CreatedDate)
            .Take(8)
            .Select(row => new PayrollActivityDto(row.Id, row.ActionType, row.ActionStatus, row.Reason, row.CreatedDate))
            .ToListAsync(cancellationToken);
        return new PayrollDashboardDto(
            employees.Count,
            withSalary,
            employees.Count - withSalary,
            monthStatus,
            access.CanViewAmounts ? monthRuns.Sum(row => row.TotalGross) : null,
            access.CanViewAmounts ? monthRuns.Sum(row => row.TotalNet) : null,
            pending,
            access.CanViewAmounts,
            activities);
    }

    public async Task LockPayrollAsync(CancellationToken cancellationToken)
    {
        await AuditAsync("PAYROLL_LOCK", "Success", "Payroll module locked from dashboard.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PayrollRunKpiDto> GetRunKpisAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var weekEnd = today.AddDays(7);
        var rows = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Status, row.PayDate, row.PayrollMonth, row.PayrollYear, row.TotalNet })
            .ToListAsync(cancellationToken);
        return new PayrollRunKpiDto(
            rows.Count,
            rows.Count(row => row.Status == PeoplePayrollRules.Draft),
            rows.Count(row => PeoplePayrollRules.ProcessingBucket.Contains(row.Status)),
            rows.Count(row => PeoplePayrollRules.ProcessedBucket.Contains(row.Status)),
            rows.Count(row => row.Status == PeoplePayrollRules.Cancelled),
            rows.Where(row => row.PayrollMonth == today.Month && row.PayrollYear == today.Year).Sum(row => row.TotalNet),
            rows.Count(row => row.PayDate >= today && row.PayDate <= weekEnd && row.Status != PeoplePayrollRules.Cancelled && row.Status != PeoplePayrollRules.Released));
    }

    public async Task<PagedResult<PayrollRunDto>> SearchRunsAsync(PayrollRunFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var query = db.PayrollRuns.AsNoTracking().Where(row => row.CompanyId == companyId && !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.RunCode.Contains(term) || row.Status.Contains(term));
        }
        if (request.PeriodStartFrom is DateOnly from) query = query.Where(row => row.PeriodStart >= from);
        if (request.PeriodStartTo is DateOnly to) query = query.Where(row => row.PeriodStart <= to);
        if (request.PayDateFrom is DateOnly payFrom) query = query.Where(row => row.PayDate >= payFrom);
        if (request.PayDateTo is DateOnly payTo) query = query.Where(row => row.PayDate <= payTo);
        if (request.DepartmentId is Guid departmentId)
        {
            var departmentPk = await DepartmentPkAsync(departmentId, cancellationToken);
            var runIds = db.PayrollLines.AsNoTracking()
                .Where(line => line.CompanyId == companyId)
                .Join(db.Employees.AsNoTracking(), line => line.EmployeeId, emp => emp.Id, (line, emp) => new { line.PayrollRunId, emp.DepartmentId })
                .Where(row => row.DepartmentId == departmentPk)
                .Select(row => row.PayrollRunId);
            query = query.Where(row => runIds.Contains(row.Id));
        }

        var rows = await query.OrderByDescending(row => row.PayDate).ThenByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(request.Status))
            rows = rows.Where(row => PeoplePayrollRules.MatchesStatusFilter(row.Status, request.Status)).ToList();
        var total = rows.Count;
        var page = rows.Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToList();
        var ids = page.Select(row => row.Id).ToList();
        var counts = await db.PayrollLines.AsNoTracking()
            .Where(row => ids.Contains(row.PayrollRunId))
            .GroupBy(row => row.PayrollRunId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var countMap = counts.ToDictionary(row => row.Key, row => row.Count);
        var items = page.Select(row => MapRun(row, countMap.GetValueOrDefault(row.Id))).ToList();
        return PagedResult<PayrollRunDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<PayrollRunDetailDto> GetRunAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await RequireRunAsync(id, cancellationToken);
        var lines = await (
            from line in db.PayrollLines.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on line.EmployeeId equals emp.Id
            where line.PayrollRunId == run.Id
            orderby emp.EmployeeCode
            select new { line, emp.PublicId, emp.EmployeeCode, emp.FirstName, emp.LastName, emp.DepartmentId })
            .ToListAsync(cancellationToken);
        var departments = await DepartmentNamesAsync(lines.Select(row => row.DepartmentId).ToList(), cancellationToken);
        var mapped = lines.Select(row => new PayrollLineDto(
            row.line.PublicId,
            row.PublicId,
            row.EmployeeCode,
            (row.FirstName + " " + row.LastName).Trim(),
            row.DepartmentId is long deptId ? departments.GetValueOrDefault(deptId) : null,
            row.line.GrossAmount,
            row.line.TotalDeductions,
            row.line.NetAmount,
            row.line.PayableDays,
            row.line.Status)).ToList();
        return new PayrollRunDetailDto(MapRun(run, mapped.Count), mapped);
    }

    public async Task<IReadOnlyList<PayrollRunDeskRowDto>> GetRunDeskAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var runs = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        var roster = await RosterAsync(companyId, cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Id, row.Name })
            .ToListAsync(cancellationToken);
        var departmentNames = departments.ToDictionary(row => row.Id, row => row.Name);
        var scopeDepartmentIds = await ScopeDepartmentIdMapAsync(
            companyId,
            runs.Where(row => row.ScopeDepartmentId.HasValue).Select(row => row.ScopeDepartmentId!.Value).Distinct().ToList(),
            cancellationToken);
        var userIds = runs.Where(row => row.CreatedBy.HasValue).Select(row => row.CreatedBy!.Value).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(row => row.CompanyId == companyId && userIds.Contains(row.Id))
            .Select(row => new { row.Id, row.FirstName, row.LastName })
            .ToListAsync(cancellationToken);
        var userNames = users.ToDictionary(row => row.Id, row => $"{row.FirstName} {row.LastName}".Trim());
        var attention = await db.PayrollLines.AsNoTracking()
            .Where(line => line.CompanyId == companyId && !line.IsDeleted &&
                (line.VerificationStatus == "Query" || EF.Functions.Like(line.Status, "%fail%")))
            .Select(line => line.PayrollRunId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return runs.Select(row => new PayrollRunDeskRowDto(
            row.PublicId,
            row.RunCode,
            row.PeriodStart,
            row.PeriodEnd,
            row.Status,
            string.IsNullOrWhiteSpace(row.PayGroup) ? "Monthly" : row.PayGroup,
            DescribeEmployeeScope(row),
            DescribeScopeLabel(row, departmentNames),
            roster.Count(person => MatchesRunScope(person.DepartmentId, person.EmployeeCategoryCode, person.EmploymentType, person.EmploymentStatus, row, scopeDepartmentIds)),
            row.TotalGross,
            row.TotalDeductions,
            row.TotalNet,
            row.CreatedBy is long userId && userNames.TryGetValue(userId, out var creator) ? creator : null,
            row.CreatedDate,
            attention.Contains(row.Id),
            row.AttendanceFetchedAt,
            row.AttendanceApprovedAt,
            row.ScopeCategoryCodes)).ToList();
    }

    public async Task<PayrollRunBoardDto> GetRunBoardAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var run = await RequireRunAsync(id, cancellationToken);
        // Prefer the same authoritative scope used by attendance fetch (category + salary gate).
        var scopedIds = (await ScopedActiveEmployeesAsync(run, cancellationToken)).ToHashSet();
        var roster = (await RosterAsync(companyId, cancellationToken))
            .Where(person => scopedIds.Contains(person.Id))
            .ToList();
        var lines = await db.PayrollLines.AsNoTracking()
            .Where(line => line.PayrollRunId == run.Id && line.CompanyId == companyId && !line.IsDeleted)
            .ToListAsync(cancellationToken);
        var known = roster.Select(person => person.Id).ToHashSet();
        // Only hydrate missing employees that still have an active (non-deleted) payroll line.
        var missing = lines.Where(line => !known.Contains(line.EmployeeId)).Select(line => line.EmployeeId).Distinct().ToList();
        if (missing.Count > 0)
        {
            var extras = await db.Employees.IgnoreQueryFilters().AsNoTracking()
                .Where(emp => emp.CompanyId == companyId && missing.Contains(emp.Id))
                .Select(emp => new
                {
                    emp.Id,
                    emp.PublicId,
                    emp.EmployeeCode,
                    emp.FirstName,
                    emp.LastName,
                    emp.DepartmentId,
                    emp.EmployeeCategoryCode,
                    emp.EmploymentType,
                    emp.EmploymentStatus
                })
                .ToListAsync(cancellationToken);
            roster.AddRange(extras.Select(emp => new RosterPerson(
                emp.Id,
                emp.PublicId,
                emp.EmployeeCode,
                $"{emp.FirstName} {emp.LastName}".Trim(),
                emp.DepartmentId,
                emp.EmployeeCategoryCode,
                emp.EmploymentType,
                emp.EmploymentStatus)));
        }
        var departmentIds = roster.Where(person => person.DepartmentId.HasValue).Select(person => person.DepartmentId!.Value).Distinct().ToList();
        var departmentNames = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && departmentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var lineMap = lines.GroupBy(line => line.EmployeeId).ToDictionary(group => group.Key, group => group.First());
        var boardLines = roster
            .OrderBy(person => person.Code)
            .Select(person =>
            {
                lineMap.TryGetValue(person.Id, out var line);
                var failed = line != null && line.Status.Contains("fail", StringComparison.OrdinalIgnoreCase);
                var attendanceOnly = line != null && line.Status.Equals("Attendance", StringComparison.OrdinalIgnoreCase);
                var processStatus = line == null
                    ? "NotProcessed"
                    : failed
                        ? "Failed"
                        : attendanceOnly
                            ? "AttendanceReady"
                            : "Processed";
                return new PayrollRunBoardLineDto(
                    line?.PublicId,
                    person.PublicId,
                    person.Code,
                    person.Name,
                    person.DepartmentId is long departmentId && departmentNames.TryGetValue(departmentId, out var departmentName) ? departmentName : null,
                    line?.GrossAmount,
                    line?.TotalDeductions,
                    line?.NetAmount,
                    processStatus,
                    line == null || string.IsNullOrWhiteSpace(line.VerificationStatus) ? "Pending" : line.VerificationStatus,
                    line?.VerificationRemarks,
                    line?.WorkingDays,
                    line?.DaysWorked,
                    line?.PaidLeaveDays,
                    line?.OtherApprovedPaidDays,
                    line?.PayableDays,
                    line?.LopDays,
                    line?.LopDeductionAmount,
                    line == null || string.IsNullOrWhiteSpace(line.AttendanceReviewStatus) ? "Pending" : line.AttendanceReviewStatus,
                    line?.AttendanceReviewRemarks,
                    line?.UnpaidDays,
                    line?.WeeklyOffDays,
                    line?.HolidayDays,
                    line?.CalculationTrace,
                    ExtractTdsAmount(line?.CalculationTrace));
            })
            .ToList();
        var desk = (await GetRunDeskAsync(cancellationToken)).FirstOrDefault(row => row.Id == id)
            ?? throw new KeyNotFoundException("Payroll run was not found.");
        var attendanceRows = boardLines.Where(row => row.ProcessStatus is "AttendanceReady" or "Processed" or "Failed").ToList();
        return new PayrollRunBoardDto(
            desk,
            boardLines.Count(row => row.ProcessStatus == "Processed"),
            boardLines.Count(row => row.ProcessStatus == "Failed"),
            boardLines.Count(row => row.ProcessStatus == "NotProcessed"),
            boardLines.Count(row => row.VerificationStatus == "Verified"),
            boardLines.Count(row => row.VerificationStatus == "Query"),
            boardLines.Count(row => row.ProcessStatus == "Processed" && row.VerificationStatus == "Pending"),
            boardLines,
            attendanceRows.Count(row => row.AttendanceReviewStatus == "Approved"),
            attendanceRows.Count(row =>
                string.IsNullOrWhiteSpace(row.AttendanceReviewStatus) || row.AttendanceReviewStatus == "Pending"),
            attendanceRows.Count(row => row.AttendanceReviewStatus is "Exception" or "Query"));
    }

    public async Task<PayrollRunBoardDto> SetLineVerificationAsync(Guid id, Guid lineId, SavePayrollLineVerificationDto dto, CancellationToken cancellationToken)
    {
        RequireApprove();
        var run = await RequireRunTrackedAsync(id, cancellationToken);
        if (!run.Status.Equals(PeoplePayrollRules.Processing, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Line verification is available after payroll is processed and before it is sent to finance.");
        var normalized = dto.Status.Trim().ToLowerInvariant() switch
        {
            "verified" => "Verified",
            "query" or "query raised" => "Query",
            _ => throw new InvalidOperationException("Verification status must be Verified or Query.")
        };
        var remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
        if (normalized == "Query" && remarks is null)
            throw new InvalidOperationException("A remark is required when a query is raised.");
        if (remarks is { Length: > 500 }) remarks = remarks[..500];
        var line = await db.PayrollLines.FirstOrDefaultAsync(
            row => row.PublicId == lineId && row.PayrollRunId == run.Id && row.CompanyId == run.CompanyId,
            cancellationToken) ?? throw new KeyNotFoundException("Payroll line was not found.");
        line.VerificationStatus = normalized;
        line.VerificationRemarks = normalized == "Verified" ? null : remarks;
        line.ModifiedDate = DateTime.UtcNow;
        line.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_LINE_VERIFY", "Success", $"{run.RunCode} {normalized}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetRunBoardAsync(id, cancellationToken);
    }

    public async Task<PayrollRunBoardDto> UpdateDeskDetailAsync(Guid id, SavePayrollDeskDetailDto dto, CancellationToken cancellationToken)
    {
        RequireMaintain();
        var run = await RequireRunTrackedAsync(id, cancellationToken);
        if (run.Status.Equals(PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase)
            || run.Status.Equals(PeoplePayrollRules.Cancelled, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This payroll run can no longer be edited.");
        var employee = await db.Employees.FirstOrDefaultAsync(
            row => row.PublicId == dto.EmployeeId && row.CompanyId == run.CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var code = (dto.EmployeeCode ?? "").Trim();
        if (code.Length == 0 || code.Length > 30)
            throw new InvalidOperationException("Employee ID is required and must be 30 characters or less.");
        var name = (dto.EmployeeName ?? "").Trim();
        if (name.Length == 0)
            throw new InvalidOperationException("Employee name is required.");
        var (first, last) = SplitPersonName(name);
        var codeTaken = await db.Employees.AnyAsync(
            row => row.CompanyId == run.CompanyId && row.Id != employee.Id && row.EmployeeCode == code, cancellationToken);
        if (codeTaken)
            throw new InvalidOperationException($"Employee ID {code} is already used.");
        employee.EmployeeCode = code;
        employee.FirstName = first;
        employee.LastName = last;
        if (dto.DepartmentId is Guid departmentId && departmentId != Guid.Empty)
            employee.DepartmentId = await ScopeDepartmentAsync(departmentId, cancellationToken);
        employee.ModifiedDate = DateTime.UtcNow;
        employee.ModifiedBy = currentUser.UserId;

        if (dto.LineId is Guid lineId)
        {
            var line = await db.PayrollLines.FirstOrDefaultAsync(
                row => row.PublicId == lineId && row.PayrollRunId == run.Id && row.CompanyId == run.CompanyId && row.EmployeeId == employee.Id,
                cancellationToken) ?? throw new KeyNotFoundException("Payroll line was not found.");
            if (dto.GrossAmount is not decimal gross || dto.TotalDeductions is not decimal deductions || dto.NetAmount is not decimal net)
                throw new InvalidOperationException("Gross salary, deductions and net payable are required.");
            if (gross < 0 || deductions < 0 || net < 0)
                throw new InvalidOperationException("Amounts cannot be negative.");
            line.GrossAmount = RoundMoney(gross);
            line.TotalDeductions = RoundMoney(deductions);
            line.NetAmount = RoundMoney(net);
            ApplyDeskStatus(line, dto.Status, dto.Remarks);
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = currentUser.UserId;
            await FitComponentTotalsAsync(line, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await RecalculateAsync(run, cancellationToken);
        }
        await AuditAsync("PAYROLL_DESK_EDIT", "Success", run.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetRunBoardAsync(id, cancellationToken);
    }

    public async Task<PayrollRunDto> SendBackAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireApprove();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        // Allow send-back from Processing (pre-HR) or Processed (HR verified, pre-Finance) so corrections
        // can re-fetch / re-process without deleting the run or bypassing lifecycle via SQL.
        if (!row.Status.Equals(PeoplePayrollRules.Processing, StringComparison.OrdinalIgnoreCase)
            && !row.Status.Equals(PeoplePayrollRules.Processed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Only a Processing or Processed (HR verified, not yet Finance-approved) run can be sent back.");
        var lines = await db.PayrollLines
            .Where(line => line.PayrollRunId == row.Id && line.CompanyId == row.CompanyId && !line.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            if (line.Status.Contains("fail", StringComparison.OrdinalIgnoreCase)) continue;
            line.Status = "Attendance";
            line.GrossAmount = 0;
            line.TotalDeductions = 0;
            line.NetAmount = 0;
            line.LopDeductionAmount = 0;
            line.VerificationStatus = "Pending";
            line.VerificationRemarks = null;
            line.AttendanceReviewStatus = "Pending";
            line.AttendanceReviewRemarks = null;
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = currentUser.UserId;
        }
        row.Status = PeoplePayrollRules.Draft;
        row.ProcessedDate = null;
        row.ProcessedByUserId = null;
        row.AttendanceApprovedAt = null;
        // Keep AttendanceFetchedAt + day snapshot so HR re-approves without a full re-fetch.
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_RUN_SEND_BACK", "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapRunByIdAsync(row.Id, cancellationToken);
    }

    public async Task<PayrollRunDto> CreateRunAsync(SavePayrollRunDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        PeoplePayrollRules.ValidatePeriod(dto.PeriodStart, dto.PeriodEnd, dto.PayDate);
        var companyId = RequireCompany();
        var companyCurrency = await db.Companies.AsNoTracking()
            .Where(row => row.Id == companyId)
            .Select(row => row.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken);
        var currency = PeoplePayrollRules.NormalizeCurrency(
            string.IsNullOrWhiteSpace(dto.CurrencyCode) ? companyCurrency : dto.CurrencyCode);
        var runCode = await ResolveRunCodeAsync(companyId, PeoplePayrollRules.NormalizeRunCode(dto.RunCode), dto.PeriodStart, cancellationToken);
        if (await db.PayrollRuns.AnyAsync(row => row.CompanyId == companyId && row.RunCode == runCode, cancellationToken))
            throw new InvalidOperationException($"Run code {runCode} already exists.");
        var legal = await globalStructure.EnsureDefaultIndiaLegalEntityAsync(companyId, cancellationToken);
        var pack = countryPacks.ResolveApproved(legal.CountryCode);
        var row = new PayrollRun
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            RunCode = runCode,
            PeriodStart = dto.PeriodStart,
            PeriodEnd = dto.PeriodEnd,
            PayDate = dto.PayDate,
            CurrencyCode = currency,
            LegalEntityId = legal.Id,
            CountryCode = legal.CountryCode,
            CountryPackCode = pack.PackCode,
            Status = PeoplePayrollRules.Draft,
            PayGroup = NormalizePayGroup(dto.PayGroup),
            EmployeeScope = ResolveEmployeeScope(dto),
            ScopeDepartmentId = await ScopeDepartmentAsync(dto.DepartmentId, cancellationToken),
            ScopeCategoryCodes = await NormalizeScopeCategoriesAsync(companyId, dto.CategoryCodes, cancellationToken),
            PayrollMonth = dto.PeriodStart.Month,
            PayrollYear = dto.PeriodStart.Year,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        await globalStructure.SnapshotReportingFxAsync(row, requireRate: false, cancellationToken);
        db.PayrollRuns.Add(row);
        await AuditAsync("PAYROLL_RUN_CREATE", "Success", runCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return MapRun(row, 0);
    }

    public async Task<PayrollRunDto> UpdateRunAsync(Guid id, SavePayrollRunDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        PeoplePayrollRules.ValidatePeriod(dto.PeriodStart, dto.PeriodEnd, dto.PayDate);
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (row.Status != PeoplePayrollRules.Draft)
            throw new InvalidOperationException("Only draft runs can be edited.");
        var currency = PeoplePayrollRules.NormalizeCurrency(dto.CurrencyCode);
        var runCode = PeoplePayrollRules.NormalizeRunCode(dto.RunCode);
        if (!string.IsNullOrWhiteSpace(runCode) && !runCode.Equals(row.RunCode, StringComparison.OrdinalIgnoreCase))
        {
            if (await db.PayrollRuns.AnyAsync(item => item.CompanyId == row.CompanyId && item.RunCode == runCode && item.Id != row.Id, cancellationToken))
                throw new InvalidOperationException($"Run code {runCode} already exists.");
            row.RunCode = runCode;
        }
        row.PeriodStart = dto.PeriodStart;
        row.PeriodEnd = dto.PeriodEnd;
        row.PayDate = dto.PayDate;
        row.CurrencyCode = currency;
        row.PayGroup = NormalizePayGroup(dto.PayGroup);
        row.EmployeeScope = ResolveEmployeeScope(dto);
        row.ScopeDepartmentId = await ScopeDepartmentAsync(dto.DepartmentId, cancellationToken);
        row.ScopeCategoryCodes = await NormalizeScopeCategoriesAsync(row.CompanyId, dto.CategoryCodes, cancellationToken);
        row.PayrollMonth = dto.PeriodStart.Month;
        row.PayrollYear = dto.PeriodStart.Year;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_RUN_UPDATE", "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapRunByIdAsync(row.Id, cancellationToken);
    }

    public async Task<PayrollRunBoardDto> FetchAttendanceAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (row.Status != PeoplePayrollRules.Draft)
            throw new InvalidOperationException("Attendance can only be fetched while the run is in Draft.");
        await PinCountryPackAsync(row, cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var employees = await ScopedActiveEmployeesAsync(row, cancellationToken);
            var employeeSet = employees.ToHashSet();
            var existing = await db.PayrollLines
                .Where(line => line.PayrollRunId == row.Id && !line.IsDeleted)
            .ToListAsync(cancellationToken);
            // Drop lines for employees no longer in scope (e.g. superseded salary / category gate).
            foreach (var orphan in existing.Where(line => !employeeSet.Contains(line.EmployeeId)))
            {
                orphan.IsDeleted = true;
                orphan.DeletedDate = DateTime.UtcNow;
                orphan.DeletedBy = currentUser.UserId;
                orphan.ModifiedDate = DateTime.UtcNow;
                orphan.ModifiedBy = currentUser.UserId;
            }
            var byEmployee = existing.Where(line => !line.IsDeleted).ToDictionary(line => line.EmployeeId);
            foreach (var employeeId in employees)
            {
                if (!byEmployee.TryGetValue(employeeId, out var line))
                {
                    line = new PayrollLine
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                PayrollRunId = row.Id,
                        EmployeeId = employeeId,
                        Status = "Attendance",
                VerificationStatus = "Pending",
                        AttendanceReviewStatus = "Pending",
                        GrossAmount = 0,
                        TotalDeductions = 0,
                        NetAmount = 0,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.PayrollLines.Add(line);
                    byEmployee[employeeId] = line;
                }
                else if (!line.Status.Equals("Attendance", StringComparison.OrdinalIgnoreCase)
                    && !line.Status.Contains("fail", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep salary-calculated lines intact on re-fetch of a draft that somehow has them.
                    continue;
                }

                try
                {
                    var ledger = await calculator.BuildAttendanceLedgerAsync(
                        row.CompanyId, employeeId, row.PeriodStart, row.PeriodEnd, cancellationToken);
                    ApplyAttendanceSnapshot(line, ledger);
                    line.Status = "Attendance";
                    line.AttendanceReviewStatus = "Pending";
                    line.AttendanceReviewRemarks = IsCalendarFallback(ledger)
                        ? "No Time & Attendance punches for this period — calendar fallback (weekdays treated as LOP)."
                        : null;
                    line.GrossAmount = 0;
                    line.TotalDeductions = 0;
                    line.NetAmount = 0;
                    line.LopDeductionAmount = 0;
                    line.ModifiedDate = DateTime.UtcNow;
                    line.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
                    await ReplaceAttendanceDaysAsync(row, line, ledger.Days, cancellationToken);
                }
                catch (InvalidOperationException ex)
                {
                    // Last-resort calendar fallback so the Attendance table is never blank.
                    var fallback = PayrollAttendanceDayLedger.Build(
                        row.PeriodStart, row.PeriodEnd, Array.Empty<(DateOnly, string, int, string?)>(), Array.Empty<(DateOnly, decimal, bool, bool, string?, bool)>());
                    ApplyAttendanceSnapshot(line, fallback);
                    line.Status = "Attendance";
                    line.AttendanceReviewStatus = "Pending";
                    var fallbackNote = "No Time & Attendance punches for this period — calendar fallback (weekdays treated as LOP).";
                    var detail = ex.Message.Length > 400 ? ex.Message[..400] : ex.Message;
                    line.AttendanceReviewRemarks = $"{fallbackNote} ({detail})";
                    line.GrossAmount = 0;
                    line.TotalDeductions = 0;
                    line.NetAmount = 0;
                    line.LopDeductionAmount = 0;
                    line.ModifiedDate = DateTime.UtcNow;
                    line.ModifiedBy = currentUser.UserId;
                    await db.SaveChangesAsync(cancellationToken);
                    await ReplaceAttendanceDaysAsync(row, line, fallback.Days, cancellationToken);
                }
            }

            row.AttendanceFetchedAt = DateTime.UtcNow;
            row.AttendanceApprovedAt = null;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
            await AuditAsync("PAYROLL_ATTENDANCE_FETCH", "Success", row.RunCode, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return await GetRunBoardAsync(id, cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PayrollRunDto> ProcessRunAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (row.Status != PeoplePayrollRules.Draft)
            throw new InvalidOperationException("Only draft runs can be processed.");
        if (row.AttendanceFetchedAt is null)
            throw new InvalidOperationException("Fetch and approve attendance before calculating salary.");
        await PinCountryPackAsync(row, cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var existing = await db.PayrollLines
                .Where(line => line.PayrollRunId == row.Id && !line.IsDeleted)
                .ToListAsync(cancellationToken);
            if (existing.Count == 0)
                throw new InvalidOperationException("Fetch attendance before calculating salary.");

            var salaryEmployees = (await ScopedSalaryEmployeesAsync(row, cancellationToken)).ToHashSet();
            var salaryLines = existing.Where(line => salaryEmployees.Contains(line.EmployeeId)).ToList();
            if (salaryLines.Count == 0)
                throw new InvalidOperationException("No employees with an active salary mapping were found for this period.");

            var ready = salaryLines
                .Where(line => string.Equals(line.AttendanceReviewStatus, "Approved", StringComparison.OrdinalIgnoreCase)
                    && line.WorkingDays is > 0)
                .ToList();
            var blocked = salaryLines
                .Where(line => !string.Equals(line.AttendanceReviewStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (ready.Count == 0)
                throw new InvalidOperationException(
                    blocked.Count > 0
                        ? $"{blocked.Count} salary-mapped employee line(s) still need attendance approval (and a valid Working Days snapshot) before salary calculation."
                        : "No approved attendance snapshots with Working Days are ready for salary calculation. Re-fetch attendance first.");

            foreach (var line in ready)
            {
                var attendance = AttendanceFromLine(line);
                var result = await calculator.CalculateEmployeeAsync(
                    row.CompanyId, line.EmployeeId, row.PeriodStart, row.PeriodEnd, attendance, cancellationToken);
                // Stage 6 — post-tax LOAN_EMI enrichment (no-op unless company activation enabled).
                result = await loanRecovery.ApplyRecoveriesToResultAsync(
                    row.CompanyId, line.EmployeeId, row.Id, line.Id, row.PeriodStart, row.PeriodEnd,
                    result, persistPreviewAllocations: true, cancellationToken);
                await calculator.ApplyLineAsync(line, result, row.CompanyId, cancellationToken);
                line.Status = PeoplePayrollRules.Processing;
                line.VerificationStatus = "Pending";
                line.AttendanceReviewStatus = "Approved";
                line.ModifiedDate = DateTime.UtcNow;
                line.ModifiedBy = currentUser.UserId;
            }

        await db.SaveChangesAsync(cancellationToken);
        await RecalculateAsync(row, cancellationToken);
        row.Status = PeoplePayrollRules.Processing;
        row.ProcessedDate = DateTime.UtcNow;
        row.ProcessedByUserId = currentUser.UserId;
            row.AttendanceApprovedAt ??= DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_RUN_PROCESS", "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        return await MapRunByIdAsync(row.Id, cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<PayrollRunDto> CancelRunAsync(Guid id, CancellationToken cancellationToken) =>
        AdvanceAsync(id, PeoplePayrollRules.Draft, PeoplePayrollRules.Cancelled, "PAYROLL_RUN_CANCEL", true, cancellationToken);

    public async Task DeleteRunAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        var status = row.Status ?? "";
        // Locked / Released payslip periods stay immutable; earlier workflow states can be soft-deleted.
        if (status.Equals(PeoplePayrollRules.Locked, StringComparison.OrdinalIgnoreCase)
            || status.Equals(PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase)
            || status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Locked or released payroll runs cannot be deleted.");
        row.IsDeleted = true;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_RUN_DELETE", "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PayrollRunDto> VerifyHrAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (!row.Status.Equals(PeoplePayrollRules.Processing, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Run must be {PeoplePayrollRules.Processing} to move to {PeoplePayrollRules.Processed}.");
        var lines = await db.PayrollLines.Where(line => line.PayrollRunId == row.Id && line.CompanyId == row.CompanyId && !line.IsDeleted).ToListAsync(cancellationToken);
        if (lines.Count == 0)
            throw new InvalidOperationException("Process the payroll run before HR verification.");
        var blocked = lines.Where(line =>
            string.Equals(line.VerificationStatus, "Query", StringComparison.OrdinalIgnoreCase)
            || string.Equals(line.VerificationStatus, "Blocked", StringComparison.OrdinalIgnoreCase)
            || string.Equals(line.VerificationStatus, "Failed", StringComparison.OrdinalIgnoreCase)).ToList();
        if (blocked.Count > 0)
            throw new InvalidOperationException(
                $"{blocked.Count} employee line(s) still have unresolved verification queries. Resolve them before HR verify.");
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.VerificationStatus) || line.VerificationStatus == "Pending")
                line.VerificationStatus = "Verified";
        }
        return await AdvanceAsync(id, PeoplePayrollRules.Processing, PeoplePayrollRules.Processed, "PAYROLL_HR_VERIFY", false, cancellationToken);
    }

    public Task<PayrollRunDto> ApproveFinanceAsync(Guid id, CancellationToken cancellationToken) =>
        AdvanceAsync(id, PeoplePayrollRules.Processed, PeoplePayrollRules.Approved, "PAYROLL_FINANCE_APPROVE", false, cancellationToken);

    public async Task<PayrollRunDto> LockRunAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        var lines = await db.PayrollLines
            .Where(line => line.PayrollRunId == row.Id && line.CompanyId == row.CompanyId && !line.IsDeleted)
            .ToListAsync(cancellationToken);
        var incomplete = lines.Where(line =>
            !string.Equals(line.AttendanceReviewStatus, "Approved", StringComparison.OrdinalIgnoreCase)).ToList();
        if (incomplete.Count > 0)
            throw new InvalidOperationException(
                $"Attendance & LOP review is incomplete for {incomplete.Count} employee line(s). Approve attendance before lock.");
        await EnsureLineComponentsAsync(row, lines, cancellationToken);
        // Stage 6 financial commit point: Approved → Locked posts loan recoveries (idempotent; gated by activation).
        await loanRecovery.CommitRunRecoveriesAsync(row.CompanyId, row.Id, cancellationToken);
        return await AdvanceAsync(id, PeoplePayrollRules.Approved, PeoplePayrollRules.Locked, "PAYROLL_RUN_LOCK", false, cancellationToken);
    }

    public async Task<PayrollRunBoardDto> SetAttendanceReviewAsync(
        Guid id, Guid lineId, SavePayrollAttendanceReviewDto dto, CancellationToken cancellationToken)
    {
        RequireApprove();
        var run = await RequireRunTrackedAsync(id, cancellationToken);
        EnsureAttendanceReviewOpen(run.Status, run.AttendanceFetchedAt);
        var normalized = dto.Status.Trim().ToLowerInvariant() switch
        {
            "approved" => "Approved",
            "exception" or "query" => "Exception",
            "pending" => "Pending",
            _ => throw new InvalidOperationException("Attendance review status must be Approved, Exception, or Pending.")
        };
        var remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
        if (normalized == "Exception" && remarks is null)
            throw new InvalidOperationException("A remark is required when marking an attendance exception.");
        if (remarks is { Length: > 500 }) remarks = remarks[..500];
        var line = await db.PayrollLines.FirstOrDefaultAsync(
            row => row.PublicId == lineId && row.PayrollRunId == run.Id && row.CompanyId == run.CompanyId,
            cancellationToken) ?? throw new KeyNotFoundException("Payroll line was not found.");
        if (normalized == "Approved" && line.WorkingDays is null or <= 0)
            await EnsureAttendanceSnapshotAsync(run, line, cancellationToken);
        line.AttendanceReviewStatus = normalized;
        line.AttendanceReviewRemarks = normalized == "Approved" ? null : remarks;
        if (normalized == "Approved" && line.Status.Contains("fail", StringComparison.OrdinalIgnoreCase))
            line.Status = "Attendance";
        line.ModifiedDate = DateTime.UtcNow;
        line.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_ATTENDANCE_REVIEW", "Success", $"{run.RunCode} {normalized}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await RefreshAttendanceApprovedAtAsync(run, cancellationToken);
        return await GetRunBoardAsync(id, cancellationToken);
    }

    public async Task<PayrollRunBoardDto> ApproveAllAttendanceAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireApprove();
        var run = await RequireRunTrackedAsync(id, cancellationToken);
        EnsureAttendanceReviewOpen(run.Status, run.AttendanceFetchedAt);
        var lines = await db.PayrollLines
            .Where(line => line.PayrollRunId == run.Id && line.CompanyId == run.CompanyId && !line.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            if (string.Equals(line.AttendanceReviewStatus, "Exception", StringComparison.OrdinalIgnoreCase)
                || line.Status.Contains("fail", StringComparison.OrdinalIgnoreCase))
                continue;
            if (line.WorkingDays is null or <= 0)
                await EnsureAttendanceSnapshotAsync(run, line, cancellationToken);
            line.AttendanceReviewStatus = "Approved";
            line.AttendanceReviewRemarks = null;
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = currentUser.UserId;
        }
        await AuditAsync("PAYROLL_ATTENDANCE_APPROVE_ALL", "Success", run.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await RefreshAttendanceApprovedAtAsync(run, cancellationToken);
        return await GetRunBoardAsync(id, cancellationToken);
    }

    public async Task<PayrollAttendanceDrilldownDto> GetAttendanceDrilldownAsync(
        Guid id, Guid lineId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var run = await RequireRunAsync(id, cancellationToken);
        var line = await db.PayrollLines.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == lineId && row.PayrollRunId == run.Id && row.CompanyId == companyId,
                cancellationToken) ?? throw new KeyNotFoundException("Payroll line was not found.");
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == line.EmployeeId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");

        var snapshot = await db.PayrollAttendanceDays.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.PayrollLineId == line.Id)
            .OrderBy(row => row.AttendanceDate)
            .Select(row => new PayrollAttendanceDayDto(row.AttendanceDate, row.Kind, row.Unit, row.Source, row.Note))
            .ToListAsync(cancellationToken);

        IReadOnlyList<PayrollAttendanceDayDto> days = snapshot;
        if (days.Count == 0)
        {
            try
            {
                var ledger = await calculator.BuildAttendanceLedgerAsync(
                    companyId, line.EmployeeId, run.PeriodStart, run.PeriodEnd, cancellationToken);
                days = ledger.Days.Select(day => new PayrollAttendanceDayDto(
                    day.Date, day.Kind.ToString(), day.Unit, day.Source, day.Note)).ToList();
            }
            catch (InvalidOperationException)
            {
                days = Array.Empty<PayrollAttendanceDayDto>();
            }
        }

        return new PayrollAttendanceDrilldownDto(
            line.PublicId,
            employee.PublicId,
            employee.EmployeeCode,
            $"{employee.FirstName} {employee.LastName}".Trim(),
            line.WorkingDays,
            line.DaysWorked,
            line.PaidLeaveDays,
            line.OtherApprovedPaidDays,
            line.PayableDays,
            line.LopDays,
            line.LopDeductionAmount,
            line.AttendanceReviewStatus,
            days);
    }

    public async Task<PayrollRunDto> ReleaseRunAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireApprove();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (!row.Status.Equals(PeoplePayrollRules.Locked, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Lock the payroll period before releasing payslips.");
        var lines = await db.PayrollLines
            .Where(line => line.PayrollRunId == row.Id && !line.IsDeleted)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
            throw new InvalidOperationException("No payroll lines to release.");
        var unresolved = lines.Where(line =>
            !string.Equals(line.VerificationStatus, "Verified", StringComparison.OrdinalIgnoreCase)).ToList();
        if (unresolved.Count > 0)
            throw new InvalidOperationException(
                $"{unresolved.Count} employee line(s) are not verified. Complete HR verification before release.");
        await EnsureLineComponentsAsync(row, lines, cancellationToken);
        var lineIds = lines.Select(line => line.Id).ToList();
        var existing = await db.Payslips
            .Where(slip => lineIds.Contains(slip.PayrollLineId))
            .Select(slip => slip.PayrollLineId)
            .ToListAsync(cancellationToken);
        var seen = existing.ToHashSet();
        var seq = 1;
        await AetramPayrollCatalog.EnsureAsync(db, row.CompanyId, cancellationToken);
        var defaultTemplate = await db.PayslipTemplates.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId && item.IsActive)
            .OrderByDescending(item => item.IsDefault)
            .ThenBy(item => item.Id)
            .Select(item => new { item.Id, item.Code, item.LayoutStyle, item.PasswordType })
            .FirstOrDefaultAsync(cancellationToken);
        var passwordType = defaultTemplate?.PasswordType ?? "Pan";
        foreach (var line in lines)
        {
            line.Status = PeoplePayrollRules.Released;
            if (!seen.Add(line.Id)) continue;
            db.Payslips.Add(new Payslip
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                PayrollLineId = line.Id,
                PayslipNumber = $"PS-{row.PayrollYear:0000}-{row.PayrollMonth:00}-{seq:000}",
                Status = "Published",
                RevisionNumber = 1,
                PasswordType = PayslipAppearance.NormalizePasswordType(passwordType),
                TemplateId = defaultTemplate?.Id,
                TemplateCode = defaultTemplate?.Code,
                LayoutStyle = PayslipLayoutStyles.Normalize(defaultTemplate?.LayoutStyle),
                PublishedDate = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            seq++;
        }
        row.Status = PeoplePayrollRules.Released;
        row.ReleasedDate = DateTime.UtcNow;
        row.ReleasedByUserId = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync("PAYROLL_RUN_RELEASE", "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapRunByIdAsync(row.Id, cancellationToken);
    }

    public async Task<PayrollFileDto> ExportDumpAsync(Guid id, CancellationToken cancellationToken)
    {
        var detail = await GetRunAsync(id, cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine("EmployeeCode,EmployeeName,Department,Gross,Deductions,Net,Status,PayableDays");
        foreach (var line in detail.Lines)
        {
            builder.Append(Csv(line.EmployeeCode)).Append(',')
                .Append(Csv(line.EmployeeName)).Append(',')
                .Append(Csv(line.DepartmentName ?? "")).Append(',')
                .Append(line.GrossAmount.ToString("0.00")).Append(',')
                .Append(line.TotalDeductions.ToString("0.00")).Append(',')
                .Append(line.NetAmount.ToString("0.00")).Append(',')
                .Append(Csv(line.Status)).Append(',')
                .Append(line.PayableDays?.ToString("0.##") ?? "").AppendLine();
        }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
        return new PayrollFileDto(bytes, $"{detail.Run.RunCode}-dump.csv", "text/csv");
    }

    public async Task<PayrollOversightLookupsDto> GetOversightLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var runs = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderByDescending(row => row.PayDate)
            .Select(row => new { row.PublicId, row.RunCode, row.Status, row.PeriodStart })
            .ToListAsync(cancellationToken);
        var runItems = runs
            .Select(row => new PayrollLookupItemDto(row.PublicId, $"{row.RunCode} · {row.Status} · {row.PeriodStart:MMM yyyy}", row.RunCode))
            .ToList();
        var actions = await db.PayrollAuditLogs.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => row.ActionType)
            .Distinct()
            .OrderBy(row => row)
            .ToListAsync(cancellationToken);
        var statuses = await db.PayrollAuditLogs.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => row.ActionStatus)
            .Distinct()
            .OrderBy(row => row)
            .ToListAsync(cancellationToken);
        return new PayrollOversightLookupsDto(runItems, PeoplePayrollRules.Workflow, actions, statuses);
    }

    public async Task<PagedResult<PayrollAuditRowDto>> SearchAuditAsync(PayrollAuditFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var query =
            from log in db.PayrollAuditLogs.AsNoTracking()
            join user in db.Users.AsNoTracking() on log.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            where log.CompanyId == companyId
            select new { log, user };
        if (!string.IsNullOrWhiteSpace(request.ActionType))
        {
            var action = request.ActionType.Trim();
            query = query.Where(row => row.log.ActionType == action);
        }
        if (!string.IsNullOrWhiteSpace(request.ActionStatus))
        {
            var status = request.ActionStatus.Trim();
            query = query.Where(row => row.log.ActionStatus == status);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row =>
                row.log.ActionType.Contains(term) ||
                (row.log.Reason ?? "").Contains(term) ||
                (row.user != null && (row.user.FirstName + " " + row.user.LastName).Contains(term)));
        }
        if (request.FromDate is DateTime fromDate)
            query = query.Where(row => row.log.CreatedDate >= fromDate);
        if (request.ToDate is DateTime toDate)
        {
            var end = toDate.Date.AddDays(1);
            query = query.Where(row => row.log.CreatedDate < end);
        }
        if (!string.IsNullOrWhiteSpace(request.RunCode))
        {
            var code = request.RunCode.Trim();
            query = query.Where(row => (row.log.Reason ?? "").Contains(code));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.log.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var userIds = page.Where(row => row.user != null).Select(row => row.user!.Id).Distinct().ToList();
        var roleRows = userIds.Count == 0
            ? []
            : await (
                from link in db.UserRoles.AsNoTracking()
                join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
                where userIds.Contains(link.UserId) && !link.IsDeleted
                select new { link.UserId, role.Name }).ToListAsync(cancellationToken);
        var roleNames = roleRows
            .GroupBy(row => row.UserId)
            .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(row => row.Name).Distinct()));
        var items = page.Select(row => new PayrollAuditRowDto(
            row.log.Id,
            row.log.CreatedDate,
            row.user is null ? null : (row.user.FirstName + " " + row.user.LastName).Trim(),
            row.log.ActionType,
            row.log.ActionStatus,
            row.log.Reason,
            row.log.IpAddress,
            row.user is null ? null : roleNames.GetValueOrDefault(row.user.Id))).ToList();
        return PagedResult<PayrollAuditRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<IReadOnlyList<PayrollMonthSummaryDto>> GetMonthlySummaryAsync(int? year, int? month, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var access = await GetAccessContextAsync(cancellationToken);
        var query = db.PayrollRuns.AsNoTracking().Where(row => row.CompanyId == companyId && row.Status != PeoplePayrollRules.Cancelled && row.PayrollYear != null && row.PayrollMonth != null);
        if (year is int selectedYear) query = query.Where(row => row.PayrollYear == selectedYear);
        if (month is int selectedMonth) query = query.Where(row => row.PayrollMonth == selectedMonth);
        var rows = await query
            .Select(row => new { Year = row.PayrollYear!.Value, Month = row.PayrollMonth!.Value, row.Status, row.TotalGross, row.TotalDeductions, row.TotalNet, row.PayDate })
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(row => new { row.Year, row.Month })
            .OrderByDescending(group => group.Key.Year).ThenByDescending(group => group.Key.Month)
            .Select(group =>
            {
                var latest = group.OrderByDescending(row => row.PayDate).First();
                return new PayrollMonthSummaryDto(
                    group.Key.Year,
                    group.Key.Month,
                    new DateOnly(group.Key.Year, group.Key.Month, 1).ToString("MMM yyyy"),
                    group.Count(),
                    access.CanViewAmounts ? group.Sum(row => row.TotalGross) : 0,
                    access.CanViewAmounts ? group.Sum(row => row.TotalDeductions) : 0,
                    access.CanViewAmounts ? group.Sum(row => row.TotalNet) : 0,
                    latest.Status);
            })
            .ToList();
    }

    public async Task<PayrollReportPackDto> GetReportPackAsync(int? year, int? month, Guid? departmentId, string? payGroup, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var access = await GetAccessContextAsync(cancellationToken);
        var show = access.CanViewAmounts;
        long? departmentPk = departmentId is Guid department && department != Guid.Empty
            ? await DepartmentPkAsync(department, cancellationToken)
            : null;
        var runs = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Status != PeoplePayrollRules.Cancelled && row.Status != PeoplePayrollRules.Draft)
            .ToListAsync(cancellationToken);
        if (year is int selectedYear)
            runs = runs.Where(row => row.PayrollYear == selectedYear || row.PeriodStart.Year == selectedYear).ToList();
        if (!string.IsNullOrWhiteSpace(payGroup))
        {
            var group = payGroup.Trim();
            runs = runs.Where(row => string.Equals(string.IsNullOrWhiteSpace(row.PayGroup) ? "Monthly" : row.PayGroup, group, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var trendRuns = runs;
        if (month is int selectedMonth)
            runs = runs.Where(row => row.PayrollMonth == selectedMonth || row.PeriodStart.Month == selectedMonth).ToList();
        var runIds = runs.Select(row => row.Id).ToList();
        var lines = runIds.Count == 0
            ? []
            : await db.PayrollLines.AsNoTracking()
                .Where(row => row.CompanyId == companyId && runIds.Contains(row.PayrollRunId) && !row.IsDeleted)
                .ToListAsync(cancellationToken);
        var employeeIds = lines.Select(row => row.EmployeeId).Distinct().ToList();
        var people = employeeIds.Count == 0
            ? []
            : await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == companyId && employeeIds.Contains(row.Id))
                .Select(row => new { row.Id, row.EmployeeCode, row.FirstName, row.LastName, row.DepartmentId })
                .ToListAsync(cancellationToken);
        if (departmentPk is long departmentIdPk)
        {
            var allowed = people.Where(row => row.DepartmentId == departmentIdPk).Select(row => row.Id).ToHashSet();
            lines = lines.Where(row => allowed.Contains(row.EmployeeId)).ToList();
            people = people.Where(row => allowed.Contains(row.Id)).ToList();
            employeeIds = people.Select(row => row.Id).ToList();
        }
        var departmentIds = people.Where(row => row.DepartmentId.HasValue).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var departmentNames = departmentIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.AsNoTracking()
                .Where(row => row.CompanyId == companyId && departmentIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var lineIds = lines.Select(row => row.Id).ToList();
        var components = lineIds.Count == 0
            ? []
            : await (
                from lineComponent in db.PayrollLineComponents.AsNoTracking()
                join component in db.PayrollComponents.AsNoTracking() on lineComponent.PayrollComponentId equals component.Id
                where lineComponent.CompanyId == companyId && lineIds.Contains(lineComponent.PayrollLineId) && !lineComponent.IsDeleted
                select new { component.Code, component.Name, lineComponent.Amount }).ToListAsync(cancellationToken);
        var banks = employeeIds.Count == 0
            ? []
            : await db.EmployeeBankAccounts.AsNoTracking()
                .Where(row => row.CompanyId == companyId && employeeIds.Contains(row.EmployeeId) && !row.IsDeleted)
                .Select(row => new { row.EmployeeId, row.BankName, row.AccountLast4, row.IfscCode, row.IsPrimary })
                .ToListAsync(cancellationToken);
        var bankByEmployee = banks
            .GroupBy(row => row.EmployeeId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.IsPrimary).First());
        decimal Money(decimal value) => show ? value : 0;
        var componentSlices = components
            .GroupBy(row => string.IsNullOrWhiteSpace(row.Name) ? row.Code : row.Name)
            .Select(group => new PayrollReportSliceDto(group.Key, Money(group.Sum(row => row.Amount))))
            .OrderByDescending(row => row.Amount)
            .ToList();
        var statutory = components
            .Where(row => IsStatutory(row.Code, row.Name))
            .GroupBy(row => string.IsNullOrWhiteSpace(row.Name) ? row.Code : row.Name)
            .Select(group => new PayrollReportSliceDto(group.Key, Money(group.Sum(row => row.Amount))))
            .OrderByDescending(row => row.Amount)
            .ToList();
        var peopleById = people.ToDictionary(row => row.Id);
        var employees = lines
            .GroupBy(row => row.EmployeeId)
            .Select(group =>
            {
                peopleById.TryGetValue(group.Key, out var person);
                bankByEmployee.TryGetValue(group.Key, out var bank);
                var departmentName = person?.DepartmentId is long dept && departmentNames.TryGetValue(dept, out var name) ? name : null;
                return new PayrollReportPersonDto(
                    person?.EmployeeCode ?? "",
                    person is null ? "" : $"{person.FirstName} {person.LastName}".Trim(),
                    departmentName,
                    Money(group.Sum(row => row.GrossAmount)),
                    Money(group.Sum(row => row.TotalDeductions)),
                    Money(group.Sum(row => row.NetAmount)),
                    show ? bank?.BankName : null,
                    show ? bank?.AccountLast4 : null,
                    show ? bank?.IfscCode : null);
            })
            .OrderBy(row => row.EmployeeCode)
            .ToList();
        var departments = employees
            .GroupBy(row => string.IsNullOrWhiteSpace(row.DepartmentName) ? "No department" : row.DepartmentName)
            .Select(group => new PayrollReportDepartmentDto(
                group.Key,
                group.Count(),
                group.Sum(row => row.Gross),
                group.Sum(row => row.Deductions),
                group.Sum(row => row.Net)))
            .OrderBy(row => row.DepartmentName)
            .ToList();
        var trend = trendRuns
            .GroupBy(row => new { Year = row.PayrollYear ?? row.PeriodStart.Year, Month = row.PayrollMonth ?? row.PeriodStart.Month })
            .OrderBy(group => group.Key.Year).ThenBy(group => group.Key.Month)
            .Select(group => new PayrollMonthSummaryDto(
                group.Key.Year,
                group.Key.Month,
                new DateOnly(group.Key.Year, group.Key.Month, 1).ToString("MMM yyyy"),
                group.Count(),
                Money(group.Sum(row => row.TotalGross)),
                Money(group.Sum(row => row.TotalDeductions)),
                Money(group.Sum(row => row.TotalNet)),
                group.OrderByDescending(row => row.CreatedDate).First().Status))
            .ToList();
        return new PayrollReportPackDto(
            employees.Count,
            Money(lines.Sum(row => row.GrossAmount)),
            Money(lines.Sum(row => row.TotalDeductions)),
            Money(lines.Sum(row => row.NetAmount)),
            componentSlices,
            trend,
            employees,
            departments,
            statutory);
    }

    static bool IsStatutory(string code, string name)
    {
        var text = $"{code} {name}".ToUpperInvariant();
        return text.Contains("PF") || text.Contains("ESI") || text.Contains("PROFESSIONAL TAX") || text.Contains(" PT") || text.StartsWith("PT ") || text.Contains("TDS") || text.Contains("VPF");
    }

    static decimal? ExtractTdsAmount(string? calculationTrace)
    {
        if (string.IsNullOrWhiteSpace(calculationTrace)) return null;
        foreach (var part in calculationTrace.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!part.StartsWith("TDS=", StringComparison.OrdinalIgnoreCase)) continue;
            var token = part.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            var value = token["TDS=".Length..];
            if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
                return amount;
        }
        return null;
    }

    public async Task<PayrollFileDto> ExportFilteredDumpAsync(PayrollDumpFilter filter, CancellationToken cancellationToken)
    {
        Guid id;
        if (filter.PayrollRunId is Guid runId && runId != Guid.Empty)
        {
            id = runId;
        }
        else
        {
            var companyId = RequireCompany();
            var query = db.PayrollRuns.AsNoTracking().Where(row => row.CompanyId == companyId);
            if (filter.Year is int year) query = query.Where(row => row.PayrollYear == year);
            if (filter.Month is int month) query = query.Where(row => row.PayrollMonth == month);
            var candidates = await query.OrderByDescending(row => row.PayDate).ThenByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(filter.Status))
                candidates = candidates.Where(row => PeoplePayrollRules.MatchesStatusFilter(row.Status, filter.Status)).ToList();
            else
            {
                var released = candidates.Where(row => row.Status == PeoplePayrollRules.Released).ToList();
                if (released.Count > 0) candidates = released;
            }
            var chosen = candidates.FirstOrDefault()
                ?? throw new InvalidOperationException("No processed payroll run matches the selected period.");
            id = chosen.PublicId;
        }

        var detail = await GetRunAsync(id, cancellationToken);
        var lines = detail.Lines.ToList();
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            lines = lines.Where(line =>
                line.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                line.EmployeeName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (lines.Count == 0)
            throw new InvalidOperationException("No payroll lines match the selected filters.");

        var builder = new StringBuilder();
        builder.AppendLine("EmployeeCode,EmployeeName,Department,Gross,Deductions,Net,Status,PayableDays");
        foreach (var line in lines)
        {
            builder.Append(Csv(line.EmployeeCode)).Append(',')
                .Append(Csv(line.EmployeeName)).Append(',')
                .Append(Csv(line.DepartmentName ?? "")).Append(',')
                .Append(line.GrossAmount.ToString("0.00")).Append(',')
                .Append(line.TotalDeductions.ToString("0.00")).Append(',')
                .Append(line.NetAmount.ToString("0.00")).Append(',')
                .Append(Csv(line.Status)).Append(',')
                .Append(line.PayableDays?.ToString("0.##") ?? "").AppendLine();
        }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
        return new PayrollFileDto(bytes, $"{detail.Run.RunCode}-dump.csv", "text/csv");
    }

    public async Task<PagedResult<PayslipAdminDto>> SearchPayslipsAsync(PayslipAdminFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var access = await GetAccessContextAsync(cancellationToken);
        long? employeePk = request.EmployeeId is Guid employeeId
            ? await db.Employees.AsNoTracking().Where(row => row.PublicId == employeeId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : null;
        long? departmentPk = request.DepartmentId is Guid departmentId
            ? await DepartmentPkAsync(departmentId, cancellationToken)
            : null;
        long? runPk = request.PayrollRunId is Guid runId
            ? await db.PayrollRuns.AsNoTracking().Where(row => row.PublicId == runId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : null;

        var query =
            from view in db.VPayslipLists.AsNoTracking()
            join slip in db.Payslips.AsNoTracking() on view.PayslipId equals slip.Id
            join emp in db.Employees.AsNoTracking() on view.EmployeeId equals emp.Id
            where view.CompanyId == companyId && !slip.IsDeleted
            select new { view, slip, emp };

        if (employeePk is long empId) query = query.Where(row => row.view.EmployeeId == empId);
        if (departmentPk is long deptId) query = query.Where(row => row.emp.DepartmentId == deptId);
        if (runPk is long payrollRunId) query = query.Where(row => row.view.PayrollRunId == payrollRunId);
        if (request.Month is int month) query = query.Where(row => row.view.PayrollMonth == month);
        if (request.Year is int year) query = query.Where(row => row.view.PayrollYear == year);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            var released = status.Equals("Released", StringComparison.OrdinalIgnoreCase) || status.Equals("Published", StringComparison.OrdinalIgnoreCase);
            query = released
                ? query.Where(row => row.view.Status == "Published" || row.view.Status == "Released" || row.slip.Status == "Published" || row.slip.Status == "Released")
                : query.Where(row => row.view.Status == status || row.slip.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.view.EmployeeName.Contains(term) || row.view.EmployeeCode.Contains(term) || row.view.RunCode.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var page = await query
            .OrderByDescending(row => row.view.PayrollYear).ThenByDescending(row => row.view.PayrollMonth).ThenBy(row => row.view.EmployeeCode)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var departments = await DepartmentNamesAsync(page.Select(row => row.emp.DepartmentId).ToList(), cancellationToken);
        var items = page.Select(row => new PayslipAdminDto(
            row.slip.PublicId,
            row.emp.PublicId,
            row.view.EmployeeName,
            row.view.EmployeeCode,
            row.emp.DepartmentId is long dept ? departments.GetValueOrDefault(dept) : null,
            row.view.RunCode,
            row.view.PayrollMonth ?? 0,
            row.view.PayrollYear ?? 0,
            row.view.CurrencyCode,
            row.view.GrossAmount,
            row.view.TotalDeductions,
            access.CanViewAmounts ? row.view.NetAmount : 0,
            row.slip.Status == "Published" ? PeoplePayrollRules.Released : row.slip.Status,
            row.slip.PublishedDate,
            row.slip.CreatedDate,
            row.slip.FirstViewedDate)).ToList();
        return PagedResult<PayslipAdminDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<PayslipViewDto> GetPayslipDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var slip = await db.Payslips.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        return await calculator.ViewAsync(slip.Id, companyId, cancellationToken);
    }

    public async Task<PayrollFileDto> DownloadPayslipAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var slip = await db.Payslips.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        var view = await db.VPayslipLists.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PayslipId == slip.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        var dto = new MyPayslipDto(
            slip.PublicId,
            view.PayrollYear ?? 0,
            view.PayrollMonth ?? 0,
            $"{view.PayrollYear:0000}-{view.PayrollMonth:00}",
            view.GrossAmount,
            view.TotalDeductions,
            view.NetAmount,
            slip.Status == "Published" ? PeoplePayrollRules.Released : slip.Status,
            view.EmployeeCode,
            view.EmployeeName);
        var document = await calculator.DocumentAsync(slip.Id, companyId, cancellationToken);
        var file = new PayrollFileDto(PayslipPdfBuilder.Build(document), $"Payslip-{view.EmployeeCode}-{dto.Period}.pdf", "application/pdf");
        var tracked = await db.Payslips.FirstOrDefaultAsync(row => row.Id == slip.Id && row.CompanyId == companyId, cancellationToken);
        if (tracked is not null && tracked.FirstViewedDate is null)
        {
            tracked.FirstViewedDate = DateTime.UtcNow;
            tracked.ModifiedDate = DateTime.UtcNow;
            tracked.ModifiedBy = currentUser.UserId;
            await db.SaveChangesAsync(cancellationToken);
        }
        return file;
    }

    async Task<PayrollRunDto> AdvanceAsync(Guid id, string from, string to, string action, bool writeNotApprove, CancellationToken cancellationToken)
    {
        if (writeNotApprove) RequireWrite();
        else RequireApprove();
        var row = await RequireRunTrackedAsync(id, cancellationToken);
        if (!row.Status.Equals(from, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Run must be {from} to move to {to}.");
        row.Status = to;
        if (to == PeoplePayrollRules.Approved)
        {
            row.ApprovedDate = DateTime.UtcNow;
            row.ApprovedByUserId = currentUser.UserId;
        }
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync(action, "Success", row.RunCode, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapRunByIdAsync(row.Id, cancellationToken);
    }

    async Task RecalculateAsync(PayrollRun row, CancellationToken cancellationToken)
    {
        var totals = await db.PayrollLines.AsNoTracking()
            .Where(line => line.PayrollRunId == row.Id)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Gross = group.Sum(line => line.GrossAmount),
                Deduct = group.Sum(line => line.TotalDeductions),
                Net = group.Sum(line => line.NetAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);
        row.TotalGross = totals?.Gross ?? 0;
        row.TotalDeductions = totals?.Deduct ?? 0;
        row.TotalNet = totals?.Net ?? 0;
    }

    async Task<string> ResolveRunCodeAsync(long companyId, string requested, DateOnly periodStart, CancellationToken cancellationToken)
    {
        var existing = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => row.RunCode)
            .ToListAsync(cancellationToken);
        var taken = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        // Requested codes (e.g. PR-2026-11) must stay unique per company. When a department-scoped
        // run reuses the month code after another scope already claimed it, allocate PR-2026-11-02+.
        if (!string.IsNullOrWhiteSpace(requested))
        {
            if (!taken.Contains(requested)) return requested;
            for (var index = 2; index <= 99; index++)
            {
                var candidate = $"{requested}-{index:00}";
                if (candidate.Length > 50) break;
                if (!taken.Contains(candidate)) return candidate;
            }

            throw new InvalidOperationException($"Run code {requested} already exists.");
        }

        var prefix = $"PAY-{periodStart:yyyy-MM}-";
        for (var index = 1; index <= 99; index++)
        {
            var code = $"{prefix}{index:00}";
            if (!taken.Contains(code)) return code;
        }

        throw new InvalidOperationException("Unable to allocate a run code for this period.");
    }

    async Task<PayrollRun> RequireRunAsync(Guid id, CancellationToken cancellationToken) =>
        await db.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == RequireCompany() && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Payroll run was not found.");

    async Task<PayrollRun> RequireRunTrackedAsync(Guid id, CancellationToken cancellationToken) =>
        await db.PayrollRuns.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == RequireCompany() && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Payroll run was not found.");

    async Task<PayrollRunDto> MapRunByIdAsync(long id, CancellationToken cancellationToken)
    {
        var row = await db.PayrollRuns.AsNoTracking().FirstAsync(item => item.Id == id, cancellationToken);
        var count = await db.PayrollLines.AsNoTracking().CountAsync(line => line.PayrollRunId == id, cancellationToken);
        return MapRun(row, count);
    }

    static PayrollRunDto MapRun(PayrollRun row, int lineCount) => new(
        row.PublicId,
        row.RunCode,
        row.PeriodStart,
        row.PeriodEnd,
        row.PayDate,
        row.CurrencyCode,
        row.Status,
        row.TotalGross,
        row.TotalDeductions,
        row.TotalNet,
        lineCount,
        row.CreatedDate,
        row.ProcessedDate,
        row.ApprovedDate,
        row.ReleasedDate);

    static void EnsureAttendanceReviewOpen(string status, DateTime? attendanceFetchedAt)
    {
        if (status.Equals(PeoplePayrollRules.Draft, StringComparison.OrdinalIgnoreCase) && attendanceFetchedAt is not null)
            return;
        if (status.Equals(PeoplePayrollRules.Processing, StringComparison.OrdinalIgnoreCase)
            || status.Equals(PeoplePayrollRules.Processed, StringComparison.OrdinalIgnoreCase)
            || status.Equals(PeoplePayrollRules.Approved, StringComparison.OrdinalIgnoreCase))
            return;

        if (status.Equals(PeoplePayrollRules.Locked, StringComparison.OrdinalIgnoreCase)
            || status.Equals(PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase)
            || status.Equals(PeoplePayrollRules.Cancelled, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Attendance review is closed for this run. Use a Draft (after fetch), Processing, HR Verified, or Finance Approved run.");

        throw new InvalidOperationException("Fetch attendance first, then approve before lock.");
    }

    async Task<List<long>> ScopedActiveEmployeesAsync(PayrollRun row, CancellationToken cancellationToken)
    {
        var employees = await db.Employees.AsNoTracking()
            .Where(emp => emp.CompanyId == row.CompanyId && emp.IsActive)
            .Select(emp => new { emp.Id, emp.DepartmentId, emp.EmployeeCategoryCode, emp.EmploymentType, emp.EmploymentStatus })
            .ToListAsync(cancellationToken);
        var scopeDepts = row.ScopeDepartmentId is long scopeDepartment
            ? await ScopeDepartmentIdMapAsync(row.CompanyId, [scopeDepartment], cancellationToken)
            : new Dictionary<long, HashSet<long>>();
        var ids = employees
            .Where(emp => MatchesRunScope(emp.DepartmentId, emp.EmployeeCategoryCode, emp.EmploymentType, emp.EmploymentStatus, row, scopeDepts))
            .Select(emp => emp.Id)
            .ToList();

        // Category-scoped payroll runs only include employees with an approved/active salary
        // effective in the period (excludes parked / superseded / unapproved assignments).
        if (!string.IsNullOrWhiteSpace(row.ScopeCategoryCodes) && ids.Count > 0)
        {
            var salaryEligible = await db.EmployeeSalaries.AsNoTracking()
                .Where(salary => salary.CompanyId == row.CompanyId && salary.SalaryStatus == "Active"
                    && salary.EffectiveFrom <= row.PeriodEnd
                    && (salary.EffectiveTo == null || salary.EffectiveTo >= row.PeriodStart)
                    && ids.Contains(salary.EmployeeId))
                .Select(salary => salary.EmployeeId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var allowed = salaryEligible.ToHashSet();
            ids = ids.Where(allowed.Contains).ToList();
        }

        return ids;
    }

    async Task<List<long>> ScopedSalaryEmployeesAsync(PayrollRun row, CancellationToken cancellationToken)
    {
        var salaryIds = await db.EmployeeSalaries.AsNoTracking()
            .Where(salary => salary.CompanyId == row.CompanyId && salary.SalaryStatus == "Active"
                && salary.EffectiveFrom <= row.PeriodEnd
                && (salary.EffectiveTo == null || salary.EffectiveTo >= row.PeriodStart))
            .Select(salary => salary.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var withSalary = salaryIds.ToHashSet();
        return (await ScopedActiveEmployeesAsync(row, cancellationToken))
            .Where(withSalary.Contains)
            .ToList();
    }

    async Task EnsureAttendanceSnapshotAsync(PayrollRun run, PayrollLine line, CancellationToken cancellationToken)
    {
        try
        {
            var ledger = await calculator.BuildAttendanceLedgerAsync(
                run.CompanyId, line.EmployeeId, run.PeriodStart, run.PeriodEnd, cancellationToken);
            ApplyAttendanceSnapshot(line, ledger);
            await ReplaceAttendanceDaysAsync(run, line, ledger.Days, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            var fallback = PayrollAttendanceDayLedger.Build(
                run.PeriodStart,
                run.PeriodEnd,
                Array.Empty<(DateOnly, string, int, string?)>(),
                Array.Empty<(DateOnly, decimal, bool, bool, string?, bool)>());
            ApplyAttendanceSnapshot(line, fallback);
            await ReplaceAttendanceDaysAsync(run, line, fallback.Days, cancellationToken);
        }

        line.Status = "Attendance";
        line.GrossAmount = 0;
        line.TotalDeductions = 0;
        line.NetAmount = 0;
        line.LopDeductionAmount = 0;
    }

    static void ApplyAttendanceSnapshot(PayrollLine line, AttendanceLedgerResult ledger)
    {
        var attendance = ledger.Attendance;
        line.WorkingDays = attendance.WorkingDays;
        line.DaysWorked = attendance.DaysWorked;
        line.LeaveDays = attendance.LeaveDays;
        line.LateDays = attendance.LateDays;
        line.PaidLeaveDays = attendance.PaidLeaveDays;
        line.OtherApprovedPaidDays = attendance.OtherApprovedPaidDays;
        line.UnpaidDays = attendance.UnpaidDays;
        line.NightShiftDays = attendance.NightShiftDays;
        var payable = Math.Min(
            attendance.WorkingDays,
            attendance.DaysWorked + attendance.PaidLeaveDays + attendance.OtherApprovedPaidDays);
        line.LopDays = attendance.ExplicitLopDays > 0
            ? attendance.ExplicitLopDays
            : Math.Max(0, attendance.WorkingDays - payable);
        line.PayableDays = payable;
        line.WeeklyOffDays = ledger.Days.Count(day => day.Kind == AttendanceDayKind.WeeklyOff);
        line.HolidayDays = ledger.Days.Count(day => day.Kind == AttendanceDayKind.Holiday);
        line.LopDeductionAmount = 0;
    }

    static AttendanceInput AttendanceFromLine(PayrollLine line) => new(
        line.WorkingDays ?? line.PayableDays ?? 0,
        line.DaysWorked ?? 0,
        line.LeaveDays ?? 0,
        line.LateDays ?? 0,
        line.PaidLeaveDays ?? 0,
        line.NightShiftDays ?? 0,
        line.OtherApprovedPaidDays ?? 0,
        line.UnpaidDays ?? 0,
        line.LopDays ?? 0);

    async Task ReplaceAttendanceDaysAsync(
        PayrollRun run,
        PayrollLine line,
        IReadOnlyList<AttendanceDayEntry> days,
        CancellationToken cancellationToken)
    {
        var existing = await db.PayrollAttendanceDays
            .Where(row => row.CompanyId == run.CompanyId && row.PayrollLineId == line.Id)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0) db.PayrollAttendanceDays.RemoveRange(existing);
        foreach (var day in days)
        {
            db.PayrollAttendanceDays.Add(new PayrollAttendanceDay
            {
                PublicId = Guid.NewGuid(),
                CompanyId = run.CompanyId,
                PayrollRunId = run.Id,
                PayrollLineId = line.Id,
                AttendanceDate = day.Date,
                Kind = day.Kind.ToString(),
                Unit = day.Unit,
                Source = day.Source,
                Note = day.Note,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task RefreshAttendanceApprovedAtAsync(PayrollRun run, CancellationToken cancellationToken)
    {
        var salaryIds = (await ScopedSalaryEmployeesAsync(run, cancellationToken)).ToHashSet();
        var lines = await db.PayrollLines.AsNoTracking()
            .Where(line => line.PayrollRunId == run.Id && line.CompanyId == run.CompanyId && !line.IsDeleted)
            .Select(line => new { line.EmployeeId, line.AttendanceReviewStatus, line.WorkingDays })
            .ToListAsync(cancellationToken);
        // Gate salary calc on salary-mapped employees only (others can remain pending).
        var reviewable = lines.Where(line => salaryIds.Contains(line.EmployeeId)).ToList();
        if (reviewable.Count == 0)
            reviewable = lines;
        if (reviewable.Count > 0
            && reviewable.All(line =>
                string.Equals(line.AttendanceReviewStatus, "Approved", StringComparison.OrdinalIgnoreCase)
                && line.WorkingDays is > 0))
            run.AttendanceApprovedAt = DateTime.UtcNow;
        else
            run.AttendanceApprovedAt = null;
        run.ModifiedDate = DateTime.UtcNow;
        run.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    static void ApplyDeskStatus(PayrollLine line, string? status, string? remarks)
    {
        var label = (status ?? "").Trim();
        var note = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        if (note is { Length: > 500 }) note = note[..500];
        if (label.Equals("Failed", StringComparison.OrdinalIgnoreCase))
        {
            line.Status = "Failed";
            line.VerificationRemarks = note;
            return;
        }
        if (label.Equals("Processed", StringComparison.OrdinalIgnoreCase))
        {
            line.Status = PeoplePayrollRules.Processing;
            line.VerificationRemarks = note;
            return;
        }
        var verification = label.ToLowerInvariant() switch
        {
            "verified" or "approved" => "Verified",
            "query" or "query raised" => "Query",
            "pending" or "" => "Pending",
            _ => throw new InvalidOperationException("Status must be a payroll status from this list.")
        };
        if (verification == "Query" && note is null)
            throw new InvalidOperationException("A remark is required when a query is raised.");
        line.VerificationStatus = verification;
        line.VerificationRemarks = verification == "Verified" ? null : note;
    }

    /// <summary>
    /// Ensures every payroll line has active component breakdown rows required for payslip release.
    /// Regenerates missing rows by recalculating the employee for this period (idempotent soft-replace).
    /// </summary>
    async Task EnsureLineComponentsAsync(PayrollRun run, IReadOnlyList<PayrollLine> lines, CancellationToken cancellationToken)
    {
        if (lines.Count == 0) return;
        var lineIds = lines.Select(line => line.Id).ToList();
        var withComponents = (await db.PayrollLineComponents.AsNoTracking()
            .Where(item => lineIds.Contains(item.PayrollLineId) && !item.IsDeleted)
            .Select(item => item.PayrollLineId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();
        var incomplete = lines.Where(line => !withComponents.Contains(line.Id)).ToList();
        if (incomplete.Count == 0) return;

        await AetramPayrollCatalog.EnsureAsync(db, run.CompanyId, cancellationToken);
        var failures = new List<string>();
        foreach (var line in incomplete)
        {
            try
            {
                var attendance = AttendanceFromLine(line);
                var result = await calculator.CalculateEmployeeAsync(
                    run.CompanyId, line.EmployeeId, run.PeriodStart, run.PeriodEnd, attendance, cancellationToken);
                result = await loanRecovery.ApplyRecoveriesToResultAsync(
                    run.CompanyId, line.EmployeeId, run.Id, line.Id, run.PeriodStart, run.PeriodEnd,
                    result, persistPreviewAllocations: true, cancellationToken);
                await calculator.ApplyLineAsync(line, result, run.CompanyId, cancellationToken);
                line.ModifiedDate = DateTime.UtcNow;
                line.ModifiedBy = currentUser.UserId;
                if (string.IsNullOrWhiteSpace(line.VerificationStatus) || line.VerificationStatus == "Pending")
                    line.VerificationStatus = "Verified";
            }
            catch (Exception ex)
            {
                failures.Add($"Employee line {line.PublicId:N}: {ex.Message}");
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var stillMissing = (await db.PayrollLineComponents.AsNoTracking()
            .Where(item => lineIds.Contains(item.PayrollLineId) && !item.IsDeleted)
            .Select(item => item.PayrollLineId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();
        var unresolved = lines.Where(line => !stillMissing.Contains(line.Id)).ToList();
        if (unresolved.Count > 0 || failures.Count > 0)
        {
            var detail = failures.Count > 0
                ? string.Join(" ", failures.Take(3))
                : $"{unresolved.Count} employee line(s) still have no pay-component rows after recalculation.";
            throw new InvalidOperationException(
                $"Could not build payslip component rows for {Math.Max(unresolved.Count, failures.Count)} employee(s). {detail}");
        }
    }

    async Task FitComponentTotalsAsync(PayrollLine line, CancellationToken cancellationToken)
    {
        var rows = await db.PayrollLineComponents
            .Where(row => row.PayrollLineId == line.Id && row.CompanyId == line.CompanyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        FitGroup(rows.Where(row => IsEarningType(row.ComponentType)).ToList(), line.GrossAmount);
        FitGroup(rows.Where(row => !IsEarningType(row.ComponentType)).ToList(), line.TotalDeductions);
    }

    static void FitGroup(IReadOnlyList<PayrollLineComponent> rows, decimal target)
    {
        if (rows.Count == 0) return;
        var delta = Math.Round(target - rows.Sum(row => row.Amount), 2, MidpointRounding.AwayFromZero);
        if (delta == 0) return;
        var row = rows.OrderByDescending(item => item.Amount).First();
        var updated = Math.Round(row.Amount + delta, 2, MidpointRounding.AwayFromZero);
        if (updated < 0)
            throw new InvalidOperationException("The edited total is lower than the other pay components.");
        row.Amount = updated;
    }

    static bool IsEarningType(string? type) =>
        type != null && (type.Equals("Earning", StringComparison.OrdinalIgnoreCase) || type.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase));

    static (string First, string Last) SplitPersonName(string name)
    {
        var text = name.Trim();
        var space = text.LastIndexOf(' ');
        var first = space <= 0 ? text : text[..space].Trim();
        var last = space <= 0 ? text : text[(space + 1)..].Trim();
        if (first.Length > 100) first = first[..100];
        if (last.Length > 100) last = last[..100];
        return (first, last.Length == 0 ? first : last);
    }

    static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    static string NormalizePayGroup(string? value)
    {
        var text = string.IsNullOrWhiteSpace(value) ? "Monthly" : value.Trim();
        return text.Length > 30 ? text[..30] : text;
    }

    async Task<long?> ScopeDepartmentAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        if (publicId is not Guid id || id == Guid.Empty) return null;
        var companyId = RequireCompany();
        return await db.Departments.AsNoTracking()
            .Where(row => row.PublicId == id && row.CompanyId == companyId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Department not found.");
    }

    /// <summary>
    /// Department-scoped runs should include every active employee in that company whose department
    /// name matches the scoped department (covers duplicate Sales department rows).
    /// </summary>
    async Task<HashSet<long>> ScopeDepartmentIdsAsync(long companyId, long scopeDepartmentId, CancellationToken cancellationToken)
    {
        var name = await db.Departments.AsNoTracking()
            .Where(row => row.Id == scopeDepartmentId && row.CompanyId == companyId)
            .Select(row => row.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            return [scopeDepartmentId];
        var ids = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Name == name)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        return ids.Count == 0 ? [scopeDepartmentId] : ids.ToHashSet();
    }

    async Task<Dictionary<long, HashSet<long>>> ScopeDepartmentIdMapAsync(
        long companyId,
        IReadOnlyList<long> scopeDepartmentIds,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<long, HashSet<long>>();
        foreach (var scopeId in scopeDepartmentIds.Distinct())
            map[scopeId] = await ScopeDepartmentIdsAsync(companyId, scopeId, cancellationToken);
        return map;
    }

    static bool IsCalendarFallback(AttendanceLedgerResult ledger) =>
        ledger.Days.Count > 0
        && ledger.Days.All(day => string.Equals(day.Source, "CalendarFallback", StringComparison.OrdinalIgnoreCase));

    async Task<List<RosterPerson>> RosterAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await db.Employees.AsNoTracking()
            .Where(emp => emp.CompanyId == companyId && emp.IsActive)
            .Select(emp => new
            {
                emp.Id,
                emp.PublicId,
                emp.EmployeeCode,
                emp.FirstName,
                emp.LastName,
                emp.DepartmentId,
                emp.EmployeeCategoryCode,
                emp.EmploymentType,
                emp.EmploymentStatus
            })
            .ToListAsync(cancellationToken);
        return rows.Select(emp => new RosterPerson(
            emp.Id,
            emp.PublicId,
            emp.EmployeeCode,
            $"{emp.FirstName} {emp.LastName}".Trim(),
            emp.DepartmentId,
            emp.EmployeeCategoryCode,
            emp.EmploymentType,
            emp.EmploymentStatus)).ToList();
    }

    sealed record RosterPerson(
        long Id,
        Guid PublicId,
        string Code,
        string Name,
        long? DepartmentId,
        string? EmployeeCategoryCode = null,
        string? EmploymentType = null,
        string? EmploymentStatus = null);

    static string ResolveEmployeeScope(SavePayrollRunDto dto)
    {
        var hasDept = dto.DepartmentId is Guid;
        var hasCat = dto.CategoryCodes is { Count: > 0 };
        if (hasDept && hasCat) return "DepartmentCategory";
        if (hasCat) return "Category";
        if (hasDept) return "Department";
        return "All";
    }

    static string DescribeEmployeeScope(PayrollRun row)
    {
        var hasDept = row.ScopeDepartmentId is long;
        var hasCat = !string.IsNullOrWhiteSpace(row.ScopeCategoryCodes);
        if (hasDept && hasCat) return "Department+Category";
        if (hasCat) return "Category";
        if (hasDept) return "Department";
        return "All";
    }

    static string DescribeScopeLabel(PayrollRun row, Dictionary<long, string> departmentNames)
    {
        var parts = new List<string>();
        if (row.ScopeDepartmentId is long departmentId && departmentNames.TryGetValue(departmentId, out var departmentName))
            parts.Add(departmentName);
        if (!string.IsNullOrWhiteSpace(row.ScopeCategoryCodes))
            parts.Add(row.ScopeCategoryCodes.Replace(',', '+'));
        return parts.Count == 0 ? "All Employees" : string.Join(" / ", parts);
    }

    async Task<string?> NormalizeScopeCategoriesAsync(long companyId, IReadOnlyList<string>? codes, CancellationToken cancellationToken)
    {
        var catalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var normalized = EmployeeCategoryCatalog.NormalizeSelection(codes, catalog);
        if (normalized.Count == 0) return null;
        return string.Join(',', normalized);
    }

    static IReadOnlyList<string> ParseScopeCategories(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    static bool MatchesRunScope(
        long? departmentId,
        string? employeeCategoryCode,
        string? employmentType,
        string? employmentStatus,
        PayrollRun row,
        Dictionary<long, HashSet<long>> scopeDepartmentIds)
    {
        if (row.ScopeDepartmentId is long scope)
        {
            if (departmentId is not long deptId
                || !scopeDepartmentIds.TryGetValue(scope, out var allowed)
                || !allowed.Contains(deptId))
                return false;
        }

        var required = ParseScopeCategories(row.ScopeCategoryCodes);
        if (required.Count == 0) return true;
        var actual = EmployeeCategoryCatalog.ResolveForEmployee(employmentType, employmentStatus, null, employeeCategoryCode);
        return EmployeeCategoryCatalog.Matches(required.ToHashSet(StringComparer.OrdinalIgnoreCase), actual.ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    async Task<long> DepartmentPkAsync(Guid publicId, CancellationToken cancellationToken) =>
        await db.Departments.AsNoTracking().Where(row => row.PublicId == publicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
        ?? throw new InvalidOperationException("Department not found.");

    async Task<string?> MyDepartmentNameAsync(long companyId, CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin || currentUser.PublicUserId is not Guid userId) return null;
        var email = await db.Users.AsNoTracking()
            .Where(row => row.PublicId == userId && row.CompanyId == companyId)
            .Select(row => row.Email)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(email)) return null;
        return await (
            from employee in db.Employees.AsNoTracking()
            join department in db.Departments.AsNoTracking() on employee.DepartmentId equals department.Id
            where employee.CompanyId == companyId && employee.DepartmentId != null && employee.WorkEmail == email
            select department.Name).FirstOrDefaultAsync(cancellationToken);
    }

    async Task<Dictionary<long, string>> DepartmentNamesAsync(IReadOnlyCollection<long?> ids, CancellationToken cancellationToken)
    {
        var keys = ids.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (keys.Count == 0) return [];
        var rows = await db.Departments.AsNoTracking()
            .Where(row => keys.Contains(row.Id))
            .Select(row => new { row.Id, row.Code, row.Name })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.Id,
            row => string.IsNullOrWhiteSpace(row.Code) ? row.Name : $"{row.Code} - {row.Name}");
    }

    Task AuditAsync(string action, string status, string? reason, CancellationToken cancellationToken)
    {
        db.PayrollAuditLogs.Add(new PayrollAuditLog
        {
            CompanyId = RequireCompany(),
            UserId = currentUser.UserId,
            ActionType = action,
            ActionStatus = status,
            Reason = reason,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        return Task.CompletedTask;
    }

    static string Csv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    async Task PinCountryPackAsync(PayrollRun row, CancellationToken cancellationToken)
    {
        if (row.LegalEntityId is null || string.IsNullOrWhiteSpace(row.CountryCode))
        {
            var legal = await globalStructure.EnsureDefaultIndiaLegalEntityAsync(row.CompanyId, cancellationToken);
            row.LegalEntityId ??= legal.Id;
            row.CountryCode ??= legal.CountryCode;
        }

        var pack = countryPacks.ResolveApproved(row.CountryCode);
        row.CountryPackCode = pack.PackCode;
        await globalStructure.SnapshotReportingFxAsync(row, requireRate: false, cancellationToken);
    }

    void RequireMaintain()
    {
        if (PeoplePayrollRules.CanWrite(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions)
            || PeoplePayrollRules.CanApprove(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            return;
        throw new InvalidOperationException("You cannot change this payroll run.");
    }

    void RequireWrite()
    {
        if (!PeoplePayrollRules.CanWrite(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            throw new InvalidOperationException("You cannot change payroll runs.");
    }

    void RequireApprove()
    {
        if (!PeoplePayrollRules.CanApprove(currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            throw new InvalidOperationException("You cannot approve this payroll run.");
    }

    long RequireCompany() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
}
