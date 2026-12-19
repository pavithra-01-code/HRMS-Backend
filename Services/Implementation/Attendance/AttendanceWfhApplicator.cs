using AttRow = Hrms.Entities.Attendance;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

internal static class AttendanceWfhApplicator
{
    public static async Task ApplyApprovedWorkFromHomeAsync(
        HrmsDbContext db,
        AttendanceRegularization row,
        CancellationToken cancellationToken)
    {
        if (row.Status is not ("Approved" or "Verified"))
            return;
        if (!AttendanceRequestValidation.IsWorkFromHome(row.RegularizationType))
            return;

        var end = row.EndDate ?? row.AttendanceDate;
        for (var date = row.AttendanceDate; date <= end; date = date.AddDays(1))
        {
            var attendance = await db.Attendances
                .FirstOrDefaultAsync(item => item.EmployeeId == row.EmployeeId && item.AttendanceDate == date, cancellationToken);
            if (attendance is null)
            {
                db.Attendances.Add(new AttRow
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = row.CompanyId,
                    EmployeeId = row.EmployeeId,
                    AttendanceDate = date,
                    Status = "WorkFromHome",
                    Source = "Regularization",
                    WorkHours = 8m,
                    CreatedDate = DateTime.UtcNow
                });
                continue;
            }

            if (attendance.FirstCheckIn is not null)
                continue;

            attendance.Status = "WorkFromHome";
            attendance.Source = "Regularization";
            attendance.ModifiedDate = DateTime.UtcNow;
        }
    }
}
