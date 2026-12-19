using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Leave;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Leave;

public sealed class MyLeaveService(
    HrmsDbContext db,
    CurrentEmployeeResolver employees,
    ISpecialPermissionLeaveService spl) : IMyLeaveService
{
    public async Task<MyLeaveSummaryDto> GetSummaryAsync(int year, CancellationToken cancellationToken)
    {
        var employee = await TryEmployeeAsync(cancellationToken);
        if (employee is null)
            return new MyLeaveSummaryDto(false, 0, 0, [], []);

        var types = await TypesAsync(employee.CompanyId, cancellationToken);
        var requests = await db.LeaveRequests.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.StartDate.Year == year && row.Status != "Cancelled")
            .ToListAsync(cancellationToken);
        var balances = await db.LeaveBalances.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.BalanceYear == year)
            .ToListAsync(cancellationToken);
        var splBalance = await db.SplBalances.AsNoTracking()
            .FirstOrDefaultAsync(b => b.CompanyId == employee.CompanyId && b.EmployeeId == employee.Id && b.LeaveYear == (short)year, cancellationToken);
        decimal Days(LeaveRequest row) => row.IsHalfDay ? 0.5m : row.TotalDays;
        var booked = requests.Where(row => row.Status == "Approved").Sum(Days);
        var pending = requests.Where(row => row.Status == "Pending").Sum(Days);
        var cards = new List<LeaveTypeBalanceDto>();
        foreach (var type in types)
        {
            if (await spl.IsSplLeaveTypeAsync(employee.CompanyId, type.Id, cancellationToken))
            {
                var splTotal = (splBalance?.EntitledDays ?? 0m) + (splBalance?.ReceivedDays ?? 0m) - (splBalance?.TransferredOutDays ?? 0m);
                var splUsed = splBalance?.ConsumedDays ?? 0m;
                var splAvail = splBalance?.AvailableDays ?? 0m;
                if (splTotal > 0m || splUsed > 0m || splAvail > 0m)
                    cards.Add(new LeaveTypeBalanceDto(type.PublicId, type.Code, type.Name, splTotal, 0m, splUsed, splAvail));
                continue;
            }
            var balance = balances.FirstOrDefault(row => row.LeaveTypeId == type.Id);
            var entitled = balance?.EntitledDays ?? type.MaxDaysPerYear;
            var carried = balance?.CarriedForwardDays ?? 0;
            var used = requests.Where(row => row.LeaveTypeId == type.Id && row.Status == "Approved").Sum(Days);
            if (type.IsPaid && type.MaxDaysPerYear <= 0m && entitled <= 0m && carried <= 0m && used <= 0m)
                continue;
            cards.Add(new LeaveTypeBalanceDto(type.PublicId, type.Code, type.Name, entitled, carried, used, entitled + carried - used));
        }
        var upcoming = requests
            .Where(row => row.StartDate >= DateOnly.FromDateTime(DateTime.Today) || row.Status == "Pending")
            .Select(row => new UpcomingItemDto("Leave", types.First(type => type.Id == row.LeaveTypeId).Name, row.StartDate, row.EndDate, false, row.Status))
            .ToList();
        var holidays = await db.Holidays.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.HolidayDate.Year == year && !row.IsOptional)
            .Select(row => new UpcomingItemDto("Holiday", row.Name, row.HolidayDate, row.HolidayEndDate, false, null))
            .ToListAsync(cancellationToken);
        upcoming.AddRange(holidays);
        return new MyLeaveSummaryDto(true, booked, pending, cards, upcoming.OrderBy(item => item.StartDate).ToList());
    }

    public async Task<IReadOnlyList<LeaveRequestDto>> GetRequestsAsync(int year, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var rows = await db.LeaveRequests.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.StartDate.Year == year)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        return await MapAsync(employee.CompanyId, rows, cancellationToken);
    }

    public async Task<LeaveLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var types = await TypesAsync(employee.CompanyId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var availSpl = await spl.GetAvailableUnexpiredSplAsync(employee.CompanyId, employee.Id, (short)today.Year, today, cancellationToken);
        var balances = await db.LeaveBalances.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.BalanceYear == today.Year)
            .ToListAsync(cancellationToken);
        var options = new List<LeaveTypeOptionDto>();
        foreach (var type in types)
        {
            if (await spl.IsSplLeaveTypeAsync(employee.CompanyId, type.Id, cancellationToken))
            {
                if (availSpl <= 0m)
                    continue;
            }
            else if (type.IsPaid && type.MaxDaysPerYear <= 0m)
            {
                var bal = balances.FirstOrDefault(row => row.LeaveTypeId == type.Id);
                if (((bal?.EntitledDays ?? 0m) + (bal?.CarriedForwardDays ?? 0m)) <= 0m)
                    continue;
            }
            options.Add(new LeaveTypeOptionDto(
                type.PublicId,
                type.Code,
                type.Name,
                type.RequiresMedicalCertificate,
                type.Code == "OH" || type.Name.Contains("optional", StringComparison.OrdinalIgnoreCase),
                type.IsDescriptionMandatory,
                type.AdvanceNoticeValue,
                type.LateSubmissionGraceDays));
        }
        var optional = await db.Holidays.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.IsOptional)
            .OrderBy(row => row.HolidayDate)
            .Select(row => row.HolidayDate)
            .ToListAsync(cancellationToken);
        var colleagues = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.Id != employee.Id && row.IsActive)
            .OrderBy(row => row.FirstName)
            .Select(row => new LeaveColleagueDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim()))
            .ToListAsync(cancellationToken);
        return new LeaveLookupsDto($"{employee.FirstName} {employee.LastName}".Trim(), options, optional, colleagues);
    }

    public async Task<LeaveRequestDto> SaveAsync(SaveLeaveRequestDto dto, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var types = await TypesAsync(employee.CompanyId, cancellationToken);
        var type = types.FirstOrDefault(item => item.PublicId == dto.LeaveTypeId)
            ?? throw new ProfileRuleException("Leave Type is required.");
        if (dto.StartDate == default) throw new ProfileRuleException("Start Date is required.");
        if (dto.EndDate == default) throw new ProfileRuleException("End Date is required.");
        if (dto.EndDate < dto.StartDate) throw new ProfileRuleException("End Date cannot be earlier than Start Date.");
        var reason = (dto.Reason ?? "").Trim();
        if (type.IsDescriptionMandatory)
        {
            if (reason.Length == 0) throw new ProfileRuleException("Reason is required.");
            if (reason.Length < 5) throw new ProfileRuleException("Reason must be at least 5 characters.");
        }
        else if (reason.Length > 0 && reason.Length < 5) throw new ProfileRuleException("Reason must be at least 5 characters.");
        if (reason.Length > 100) throw new ProfileRuleException("Reason cannot exceed 100 characters.");
        if (reason.Length > 0 && reason.All(char.IsDigit)) throw new ProfileRuleException("Reason cannot be numbers only.");
        if (reason.Length > 0 && reason.Count(char.IsLetter) < 2) throw new ProfileRuleException("Reason must contain meaningful text.");
        if (dto.IsHalfDay)
        {
            if (dto.HalfDaySession is not ("FirstHalf" or "SecondHalf"))
                throw new ProfileRuleException("Please select a half-day session (First Half or Second Half).");
            if (dto.EndDate != dto.StartDate)
                throw new ProfileRuleException("Half-day leave must have the same start and end date.");
        }
        var optional = type.Code == "OH" || type.Name.Contains("optional", StringComparison.OrdinalIgnoreCase);
        if (optional)
        {
            var dates = await db.Holidays.AsNoTracking()
                .Where(row => row.CompanyId == employee.CompanyId && row.IsOptional)
                .Select(row => row.HolidayDate)
                .ToListAsync(cancellationToken);
            if (!dates.Contains(dto.StartDate) || dto.StartDate != dto.EndDate)
                throw new ProfileRuleException("Optional holiday leave can only be applied on a published optional holiday date.");
        }
        if (type.RequiresMedicalCertificate && string.IsNullOrWhiteSpace(dto.MedicalCertificateUrl) && string.IsNullOrWhiteSpace(dto.MedicalCertificateName))
            throw new ProfileRuleException("Sick Leave Certificate is required. Upload the certificate to submit this request.");
        long? handoverId = null;
        if (dto.HandoverToEmployeeId is Guid handoverPublicId)
        {
            handoverId = await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == employee.CompanyId && row.PublicId == handoverPublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (handoverId is null)
                throw new ProfileRuleException("Select the colleague who will take over your work.");
        }
        var grace = type.LateSubmissionGraceDays ?? 4;
        var pastLimit = DateOnly.FromDateTime(DateTime.Today).AddDays(-Math.Max(0, grace));
        if (dto.StartDate < pastLimit && dto.Id is null)
            throw new ProfileRuleException($"Leave requests cannot be submitted for dates more than {grace} days in the past.");
        if (type.AdvanceNoticeValue is int notice && notice > 0 && dto.Id is null)
        {
            var earliest = DateOnly.FromDateTime(DateTime.Today).AddDays(notice);
            if (dto.StartDate < earliest)
                throw new ProfileRuleException($"This leave type needs {notice} days advance notice.");
        }

        LeaveRequest row;
        var wasSpl = false;
        var oldSplDays = 0m;
        var oldSplYear = (short)dto.StartDate.Year;
        if (dto.Id is Guid id)
        {
            row = await db.LeaveRequests.FirstOrDefaultAsync(item => item.PublicId == id && item.EmployeeId == employee.Id, cancellationToken)
                ?? throw new KeyNotFoundException("Leave request was not found.");
            if (row.Status != "Pending") throw new ProfileRuleException("Only a pending request can be edited.");
            wasSpl = await spl.IsSplLeaveTypeAsync(employee.CompanyId, row.LeaveTypeId, cancellationToken);
            oldSplDays = row.IsHalfDay ? 0.5m : row.TotalDays;
            oldSplYear = (short)row.StartDate.Year;
        }
        else
        {
            row = new LeaveRequest
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                Status = "Pending",
                CreatedDate = DateTime.UtcNow
            };
        }

        var targetEnd = dto.IsHalfDay ? dto.StartDate : dto.EndDate;
        var targetDays = dto.IsHalfDay ? 0.5m : dto.EndDate.DayNumber - dto.StartDate.DayNumber + 1;
        var isSpl = await spl.IsSplLeaveTypeAsync(employee.CompanyId, type.Id, cancellationToken);
        if (isSpl)
        {
            var hasOverlap = await db.LeaveRequests.AsNoTracking().AnyAsync(r =>
                r.EmployeeId == employee.Id &&
                r.Id != row.Id &&
                (r.Status == "Pending" || r.Status == "Approved") &&
                r.StartDate <= targetEnd &&
                r.EndDate >= dto.StartDate, cancellationToken);
            if (hasOverlap)
                throw new ProfileRuleException("You already have a pending or approved leave request overlapping these dates.");

            var availSpl = await spl.GetAvailableUnexpiredSplAsync(employee.CompanyId, employee.Id, (short)dto.StartDate.Year, dto.StartDate, cancellationToken);
            var effectiveAvail = availSpl + (wasSpl && oldSplYear == (short)dto.StartDate.Year ? oldSplDays : 0m);
            if (effectiveAvail < targetDays)
                throw new ProfileRuleException($"Insufficient available Special Permission Leave balance ({effectiveAvail:0.##} day(s) available).");
        }

        if (dto.Id is null)
            db.LeaveRequests.Add(row);

        if (wasSpl && row.Id > 0)
        {
            await spl.ReleaseForRejectedOrCancelledLeaveAsync(
                employee.CompanyId,
                employee.Id,
                row.Id,
                oldSplYear,
                oldSplDays,
                wasApproved: false,
                actorUserId: null,
                cancellationToken);
        }

        row.LeaveTypeId = type.Id;
        row.StartDate = dto.StartDate;
        row.EndDate = targetEnd;
        row.IsHalfDay = dto.IsHalfDay;
        row.HalfDaySession = dto.IsHalfDay ? dto.HalfDaySession : null;
        row.TotalDays = targetDays;
        row.Reason = reason;
        if (isSpl)
            row.IsBalanceReserved = true;
        await db.SaveChangesAsync(cancellationToken);

        if (isSpl)
        {
            await spl.ReserveForLeaveRequestAsync(
                employee.CompanyId,
                employee.Id,
                row.Id,
                (short)row.StartDate.Year,
                row.StartDate,
                row.EndDate,
                row.TotalDays,
                cancellationToken);
        }

        if (handoverId is long toId)
        {
            var handover = await db.LeaveHandovers.FirstOrDefaultAsync(item => item.LeaveRequestId == row.Id, cancellationToken);
            if (handover is null)
            {
                db.LeaveHandovers.Add(new LeaveHandover
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = employee.CompanyId,
                    LeaveRequestId = row.Id,
                    HandoverToEmployeeId = toId,
                    Status = "Accepted",
                    SubmittedDate = DateTime.UtcNow,
                    CreatedDate = DateTime.UtcNow
                });
            }
            else
            {
                handover.HandoverToEmployeeId = toId;
                handover.Status = "Accepted";
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        return (await MapAsync(employee.CompanyId, [row], cancellationToken))[0];
    }

    public async Task<LeaveRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var row = await db.LeaveRequests.FirstOrDefaultAsync(item => item.PublicId == id && item.EmployeeId == employee.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Leave request was not found.");
        if (row.Status != "Pending") throw new ProfileRuleException("Only a pending request can be cancelled.");
        row.Status = "Cancelled";
        await db.SaveChangesAsync(cancellationToken);
        if (await spl.IsSplLeaveTypeAsync(employee.CompanyId, row.LeaveTypeId, cancellationToken))
        {
            await spl.ReleaseForRejectedOrCancelledLeaveAsync(
                employee.CompanyId,
                employee.Id,
                row.Id,
                (short)row.StartDate.Year,
                row.IsHalfDay ? 0.5m : row.TotalDays,
                wasApproved: false,
                actorUserId: null,
                cancellationToken);
        }
        return (await MapAsync(employee.CompanyId, [row], cancellationToken))[0];
    }

    async Task<IReadOnlyList<LeaveRequestDto>> MapAsync(long companyId, List<LeaveRequest> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var types = await db.LeaveTypes.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var requestIds = rows.Select(row => row.Id).ToList();
        var handovers = await db.LeaveHandovers.AsNoTracking()
            .Where(row => requestIds.Contains(row.LeaveRequestId))
            .ToListAsync(cancellationToken);
        var colleagueIds = handovers.Select(row => row.HandoverToEmployeeId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var names = colleagueIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Employees.AsNoTracking()
                .Where(row => colleagueIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => (row.FirstName + " " + row.LastName).Trim(), cancellationToken);
        return rows.Select(row =>
        {
            var type = types.GetValueOrDefault(row.LeaveTypeId);
            var handover = handovers.FirstOrDefault(item => item.LeaveRequestId == row.Id);
            var colleague = handover?.HandoverToEmployeeId is long id ? names.GetValueOrDefault(id) : null;
            return new LeaveRequestDto(
                row.PublicId,
                type?.PublicId ?? Guid.Empty,
                type?.Name ?? "",
                row.StartDate,
                row.EndDate,
                row.TotalDays,
                colleague,
                handover is null ? null : handover.Status,
                row.Status,
                DateOnly.FromDateTime(row.CreatedDate),
                row.Reason ?? "",
                row.IsHalfDay,
                row.HalfDaySession,
                null);
        }).ToList();
    }

    async Task<List<LeaveType>> TypesAsync(long companyId, CancellationToken cancellationToken)
    {
        var types = await db.LeaveTypes.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .ToListAsync(cancellationToken);
        return types.OrderBy(row => row.Code switch { "CL" => 0, "EL" => 1, "SL" => 2, "OH" => 3, _ => 4 }).ThenBy(row => row.Name).ToList();
    }

    Task<Employee?> TryEmployeeAsync(CancellationToken cancellationToken) =>
        employees.TryAsync(cancellationToken);

    Task<Employee> RequireEmployeeAsync(CancellationToken cancellationToken) =>
        employees.RequireAsync(cancellationToken);
}
