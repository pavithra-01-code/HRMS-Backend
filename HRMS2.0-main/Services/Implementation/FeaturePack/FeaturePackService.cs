using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.FeaturePack;

public sealed record AttendanceSettingWriteDto(bool IsEnabled, int? BeforeValue, string? BeforeUnit, int? AfterDays);
public sealed record VendorPunchLineDto(string EmployeeCode, string PunchTime, string? PunchType);
public sealed record VendorPunchRowDto(string EmployeeCode, string PunchTime, string PunchType, string Status, string? Error);
public sealed record VendorBatchResultDto(int Accepted, int Queued, int Processed, string Message);
public sealed record ScreeningWriteDto(string? CheckType);
public sealed record ScreeningRowDto(Guid Id, string CheckType, string Status, string? Summary, DateTime CreatedDate);
public sealed record WorkforceWriteDto(Guid? EmployeeId, string OperationType, DateOnly OperationDate, string Reason);
public sealed record WorkforceRowDto(Guid Id, string? EmployeeName, string OperationType, DateOnly OperationDate, string Status, string Reason);
public sealed record LeaveBalanceImportResultDto(int Updated, int Failed, IReadOnlyList<string> Errors);

public interface IFeaturePackService
{
    Task<IReadOnlyList<AttendanceRequestRuleDto>> GetSettingsAsync(CancellationToken cancellationToken);
    Task<AttendanceRequestRuleDto> SaveSettingAsync(string requestType, AttendanceSettingWriteDto dto, CancellationToken cancellationToken);
    Task<VendorBatchResultDto> QueueVendorPunchesAsync(IReadOnlyList<VendorPunchLineDto> lines, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorPunchRowDto>> RecentVendorPunchesAsync(CancellationToken cancellationToken);
    Task<ScreeningRowDto> RunScreeningAsync(Guid invitationId, ScreeningWriteDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<ScreeningRowDto>> ListScreeningsAsync(Guid invitationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkforceRowDto>> ListOperationsAsync(CancellationToken cancellationToken);
    Task<WorkforceRowDto> SaveOperationAsync(WorkforceWriteDto dto, CancellationToken cancellationToken);
    Task<WorkforceRowDto> DecideOperationAsync(Guid id, string status, CancellationToken cancellationToken);
    Task<string> ExportBalancesCsvAsync(int year, CancellationToken cancellationToken);
    Task<LeaveBalanceImportResultDto> ImportBalancesCsvAsync(string csv, int year, CancellationToken cancellationToken);
}

public sealed class FeaturePackService(HrmsDbContext db, ICurrentUserService currentUser) : IFeaturePackService
{
    const int VendorInlineLimit = 100;
    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<IReadOnlyList<AttendanceRequestRuleDto>> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return await AttendanceSubmissionRules.LoadAsync(db, CompanyId, today, cancellationToken);
    }

    public async Task<AttendanceRequestRuleDto> SaveSettingAsync(string requestType, AttendanceSettingWriteDto dto, CancellationToken cancellationToken)
    {
        var type = AttendanceSubmissionTypes.Normalize(requestType);
        if (dto.BeforeValue is < 0 or > 365) throw new ProfileRuleException("Apply before must be between 0 and 365.");
        if (dto.AfterDays is < -365 or > 365) throw new ProfileRuleException("Apply after must be between -365 and 365.");
        var row = await db.AttendanceRequestSettings.FirstOrDefaultAsync(item => item.CompanyId == CompanyId && item.RequestType == type, cancellationToken);
        if (row is null)
        {
            row = new AttendanceRequestSetting
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                RequestType = type,
                CreatedDate = DateTime.UtcNow
            };
            db.AttendanceRequestSettings.Add(row);
        }
        row.IsEnabled = dto.IsEnabled;
        row.BeforeValue = AttendanceSubmissionTypes.AllowsFuture(type) ? dto.BeforeValue : null;
        row.BeforeUnit = row.BeforeValue is null ? null : dto.BeforeUnit == "Hours" ? "Hours" : "Days";
        row.AfterDays = dto.AfterDays;
        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return (await GetSettingsAsync(cancellationToken)).First(item => item.RequestType == type);
    }

    public async Task<VendorBatchResultDto> QueueVendorPunchesAsync(IReadOnlyList<VendorPunchLineDto> lines, CancellationToken cancellationToken)
    {
        if (lines.Count == 0) throw new ProfileRuleException("Add at least one punch.");
        var queued = 0;
        var processed = 0;
        foreach (var line in lines)
        {
            if (!DateTime.TryParse(line.PunchTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when))
                throw new ProfileRuleException($"Invalid punch time for {line.EmployeeCode}.");
            var item = new VendorPunchQueueItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                EmployeeCode = (line.EmployeeCode ?? "").Trim(),
                PunchTime = when.ToUniversalTime(),
                PunchType = string.Equals(line.PunchType, "OUT", StringComparison.OrdinalIgnoreCase) ? "OUT" : "IN",
                Status = lines.Count > VendorInlineLimit ? "Queued" : "Received",
                CreatedDate = DateTime.UtcNow
            };
            if (string.IsNullOrWhiteSpace(item.EmployeeCode))
                throw new ProfileRuleException("Employee code is required.");
            db.VendorPunchQueue.Add(item);
            if (lines.Count <= VendorInlineLimit)
            {
                await ApplyVendorPunchAsync(item, cancellationToken);
                processed++;
            }
            else queued++;
        }
        await db.SaveChangesAsync(cancellationToken);
        var message = queued > 0
            ? $"{queued} punches queued for background processing."
            : $"{processed} punches stored.";
        return new VendorBatchResultDto(lines.Count, queued, processed, message);
    }

    public async Task<IReadOnlyList<VendorPunchRowDto>> RecentVendorPunchesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.VendorPunchQueue.AsNoTracking()
            .OrderByDescending(row => row.CreatedDate)
            .Take(50)
            .ToListAsync(cancellationToken);
        return rows.Select(row => new VendorPunchRowDto(row.EmployeeCode, row.PunchTime.ToString("o"), row.PunchType, row.Status, row.Error)).ToList();
    }

    public async Task<ScreeningRowDto> RunScreeningAsync(Guid invitationId, ScreeningWriteDto dto, CancellationToken cancellationToken)
    {
        var invite = await db.CandidateOnboardingInvitations.FirstOrDefaultAsync(row => row.PublicId == invitationId && row.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Invitation was not found.");
        if (invite.Status is "Cancelled" or "Rejected")
            throw new ProfileRuleException("Screening cannot run for a cancelled or rejected invitation.");
        var check = string.IsNullOrWhiteSpace(dto.CheckType) ? "Identity" : dto.CheckType.Trim();
        var row = new CandidateScreening
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            InvitationId = invite.Id,
            CheckType = check,
            Status = "Completed",
            Summary = $"Screening recorded for {check}. Connect Surepass credentials to replace this stored result with a live report.",
            CreatedDate = DateTime.UtcNow,
            CompletedDate = DateTime.UtcNow
        };
        db.CandidateScreenings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new ScreeningRowDto(row.PublicId, row.CheckType, row.Status, row.Summary, row.CreatedDate);
    }

    public async Task<IReadOnlyList<ScreeningRowDto>> ListScreeningsAsync(Guid invitationId, CancellationToken cancellationToken)
    {
        var inviteId = await db.CandidateOnboardingInvitations.AsNoTracking()
            .Where(row => row.PublicId == invitationId && row.CompanyId == CompanyId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Invitation was not found.");
        var rows = await db.CandidateScreenings.AsNoTracking()
            .Where(row => row.InvitationId == inviteId)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        return rows.Select(row => new ScreeningRowDto(row.PublicId, row.CheckType, row.Status, row.Summary, row.CreatedDate)).ToList();
    }

    public async Task<IReadOnlyList<WorkforceRowDto>> ListOperationsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.WorkforceOperations.AsNoTracking().OrderByDescending(row => row.CreatedDate).Take(200).ToListAsync(cancellationToken);
        var employeeIds = rows.Where(row => row.EmployeeId != null).Select(row => row.EmployeeId!.Value).Distinct().ToList();
        var names = employeeIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Employees.AsNoTracking().Where(row => employeeIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => (row.FirstName + " " + row.LastName).Trim(), cancellationToken);
        return rows.Select(row => new WorkforceRowDto(
            row.PublicId,
            row.EmployeeId is long id && names.TryGetValue(id, out var name) ? name : null,
            row.OperationType,
            row.OperationDate,
            row.Status,
            row.Reason)).ToList();
    }

    public async Task<WorkforceRowDto> SaveOperationAsync(WorkforceWriteDto dto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Trim().Length < 5)
            throw new ProfileRuleException("Reason must be at least 5 characters.");
        long? employeeId = null;
        if (dto.EmployeeId is Guid publicId)
        {
            employeeId = await db.Employees.AsNoTracking().Where(row => row.PublicId == publicId && row.CompanyId == CompanyId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Employee was not found.");
        }
        var row = new WorkforceOperation
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            EmployeeId = employeeId,
            OperationType = string.IsNullOrWhiteSpace(dto.OperationType) ? "AttendanceCorrection" : dto.OperationType.Trim(),
            OperationDate = dto.OperationDate == default ? DateOnly.FromDateTime(DateTime.Today) : dto.OperationDate,
            Status = "Pending",
            Reason = dto.Reason.Trim(),
            CreatedDate = DateTime.UtcNow
        };
        db.WorkforceOperations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await ListOperationsAsync(cancellationToken)).First(item => item.Id == row.PublicId);
    }

    public async Task<WorkforceRowDto> DecideOperationAsync(Guid id, string status, CancellationToken cancellationToken)
    {
        var row = await db.WorkforceOperations.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Workforce operation was not found.");
        row.Status = status is "Approved" or "Rejected" ? status : throw new ProfileRuleException("Status must be Approved or Rejected.");
        await db.SaveChangesAsync(cancellationToken);
        return (await ListOperationsAsync(cancellationToken)).First(item => item.Id == id);
    }

    public async Task<string> ExportBalancesCsvAsync(int year, CancellationToken cancellationToken)
    {
        var sessionEmployeeIds = SessionEmployeeQuery.EmployeeIdScope(db, currentUser, CompanyId);
        var rows = await (
            from balance in db.LeaveBalances.AsNoTracking()
            join employee in db.Employees.AsNoTracking() on balance.EmployeeId equals employee.Id
            join type in db.LeaveTypes.AsNoTracking() on balance.LeaveTypeId equals type.Id
            where balance.CompanyId == CompanyId && balance.BalanceYear == year
                  && sessionEmployeeIds.Contains(balance.EmployeeId)
            orderby employee.EmployeeCode, type.Code
            select new { employee.EmployeeCode, type.Code, balance.EntitledDays, balance.UsedDays, balance.CarriedForwardDays }
        ).ToListAsync(cancellationToken);
        var lines = new List<string> { "EmployeeCode,LeaveTypeCode,EntitledDays,UsedDays,CarriedForwardDays" };
        lines.AddRange(rows.Select(row => $"{row.EmployeeCode},{row.Code},{row.EntitledDays},{row.UsedDays},{row.CarriedForwardDays}"));
        return string.Join('\n', lines);
    }

    public async Task<LeaveBalanceImportResultDto> ImportBalancesCsvAsync(string csv, int year, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var updated = 0;
        var balanceYear = (short)(year is < 2000 or > 2099 ? DateTime.Today.Year : year);
        var lines = csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Skip(1);
        foreach (var line in lines)
        {
            var parts = line.Split(',');
            if (parts.Length < 5)
            {
                errors.Add($"Invalid row: {line}");
                continue;
            }
            var code = parts[0].Trim();
            var typeCode = parts[1].Trim();
            if (!decimal.TryParse(parts[2], out var entitled) || !decimal.TryParse(parts[3], out var used) || !decimal.TryParse(parts[4], out var carried))
            {
                errors.Add($"Numbers are invalid for {code}.");
                continue;
            }
            var employee = await db.Employees.FirstOrDefaultAsync(row => row.CompanyId == CompanyId && row.EmployeeCode == code, cancellationToken);
            var type = await db.LeaveTypes.FirstOrDefaultAsync(row => row.CompanyId == CompanyId && row.Code == typeCode, cancellationToken);
            if (employee is null || type is null)
            {
                errors.Add($"Employee or leave type not found for {code}/{typeCode}.");
                continue;
            }
            try
            {
                await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, CompanyId, employee.Id, cancellationToken);
            }
            catch (UnauthorizedAccessException)
            {
                errors.Add($"Employee {code} is outside the active legal entity.");
                continue;
            }
            var balance = await db.LeaveBalances.FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.LeaveTypeId == type.Id && row.BalanceYear == balanceYear, cancellationToken);
            if (balance is null)
            {
                errors.Add($"No {balanceYear} balance row for {code}/{typeCode}. Create it from Leave Balances first.");
                continue;
            }
            balance.EntitledDays = entitled;
            balance.UsedDays = used;
            balance.CarriedForwardDays = carried;
            balance.RemainingDays = entitled + carried - used;
            balance.ModifiedDate = DateTime.UtcNow;
            updated++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return new LeaveBalanceImportResultDto(updated, errors.Count, errors);
    }

    async Task ApplyVendorPunchAsync(VendorPunchQueueItem item, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.CompanyId == item.CompanyId && row.EmployeeCode == item.EmployeeCode, cancellationToken);
        if (employee is null)
        {
            item.Status = "Failed";
            item.Error = "Employee code was not found.";
            item.ProcessedDate = DateTime.UtcNow;
            return;
        }
        try
        {
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, item.CompanyId, employee.Id, cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            item.Status = "Failed";
            item.Error = "Employee is outside the active legal entity.";
            item.ProcessedDate = DateTime.UtcNow;
            return;
        }
        var timeZoneId = await db.Companies.AsNoTracking()
            .Where(company => company.Id == item.CompanyId)
            .Select(company => company.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);
        var punch = new AttendanceRawPunch
        {
            PublicId = Guid.NewGuid(),
            CompanyId = item.CompanyId,
            EmployeeId = employee.Id,
            AttendanceDate = AttendanceLocalCalendar.TodayForCompany(timeZoneId),
            PunchTime = item.PunchTime,
            PunchType = item.PunchType,
            Source = "Vendor Biometric",
            ProcessStatus = "Received",
            CreatedDate = DateTime.UtcNow
        };
        punch.AttendanceDate = DateOnly.FromDateTime(AttendanceLocalCalendar.ToCompanyLocal(item.PunchTime, timeZoneId));
        db.AttendanceRawPunches.Add(punch);
        await AttendancePunchApplicator.ApplyAsync(db, employee, punch, timeZoneId, cancellationToken);
        item.Status = "Processed";
        item.ProcessedDate = DateTime.UtcNow;
    }
}
