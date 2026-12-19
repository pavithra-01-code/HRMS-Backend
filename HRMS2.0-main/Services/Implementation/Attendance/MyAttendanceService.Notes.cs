#nullable enable
using System.Globalization;
using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Attendance;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public sealed partial class MyAttendanceService
{
    const string EventNoteEntityName = "AttendanceEventNote";
    const string DefaultNoteLabel = "Note";
    const string NoteGuidance =
        "Notes explain an attendance gap. They are optional, are not proof of exact duration or reason, "
        + "and do not change payable hours, LOP, or scheduled-break excess. Do not include medical or sensitive personal details.";

    public async Task<AttendanceDayDetailDto> GetDayDetailAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var timeZoneId = await CompanyTimeZoneAsync(employee.CompanyId, cancellationToken);
        var shift = employee.ShiftId is long shiftId
            ? await db.Shifts.AsNoTracking().FirstOrDefaultAsync(row => row.Id == shiftId, cancellationToken)
            : null;
        var shiftName = shift?.Name ?? "General";
        var shiftStart = (shift?.StartTime ?? new TimeOnly(9, 15)).ToString("HH:mm", CultureInfo.InvariantCulture);
        var shiftEnd = (shift?.EndTime ?? new TimeOnly(18, 15)).ToString("HH:mm", CultureInfo.InvariantCulture);

        var attendance = await db.Attendances.AsNoTracking()
            .FirstOrDefaultAsync(row =>
                row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && row.AttendanceDate == date, cancellationToken);

        var logs = attendance is null
            ? []
            : await db.AttendanceLogs.AsNoTracking()
                .Where(row => row.AttendanceId == attendance.Id)
                .OrderBy(row => row.CheckInTime)
                .ToListAsync(cancellationToken);

        var dayRaw = await db.AttendanceRawPunches.AsNoTracking()
            .Where(row =>
                row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && row.AttendanceDate == date)
            .ToListAsync(cancellationToken);

        var isToday = date == AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        var sessions = BuildDayPunches(attendance, logs, dayRaw, attendance?.Status == "WorkFromHome", timeZoneId);
        var realLogs = logs
            .Where(item => item.CheckOutNote != "Superseded by a later check-in")
            .Where(item => item.WorkedMinutes is null or > 0 || item.CheckOutTime is null || item.CheckOutTime > item.CheckInTime)
            .OrderBy(item => item.CheckInTime)
            .ToList();

        var notes = await db.AttendanceEventNotes.AsNoTracking()
            .Where(row =>
                row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && row.AttendanceDate == date)
            .ToListAsync(cancellationToken);
        var noteByEvent = notes.ToDictionary(row => row.EventId);

        var scheduledWindows = await LoadScheduledWindowsAsync(employee, date, cancellationToken);
        var gapSpans = BuildClosedGapSpans(realLogs, timeZoneId);
        var gaps = UnscheduledBreakGapCalculator.Compute(gapSpans, scheduledWindows);

        var otherBreaks = gaps.Select(gap =>
        {
            noteByEvent.TryGetValue(gap.EventId, out var note);
            return new UnscheduledBreakGapDto(
                gap.EventId,
                ClockLocal(gap.GapStart),
                ClockLocal(gap.GapEnd),
                gap.DurationMinutes,
                gap.ScheduledOverlapMinutes,
                gap.UnscheduledMinutes,
                note is null ? null : ToNoteDto(note));
        }).ToList();

        var otherMinutes = otherBreaks.Sum(row => row.UnscheduledMinutes);
        var worked = SessionMinutes(sessions, isToday, timeZoneId);
        if (worked <= 0 && attendance?.WorkHours is decimal hours && hours > 0)
            worked = (int)Math.Round(hours * 60m);

        var isPresentDay = sessions.Count > 0
            || (attendance?.Status is "Present" or "Late" or "WorkFromHome");
        var paidBreak = isPresentDay ? (shift?.BreakMinutes ?? 0) : 0;
        // Break taken: unscheduled gaps only (does not mix into scheduled excess).
        var breakTaken = otherMinutes;

        var noteKeys = notes.Select(n => n.PublicId.ToString()).ToList();
        var audit = noteKeys.Count == 0
            ? []
            : await db.AuditLogs.AsNoTracking()
                .Where(row =>
                    row.CompanyId == employee.CompanyId
                    && row.EntityName == EventNoteEntityName
                    && noteKeys.Contains(row.EntityKey))
                .OrderByDescending(row => row.CreatedDate)
                .Take(40)
                .Select(row => new AttendanceAuditEntryDto(
                    row.CreatedDate,
                    row.Action,
                    row.NewValues ?? row.OldValues ?? row.Action))
                .ToListAsync(cancellationToken);

        return new AttendanceDayDetailDto(
            date,
            shiftName,
            shiftStart,
            shiftEnd,
            sessions.FirstOrDefault()?.CheckIn ?? AttendanceLocalCalendar.Clock24(attendance?.FirstCheckIn, timeZoneId),
            sessions.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.CheckOut))?.CheckOut
                ?? AttendanceLocalCalendar.Clock24(attendance?.LastCheckOut, timeZoneId),
            worked,
            otherMinutes,
            paidBreak,
            breakTaken,
            sessions,
            otherBreaks,
            audit,
            NoteGuidance);
    }

    public async Task<AttendanceEventNoteDto> UpsertEventNoteAsync(
        SaveAttendanceEventNoteDto dto,
        CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var text = (dto.NoteText ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Note text is required.");
        if (text.Length > 500)
            throw new InvalidOperationException("Note text cannot exceed 500 characters.");

        var label = string.IsNullOrWhiteSpace(dto.Label) ? DefaultNoteLabel : dto.Label.Trim();
        if (label.Length > 80)
            throw new InvalidOperationException("Label cannot exceed 80 characters.");

        var log = await db.AttendanceLogs
            .Include(row => row.Attendance)
            .FirstOrDefaultAsync(row =>
                row.PublicId == dto.EventId
                && row.CompanyId == employee.CompanyId
                && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Attendance event was not found.");

        if (log.Attendance.EmployeeId != employee.Id)
            throw new ProfileRuleException("You can only manage notes on your own attendance.");

        if (log.Attendance.AttendanceDate != dto.AttendanceDate)
            throw new InvalidOperationException("Attendance date does not match the selected event.");

        if (log.CheckOutTime is null)
            throw new InvalidOperationException("Add a note only after the session has a check-out (gap start).");

        var now = DateTime.UtcNow;
        var existing = await db.AttendanceEventNotes
            .FirstOrDefaultAsync(row =>
                row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && row.EventId == dto.EventId
                && !row.IsDeleted, cancellationToken);

        if (existing is null)
        {
            existing = new AttendanceEventNote
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                AttendanceDate = dto.AttendanceDate,
                EventId = dto.EventId,
                AttendanceLogId = log.Id,
                Label = label,
                NoteText = text,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            };
            db.AttendanceEventNotes.Add(existing);
            await WriteNoteAuditAsync(employee.CompanyId, existing.PublicId, "Create", null, existing, cancellationToken);
        }
        else
        {
            var before = SnapshotNote(existing);
            existing.Label = label;
            existing.NoteText = text;
            existing.ModifiedDate = now;
            existing.ModifiedBy = currentUser.UserId;
            await WriteNoteAuditAsync(employee.CompanyId, existing.PublicId, "Update", before, existing, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToNoteDto(existing);
    }

    public async Task DeleteEventNoteAsync(Guid noteId, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var note = await db.AttendanceEventNotes
            .FirstOrDefaultAsync(row =>
                row.PublicId == noteId
                && row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Note was not found.");

        var before = SnapshotNote(note);
        note.IsDeleted = true;
        note.DeletedDate = DateTime.UtcNow;
        note.DeletedBy = currentUser.UserId;
        note.ModifiedDate = note.DeletedDate;
        note.ModifiedBy = currentUser.UserId;
        await WriteNoteAuditAsync(employee.CompanyId, note.PublicId, "Delete", before, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<IReadOnlyList<UnscheduledBreakGapCalculator.ScheduledWindow>> LoadScheduledWindowsAsync(
        Employee employee,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (employee.ShiftId is not long shiftId)
            return [];

        var configs = await db.ShiftBreakConfigurations.AsNoTracking()
            .Where(row =>
                row.CompanyId == employee.CompanyId
                && row.ShiftId == shiftId
                && row.IsActive
                && row.EffectiveFrom <= date
                && (row.EffectiveTo == null || row.EffectiveTo >= date))
            .ToListAsync(cancellationToken);

        return configs
            .Select(row => new UnscheduledBreakGapCalculator.ScheduledWindow(row.StartTime, row.EndTime))
            .ToList();
    }

    static List<UnscheduledBreakGapCalculator.SessionSpan> BuildClosedGapSpans(
        IReadOnlyList<AttendanceLog> logs,
        string? timeZoneId)
    {
        var spans = new List<UnscheduledBreakGapCalculator.SessionSpan>();
        for (var i = 0; i < logs.Count - 1; i++)
        {
            var current = logs[i];
            var next = logs[i + 1];
            if (current.CheckOutTime is null)
                continue;

            var checkOutLocal = AttendanceLocalCalendar.ToCompanyLocal(current.CheckOutTime.Value, timeZoneId);
            var nextInLocal = AttendanceLocalCalendar.ToCompanyLocal(next.CheckInTime, timeZoneId);
            spans.Add(new UnscheduledBreakGapCalculator.SessionSpan(
                current.PublicId,
                TimeOnly.FromDateTime(checkOutLocal),
                TimeOnly.FromDateTime(nextInLocal)));
        }

        return spans;
    }

    static AttendanceEventNoteDto ToNoteDto(AttendanceEventNote note) =>
        new(
            note.PublicId,
            note.EventId,
            note.AttendanceDate,
            note.Label,
            note.NoteText,
            note.CreatedDate,
            note.ModifiedDate);

    static string ClockLocal(TimeOnly value) =>
        value.ToString("HH:mm", CultureInfo.InvariantCulture);

    static object SnapshotNote(AttendanceEventNote note) => new
    {
        note.PublicId,
        note.EventId,
        note.AttendanceDate,
        note.Label,
        note.NoteText,
    };

    async Task WriteNoteAuditAsync(
        long companyId,
        Guid noteId,
        string action,
        object? oldValues,
        AttendanceEventNote? current,
        CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            UserId = currentUser.UserId,
            EntityName = EventNoteEntityName,
            EntityKey = noteId.ToString(),
            Action = action,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValues = current is null
                ? null
                : JsonSerializer.Serialize(SnapshotNote(current)),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
        });
        await Task.CompletedTask;
    }
}
