using Hrms.DBContext;
using Hrms.Entities;
using AttRow = Hrms.Entities.Attendance;
using Hrms.Models.Common;
using Hrms.Models.TimeOperations;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.TimeOperations;

public sealed class TimeOperationsService(HrmsDbContext db, ICurrentUserService currentUser) : ITimeOperationsService
{
    public Task<TimeOperationsAccessDto> GetAccessContextAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new TimeOperationsAccessDto(true, true));

    public async Task<AttendanceLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var employeeQuery = SessionEmployeeQuery.ForSession(
            db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive),
            db, currentUser, companyId);
        var employees = await employeeQuery
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new TimeOperationsLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Code ?? row.Name).ThenBy(row => row.Name)
            .Select(row => new { row.PublicId, row.Name, row.Code })
            .ToListAsync(cancellationToken);
        var uniqueDepartments = departments
            .GroupBy(row => ((row.Code ?? "") + "|" + row.Name).ToLowerInvariant())
            .Select(group => group.First())
            .Select(row => new TimeOperationsLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToList();
        var shifts = await db.Shifts.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new TimeOperationsLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        return new AttendanceLookupsDto(employees, uniqueDepartments, shifts, TimeOperationsRules.Statuses, TimeOperationsRules.Sources);
    }

    public async Task<AttendanceKpiDto> GetDashboardKpisAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activeIds = await SessionEmployeeQuery.ForSession(
                db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive),
                db, currentUser, companyId)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        var sessionEmployeeIds = activeIds.ToHashSet();
        var todayRows = await db.Attendances.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.AttendanceDate == today && sessionEmployeeIds.Contains(row.EmployeeId))
            .Select(row => new { row.EmployeeId, row.Status, row.FirstCheckIn, row.LastCheckOut })
            .ToListAsync(cancellationToken);
        var active = activeIds.Count;
        var marked = todayRows.Select(row => row.EmployeeId).ToHashSet();
        return new AttendanceKpiDto(
            active,
            todayRows.Count(row => row.FirstCheckIn is not null && row.LastCheckOut is null),
            todayRows.Count(row => TimeOperationsRules.PresentStatuses.Contains(row.Status)),
            todayRows.Count(row => row.Status == "Absent"),
            todayRows.Count(row => row.Status == "Late"),
            todayRows.Count(row => row.Status is "OnLeave" or "PaidLeave"),
            todayRows.Count(row => row.Status == "HalfDay"),
            activeIds.Count(id => !marked.Contains(id)));
    }

    public async Task<PagedResult<AttendanceHistoryDto>> SearchAttendanceAsync(AttendanceHistoryFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var sessionEmployeeIds = SessionEmployeeQuery.EmployeeIdScope(db, currentUser, companyId);
        long? employeePk = request.EmployeeId is Guid employeePublicId
            ? await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == employeePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (employeePk is long requestedEmployeeId)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, requestedEmployeeId, cancellationToken);
        long? departmentPk = request.DepartmentId is Guid departmentPublicId
            ? await db.Departments.AsNoTracking()
                .Where(row => row.PublicId == departmentPublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var query =
            from row in db.Attendances.AsNoTracking()
            join employee in db.Employees.AsNoTracking() on row.EmployeeId equals employee.Id
            join department in db.Departments.AsNoTracking() on employee.DepartmentId equals department.Id into deptJoin
            from department in deptJoin.DefaultIfEmpty()
            where row.CompanyId == companyId && sessionEmployeeIds.Contains(row.EmployeeId)
            select new { row, employee, department };

        if (employeePk is long employeeId)
            query = query.Where(item => item.employee.Id == employeeId);
        if (departmentPk is long departmentId)
            query = query.Where(item => item.employee.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.row.Status == request.Status.Trim());
        if (request.DateFrom is DateOnly from)
            query = query.Where(item => item.row.AttendanceDate >= from);
        if (request.DateTo is DateOnly to)
            query = query.Where(item => item.row.AttendanceDate <= to);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(item =>
                item.employee.FirstName.Contains(term)
                || item.employee.LastName.Contains(term)
                || item.employee.EmployeeCode.Contains(term)
                || item.row.Status.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var page = await query
            .OrderByDescending(item => item.row.AttendanceDate)
            .ThenBy(item => item.employee.FirstName)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var shifts = await ShiftMapAsync(companyId, cancellationToken);
        var items = page.Select(item => Map(item.row, item.employee, item.department, shifts)).ToList();
        return PagedResult<AttendanceHistoryDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<AttendanceHistoryDto> GetAttendanceAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var match = await (
            from row in db.Attendances.AsNoTracking()
            join employee in db.Employees.AsNoTracking() on row.EmployeeId equals employee.Id
            join department in db.Departments.AsNoTracking() on employee.DepartmentId equals department.Id into deptJoin
            from department in deptJoin.DefaultIfEmpty()
            where row.PublicId == id && row.CompanyId == companyId
            select new { row, employee, department }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Attendance record not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, match.employee.Id, cancellationToken);
        var shifts = await ShiftMapAsync(companyId, cancellationToken);
        return Map(match.row, match.employee, match.department, shifts);
    }

    public async Task<AttendanceHistoryDto> CreateAttendanceAsync(SaveAttendanceDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var employee = await RequireEmployeeAsync(dto.EmployeeId, companyId, cancellationToken);
        var date = dto.AttendanceDate;
        if (await db.Attendances.AnyAsync(row => row.EmployeeId == employee.Id && row.AttendanceDate == date, cancellationToken))
            throw new InvalidOperationException("Attendance already exists for this employee and date.");
        var shiftId = await ResolveShiftAsync(dto.ShiftId, companyId, cancellationToken);
        var status = TimeOperationsRules.NormalizeStatus(dto.Status);
        var source = TimeOperationsRules.NormalizeSource(dto.Source);
        var row = new AttRow
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employee.Id,
            AttendanceDate = date,
            ShiftId = shiftId,
            FirstCheckIn = dto.CheckInTime,
            LastCheckOut = dto.CheckOutTime,
            Status = status,
            WorkHours = TimeOperationsRules.WorkHours(dto.CheckInTime, dto.CheckOutTime, dto.WorkHours),
            OvertimeHours = dto.OvertimeHours,
            LateMinutes = Math.Max(0, dto.LateMinutes),
            Source = source,
            Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Attendances.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAttendanceAsync(row.PublicId, cancellationToken);
    }

    public async Task<AttendanceHistoryDto> UpdateAttendanceAsync(Guid id, SaveAttendanceDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var row = await db.Attendances.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Attendance record not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, row.EmployeeId, cancellationToken);
        var employee = await RequireEmployeeAsync(dto.EmployeeId, companyId, cancellationToken);
        if (await db.Attendances.AnyAsync(item => item.Id != row.Id && item.EmployeeId == employee.Id && item.AttendanceDate == dto.AttendanceDate, cancellationToken))
            throw new InvalidOperationException("Attendance already exists for this employee and date.");
        row.EmployeeId = employee.Id;
        row.AttendanceDate = dto.AttendanceDate;
        row.ShiftId = await ResolveShiftAsync(dto.ShiftId, companyId, cancellationToken);
        row.FirstCheckIn = dto.CheckInTime;
        row.LastCheckOut = dto.CheckOutTime;
        row.Status = TimeOperationsRules.NormalizeStatus(dto.Status);
        row.WorkHours = TimeOperationsRules.WorkHours(dto.CheckInTime, dto.CheckOutTime, dto.WorkHours);
        row.OvertimeHours = dto.OvertimeHours;
        row.LateMinutes = Math.Max(0, dto.LateMinutes);
        row.Source = TimeOperationsRules.NormalizeSource(dto.Source);
        row.Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAttendanceAsync(row.PublicId, cancellationToken);
    }

    public async Task<AttendanceHistoryDto> CheckInAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var row = await db.Attendances.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Attendance record not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, row.EmployeeId, cancellationToken);
        if (row.FirstCheckIn.HasValue)
            throw new InvalidOperationException("Employee has already checked in.");
        row.FirstCheckIn = DateTime.Now;
        if (row.Status is "Absent" or "OnLeave")
            row.Status = "Present";
        row.Source = "Manual";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAttendanceAsync(row.PublicId, cancellationToken);
    }

    public async Task<AttendanceHistoryDto> CheckOutAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var row = await db.Attendances.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Attendance record not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, row.EmployeeId, cancellationToken);
        if (!row.FirstCheckIn.HasValue)
            throw new InvalidOperationException("Check-in is required before check-out.");
        if (row.LastCheckOut.HasValue)
            throw new InvalidOperationException("Employee has already checked out.");
        row.LastCheckOut = DateTime.Now;
        row.WorkHours = TimeOperationsRules.WorkHours(row.FirstCheckIn, row.LastCheckOut, null);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAttendanceAsync(row.PublicId, cancellationToken);
    }

    public async Task<PagedResult<LeaveBalanceListDto>> SearchLeaveBalancesAsync(LeaveBalanceFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        var sessionEmployeeIds = SessionEmployeeQuery.EmployeeIdScope(db, currentUser, companyId);
        long? employeePk = request.EmployeeId is Guid employeePublicId
            ? await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == employeePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (employeePk is long requestedEmployeeId)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, requestedEmployeeId, cancellationToken);
        long? typePk = request.LeaveTypeId is Guid typePublicId
            ? await db.LeaveTypes.AsNoTracking()
                .Where(row => row.PublicId == typePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var query =
            from balance in db.LeaveBalances.AsNoTracking()
            join employee in db.Employees.AsNoTracking() on balance.EmployeeId equals employee.Id
            join leaveType in db.LeaveTypes.AsNoTracking() on balance.LeaveTypeId equals leaveType.Id
            where balance.CompanyId == companyId && sessionEmployeeIds.Contains(balance.EmployeeId)
            select new { balance, employee, leaveType };

        if (employeePk is long employeeId)
            query = query.Where(item => item.employee.Id == employeeId);
        if (typePk is long leaveTypeId)
            query = query.Where(item => item.leaveType.Id == leaveTypeId);
        if (request.Year is int year)
            query = query.Where(item => item.balance.BalanceYear == year);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(item =>
                item.employee.FirstName.Contains(term)
                || item.employee.LastName.Contains(term)
                || item.employee.EmployeeCode.Contains(term)
                || item.leaveType.Name.Contains(term)
                || item.leaveType.Code.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var page = await query
            .OrderBy(item => item.employee.FirstName).ThenBy(item => item.employee.LastName).ThenBy(item => item.leaveType.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.Select(item => new LeaveBalanceListDto(
            item.balance.PublicId,
            item.employee.PublicId,
            item.employee.EmployeeCode,
            (item.employee.FirstName + " " + item.employee.LastName).Trim(),
            item.leaveType.PublicId,
            item.leaveType.Code,
            item.leaveType.Name,
            item.balance.BalanceYear,
            item.balance.EntitledDays,
            item.balance.UsedDays,
            item.balance.CarriedForwardDays,
            item.balance.EntitledDays + item.balance.CarriedForwardDays - item.balance.UsedDays)).ToList();
        return PagedResult<LeaveBalanceListDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<IReadOnlyList<LeaveBalanceListDto>> UpdateLeaveBalancesAsync(SaveEmployeeLeaveBalancesDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        LegalEntityScope.EnsureSessionBound(currentUser);
        if (dto.Year < 2000 || dto.Year > 2099)
            throw new InvalidOperationException("Year must be between 2000 and 2099.");
        if (dto.Items.Count == 0)
            throw new InvalidOperationException("Add at least one leave type to save.");
        var employeeId = await db.Employees.AsNoTracking()
            .Where(row => row.PublicId == dto.EmployeeId && row.CompanyId == companyId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Employee not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employeeId, cancellationToken);
        var ids = dto.Items.Select(item => item.Id).ToArray();
        var rows = await db.LeaveBalances
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && ids.Contains(row.PublicId) && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var item in dto.Items)
        {
            if (item.EntitledDays < 0 || item.UsedDays < 0 || item.CarriedForwardDays < 0)
                throw new InvalidOperationException("Leave days cannot be negative.");
            var row = rows.FirstOrDefault(balance => balance.PublicId == item.Id)
                ?? throw new InvalidOperationException("Leave balance not found.");
            row.EntitledDays = item.EntitledDays;
            row.UsedDays = item.UsedDays;
            row.CarriedForwardDays = item.CarriedForwardDays;
        }
        await db.SaveChangesAsync(cancellationToken);
        var refreshed = await SearchLeaveBalancesAsync(new LeaveBalanceFilterRequest
        {
            EmployeeId = dto.EmployeeId,
            Year = dto.Year,
            PageNumber = 1,
            PageSize = 100
        }, cancellationToken);
        return refreshed.Items;
    }

    async Task<Dictionary<long, (Guid PublicId, string Name)>> ShiftMapAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await db.Shifts.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Id, row.PublicId, row.Name })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => (row.PublicId, row.Name));
    }

    static AttendanceHistoryDto Map(
        AttRow row,
        Employee employee,
        Department? department,
        IReadOnlyDictionary<long, (Guid PublicId, string Name)> shifts)
    {
        Guid? shiftPublicId = null;
        string? shiftName = null;
        if (row.ShiftId is long shiftId && shifts.TryGetValue(shiftId, out var shift))
        {
            shiftPublicId = shift.PublicId;
            shiftName = shift.Name;
        }
        return new AttendanceHistoryDto(
            row.PublicId,
            employee.PublicId,
            employee.EmployeeCode,
            (employee.FirstName + " " + employee.LastName).Trim(),
            department?.Name,
            row.AttendanceDate,
            shiftPublicId,
            shiftName,
            row.FirstCheckIn,
            row.LastCheckOut,
            row.Status,
            row.WorkHours,
            row.OvertimeHours,
            row.LateMinutes,
            row.Source,
            row.Remarks);
    }

    async Task<Employee> RequireEmployeeAsync(Guid publicId, long companyId, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId, cancellationToken)
            ?? throw new InvalidOperationException("Employee not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        return employee;
    }

    async Task<long?> ResolveShiftAsync(Guid? publicId, long companyId, CancellationToken cancellationToken)
    {
        if (publicId is null || publicId == Guid.Empty) return null;
        return await db.Shifts.AsNoTracking()
            .Where(row => row.PublicId == publicId && row.CompanyId == companyId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Shift not found.");
    }

    long RequireCompany() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
}
