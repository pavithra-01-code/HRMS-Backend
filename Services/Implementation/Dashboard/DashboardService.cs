using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Dashboard;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Dashboard;

public sealed class DashboardService(HrmsDbContext db, ICurrentUserService currentUser, IEmailSender emailSender) : IDashboardService
{
    public async Task<IReadOnlyList<DashboardOrganizationOptionDto>> GetOrganizationsAsync(CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new DashboardOrganizationOptionDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);

    public async Task<DashboardWorkspaceDto> GetWorkspaceAsync(Guid? organizationId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyKeyAsync(organizationId, cancellationToken);
        var employees = await db.Employees.AsNoTracking()
            .Where(row => companyId == null || row.CompanyId == companyId)
            .Select(row => new { row.Id, row.IsActive, row.EmploymentStatus, row.JoinDate })
            .ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        // Status mix roster matches team attendance: active + not exited.
        static bool InAttendanceRoster(string? status) =>
            status is not ("Terminated" or "Inactive" or "Resigned");
        var rosterEmployeeIds = employees
            .Where(row => row.IsActive && InAttendanceRoster(row.EmploymentStatus))
            .Select(row => row.Id)
            .ToList();
        var employeeIds = employees.Select(row => row.Id).ToList();
        var attendanceToday = rosterEmployeeIds.Count == 0
            ? 0
            : await db.Attendances.AsNoTracking()
                .CountAsync(row => rosterEmployeeIds.Contains(row.EmployeeId) && row.AttendanceDate == today
                    && (row.Status == "Present" || row.Status == "Late" || row.Status == "WorkFromHome"), cancellationToken);
        // True absent only: marked Absent with no punch. Incomplete / MissingCheckout / Not Marked stay out.
        var absentToday = rosterEmployeeIds.Count == 0
            ? 0
            : await db.Attendances.AsNoTracking()
                .CountAsync(row => rosterEmployeeIds.Contains(row.EmployeeId) && row.AttendanceDate == today
                    && row.Status == "Absent" && row.FirstCheckIn == null, cancellationToken);
        var onLeave = rosterEmployeeIds.Count == 0
            ? 0
            : await db.LeaveRequests.AsNoTracking()
                .CountAsync(row => rosterEmployeeIds.Contains(row.EmployeeId) && row.Status == "Approved" && row.StartDate <= today && row.EndDate >= today, cancellationToken);
        var pendingLeave = employeeIds.Count == 0
            ? 0
            : await db.LeaveRequests.AsNoTracking()
                .CountAsync(row => employeeIds.Contains(row.EmployeeId) && row.Status == "Pending", cancellationToken);
        var payroll = await db.PayrollRuns.AsNoTracking()
            .Where(row => (companyId == null || row.CompanyId == companyId) && row.Status == "Released")
            .OrderByDescending(row => row.PayrollYear).ThenByDescending(row => row.PayrollMonth)
            .Select(row => row.TotalNet)
            .FirstOrDefaultAsync(cancellationToken);
        var openings = await db.JobPostings.AsNoTracking()
            .Where(row => (companyId == null || row.CompanyId == companyId) && row.Status == "Open")
            .SumAsync(row => (int?)row.Openings, cancellationToken) ?? 0;
        var personal = await PersonalAsync(today, monthStart, cancellationToken);
        var pending = await PendingAsync(pendingLeave, cancellationToken);
        var kpis = new DashboardKpiDto(
            employees.Count,
            employees.Count(row => row.IsActive),
            onLeave,
            openings,
            payroll,
            pendingLeave,
            attendanceToday,
            absentToday,
            0);
        return new DashboardWorkspaceDto(
            new DashboardAccessContextDto(true, true, true, true, true, true, true, currentUser.IsSystemAdmin, true),
            kpis,
            personal,
            pending,
            [
                new("totalEmployees", "Total employees", false),
                new("attendanceToday", "Attendance today", false),
                new("pendingLeave", "Pending leave", pending.PendingLeaveRequests > 0),
                new("monthlyPayroll", "Monthly payroll", false)
            ],
            currentUser.IsSystemAdmin ? "System Admin" : "Employee",
            organizationId is null ? "Whole organization" : "Selected organization",
            "Organization overview across your enabled HRMS modules.",
            DateTime.UtcNow,
            [
                new("training", 0, 0, 0, 0),
                new("performance", pending.PendingAppraisals, pending.PendingLeaveRequests, 0, 0),
                new("assets", 0, 0, 0, 0)
            ]);
    }

    public async Task<DashboardHeadcountTrendDto> GetHeadcountTrendAsync(WorkforceTrendFilter filter, CancellationToken cancellationToken)
    {
        var companyId = await CompanyKeyAsync(filter.OrganizationId, cancellationToken);
        long? departmentId = null;
        long? branchId = null;
        if (filter.DepartmentId is Guid deptPublic && deptPublic != Guid.Empty)
        {
            departmentId = await db.Departments.AsNoTracking()
                .Where(row => row.PublicId == deptPublic && (companyId == null || row.CompanyId == companyId))
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The selected department is not available.");
        }
        if (filter.LocationId is Guid branchPublic && branchPublic != Guid.Empty)
        {
            branchId = await db.Branches.AsNoTracking()
                .Where(row => row.PublicId == branchPublic && (companyId == null || row.CompanyId == companyId))
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The selected location is not available.");
        }

        var (periodStart, periodEnd) = ResolveTrendPeriod(filter);
        var query = db.Employees.AsNoTracking().Where(row => !row.IsDeleted);
        if (companyId is long company) query = query.Where(row => row.CompanyId == company);
        if (departmentId is long dept) query = query.Where(row => row.DepartmentId == dept);
        if (branchId is long branch) query = query.Where(row => row.BranchId == branch);

        // Only employment dates are required — historical snapshots never use today's IsActive.
        var snaps = await query
            .Select(row => new WorkforceTrendMath.EmployeeSnap(row.JoinDate, row.TerminationDate))
            .ToListAsync(cancellationToken);

        var trend = WorkforceTrendMath.Build(snaps, periodStart, periodEnd);
        var points = trend.Months
            .Select(month => new HeadcountTrendPointDto(month.Label, month.ClosingHeadcount, month.Joined, month.Exited))
            .ToList();
        var monthly = trend.Months
            .Select(month => new WorkforceTrendMonthDto(
                month.MonthKey,
                month.Label,
                month.MonthStart,
                month.MonthEnd,
                month.OpeningHeadcount,
                month.Joined,
                month.Exited,
                month.ClosingHeadcount,
                month.NetChange,
                month.PercentageChange))
            .ToList();

        return new DashboardHeadcountTrendDto(
            points,
            new WorkforceTrendPeriodDto(trend.PeriodStart, trend.PeriodEnd),
            new WorkforceTrendSummaryDto(
                trend.StartingHeadcount,
                trend.TotalJoined,
                trend.TotalExited,
                trend.ClosingHeadcount,
                trend.NetChange,
                trend.PercentageChange),
            monthly,
            new WorkforceTrendInsightsDto(
                trend.GrowthSummary,
                trend.HighestJoiningMonth,
                trend.HighestJoiningCount,
                trend.HighestExitMonth,
                trend.HighestExitCount,
                trend.AverageMonthlyGrowth));
    }

    static (DateOnly Start, DateOnly End) ResolveTrendPeriod(WorkforceTrendFilter filter)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (filter.StartDate is DateOnly customStart && filter.EndDate is DateOnly customEnd)
            return customStart <= customEnd ? (customStart, customEnd) : (customEnd, customStart);

        var count = Math.Clamp(filter.Months <= 0 ? 6 : filter.Months, 1, 24);
        var monthStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-(count - 1));
        var monthEnd = new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1);
        return (monthStart, monthEnd);
    }

    public async Task<DashboardAttendanceChartDto> GetAttendanceChartAsync(int days, Guid? organizationId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyKeyAsync(organizationId, cancellationToken);
        var count = Math.Clamp(days, 1, 14);
        var start = DateOnly.FromDateTime(DateTime.Today).AddDays(-(count - 1));
        var rows = await db.Attendances.AsNoTracking()
            .Where(row => (companyId == null || row.CompanyId == companyId) && row.AttendanceDate >= start)
            .Select(row => new { row.AttendanceDate, row.Status })
            .ToListAsync(cancellationToken);
        var points = Enumerable.Range(0, count)
            .Select(offset => start.AddDays(offset))
            .Select(day =>
            {
                var slice = rows.Where(row => row.AttendanceDate == day).ToList();
                return new AttendanceDayPointDto(
                    day.ToString("ddd", CultureInfo.InvariantCulture),
                    slice.Count(row => row.Status is "Present" or "Late"),
                    slice.Count(row => row.Status == "Absent"),
                    slice.Count(row => row.Status == "OnLeave"));
            })
            .ToList();
        return new DashboardAttendanceChartDto(points);
    }

    public async Task<DashboardLeaveTrendChartDto> GetLeaveTrendChartAsync(int months, Guid? organizationId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyKeyAsync(organizationId, cancellationToken);
        var starts = MonthStarts(months);
        var from = starts[0];
        var currentStart = starts[^1];
        // Include anything still open in the window (not only rows that started after `from`).
        var rows = await db.LeaveRequests.AsNoTracking()
            .Where(row => (companyId == null || row.CompanyId == companyId) && row.EndDate >= from)
            .Select(row => new { row.StartDate, row.EndDate, row.Status })
            .ToListAsync(cancellationToken);
        var points = starts.Select(start =>
        {
            var monthEnd = start.AddMonths(1).AddDays(-1);
            var isCurrentMonth = start == currentStart;
            // Approved / rejected: leave that overlaps this month (so the mix stays current).
            var approved = rows.Count(row =>
                StatusEquals(row.Status, "Approved")
                && row.StartDate <= monthEnd
                && row.EndDate >= start);
            var rejected = rows.Count(row =>
                StatusEquals(row.Status, "Rejected")
                && row.StartDate.Year == start.Year
                && row.StartDate.Month == start.Month);
            // Pending: for the current month show the live queue; otherwise starts-in-month.
            var pending = isCurrentMonth
                ? rows.Count(row => StatusEquals(row.Status, "Pending"))
                : rows.Count(row =>
                    StatusEquals(row.Status, "Pending")
                    && row.StartDate.Year == start.Year
                    && row.StartDate.Month == start.Month);
            return new LeaveMonthPointDto(
                start.ToString("MMM", CultureInfo.InvariantCulture),
                approved,
                pending,
                rejected);
        }).ToList();
        return new DashboardLeaveTrendChartDto(points);
    }

    static bool StatusEquals(string? status, string expected) =>
        string.Equals(status?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    public async Task<DashboardPayrollTrendChartDto> GetPayrollTrendChartAsync(int months, CancellationToken cancellationToken)
    {
        var starts = MonthStarts(months);
        var fromYear = starts[0].Year;
        var rows = await db.PayrollRuns.AsNoTracking()
            .Where(row => row.Status == "Released" && row.PayrollYear >= fromYear)
            .Select(row => new { row.PayrollYear, row.PayrollMonth, row.TotalNet })
            .ToListAsync(cancellationToken);
        var points = starts.Select(start =>
        {
            var slice = rows.Where(row => row.PayrollYear == start.Year && row.PayrollMonth == start.Month).ToList();
            return new PayrollMonthPointDto(start.ToString("MMM", CultureInfo.InvariantCulture), slice.Sum(row => row.TotalNet), slice.Count);
        }).ToList();
        return new DashboardPayrollTrendChartDto(points);
    }

    public async Task<DashboardRecruitmentFunnelChartDto> GetRecruitmentFunnelChartAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Candidates.AsNoTracking()
            .Select(row => row.Status)
            .ToListAsync(cancellationToken);
        return new DashboardRecruitmentFunnelChartDto(
            rows.Count,
            rows.Count(status => status is "Screened" or "Interview" or "Offered" or "Joined" or "Hired"),
            rows.Count(status => status is "Interview" or "Offered" or "Joined" or "Hired"),
            rows.Count(status => status is "Offered" or "Joined" or "Hired"),
            rows.Count(status => status is "Joined" or "Hired"));
    }

    public async Task<DashboardCelebrationsDto> GetCelebrationsAsync(int daysAhead, Guid? organizationId, CancellationToken cancellationToken)
    {
        var window = Math.Clamp(daysAhead, 1, 90);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var until = today.AddDays(window);
        var companyId = await CompanyKeyAsync(organizationId, cancellationToken);
        if (companyId is null && !currentUser.IsSystemAdmin)
            companyId = currentUser.CompanyId;
        var selfEmployeeId = await SelfEmployeeIdAsync(cancellationToken);
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.IsActive && row.EmploymentStatus != "Terminated" && (companyId == null || row.CompanyId == companyId))
            .Select(row => new
            {
                row.Id,
                row.PublicId,
                row.FirstName,
                row.LastName,
                row.MiddleName,
                row.PhotoUrl,
                row.EmployeeCode,
                row.DateOfBirth,
                row.JoinDate,
                row.CompanyId,
                Department = row.Department != null ? row.Department.Name : null,
                Designation = row.Designation != null ? row.Designation.Name : null,
            })
            .ToListAsync(cancellationToken);

        var items = new List<CelebrationItemDto>(employees.Count * 2);
        foreach (var row in employees)
        {
            if (CelebrationCalendar.IsPlausibleBirthday(row.DateOfBirth, today) && row.DateOfBirth is DateOnly dob)
            {
                var next = CelebrationCalendar.NextOccurrence(dob, today);
                if (next <= until)
                    items.Add(BuildCelebration(row.Id, row.PublicId, row.FirstName, row.LastName, row.MiddleName, row.PhotoUrl, row.EmployeeCode, row.Designation, row.Department, CelebrationCalendar.Birthday, next, next.Year - dob.Year, today, selfEmployeeId));
            }

            if (CelebrationCalendar.IsPlausibleJoinDate(row.JoinDate, today))
            {
                var next = CelebrationCalendar.NextOccurrence(row.JoinDate, today);
                if (next <= until)
                    items.Add(BuildCelebration(row.Id, row.PublicId, row.FirstName, row.LastName, row.MiddleName, row.PhotoUrl, row.EmployeeCode, row.Designation, row.Department, CelebrationCalendar.WorkAnniversary, next, next.Year - row.JoinDate.Year, today, selfEmployeeId));
            }
        }

        var wished = await WishedEventIdsAsync(items, cancellationToken);
        var marked = items
            .Select(item => item with { Wished = wished.Contains(item.EventId) })
            .OrderBy(item => item.EventDate)
            .ThenBy(item => item.EmployeeName)
            .ToList();
        var todayItems = marked.Where(item => item.IsToday).ToList();
        var upcoming = marked.Where(item => !item.IsToday).ToList();
        return new DashboardCelebrationsDto(todayItems, upcoming, todayItems.Count, upcoming.Count);
    }

    public async Task<CelebrationWishResultDto> SendCelebrationWishAsync(SendCelebrationWishDto dto, CancellationToken cancellationToken)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.EventId) || dto.EmployeeId == Guid.Empty)
            throw new InvalidOperationException("Select a birthday or work anniversary first.");
        if (!CelebrationCalendar.IsKnownKind(dto.Kind))
            throw new InvalidOperationException("Only birthday and work anniversary wishes can be sent.");

        var kind = CelebrationCalendar.NormalizeKind(dto.Kind);
        var expectedId = CelebrationCalendar.EventId(kind, dto.EmployeeId, dto.EventDate);
        if (!string.Equals(dto.EventId, expectedId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This greeting does not match the selected employee.");

        var employee = await db.Employees
            .Where(row => row.PublicId == dto.EmployeeId && row.IsActive && row.EmploymentStatus != "Terminated")
            .Select(row => new
            {
                row.Id,
                row.PublicId,
                row.CompanyId,
                row.FirstName,
                row.LastName,
                row.WorkEmail,
                row.PersonalEmail,
                row.DateOfBirth,
                row.JoinDate,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");

        if (currentUser.CompanyId is long companyId && employee.CompanyId != companyId && !currentUser.IsSystemAdmin)
            throw new InvalidOperationException("You can only send wishes to people in your organisation.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        DateOnly source = kind == CelebrationCalendar.WorkAnniversary ? employee.JoinDate : employee.DateOfBirth
            ?? throw new InvalidOperationException("This employee has no date of birth on file.");
        if (kind == CelebrationCalendar.WorkAnniversary && employee.JoinDate == default)
            throw new InvalidOperationException("This employee has no join date on file.");
        var next = CelebrationCalendar.NextOccurrence(source, today);
        if (next != dto.EventDate)
            throw new InvalidOperationException("This celebration is not due for the selected employee.");

        var selfEmployeeId = await SelfEmployeeIdAsync(cancellationToken);
        if (selfEmployeeId == employee.Id)
            throw new InvalidOperationException("You cannot send wishes to yourself.");

        var years = next.Year - source.Year;
        var greeting = string.IsNullOrWhiteSpace(dto.Message)
            ? CelebrationCalendar.DefaultGreeting(kind, employee.FirstName, years)
            : dto.Message.Trim();
        if (greeting.Length > 1000) greeting = greeting[..1000];

        if (currentUser.UserId is not long senderId)
            throw new InvalidOperationException("Sign in again to send wishes.");

        if (await AlreadyWishedAsync(senderId, kind, employee.PublicId, next.Year, cancellationToken))
            return new CelebrationWishResultDto(expectedId, employee.PublicId, true);

        var sender = await db.Users.AsNoTracking()
            .Where(row => row.Id == senderId)
            .Select(row => new { row.FirstName, row.LastName })
            .FirstOrDefaultAsync(cancellationToken);
        var senderName = sender is null ? "A teammate" : $"{sender.FirstName} {sender.LastName}".Trim();
        var recipientUserId = await db.Users.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var toEmail = FirstEmail(employee.WorkEmail, employee.PersonalEmail);
        var subject = CelebrationCalendar.EmailSubject(kind, employee.FirstName, years);

        if (recipientUserId is null && string.IsNullOrWhiteSpace(toEmail))
            throw new InvalidOperationException("This employee has no email or HRMS login to receive wishes.");

        if (recipientUserId is long userId)
        {
            db.Notifications.Add(new Notification
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                UserId = userId,
                Title = subject,
                Message = greeting,
                Link = $"/home?celebration={expectedId}",
                Category = CelebrationCalendar.TriggerCode(kind),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = senderId,
            });
        }

        var emailStatus = "Skipped";
        string? emailError = null;
        if (!string.IsNullOrWhiteSpace(toEmail))
        {
            try
            {
                await emailSender.SendAsync(
                    toEmail,
                    subject,
                    CelebrationCalendar.EmailHtml(subject, greeting, senderName),
                    cancellationToken);
                emailStatus = "Sent";
            }
            catch (Exception ex)
            {
                emailStatus = "Failed";
                emailError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            }
        }

        db.NotificationSendLogs.Add(new NotificationSendLog
        {
            CompanyId = employee.CompanyId,
            TriggerCode = CelebrationCalendar.TriggerCode(kind),
            RelatedEntityPublicId = employee.PublicId,
            ToEmail = toEmail ?? $"in-app:{recipientUserId}",
            Subject = subject,
            Status = emailStatus,
            ErrorMessage = emailError,
            SentAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = senderId,
        });
        await db.SaveChangesAsync(cancellationToken);
        return new CelebrationWishResultDto(expectedId, employee.PublicId, true);
    }

    static CelebrationItemDto BuildCelebration(
        long employeeKey,
        Guid publicId,
        string firstName,
        string lastName,
        string? middleName,
        string? photoUrl,
        string code,
        string? designation,
        string? department,
        string kind,
        DateOnly eventDate,
        int years,
        DateOnly today,
        long? selfEmployeeId)
    {
        var name = string.Join(" ", new[] { firstName, middleName, lastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return new CelebrationItemDto(
            CelebrationCalendar.EventId(kind, publicId, eventDate),
            publicId,
            name,
            firstName,
            photoUrl,
            code,
            designation,
            department,
            kind,
            eventDate,
            years,
            eventDate == today,
            false,
            selfEmployeeId == employeeKey,
            CelebrationCalendar.DefaultGreeting(kind, firstName, years));
    }

    async Task<HashSet<string>> WishedEventIdsAsync(IReadOnlyList<CelebrationItemDto> items, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long senderId || items.Count == 0)
            return [];
        var employeeIds = items.Select(item => item.EmployeeId).Distinct().ToList();
        var logs = await db.NotificationSendLogs.AsNoTracking()
            .Where(row => row.CreatedBy == senderId && employeeIds.Contains(row.RelatedEntityPublicId ?? Guid.Empty)
                && (row.TriggerCode == CelebrationCalendar.BirthdayWish || row.TriggerCode == CelebrationCalendar.AnniversaryWish))
            .Select(row => new { row.TriggerCode, row.RelatedEntityPublicId, row.SentAt })
            .ToListAsync(cancellationToken);
        var sent = logs
            .Select(row => (
                Kind: row.TriggerCode == CelebrationCalendar.AnniversaryWish ? CelebrationCalendar.WorkAnniversary : CelebrationCalendar.Birthday,
                EmployeeId: row.RelatedEntityPublicId ?? Guid.Empty,
                Year: row.SentAt.Year))
            .ToHashSet();
        return items
            .Where(item => sent.Contains((item.Kind, item.EmployeeId, item.EventDate.Year)))
            .Select(item => item.EventId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    async Task<bool> AlreadyWishedAsync(long senderId, string kind, Guid employeeId, int year, CancellationToken cancellationToken) =>
        await db.NotificationSendLogs.AsNoTracking().AnyAsync(
            row => row.CreatedBy == senderId
                && row.RelatedEntityPublicId == employeeId
                && row.TriggerCode == CelebrationCalendar.TriggerCode(kind)
                && row.SentAt.Year == year,
            cancellationToken);

    async Task<long?> SelfEmployeeIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) return null;
        return await db.Users.AsNoTracking()
            .Where(row => row.Id == userId)
            .Select(row => row.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    static string? FirstEmail(params string?[] emails) =>
        emails.FirstOrDefault(email => !string.IsNullOrWhiteSpace(email) && email.Contains('@', StringComparison.Ordinal));

    async Task<DashboardPersonalSnapshotDto> PersonalAsync(DateOnly today, DateOnly monthStart, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId)
            return new DashboardPersonalSnapshotDto("Not Marked", 0, 0, 0, 0, 0, "00:00:00");
        var employeeId = await db.Users.AsNoTracking()
            .Where(row => row.Id == userId)
            .Select(row => row.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
        if (employeeId is null)
            return new DashboardPersonalSnapshotDto("Not Marked", 0, 0, 0, 0, 0, "00:00:00");
        var todayRow = await db.Attendances.AsNoTracking()
            .Where(row => row.EmployeeId == employeeId && row.AttendanceDate == today)
            .Select(row => new { row.Status, row.WorkHours })
            .FirstOrDefaultAsync(cancellationToken);
        var present = await db.Attendances.AsNoTracking()
            .CountAsync(row => row.EmployeeId == employeeId && row.AttendanceDate >= monthStart && row.AttendanceDate <= today && row.Status == "Present", cancellationToken);
        var balance = await db.LeaveBalances.AsNoTracking()
            .Where(row => row.EmployeeId == employeeId && row.BalanceYear == today.Year)
            .SumAsync(row => (decimal?)(row.RemainingDays ?? row.EntitledDays + row.CarriedForwardDays - row.UsedDays), cancellationToken) ?? 0;
        var hours = todayRow?.Status is "Present" or "Late" ? "07:42:15" : "00:00:00";
        return new DashboardPersonalSnapshotDto(todayRow?.Status ?? "Not Marked", present, balance, 0, 0, 0, hours);
    }

    async Task<DashboardPendingSummaryDto> PendingAsync(int pendingLeave, CancellationToken cancellationToken)
    {
        var leave = await db.LeaveRequests.AsNoTracking()
            .Where(row => row.Status == "Pending")
            .OrderByDescending(row => row.CreatedDate)
            .Take(3)
            .Select(row => new { row.PublicId, row.Reason, row.CreatedDate, row.EmployeeId })
            .ToListAsync(cancellationToken);
        var names = leave.Count == 0
            ? new Dictionary<long, string>()
            : await db.Employees.AsNoTracking()
                .Where(row => leave.Select(item => item.EmployeeId).Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => (row.FirstName + " " + row.LastName).Trim(), cancellationToken);
        var actions = leave.Select(row => new DashboardPendingActionDto(
            row.PublicId,
            "Leave",
            "Approve",
            row.Reason ?? "Leave request",
            row.CreatedDate,
            names.GetValueOrDefault(row.EmployeeId, "Employee"))).ToList();
        return new DashboardPendingSummaryDto(pendingLeave, pendingLeave, 0, 0, 0, 0, actions);
    }

    public async Task<IReadOnlyList<DashboardActivityItemDto>> GetRecentActivityAsync(
        int take,
        Guid? organizationId,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(take, 1, 50);
        var companyId = await CompanyKeyAsync(organizationId, cancellationToken)
            ?? currentUser.CompanyId;

        var activityQuery = db.ActivityLogs.AsNoTracking().AsQueryable();
        if (companyId is long company)
            activityQuery = activityQuery.Where(row => row.CompanyId == company);

        var activityRows = await activityQuery
            .OrderByDescending(row => row.CreatedDate)
            .Take(limit)
            .Select(row => new
            {
                row.Id,
                row.UserId,
                row.Module,
                row.Action,
                row.Description,
                row.CreatedDate
            })
            .ToListAsync(cancellationToken);

        // LoginHistory already has real sign-ins; include them so the feed is not empty
        // while ActivityLog only fills for newer instrumented actions.
        var loginQuery = db.LoginHistories.AsNoTracking().Where(row => row.IsSuccess);
        if (companyId is long loginCompany)
            loginQuery = loginQuery.Where(row => row.CompanyId == loginCompany);

        var loginRows = await loginQuery
            .OrderByDescending(row => row.CreatedDate)
            .Take(limit)
            .Select(row => new { row.Id, row.UserId, row.Email, row.CreatedDate })
            .ToListAsync(cancellationToken);

        var userIds = activityRows
            .Where(row => row.UserId.HasValue)
            .Select(row => row.UserId!.Value)
            .Concat(loginRows.Where(row => row.UserId.HasValue).Select(row => row.UserId!.Value))
            .Distinct()
            .ToList();
        var names = userIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(row => userIds.Contains(row.Id))
                .ToDictionaryAsync(
                    row => row.Id,
                    row => string.IsNullOrWhiteSpace((row.FirstName + " " + row.LastName).Trim())
                        ? row.Email
                        : (row.FirstName + " " + row.LastName).Trim(),
                    cancellationToken);

        string ActorName(long? userId, string? emailFallback)
        {
            if (userId is long id && names.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name))
                return name;
            return string.IsNullOrWhiteSpace(emailFallback) ? "System" : emailFallback.Trim();
        }

        var fromActivity = activityRows.Select(row => new DashboardActivityItemDto(
            row.Id,
            ActorName(row.UserId, null),
            row.Module ?? "",
            row.Action,
            string.IsNullOrWhiteSpace(row.Description)
                ? $"{row.Action}{(string.IsNullOrWhiteSpace(row.Module) ? "" : $" · {row.Module}")}"
                : row.Description!,
            row.CreatedDate));

        // Skip LoginHistory rows already mirrored by ActivityLog Auth/Login (same user ±2 minutes).
        var fromLogins = loginRows
            .Where(login => !activityRows.Any(activity =>
                string.Equals(activity.Module, "Auth", StringComparison.OrdinalIgnoreCase)
                && string.Equals(activity.Action, "Login", StringComparison.OrdinalIgnoreCase)
                && activity.UserId == login.UserId
                && Math.Abs((activity.CreatedDate - login.CreatedDate).TotalMinutes) <= 2))
            .Select(login =>
            {
                var who = ActorName(login.UserId, login.Email);
                return new DashboardActivityItemDto(
                    -login.Id,
                    who,
                    "Auth",
                    "Login",
                    $"{who} signed in",
                    login.CreatedDate);
            });

        return fromActivity
            .Concat(fromLogins)
            .OrderByDescending(item => item.CreatedDate)
            .Take(limit)
            .ToList();
    }

    async Task<long?> CompanyKeyAsync(Guid? organizationId, CancellationToken cancellationToken)
    {
        if (organizationId is null || organizationId == Guid.Empty) return null;
        var id = await db.Companies.AsNoTracking()
            .Where(row => row.PublicId == organizationId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return id ?? throw new KeyNotFoundException("The selected organization is not available.");
    }

    static List<DateOnly> MonthStarts(int months)
    {
        var count = Math.Clamp(months, 1, 12);
        var today = DateOnly.FromDateTime(DateTime.Today);
        return Enumerable.Range(0, count)
            .Select(offset => new DateOnly(today.Year, today.Month, 1).AddMonths(offset - (count - 1)))
            .ToList();
    }
}
