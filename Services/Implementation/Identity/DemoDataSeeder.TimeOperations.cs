using Hrms.DBContext;
using Hrms.Entities;
using AttRow = Hrms.Entities.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    async Task EnsureTimeOperationsAsync(Company abs, CancellationToken cancellationToken)
    {
        var types = await db.LeaveTypes.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        if (types.Count == 0) return;

        var employees = await db.Employees.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted && row.IsActive)
            .Select(row => new { row.Id, row.PublicId })
            .ToListAsync(cancellationToken);
        var years = new[] { (short)2025, (short)2026 };
        foreach (var employee in employees)
        {
            foreach (var type in types)
            {
                foreach (var year in years)
                {
                    if (await db.LeaveBalances.IgnoreQueryFilters().AnyAsync(row =>
                            row.EmployeeId == employee.Id && row.LeaveTypeId == type.Id && row.BalanceYear == year, cancellationToken))
                        continue;
                    var entitled = type.Code == "CL" ? 9m : type.Code == "EL" ? 12m : type.Code == "OH" ? 2m : 6m;
                    var used = type.Code == "CL" ? employee.Id % 5 : type.Code == "EL" ? employee.Id % 4 : type.Code == "SL" ? employee.Id % 3 : employee.Id % 2;
                    var carried = type.Code == "EL" && year == 2026 ? 1m : 0m;
                    db.LeaveBalances.Add(new LeaveBalance
                    {
                        PublicId = Stable($"bal:{employee.PublicId}:{type.Code}:{year}"),
                        CompanyId = abs.Id,
                        EmployeeId = employee.Id,
                        LeaveTypeId = type.Id,
                        BalanceYear = year,
                        EntitledDays = entitled,
                        CarriedForwardDays = carried,
                        UsedDays = used,
                        RemainingDays = entitled + carried - used,
                        CreatedDate = DateTime.UtcNow
                    });
                }
            }
        }

        var priya = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.PublicId == PriyaId, cancellationToken);
        var divya = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.PublicId == DivyaId, cancellationToken);
        await SetAttendanceStatusAsync(priya?.Id, new DateOnly(2026, 9, 8), "WorkFromHome", cancellationToken);
        await SetAttendanceStatusAsync(priya?.Id, new DateOnly(2026, 9, 15), "HalfDay", cancellationToken);
        await SetAttendanceStatusAsync(priya?.Id, new DateOnly(2026, 9, 22), "OnPermission", cancellationToken);
        await SetAttendanceStatusAsync(divya?.Id, new DateOnly(2026, 9, 4), "Absent", cancellationToken);
        await SetAttendanceStatusAsync(divya?.Id, new DateOnly(2026, 9, 10), "OnLeave", cancellationToken);
        await SetAttendanceStatusAsync(divya?.Id, new DateOnly(2026, 9, 25), "WorkFromHome", cancellationToken);

        var existingKeys = await db.Attendances.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .Select(row => new { row.EmployeeId, row.AttendanceDate })
            .ToListAsync(cancellationToken);
        var seen = existingKeys.Select(row => (row.EmployeeId, row.AttendanceDate)).ToHashSet();
        var shiftId = await db.Shifts.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && row.Code == "GEN")
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        var pending = new List<AttRow>();
        foreach (var employee in employees)
        {
            for (var date = from; date <= today; date = date.AddDays(1))
            {
                if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                if (!seen.Add((employee.Id, date))) continue;
                var status = date.Day % 11 == 0 ? "Late" : date.Day % 13 == 0 ? "Absent" : "Present";
                var checkIn = status == "Absent" ? (TimeOnly?)null : status == "Late" ? new TimeOnly(10, 20) : new TimeOnly(9, 15);
                var checkOut = status == "Absent" ? (TimeOnly?)null : new TimeOnly(18, 0);
                var first = checkIn is null ? (DateTime?)null : date.ToDateTime(checkIn.Value);
                var last = checkOut is null ? (DateTime?)null : date.ToDateTime(checkOut.Value);
                pending.Add(new AttRow
                {
                    PublicId = Stable($"att:{employee.Id}:{date:yyyyMMdd}"),
                    CompanyId = abs.Id,
                    EmployeeId = employee.Id,
                    AttendanceDate = date,
                    ShiftId = shiftId,
                    FirstCheckIn = first,
                    LastCheckOut = last,
                    Status = status,
                    WorkHours = first is null || last is null ? 0 : 8.75m,
                    LateMinutes = status == "Late" ? 65 : 0,
                    Source = "Biometric",
                    CreatedDate = DateTime.UtcNow
                });
            }
        }
        if (pending.Count > 0)
            db.Attendances.AddRange(pending);
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task SetAttendanceStatusAsync(long? employeeId, DateOnly date, string status, CancellationToken cancellationToken)
    {
        if (employeeId is null) return;
        var row = await db.Attendances.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId && item.AttendanceDate == date && !item.IsDeleted, cancellationToken);
        if (row is null) return;
        row.Status = status;
        if (status is "Absent" or "OnLeave" or "Holiday" or "WeekOff")
        {
            row.FirstCheckIn = null;
            row.LastCheckOut = null;
            row.WorkHours = 0;
            row.LateMinutes = 0;
        }
        else if (status == "HalfDay" && row.FirstCheckIn is DateTime checkIn)
        {
            row.LastCheckOut = DateOnly.FromDateTime(checkIn).ToDateTime(new TimeOnly(13, 30));
            row.WorkHours = 4.25m;
        }
    }
}
