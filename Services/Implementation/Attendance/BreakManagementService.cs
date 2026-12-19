#nullable enable
using System.Globalization;
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Break;
using Hrms.Models.Common;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public sealed class BreakManagementService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IBreakCalculationService calculator) : IBreakManagementService
{
    static readonly (string Name, TimeOnly Start, TimeOnly End, int Allowed)[] DefaultBreaks =
    [
        ("Morning Break", new TimeOnly(11, 45), new TimeOnly(12, 0), 15),
        ("Lunch Break", new TimeOnly(13, 30), new TimeOnly(14, 0), 30),
        ("Evening Break", new TimeOnly(16, 45), new TimeOnly(17, 0), 15),
    ];

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<BreakConfigurationSummaryDto> ListConfigurationsAsync(Guid? shiftId, CancellationToken cancellationToken)
    {
        RequireRead();
        var companyId = CompanyId;
        var shifts = await db.Shifts.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .Where(row => shiftId == null || row.PublicId == shiftId)
            .OrderBy(row => row.Code)
            .ToListAsync(cancellationToken);
        if (shifts.Count == 0)
            return new BreakConfigurationSummaryDto(Guid.Empty, "", [], 0, 0, "DailyTotal", "All Departments");

        var shift = shifts[0];
        var configs = await db.ShiftBreakConfigurations.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.ShiftId == shift.Id)
            .OrderBy(row => row.StartTime)
            .ToListAsync(cancellationToken);
        var usedIds = await UsedConfigurationIdsAsync(configs.Select(row => row.Id).ToList(), cancellationToken);
        var rows = configs.Select(row => MapConfig(row, shift, usedIds.Contains(row.Id))).ToList();
        var active = rows.Where(row => row.IsActive).ToList();
        var dailyGrace = active.Count == 0 ? 0 : active.Max(row => row.DailyGraceMinutes);
        var graceMode = active.FirstOrDefault()?.GraceMode ?? "DailyTotal";
        var applicableTo = ResolveApplicableToLabel(active.Select(row => row.ApplicableDepartmentIds).FirstOrDefault());
        return new BreakConfigurationSummaryDto(
            shift.PublicId,
            shift.Name,
            rows,
            active.Sum(row => row.AllowedMinutes),
            dailyGrace,
            graceMode,
            applicableTo);
    }

    public async Task<BreakConfigurationRowDto> GetConfigurationAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireRead();
        var row = await RequireConfigAsync(id, cancellationToken);
        var shift = await db.Shifts.AsNoTracking().FirstAsync(item => item.Id == row.ShiftId, cancellationToken);
        var used = await UsedConfigurationIdsAsync([row.Id], cancellationToken);
        return MapConfig(row, shift, used.Contains(row.Id));
    }

    public async Task<BreakConfigurationRowDto> SaveConfigurationAsync(Guid? id, SaveBreakConfigurationDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = CompanyId;
        var shift = await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == dto.ShiftId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Shift was not found.");
        var start = ParseClock(dto.StartTime, "Start time");
        var end = ParseClock(dto.EndTime, "End time");
        ValidateInterval(start, end, dto.AllowedMinutes, dto.GraceMinutes, dto.EffectiveFrom, dto.EffectiveTo);

        var siblings = await db.ShiftBreakConfigurations
            .Where(row => row.CompanyId == companyId && row.ShiftId == shift.Id && (id == null || row.PublicId != id))
            .ToListAsync(cancellationToken);

        var name = dto.BreakName.Trim();
        if (siblings.Any(row => row.IsActive && string.Equals(row.BreakName, name, StringComparison.OrdinalIgnoreCase)
            && OverlapsEffective(row.EffectiveFrom, row.EffectiveTo, dto.EffectiveFrom, dto.EffectiveTo)))
            throw new InvalidOperationException("A break with this name already exists for the shift in the effective period.");

        if (dto.IsActive)
        {
            foreach (var sibling in siblings.Where(row => row.IsActive
                && OverlapsEffective(row.EffectiveFrom, row.EffectiveTo, dto.EffectiveFrom, dto.EffectiveTo)))
            {
                if (TimesOverlap(start, end, sibling.StartTime, sibling.EndTime, shift.IsNightShift))
                    throw new InvalidOperationException($"Break interval overlaps with '{sibling.BreakName}'.");
            }
        }

        ShiftBreakConfiguration entity;
        if (id is Guid publicId)
        {
            entity = await db.ShiftBreakConfigurations.FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId, cancellationToken)
                ?? throw new KeyNotFoundException("Break configuration was not found.");
        }
        else
        {
            entity = new ShiftBreakConfiguration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
            };
            db.ShiftBreakConfigurations.Add(entity);
        }

        entity.ShiftId = shift.Id;
        entity.ConfigurationName = string.IsNullOrWhiteSpace(dto.ConfigurationName) ? "Default" : dto.ConfigurationName.Trim();
        entity.BreakName = name;
        entity.StartTime = start;
        entity.EndTime = end;
        entity.AllowedMinutes = dto.AllowedMinutes;
        entity.GraceMinutes = dto.GraceMinutes;
        entity.MaximumMinutes = dto.MaximumMinutes > 0
            ? dto.MaximumMinutes
            : dto.AllowedMinutes + Math.Max(0, dto.GraceMinutes);
        entity.DailyGraceMinutes = Math.Max(0, dto.DailyGraceMinutes);
        entity.GraceMode = NormalizeGraceMode(dto.GraceMode);
        entity.ApplicableDays = string.IsNullOrWhiteSpace(dto.ApplicableDays) ? null : dto.ApplicableDays.Trim();
        entity.ApplicableDepartmentIds = string.IsNullOrWhiteSpace(dto.ApplicableDepartmentIds)
            ? null
            : dto.ApplicableDepartmentIds.Trim();
        entity.EffectiveFrom = dto.EffectiveFrom;
        entity.EffectiveTo = dto.EffectiveTo;
        entity.IsActive = dto.IsActive;
        entity.ModifiedDate = DateTime.UtcNow;
        entity.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);

        // Keep legacy Shift.BreakMinutes in sync with active configured total (does not affect payroll).
        await SyncShiftBreakMinutesAsync(shift.Id, cancellationToken);

        var used = await UsedConfigurationIdsAsync([entity.Id], cancellationToken);
        return MapConfig(entity, shift, used.Contains(entity.Id));
    }

    public async Task SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        RequireWrite();
        var entity = await RequireConfigAsync(id, cancellationToken);
        entity.IsActive = isActive;
        entity.ModifiedDate = DateTime.UtcNow;
        entity.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await SyncShiftBreakMinutesAsync(entity.ShiftId, cancellationToken);
    }

    public async Task DeleteConfigurationAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var entity = await RequireConfigAsync(id, cancellationToken);
        var used = await UsedConfigurationIdsAsync([entity.Id], cancellationToken);
        if (used.Contains(entity.Id))
            throw new InvalidOperationException("This configuration is used by attendance break records. Deactivate it instead of deleting.");

        entity.IsDeleted = true;
        entity.DeletedDate = DateTime.UtcNow;
        entity.DeletedBy = currentUser.UserId;
        entity.ModifiedDate = DateTime.UtcNow;
        entity.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await SyncShiftBreakMinutesAsync(entity.ShiftId, cancellationToken);
    }

    public async Task<BreakConfigurationSummaryDto> CopyToShiftAsync(CopyBreakConfigurationDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = CompanyId;
        var source = await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == dto.SourceShiftId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Source shift was not found.");
        var target = await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == dto.TargetShiftId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Target shift was not found.");
        if (source.Id == target.Id)
            throw new InvalidOperationException("Choose a different target shift.");

        var effectiveFrom = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var sourceRows = await db.ShiftBreakConfigurations
            .Where(row => row.CompanyId == companyId && row.ShiftId == source.Id && row.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var row in sourceRows)
        {
            db.ShiftBreakConfigurations.Add(new ShiftBreakConfiguration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ShiftId = target.Id,
                ConfigurationName = row.ConfigurationName,
                BreakName = row.BreakName,
                StartTime = row.StartTime,
                EndTime = row.EndTime,
                AllowedMinutes = row.AllowedMinutes,
                GraceMinutes = row.GraceMinutes,
                MaximumMinutes = row.MaximumMinutes > 0 ? row.MaximumMinutes : row.AllowedMinutes + row.GraceMinutes,
                DailyGraceMinutes = row.DailyGraceMinutes,
                GraceMode = row.GraceMode,
                ApplicableDays = row.ApplicableDays,
                ApplicableDepartmentIds = row.ApplicableDepartmentIds,
                EffectiveFrom = effectiveFrom,
                EffectiveTo = null,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await SyncShiftBreakMinutesAsync(target.Id, cancellationToken);
        return await ListConfigurationsAsync(target.PublicId, cancellationToken);
    }

    public async Task<BreakConfigurationSummaryDto> SeedDefaultsAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        RequireWrite();
        var companyId = CompanyId;
        var shift = await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == shiftId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Shift was not found.");
        var existing = await db.ShiftBreakConfigurations.CountAsync(row => row.CompanyId == companyId && row.ShiftId == shift.Id, cancellationToken);
        if (existing > 0)
            return await ListConfigurationsAsync(shift.PublicId, cancellationToken);

        var from = DateOnly.FromDateTime(DateTime.UtcNow);
        const int dailyGrace = 5;
        foreach (var item in DefaultBreaks)
        {
            db.ShiftBreakConfigurations.Add(new ShiftBreakConfiguration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ShiftId = shift.Id,
                ConfigurationName = $"{shift.Name} Break Policy",
                BreakName = item.Name,
                StartTime = item.Start,
                EndTime = item.End,
                AllowedMinutes = item.Allowed,
                GraceMinutes = dailyGrace,
                MaximumMinutes = item.Allowed + dailyGrace,
                DailyGraceMinutes = dailyGrace,
                GraceMode = "DailyTotal",
                ApplicableDays = null,
                ApplicableDepartmentIds = null,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await SyncShiftBreakMinutesAsync(shift.Id, cancellationToken);
        return await ListConfigurationsAsync(shift.PublicId, cancellationToken);
    }

    public async Task<EmployeeBreakTodayDto> GetTodayAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        EnsureOwnCompany(employee);
        return await BuildDayAsync(employee, date: null, cancellationToken);
    }

    public async Task<EmployeeBreakTodayDto> GetDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        EnsureOwnCompany(employee);
        return await BuildDayAsync(employee, date, cancellationToken);
    }

    public async Task<EmployeeBreakTodayDto> StartBreakAsync(StartBreakDto dto, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        EnsureOwnCompany(employee);
        var companyId = employee.CompanyId;
        var timeZoneId = await CompanyTimeZoneAsync(companyId, cancellationToken);
        var today = AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        var nowUtc = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(dto.IdempotencyKey))
        {
            var prior = await db.EmployeeBreakLogs.AsNoTracking()
                .FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.EmployeeId == employee.Id
                    && row.IdempotencyKey == dto.IdempotencyKey, cancellationToken);
            if (prior is not null)
                return await BuildDayAsync(employee, today, cancellationToken);
        }

        var active = await db.EmployeeBreakLogs
            .FirstOrDefaultAsync(row =>
                row.CompanyId == companyId
                && row.EmployeeId == employee.Id
                && row.AttendanceDate == today
                && row.Status == "Active"
                && row.ActualEndUtc == null, cancellationToken);
        if (active is not null)
            throw new InvalidOperationException("You already have an active break. End it before starting another.");

        var config = await db.ShiftBreakConfigurations
            .FirstOrDefaultAsync(row =>
                row.PublicId == dto.BreakConfigurationId
                && row.CompanyId == companyId
                && row.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Break configuration was not found.");

        if (!IsEffectiveOn(config, today))
            throw new InvalidOperationException("This break is not effective today.");
        var employeeDeptPublicId = employee.DepartmentId is long deptId
            ? await db.Departments.AsNoTracking()
                .Where(row => row.Id == deptId)
                .Select(row => (Guid?)row.PublicId)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (!AppliesToDepartment(config, employeeDeptPublicId?.ToString()))
            throw new InvalidOperationException("This break policy does not apply to your department.");

        var sessionNumber = await db.EmployeeBreakLogs.CountAsync(row =>
            row.CompanyId == companyId
            && row.EmployeeId == employee.Id
            && row.AttendanceDate == today
            && row.BreakConfigurationId == config.Id, cancellationToken) + 1;

        db.EmployeeBreakLogs.Add(new EmployeeBreakLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employee.Id,
            ShiftId = employee.ShiftId ?? config.ShiftId,
            BreakConfigurationId = config.Id,
            AttendanceDate = today,
            BreakSessionNumber = sessionNumber,
            ActualStartUtc = nowUtc,
            Status = "Active",
            EmployeeRemarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
            IdempotencyKey = string.IsNullOrWhiteSpace(dto.IdempotencyKey) ? null : dto.IdempotencyKey.Trim(),
            CreatedDate = nowUtc,
        });
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateDailySummaryAsync(employee.Id, companyId, today, employee.ShiftId ?? config.ShiftId, cancellationToken);
        return await BuildDayAsync(employee, today, cancellationToken);
    }

    public async Task<EmployeeBreakTodayDto> EndBreakAsync(EndBreakDto dto, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        EnsureOwnCompany(employee);
        var companyId = employee.CompanyId;
        var timeZoneId = await CompanyTimeZoneAsync(companyId, cancellationToken);
        var today = AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        var nowUtc = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(dto.IdempotencyKey))
        {
            var prior = await db.EmployeeBreakLogs.AsNoTracking()
                .FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.EmployeeId == employee.Id
                    && row.IdempotencyKey == dto.IdempotencyKey
                    && row.ActualEndUtc != null, cancellationToken);
            if (prior is not null)
                return await BuildDayAsync(employee, today, cancellationToken);
        }

        EmployeeBreakLog? active;
        if (dto.BreakLogId is Guid logId)
        {
            active = await db.EmployeeBreakLogs.FirstOrDefaultAsync(row =>
                row.PublicId == logId
                && row.CompanyId == companyId
                && row.EmployeeId == employee.Id, cancellationToken)
                ?? throw new KeyNotFoundException("Break session was not found.");
            if (active.ActualEndUtc is not null)
                return await BuildDayAsync(employee, today, cancellationToken);
        }
        else
        {
            active = await db.EmployeeBreakLogs.FirstOrDefaultAsync(row =>
                row.CompanyId == companyId
                && row.EmployeeId == employee.Id
                && row.AttendanceDate == today
                && row.Status == "Active"
                && row.ActualEndUtc == null, cancellationToken);
        }

        if (active is null)
            throw new InvalidOperationException("No active break to end.");

        var config = await db.ShiftBreakConfigurations.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == active.BreakConfigurationId, cancellationToken);

        active.ActualEndUtc = nowUtc;
        active.ActualDurationMinutes = (int)Math.Round((nowUtc - active.ActualStartUtc).TotalMinutes);
        active.IndividualExcessMinutes = Math.Max(0,
            (active.ActualDurationMinutes ?? 0) - (config?.AllowedMinutes ?? 0) - Math.Max(0, config?.GraceMinutes ?? 0));
        active.Status = "Completed";
        active.ModifiedDate = nowUtc;
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
            active.EmployeeRemarks = dto.Remarks.Trim();
        if (!string.IsNullOrWhiteSpace(dto.IdempotencyKey))
            active.IdempotencyKey = dto.IdempotencyKey.Trim();
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateDailySummaryAsync(employee.Id, companyId, today, active.ShiftId, cancellationToken);
        return await BuildDayAsync(employee, today, cancellationToken);
    }

    public async Task<PagedResult<EmployeeBreakHistoryRowDto>> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        EnsureOwnCompany(employee);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 100);
        var query = db.EmployeeBreakDailySummaries.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.EmployeeId == employee.Id)
            .OrderByDescending(row => row.AttendanceDate);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(row => new EmployeeBreakHistoryRowDto(
                row.AttendanceDate,
                row.TotalAllowedMinutes,
                row.TotalActualMinutes,
                row.TotalExcessMinutes,
                row.BeyondGraceMinutes,
                row.Status))
            .ToListAsync(cancellationToken);
        return PagedResult<EmployeeBreakHistoryRowDto>.Create(items, total, page, pageSize);
    }

    public async Task<BreakMonitorPageDto> MonitorAsync(
        DateOnly start,
        DateOnly end,
        Guid? departmentId,
        Guid? locationId,
        Guid? shiftId,
        Guid? employeeId,
        string? breakName,
        string? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        RequireMonitor();
        var companyId = CompanyId;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 100);
        if (end < start) (start, end) = (end, start);

        long? deptPk = null;
        long? locPk = null;
        long? shiftPk = null;
        long? empPk = null;
        if (departmentId is Guid d)
            deptPk = await db.Departments.AsNoTracking().Where(row => row.PublicId == d).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
        if (locationId is Guid l)
            locPk = await db.Branches.AsNoTracking().Where(row => row.PublicId == l).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
        if (shiftId is Guid s)
            shiftPk = await db.Shifts.AsNoTracking().Where(row => row.PublicId == s).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
        if (employeeId is Guid e)
            empPk = await db.Employees.AsNoTracking().Where(row => row.PublicId == e).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);

        var summaries = await (
            from summary in db.EmployeeBreakDailySummaries.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on summary.EmployeeId equals emp.Id
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            join shift in db.Shifts.AsNoTracking() on summary.ShiftId equals shift.Id into shiftJoin
            from shift in shiftJoin.DefaultIfEmpty()
            where summary.CompanyId == companyId
                  && summary.AttendanceDate >= start
                  && summary.AttendanceDate <= end
                  && (deptPk == null || emp.DepartmentId == deptPk)
                  && (locPk == null || emp.BranchId == locPk)
                  && (shiftPk == null || summary.ShiftId == shiftPk)
                  && (empPk == null || summary.EmployeeId == empPk)
            select new
            {
                summary,
                emp.PublicId,
                emp.EmployeeCode,
                Name = emp.FirstName + " " + emp.LastName,
                Department = dept != null ? dept.Name : "",
                ShiftName = shift != null ? shift.Name : null,
            }).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            summaries = summaries.Where(row =>
                row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "__all__")
        {
            summaries = summaries.Where(row =>
                string.Equals(row.summary.Status, status, StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.summary.ReviewStatus, status, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var employeeIds = summaries.Select(row => row.summary.EmployeeId).Distinct().ToList();
        var dates = summaries.Select(row => row.summary.AttendanceDate).Distinct().ToList();
        var logs = employeeIds.Count == 0
            ? []
            : await (
                from log in db.EmployeeBreakLogs.AsNoTracking()
                join cfg in db.ShiftBreakConfigurations.AsNoTracking() on log.BreakConfigurationId equals cfg.Id
                where log.CompanyId == companyId
                      && employeeIds.Contains(log.EmployeeId)
                      && dates.Contains(log.AttendanceDate)
                select new { log.EmployeeId, log.AttendanceDate, cfg.BreakName, log.ActualDurationMinutes, log.Status, log.IndividualExcessMinutes }
            ).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(breakName))
        {
            var name = breakName.Trim();
            var matched = logs
                .Where(row => row.BreakName.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(row => (row.EmployeeId, row.AttendanceDate))
                .ToHashSet();
            summaries = summaries.Where(row => matched.Contains((row.summary.EmployeeId, row.summary.AttendanceDate))).ToList();
        }

        string LabelFor(long employeeId, DateOnly date, string needle)
        {
            var sessions = logs.Where(row => row.EmployeeId == employeeId && row.AttendanceDate == date
                && row.BreakName.Contains(needle, StringComparison.OrdinalIgnoreCase)).ToList();
            if (sessions.Count == 0) return "—";
            if (sessions.Any(row => row.Status is "Active" or "Incomplete")) return "Incomplete";
            var mins = sessions.Sum(row => row.ActualDurationMinutes ?? 0);
            var excess = sessions.Sum(row => row.IndividualExcessMinutes ?? 0);
            return excess > 0 ? $"{mins}m (+{excess})" : $"{mins}m";
        }

        var rows = summaries
            .OrderByDescending(row => row.summary.AttendanceDate)
            .ThenBy(row => row.Name)
            .Select(row => new BreakMonitorRowDto(
                row.summary.PublicId,
                row.PublicId,
                row.EmployeeCode,
                row.Name.Trim(),
                row.Department,
                row.ShiftName,
                row.summary.AttendanceDate,
                LabelFor(row.summary.EmployeeId, row.summary.AttendanceDate, "Morning"),
                LabelFor(row.summary.EmployeeId, row.summary.AttendanceDate, "Lunch"),
                LabelFor(row.summary.EmployeeId, row.summary.AttendanceDate, "Evening"),
                row.summary.TotalAllowedMinutes,
                row.summary.TotalActualMinutes,
                row.summary.TotalExcessMinutes,
                row.summary.TotalGraceMinutes,
                row.summary.BeyondGraceMinutes,
                row.summary.ExceededBreakCount,
                row.summary.Status,
                row.summary.ReviewStatus))
            .ToList();

        var kpis = new BreakMonitorKpiDto(
            rows.Select(row => row.EmployeeId).Distinct().Count(),
            rows.Count(row => row.Status == "WithinLimit"),
            rows.Count(row => row.Status == "WithinGrace"),
            rows.Count(row => row.Status == "Exceeded"),
            rows.Count(row => row.Status == "Incomplete"),
            rows.Sum(row => row.ExcessMinutes),
            rows.Sum(row => row.BeyondGraceMinutes),
            rows.Count(row =>
                (row.ReviewStatus is "PendingReview" or "Open")
                && row.Status is "Exceeded" or "Incomplete" or "WithinGrace"));

        var pageItems = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new BreakMonitorPageDto(kpis, pageItems, rows.Count, page, pageSize);
    }

    public async Task<BreakDetailDto> GetMonitorDetailAsync(Guid summaryId, CancellationToken cancellationToken)
    {
        RequireMonitor();
        var companyId = CompanyId;
        var summary = await db.EmployeeBreakDailySummaries.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == summaryId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Break summary was not found.");
        var emp = await db.Employees.AsNoTracking().FirstAsync(row => row.Id == summary.EmployeeId, cancellationToken);
        var dept = emp.DepartmentId is long deptId
            ? await db.Departments.AsNoTracking().Where(row => row.Id == deptId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var designation = emp.DesignationId is long desId
            ? await db.Designations.AsNoTracking().Where(row => row.Id == desId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var shiftName = summary.ShiftId is long shiftId
            ? await db.Shifts.AsNoTracking().Where(row => row.Id == shiftId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var timeZoneId = await CompanyTimeZoneAsync(companyId, cancellationToken);

        var logs = await (
            from log in db.EmployeeBreakLogs.AsNoTracking()
            join cfg in db.ShiftBreakConfigurations.AsNoTracking() on log.BreakConfigurationId equals cfg.Id
            where log.CompanyId == companyId
                  && log.EmployeeId == summary.EmployeeId
                  && log.AttendanceDate == summary.AttendanceDate
            orderby cfg.StartTime, log.BreakSessionNumber
            select new { log, cfg }).ToListAsync(cancellationToken);

        var timeline = logs.Select(row =>
        {
            var duration = row.log.ActualDurationMinutes ?? 0;
            var excess = Math.Max(0, duration - row.cfg.AllowedMinutes);
            var beyond = Math.Max(0, excess - Math.Max(0, row.cfg.GraceMinutes));
            return new BreakDetailSessionDto(
                row.cfg.BreakName,
                $"{Clock(row.cfg.StartTime)}–{Clock(row.cfg.EndTime)}",
                AttendanceLocalCalendar.Clock24(row.log.ActualStartUtc, timeZoneId),
                AttendanceLocalCalendar.Clock24(row.log.ActualEndUtc, timeZoneId),
                duration,
                row.cfg.AllowedMinutes,
                row.log.IndividualExcessMinutes ?? excess,
                beyond,
                row.log.Status,
                row.log.BreakSessionNumber);
        }).ToList();

        var audit = new List<string>();
        if (summary.ReviewedAt is DateTime reviewedAt)
            audit.Add($"Reviewed at {reviewedAt:u}" + (summary.HrRemarks is null ? "" : $" — {summary.HrRemarks}"));
        foreach (var row in logs)
            audit.Add($"{row.cfg.BreakName} session {row.log.BreakSessionNumber}: {row.log.Status} ({AttendanceLocalCalendar.Clock24(row.log.ActualStartUtc, timeZoneId)}–{AttendanceLocalCalendar.Clock24(row.log.ActualEndUtc, timeZoneId) ?? "open"})");

        return new BreakDetailDto(
            summary.PublicId,
            emp.PublicId,
            (emp.FirstName + " " + emp.LastName).Trim(),
            emp.EmployeeCode,
            dept ?? "",
            designation,
            shiftName,
            summary.AttendanceDate,
            timeline,
            summary.TotalAllowedMinutes,
            summary.TotalActualMinutes,
            summary.TotalExcessMinutes,
            summary.TotalGraceMinutes,
            summary.BeyondGraceMinutes,
            summary.EmployeeExplanation,
            summary.HrRemarks,
            summary.Status,
            summary.ReviewStatus,
            audit);
    }

    public async Task<BreakDetailDto> ReviewAsync(Guid summaryId, BreakReviewDto dto, CancellationToken cancellationToken)
    {
        RequireMonitor();
        var companyId = CompanyId;
        var summary = await db.EmployeeBreakDailySummaries
            .FirstOrDefaultAsync(row => row.PublicId == summaryId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Break summary was not found.");
        summary.ReviewStatus = "Reviewed";
        summary.Status = summary.Status is "Exceeded" or "Incomplete" ? "Reviewed" : summary.Status;
        summary.HrRemarks = string.IsNullOrWhiteSpace(dto.HrRemarks) ? summary.HrRemarks : dto.HrRemarks.Trim();
        if (!string.IsNullOrWhiteSpace(dto.EmployeeExplanation))
            summary.EmployeeExplanation = dto.EmployeeExplanation.Trim();
        summary.ReviewedAt = DateTime.UtcNow;
        summary.ReviewedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetMonitorDetailAsync(summaryId, cancellationToken);
    }

    async Task<EmployeeBreakTodayDto> BuildDayAsync(Employee employee, DateOnly? date, CancellationToken cancellationToken)
    {
        var companyId = employee.CompanyId;
        var timeZoneId = await CompanyTimeZoneAsync(companyId, cancellationToken);
        var today = AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        var attendanceDate = date ?? today;
        var nowUtc = DateTime.UtcNow;
        var shift = employee.ShiftId is long shiftId
            ? await db.Shifts.AsNoTracking().FirstOrDefaultAsync(row => row.Id == shiftId, cancellationToken)
            : null;

        var configs = shift is null
            ? []
            : await db.ShiftBreakConfigurations.AsNoTracking()
                .Where(row => row.CompanyId == companyId && row.ShiftId == shift.Id && row.IsActive)
                .Where(row => row.EffectiveFrom <= attendanceDate && (row.EffectiveTo == null || row.EffectiveTo >= attendanceDate))
                .OrderBy(row => row.StartTime)
                .ToListAsync(cancellationToken);

        string? departmentPublicId = null;
        if (employee.DepartmentId is long deptPk)
        {
            var deptGuid = await db.Departments.AsNoTracking()
                .Where(row => row.Id == deptPk)
                .Select(row => (Guid?)row.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
            departmentPublicId = deptGuid?.ToString();
        }

        configs = configs
            .Where(row => AppliesToday(row, attendanceDate) && AppliesToDepartment(row, departmentPublicId))
            .ToList();

        var logs = await db.EmployeeBreakLogs.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employee.Id && row.AttendanceDate == attendanceDate)
            .ToListAsync(cancellationToken);

        foreach (var stale in logs.Where(row => row.Status == "Active" && row.ActualEndUtc is null && row.AttendanceDate < today))
            stale.Status = "Incomplete";

        var calcInputs = configs.Select(cfg =>
        {
            var sessions = logs.Where(row => row.BreakConfigurationId == cfg.Id)
                .Select(row => new BreakSessionSpan(row.ActualStartUtc, row.ActualEndUtc))
                .ToList();
            return new BreakSessionCalcInput(cfg.PublicId, cfg.BreakName, cfg.AllowedMinutes, cfg.GraceMinutes, sessions);
        }).ToList();
        var calcOptions = ResolveCalcOptions(configs);
        var daily = calculator.CalculateDaily(calcInputs, calcOptions, nowUtc);

        var activeLog = attendanceDate == today
            ? logs.FirstOrDefault(row => row.Status == "Active" && row.ActualEndUtc is null)
            : null;
        var slots = new List<EmployeeBreakSlotDto>();
        foreach (var cfg in configs)
        {
            var individual = daily.Breaks.First(row => row.ConfigurationId == cfg.PublicId);
            var cfgLogs = logs.Where(row => row.BreakConfigurationId == cfg.Id).OrderBy(row => row.BreakSessionNumber).ToList();
            var open = cfgLogs.FirstOrDefault(row => row.ActualEndUtc is null && row.Status == "Active");
            var elapsed = open is null || attendanceDate != today
                ? 0
                : (int)Math.Round((nowUtc - open.ActualStartUtc).TotalMinutes);
            var remaining = Math.Max(0, cfg.AllowedMinutes - individual.ActualMinutes - elapsed);
            var maxMinutes = cfg.MaximumMinutes > 0 ? cfg.MaximumMinutes : cfg.AllowedMinutes + cfg.GraceMinutes;
            var status = open is not null && attendanceDate == today ? "In Progress"
                : individual.IncompleteCount > 0 ? "Incomplete"
                : individual.SessionCount == 0
                    ? (attendanceDate == today && IsUpcoming(cfg.StartTime, timeZoneId) ? "Upcoming" : "Not Started")
                : individual.BeyondGraceMinutes > 0 ? "Exceeded"
                : individual.IndividualExcessMinutes > 0 ? "Within Grace"
                : "Within Limit";

            slots.Add(new EmployeeBreakSlotDto(
                cfg.PublicId,
                cfg.BreakName,
                Clock(cfg.StartTime),
                Clock(cfg.EndTime),
                cfg.AllowedMinutes,
                cfg.GraceMinutes,
                maxMinutes,
                status,
                open?.PublicId,
                open is null && cfgLogs.Count > 0
                    ? AttendanceLocalCalendar.Clock24(cfgLogs[0].ActualStartUtc, timeZoneId)
                    : open is null ? null : AttendanceLocalCalendar.Clock24(open.ActualStartUtc, timeZoneId),
                open is null && cfgLogs.Count > 0
                    ? AttendanceLocalCalendar.Clock24(cfgLogs[^1].ActualEndUtc, timeZoneId)
                    : null,
                individual.ActualMinutes + elapsed,
                individual.IndividualExcessMinutes,
                individual.BeyondGraceMinutes,
                remaining,
                elapsed));
        }

        var overall = activeLog is not null ? "In Progress"
            : daily.Status == "Incomplete" ? "Incomplete"
            : daily.Status == "Exceeded" ? "Exceeded"
            : daily.Status == "WithinGrace" ? "Within Grace"
            : daily.TotalActualMinutes > 0 ? "Within Limit"
            : "Not Started";

        var liveActual = daily.TotalActualMinutes
            + (activeLog is null ? 0 : (int)Math.Round((nowUtc - activeLog.ActualStartUtc).TotalMinutes));
        var explanation = daily.DailyExcessMinutes <= 0
            ? null
            : $"Your total break duration exceeded the allowed time by {daily.DailyExcessMinutes} minutes. After the configured {daily.TotalGraceMinutes}-minute grace period, the excess is {daily.BeyondGraceMinutes} minutes.";

        var shiftWindow = shift is null
            ? null
            : $"{Clock(shift.StartTime)} – {Clock(shift.EndTime)}";

        return new EmployeeBreakTodayDto(
            attendanceDate,
            shift?.PublicId,
            shift?.Name,
            shiftWindow,
            activeLog is not null,
            activeLog?.PublicId,
            activeLog is null ? null : configs.FirstOrDefault(row => row.Id == activeLog.BreakConfigurationId)?.BreakName,
            slots,
            daily.TotalAllowedMinutes,
            liveActual,
            Math.Max(0, daily.TotalAllowedMinutes - daily.TotalActualMinutes),
            daily.DailyExcessMinutes,
            daily.TotalGraceMinutes,
            daily.BeyondGraceMinutes,
            overall,
            explanation);
    }

    async Task RecalculateDailySummaryAsync(long employeeId, long companyId, DateOnly date, long? shiftId, CancellationToken cancellationToken)
    {
        var configs = shiftId is long sid
            ? await db.ShiftBreakConfigurations.AsNoTracking()
                .Where(row => row.CompanyId == companyId && row.ShiftId == sid && row.IsActive)
                .Where(row => row.EffectiveFrom <= date && (row.EffectiveTo == null || row.EffectiveTo >= date))
                .ToListAsync(cancellationToken)
            : [];
        configs = configs.Where(row => AppliesToday(row, date)).ToList();

        var logs = await db.EmployeeBreakLogs
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && row.AttendanceDate == date)
            .ToListAsync(cancellationToken);

        // Preserve incomplete — mark Active from prior days only when recalculating historical dates.
        foreach (var log in logs.Where(row => row.Status == "Active" && row.ActualEndUtc is null && row.AttendanceDate < AttendanceLocalCalendar.TodayForCompany(null)))
        {
            log.Status = "Incomplete";
            log.ModifiedDate = DateTime.UtcNow;
        }

        var inputs = configs.Select(cfg => new BreakSessionCalcInput(
            cfg.PublicId,
            cfg.BreakName,
            cfg.AllowedMinutes,
            cfg.GraceMinutes,
            logs.Where(row => row.BreakConfigurationId == cfg.Id)
                .Select(row => new BreakSessionSpan(row.ActualStartUtc, row.ActualEndUtc))
                .ToList())).ToList();
        var daily = calculator.CalculateDaily(inputs, ResolveCalcOptions(configs));

        foreach (var cfg in configs)
        {
            var individual = daily.Breaks.First(row => row.ConfigurationId == cfg.PublicId);
            foreach (var log in logs.Where(row => row.BreakConfigurationId == cfg.Id && row.ActualEndUtc is not null))
            {
                var spanMinutes = (int)Math.Round((log.ActualEndUtc!.Value - log.ActualStartUtc).TotalMinutes);
                log.ActualDurationMinutes = spanMinutes;
            }

            var completed = logs.Where(row => row.BreakConfigurationId == cfg.Id && row.ActualEndUtc is not null).ToList();
            if (completed.Count > 0)
            {
                for (var i = 0; i < completed.Count; i++)
                    completed[i].IndividualExcessMinutes = i == completed.Count - 1 ? individual.IndividualExcessMinutes : 0;
            }
        }

        var summary = await db.EmployeeBreakDailySummaries
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId && row.AttendanceDate == date, cancellationToken);
        if (summary is null)
        {
            summary = new EmployeeBreakDailySummary
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                AttendanceDate = date,
            };
            db.EmployeeBreakDailySummaries.Add(summary);
        }

        summary.ShiftId = shiftId;
        summary.TotalAllowedMinutes = daily.TotalAllowedMinutes;
        summary.TotalActualMinutes = daily.TotalActualMinutes;
        summary.TotalExcessMinutes = daily.DailyExcessMinutes;
        summary.TotalGraceMinutes = daily.TotalGraceMinutes;
        summary.BeyondGraceMinutes = daily.BeyondGraceMinutes;
        summary.ExceededBreakCount = daily.ExceededBreakCount;
        summary.IncompleteBreakCount = daily.IncompleteBreakCount;
        summary.MissingBreakCount = daily.MissingBreakCount;
        summary.CalculatedAt = DateTime.UtcNow;
        if (summary.ReviewStatus != "Reviewed")
        {
            summary.Status = daily.Status;
            summary.ReviewStatus = summary.Status is "Exceeded" or "Incomplete" or "WithinGrace"
                ? "PendingReview"
                : "Open";
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task SyncShiftBreakMinutesAsync(long shiftId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var total = await db.ShiftBreakConfigurations.AsNoTracking()
            .Where(row => row.ShiftId == shiftId && row.IsActive && !row.IsDeleted)
            .Where(row => row.EffectiveFrom <= today && (row.EffectiveTo == null || row.EffectiveTo >= today))
            .SumAsync(row => (int?)row.AllowedMinutes, cancellationToken) ?? 0;
        var shift = await db.Shifts.FirstOrDefaultAsync(row => row.Id == shiftId, cancellationToken);
        if (shift is null) return;
        shift.BreakMinutes = total;
        shift.ModifiedDate = DateTime.UtcNow;
        shift.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<HashSet<long>> UsedConfigurationIdsAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return [];
        var used = await db.EmployeeBreakLogs.AsNoTracking()
            .Where(row => ids.Contains(row.BreakConfigurationId))
            .Select(row => row.BreakConfigurationId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return used.ToHashSet();
    }

    async Task<ShiftBreakConfiguration> RequireConfigAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ShiftBreakConfigurations.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken)
        ?? throw new KeyNotFoundException("Break configuration was not found.");

    async Task<string?> CompanyTimeZoneAsync(long companyId, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking().Where(row => row.Id == companyId).Select(row => row.TimeZoneId).FirstOrDefaultAsync(cancellationToken);

    static BreakConfigurationRowDto MapConfig(ShiftBreakConfiguration row, Shift shift, bool hasUsage) =>
        new(
            row.PublicId,
            row.ConfigurationName,
            shift.PublicId,
            shift.Code,
            shift.Name,
            row.BreakName,
            Clock(row.StartTime),
            Clock(row.EndTime),
            row.AllowedMinutes,
            row.GraceMinutes,
            row.MaximumMinutes > 0 ? row.MaximumMinutes : row.AllowedMinutes + row.GraceMinutes,
            row.DailyGraceMinutes,
            NormalizeGraceMode(row.GraceMode),
            row.ApplicableDays,
            row.ApplicableDepartmentIds,
            row.EffectiveFrom,
            row.EffectiveTo,
            row.IsActive,
            hasUsage);

    static BreakDailyCalcOptions ResolveCalcOptions(IReadOnlyList<ShiftBreakConfiguration> configs)
    {
        if (configs.Count == 0)
            return new BreakDailyCalcOptions();
        var mode = NormalizeGraceMode(configs[0].GraceMode);
        var dailyGrace = configs.Max(row => row.DailyGraceMinutes);
        return new BreakDailyCalcOptions(mode, dailyGrace);
    }

    static string NormalizeGraceMode(string? mode) =>
        string.Equals(mode, "PerBreak", StringComparison.OrdinalIgnoreCase) ? "PerBreak" : "DailyTotal";

    static string ResolveApplicableToLabel(string? departmentIds) =>
        string.IsNullOrWhiteSpace(departmentIds) ? "All Departments" : "Selected Departments";

    static bool AppliesToDepartment(ShiftBreakConfiguration config, string? departmentPublicId)
    {
        if (string.IsNullOrWhiteSpace(config.ApplicableDepartmentIds))
            return true;
        if (string.IsNullOrWhiteSpace(departmentPublicId))
            return false;
        return config.ApplicableDepartmentIds
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(token => token.Equals(departmentPublicId, StringComparison.OrdinalIgnoreCase));
    }

    static string Clock(TimeOnly value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    static TimeOnly ParseClock(string value, string label)
    {
        if (TimeOnly.TryParse(value, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        throw new InvalidOperationException($"{label} is invalid.");
    }

    static void ValidateInterval(TimeOnly start, TimeOnly end, int allowed, int grace, DateOnly from, DateOnly? to)
    {
        if (allowed <= 0) throw new InvalidOperationException("Allowed duration must be positive.");
        if (grace < 0) throw new InvalidOperationException("Grace period cannot be negative.");
        if (to is DateOnly until && until < from) throw new InvalidOperationException("Effective To must be on or after Effective From.");
        // Same-day: end must be after start. Overnight (end < start) is allowed for night shifts.
        if (start == end) throw new InvalidOperationException("End time must differ from start time.");
    }

    static bool TimesOverlap(TimeOnly aStart, TimeOnly aEnd, TimeOnly bStart, TimeOnly bEnd, bool nightShift)
    {
        static (int Start, int End) Span(TimeOnly start, TimeOnly end, bool overnight)
        {
            var s = start.Hour * 60 + start.Minute;
            var e = end.Hour * 60 + end.Minute;
            if (e <= s || overnight && e < s) e += 24 * 60;
            return (s, e);
        }

        var overnightA = aEnd <= aStart;
        var overnightB = bEnd <= bStart;
        if (!nightShift && !overnightA && !overnightB)
        {
            if (aEnd <= aStart || bEnd <= bStart)
                throw new InvalidOperationException("End time must be later than start time for same-day breaks.");
        }

        var a = Span(aStart, aEnd, overnightA || nightShift);
        var b = Span(bStart, bEnd, overnightB || nightShift);
        return a.Start < b.End && b.Start < a.End;
    }

    static bool OverlapsEffective(DateOnly aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var aEnd = aTo ?? DateOnly.MaxValue;
        var bEnd = bTo ?? DateOnly.MaxValue;
        return aFrom <= bEnd && bFrom <= aEnd;
    }

    static bool IsEffectiveOn(ShiftBreakConfiguration config, DateOnly date) =>
        config.IsActive
        && config.EffectiveFrom <= date
        && (config.EffectiveTo == null || config.EffectiveTo >= date)
        && AppliesToday(config, date);

    static bool AppliesToday(ShiftBreakConfiguration config, DateOnly date)
    {
        if (string.IsNullOrWhiteSpace(config.ApplicableDays)) return true;
        var day = ((int)date.DayOfWeek).ToString(CultureInfo.InvariantCulture);
        return config.ApplicableDays.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(token => token == day);
    }

    static bool IsUpcoming(TimeOnly start, string? timeZoneId)
    {
        var local = AttendanceLocalCalendar.ToCompanyLocal(DateTime.UtcNow, timeZoneId);
        return TimeOnly.FromDateTime(local) < start;
    }

    void EnsureOwnCompany(Employee employee)
    {
        if (currentUser.CompanyId is long companyId && employee.CompanyId != companyId)
            throw new UnauthorizedAccessException("You cannot access another company's records.");
    }

    void RequireRead()
    {
        if (CanManage() || HasPermission(Permissions.Attendance.View) || HasPermission(Permissions.Settings.View) || HasPermission("attendance.read") || HasPermission("settings.read"))
            return;
        throw new InvalidOperationException("You cannot view break configurations.");
    }

    void RequireWrite()
    {
        if (CanManage()) return;
        if (HasPermission(Permissions.Attendance.Edit)
            || HasPermission(Permissions.Attendance.Create)
            || HasPermission(Permissions.Settings.Edit)
            || HasPermission(Permissions.Settings.Create)
            || HasPermission("attendance.write")
            || HasPermission("settings.write"))
            return;
        throw new InvalidOperationException("You cannot change break configurations.");
    }

    void RequireMonitor()
    {
        if (CanManage()
            || HasPermission(Permissions.Attendance.View)
            || HasPermission(Permissions.Attendance.Approve)
            || HasPermission(Permissions.Settings.View)
            || HasPermission("attendance.read")
            || HasPermission("dashboard.read"))
            return;
        throw new InvalidOperationException("You cannot view break monitoring.");
    }

    bool CanManage() =>
        currentUser.IsSystemAdmin
        || HasPermission(Permissions.Settings.Edit)
        || HasPermission("settings.manage")
        || currentUser.Roles.Any(role =>
            role.Contains("HR", StringComparison.OrdinalIgnoreCase)
            || role.Contains("Admin", StringComparison.OrdinalIgnoreCase));

    bool HasPermission(string code) =>
        currentUser.Permissions.Any(item => string.Equals(item, code, StringComparison.OrdinalIgnoreCase));
}
