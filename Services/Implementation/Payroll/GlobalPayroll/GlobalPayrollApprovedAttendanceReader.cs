#nullable enable
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Read-only adapter: loads approved Time Masters attendance + leave for a payroll period
/// and maps to <see cref="GlobalPayrollAttendanceSnapshotDto"/>.
/// Does NOT recalculate punches, shifts, or Time Masters engines.
/// Does NOT invent defaults (26/30 days) when data is missing.
/// </summary>
public interface IGlobalPayrollApprovedAttendanceReader
{
    Task<GlobalPayrollEmployeeAttendanceFetchResult> FetchEmployeeAsync(
        long companyId,
        long employeeId,
        Guid employeePublicId,
        string? employeeCode,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct);
}

public sealed record GlobalPayrollEmployeeAttendanceFetchResult(
    long EmployeeId,
    Guid EmployeePublicId,
    string? EmployeeCode,
    string Status,
    string? Exception,
    GlobalPayrollAttendanceSnapshotDto? Snapshot,
    string SourceVersion);

public sealed class GlobalPayrollApprovedAttendanceReader(HrmsDbContext db)
    : IGlobalPayrollApprovedAttendanceReader
{
    public async Task<GlobalPayrollEmployeeAttendanceFetchResult> FetchEmployeeAsync(
        long companyId,
        long employeeId,
        Guid employeePublicId,
        string? employeeCode,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct)
    {
        var attendance = await db.Attendances.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.EmployeeId == employeeId
                && !row.IsDeleted
                && row.AttendanceDate >= periodStart
                && row.AttendanceDate <= periodEnd)
            .Select(row => new
            {
                row.AttendanceDate,
                row.Status,
                row.LateMinutes,
                row.Remarks,
                row.OvertimeHours,
            })
            .ToListAsync(ct);

        var leave = await (
            from day in db.LeaveRequestDays.AsNoTracking()
            join req in db.LeaveRequests.AsNoTracking() on day.LeaveRequestId equals req.Id
            join type in db.LeaveTypes.AsNoTracking() on req.LeaveTypeId equals type.Id
            where day.CompanyId == companyId && !day.IsDeleted
                && req.EmployeeId == employeeId && !req.IsDeleted
                && day.LeaveDate >= periodStart && day.LeaveDate <= periodEnd
                && (req.Status == "Approved" || req.Status == "Completed")
            select new
            {
                day.LeaveDate,
                day.Unit,
                type.IsPaid,
                day.IsHoliday,
                day.HolidayName,
                IsLop = (req.LopDays != null && req.LopDays > 0)
                    || type.Name.Contains("LOP")
                    || type.Code.Contains("LOP"),
            }).ToListAsync(ct);

        var approvedOt = await db.OvertimeRequests.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.EmployeeId == employeeId
                && !row.IsDeleted
                && row.AttendanceDate >= periodStart
                && row.AttendanceDate <= periodEnd
                && (row.Status == "Approved" || row.Status == "Completed"))
            .Select(row => row.ApprovedHours)
            .ToListAsync(ct);

        var sourceVersion =
            $"att={attendance.Count};leave={leave.Count};ot={approvedOt.Count};{periodStart:yyyyMMdd}-{periodEnd:yyyyMMdd}";

        if (attendance.Count == 0 && leave.Count == 0)
        {
            return new GlobalPayrollEmployeeAttendanceFetchResult(
                employeeId,
                employeePublicId,
                employeeCode,
                "Missing",
                "No approved Time Masters attendance or leave found for this employee in the payroll period.",
                Snapshot: null,
                sourceVersion);
        }

        var ledger = PayrollAttendanceDayLedger.Build(
            periodStart,
            periodEnd,
            attendance.Select(row => (row.AttendanceDate, row.Status ?? "", row.LateMinutes, row.Remarks)).ToList(),
            leave.Select(row => (row.LeaveDate, row.Unit, row.IsPaid, row.IsHoliday, (string?)row.HolidayName, row.IsLop)).ToList());

        var att = ledger.Attendance;
        var payable = Math.Min(
            att.WorkingDays,
            att.DaysWorked + att.PaidLeaveDays + att.OtherApprovedPaidDays);
        var lop = att.ExplicitLopDays > 0
            ? att.ExplicitLopDays
            : Math.Max(0, att.WorkingDays - payable);

        var holidayDays = ledger.Days.Count(d => d.Kind == AttendanceDayKind.Holiday);
        var otFromAttendance = attendance.Sum(a => a.OvertimeHours ?? 0m);
        var otFromRequests = approvedOt.Sum(h => h ?? 0m);
        var overtimeHours = otFromRequests > 0 ? otFromRequests : otFromAttendance;

        var snapshot = new GlobalPayrollAttendanceSnapshotDto
        {
            WorkingDays = att.WorkingDays,
            PresentDays = att.DaysWorked,
            PaidLeave = att.PaidLeaveDays,
            UnpaidLeave = att.UnpaidDays,
            PayableDays = payable,
            LopDays = lop,
            OvertimeHours = overtimeHours,
            // Hours unknown from day ledger — expose holiday day count as ExtraVariables when needed.
            HolidayHours = 0m,
            ExtraVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.HolidayDays"] = holidayDays,
                ["Attendance.WeeklyOffDays"] = ledger.Days.Count(d => d.Kind == AttendanceDayKind.WeeklyOff),
            },
        };

        return new GlobalPayrollEmployeeAttendanceFetchResult(
            employeeId,
            employeePublicId,
            employeeCode,
            "Ok",
            Exception: null,
            snapshot,
            sourceVersion);
    }
}
