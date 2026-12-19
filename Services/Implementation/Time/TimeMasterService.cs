using System.Globalization;
using System.Text;
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Time;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Time;

public sealed class TimeMasterService(HrmsDbContext db, ICurrentUserService currentUser) : ITimeMasterService
{
    static readonly string[] DayTypes = ["Working", "WeekOff", "HalfDay"];
    static readonly string[] Categories = ["Sick", "Casual", "Earned", "RestrictedHoliday", "LossOfPay"];
    static readonly string[] Accruals = ["Yearly", "Monthly"];
    static readonly string[] WeekdayNames = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<TimeLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var branches = await db.Branches.AsNoTracking().Where(row => row.CompanyId == companyId).OrderBy(row => row.Name)
            .Select(row => new TimeLookupDto(row.PublicId, row.Name, row.Code)).ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking().Where(row => row.CompanyId == companyId).OrderBy(row => row.Name)
            .Select(row => new TimeLookupDto(row.PublicId, row.Name, row.Code)).ToListAsync(cancellationToken);
        var shifts = await db.Shifts.AsNoTracking().Where(row => row.CompanyId == companyId).OrderBy(row => row.Code)
            .Select(row => new TimeLookupDto(row.PublicId, row.Name, row.Code)).ToListAsync(cancellationToken);
        var employees = await db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive).OrderBy(row => row.EmployeeCode)
            .Select(row => new TimeLookupDto(row.PublicId, row.FirstName + " " + row.LastName, row.EmployeeCode)).ToListAsync(cancellationToken);
        var types = await db.LeaveTypes.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive).OrderBy(row => row.Code)
            .Select(row => new TimeLookupDto(row.PublicId, row.Name, row.Code)).ToListAsync(cancellationToken);
        var employment = await db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && row.EmploymentType != null)
            .Select(row => row.EmploymentType!).Distinct().OrderBy(row => row).ToListAsync(cancellationToken);
        return new TimeLookupsDto(branches, departments, shifts, employees, types, employment, DayTypes, Categories, Accruals);
    }

    public async Task<PagedResult<ShiftRowDto>> SearchShiftsAsync(TimeListFilter request, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var query = db.Shifts.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.Code).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = page.Select(row => row.Id).ToList();
        var linked = await db.WorkCalendars.AsNoTracking().Where(row => row.ShiftId != null && ids.Contains(row.ShiftId.Value)).Select(row => row.ShiftId!.Value).ToListAsync(cancellationToken);
        var items = page.Select(row => new ShiftRowDto(row.PublicId, row.Code, row.Name, Clock(row.StartTime), Clock(row.EndTime), row.GraceMinutes, row.BreakMinutes, row.IsNightShift, row.IsActive, linked.Contains(row.Id))).ToList();
        return PagedResult<ShiftRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<ShiftDetailDto> GetShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        var shift = await RequireShiftAsync(id, cancellationToken);
        var calendar = await db.WorkCalendars.AsNoTracking().FirstOrDefaultAsync(row => row.ShiftId == shift.Id, cancellationToken);
        return await MapShiftAsync(shift, calendar, cancellationToken);
    }

    public async Task<ShiftDetailDto> SaveShiftAsync(Guid? id, SaveShiftDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null, attendance: true);
        var companyId = CompanyId;
        var code = Required(dto.Code, "Code").ToUpperInvariant();
        var name = Required(dto.Name, "Name");
        var start = ParseClock(dto.StartTime, "Start time");
        var end = ParseClock(dto.EndTime, "End time");
        if (dto.GraceMinutes < 0 || dto.BreakMinutes < 0) throw new InvalidOperationException("Grace and break minutes cannot be negative.");
        if (await db.Shifts.AnyAsync(row => row.CompanyId == companyId && row.Code == code && (id == null || row.PublicId != id), cancellationToken))
            throw new InvalidOperationException("A shift with this code already exists.");

        Shift shift;
        if (id is Guid publicId)
            shift = await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId, cancellationToken) ?? throw new KeyNotFoundException("Shift was not found.");
        else
        {
            shift = new Shift { PublicId = Guid.NewGuid(), CompanyId = companyId, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Shifts.Add(shift);
        }
        shift.Code = code;
        shift.Name = name;
        shift.StartTime = start;
        shift.EndTime = end;
        shift.GraceMinutes = dto.GraceMinutes;
        shift.BreakMinutes = dto.BreakMinutes;
        shift.IsNightShift = dto.IsNightShift;
        shift.IsActive = dto.IsActive;
        shift.WeekOffDays = WeekOffOf(dto.Calendar?.Days);
        shift.ModifiedDate = DateTime.UtcNow;
        shift.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);

        WorkCalendar? calendar = null;
        if (dto.MaintainCalendar)
            calendar = await SaveCalendarAsync(shift, dto.Calendar, cancellationToken);
        return await MapShiftAsync(shift, calendar, cancellationToken);
    }

    public async Task DeleteShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: true);
        var shift = await RequireShiftAsync(id, cancellationToken);
        if (await db.Employees.AnyAsync(row => row.ShiftId == shift.Id, cancellationToken))
            throw new InvalidOperationException("Shift is assigned to employees.");
        var calendars = await db.WorkCalendars.Where(row => row.ShiftId == shift.Id).ToListAsync(cancellationToken);
        foreach (var calendar in calendars)
        {
            await SoftChildrenAsync(calendar.Id, cancellationToken);
            Mark(calendar);
        }
        Mark(shift);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CalendarAssignmentDto> AddShiftAssignmentAsync(Guid shiftId, SaveAssignmentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: true, attendance: true);
        var shift = await RequireShiftAsync(shiftId, cancellationToken);
        var calendar = await db.WorkCalendars.FirstOrDefaultAsync(row => row.ShiftId == shift.Id, cancellationToken)
            ?? throw new InvalidOperationException("Save the shift with a work calendar before adding assignments.");
        var type = Required(dto.AssignmentType, "Assignment type");
        long? branchId = null, departmentId = null, employeeId = null;
        string label;
        if (type.Equals("Company", StringComparison.OrdinalIgnoreCase))
            label = await db.Companies.Where(row => row.Id == CompanyId).Select(row => row.Code + " - " + row.Name).FirstAsync(cancellationToken);
        else if (type.Equals("Branch", StringComparison.OrdinalIgnoreCase))
        {
            var branch = await RequireBranchAsync(dto.TargetId, cancellationToken);
            branchId = branch.Id;
            label = branch.Name;
        }
        else if (type.Equals("Department", StringComparison.OrdinalIgnoreCase))
        {
            var department = await RequireDepartmentAsync(dto.TargetId, cancellationToken);
            departmentId = department.Id;
            label = Coded(department.Code, department.Name);
        }
        else if (type.Equals("Employee", StringComparison.OrdinalIgnoreCase))
        {
            var employee = await RequireEmployeeAsync(dto.TargetId, cancellationToken);
            employeeId = employee.Id;
            label = Coded(employee.EmployeeCode, employee.FirstName + " " + employee.LastName);
        }
        else throw new InvalidOperationException("Assignment type is not allowed.");

        if (await db.WorkCalendarAssignments.AnyAsync(row => row.WorkCalendarId == calendar.Id && row.AssignmentType == type && row.BranchId == branchId && row.DepartmentId == departmentId && row.EmployeeId == employeeId, cancellationToken))
            throw new InvalidOperationException("That assignment already exists.");

        var row = new WorkCalendarAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            WorkCalendarId = calendar.Id,
            AssignmentType = type,
            BranchId = branchId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.WorkCalendarAssignments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new CalendarAssignmentDto(row.PublicId, type, label);
    }

    public async Task DeleteShiftAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: true);
        var row = await db.WorkCalendarAssignments.FirstOrDefaultAsync(item => item.PublicId == assignmentId && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment was not found.");
        row.IsDeleted = true;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<HolidayRowDto>> SearchHolidaysAsync(TimeListFilter request, CancellationToken cancellationToken)
    {
        var query = HolidayQuery(request);
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.HolidayDate).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var shiftIds = page.Where(row => row.ShiftId != null).Select(row => row.ShiftId!.Value).Distinct().ToList();
        var shifts = await db.Shifts.AsNoTracking().Where(row => shiftIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var items = page.Select(row => new HolidayRowDto(row.PublicId, row.Name, row.HolidayDate, row.HolidayEndDate ?? row.HolidayDate, row.ShiftId is long shiftId && shifts.TryGetValue(shiftId, out var shift) ? shift : "All Shifts", row.Description, row.IsOptional, row.IsActive)).ToList();
        return PagedResult<HolidayRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<HolidayDetailDto> GetHolidayAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Holidays.AsNoTracking().FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Holiday was not found.");
        return await MapHolidayAsync(row, cancellationToken);
    }

    public async Task<HolidayDetailDto> SaveHolidayAsync(Guid? id, SaveHolidayDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null, attendance: true);
        var name = Required(dto.Name, "Name");
        var end = dto.HolidayEndDate ?? dto.HolidayDate;
        if (end < dto.HolidayDate) throw new InvalidOperationException("To date cannot be earlier than From date.");
        if (dto.HolidayDate.Year < DateTime.UtcNow.Year) throw new InvalidOperationException("Past-year holidays cannot be added. Please select a current or future date.");
        if (!dto.AppliesToAllDepartments && dto.DepartmentIds.Count == 0) throw new InvalidOperationException("Select at least one department.");

        Holiday row;
        if (id is Guid publicId)
            row = await db.Holidays.FirstOrDefaultAsync(item => item.PublicId == publicId && item.CompanyId == CompanyId, cancellationToken) ?? throw new KeyNotFoundException("Holiday was not found.");
        else
        {
            row = new Holiday { PublicId = Guid.NewGuid(), CompanyId = CompanyId, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.Holidays.Add(row);
        }
        row.Name = name;
        row.HolidayDate = dto.HolidayDate;
        row.HolidayEndDate = end;
        row.IsOptional = dto.IsOptional;
        row.IsActive = dto.IsActive;
        row.Description = Blank(dto.Description);
        row.AppliesToAllDepartments = dto.AppliesToAllDepartments;
        row.BranchId = dto.BranchId is Guid branchId && branchId != Guid.Empty ? (await RequireBranchAsync(branchId, cancellationToken)).Id : null;
        row.ShiftId = dto.ShiftId is Guid shiftId && shiftId != Guid.Empty ? (await RequireShiftAsync(shiftId, cancellationToken)).Id : null;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceHolidayDepartmentsAsync(row, dto, cancellationToken);
        return await MapHolidayAsync(row, cancellationToken);
    }

    public async Task DeleteHolidayAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: true);
        var row = await db.Holidays.FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Holiday was not found.");
        var links = await db.HolidayDepartments.Where(item => item.HolidayId == row.Id).ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            link.IsDeleted = true;
            link.DeletedDate = DateTime.UtcNow;
            link.DeletedBy = currentUser.UserId;
        }
        Mark(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TimeFileDto> ExportHolidaysAsync(TimeListFilter request, CancellationToken cancellationToken)
    {
        request.PageNumber = 1;
        request.PageSize = 1000;
        var page = await SearchHolidaysAsync(request, cancellationToken);
        var csv = new StringBuilder("Name,From,To,Shifts,Description,RestrictedHoliday\n");
        foreach (var row in page.Items)
            csv.Append(Csv(row.Name)).Append(',').Append(row.HolidayDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)).Append(',').Append(row.HolidayEndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)).Append(',').Append(Csv(row.ShiftName)).Append(',').Append(Csv(row.Description)).Append(',').Append(row.IsOptional ? "True" : "False").Append('\n');
        return new TimeFileDto(Encoding.UTF8.GetBytes(csv.ToString()), $"holidays-{request.Year ?? DateTime.UtcNow.Year}.csv", "text/csv");
    }

    public Task<TimeFileDto> HolidayTemplateAsync(CancellationToken cancellationToken)
    {
        const string csv = "Name,From,To,Shifts,Description,RestrictedHoliday\nRepublic Day,26/01/2026,26/01/2026,All Shifts,National holiday,False\n";
        return Task.FromResult(new TimeFileDto(Encoding.UTF8.GetBytes(csv), "holidays-template.csv", "text/csv"));
    }

    public async Task<HolidayImportResultDto> ImportHolidaysAsync(Stream content, CancellationToken cancellationToken)
    {
        RequireWrite(create: true, attendance: true);
        using var reader = new StreamReader(content);
        var lines = (await reader.ReadToEndAsync(cancellationToken)).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var errors = new List<HolidayImportErrorDto>();
        var success = 0;
        var shifts = await db.Shifts.AsNoTracking().Where(row => row.CompanyId == CompanyId).ToListAsync(cancellationToken);
        for (var index = 1; index < lines.Length; index++)
        {
            var cells = lines[index].Split(',');
            try
            {
                if (cells.Length < 3) throw new InvalidOperationException("Name, From, and To are required.");
                var shiftName = cells.Length > 3 ? cells[3].Trim() : "";
                Guid? shiftId = null;
                if (!string.IsNullOrWhiteSpace(shiftName) && !shiftName.Equals("All Shifts", StringComparison.OrdinalIgnoreCase))
                {
                    var shift = shifts.FirstOrDefault(row => row.Code.Equals(shiftName, StringComparison.OrdinalIgnoreCase) || row.Name.Equals(shiftName, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException("Shift was not found.");
                    shiftId = shift.PublicId;
                }
                var restricted = cells.Length > 5 && cells[5].Trim().Equals("True", StringComparison.OrdinalIgnoreCase);
                await SaveHolidayAsync(null, new SaveHolidayDto
                {
                    Name = cells[0].Trim().Trim('"'),
                    HolidayDate = ParseDay(cells[1]),
                    HolidayEndDate = ParseDay(cells[2]),
                    ShiftId = shiftId,
                    Description = cells.Length > 4 ? cells[4].Trim().Trim('"') : null,
                    IsOptional = restricted,
                    IsActive = true,
                    AppliesToAllDepartments = true
                }, cancellationToken);
                success++;
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException)
            {
                errors.Add(new HolidayImportErrorDto(index + 1, ex.Message));
            }
        }
        return new HolidayImportResultDto(success, errors.Count, errors);
    }

    public async Task<LeaveSummaryDto> GetLeaveSummaryAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var active = await db.LeaveTypes.CountAsync(row => row.CompanyId == companyId && row.IsActive, cancellationToken);
        var requests = db.LeaveRequests.AsNoTracking().Where(row => row.CompanyId == companyId);
        var pending = await requests.CountAsync(row => row.Status == "Pending", cancellationToken);
        var approved = await requests.CountAsync(row => row.Status == "Approved" && row.StartDate >= monthStart && row.StartDate <= monthEnd, cancellationToken);
        var rejected = await requests.CountAsync(row => row.Status == "Rejected" && row.StartDate >= monthStart && row.StartDate <= monthEnd, cancellationToken);
        var onLeave = await requests.CountAsync(row => row.Status == "Approved" && row.StartDate <= today && row.EndDate >= today, cancellationToken);
        return new LeaveSummaryDto(active, pending, approved, rejected, onLeave);
    }

    public async Task<PagedResult<LeaveTypeRowDto>> SearchLeaveTypesAsync(TimeListFilter request, CancellationToken cancellationToken)
    {
        var query = db.LeaveTypes.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.Code).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var items = page.Select(row => new LeaveTypeRowDto(row.PublicId, row.Code, row.Name, row.MaxDaysPerYear, row.IsPaid, row.IsCarryForward, row.RequiresApproval, row.IsActive, row.Category)).ToList();
        return PagedResult<LeaveTypeRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<LeaveTypeDetailDto> GetLeaveTypeAsync(Guid id, CancellationToken cancellationToken) =>
        MapType(await RequireLeaveTypeAsync(id, cancellationToken));

    public async Task<LeaveTypeDetailDto> SaveLeaveTypeAsync(Guid? id, SaveLeaveTypeDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null, attendance: false);
        var code = Required(dto.Code, "Code").ToUpperInvariant();
        var name = Required(dto.Name, "Name");
        if (dto.MaxDaysPerYear <= 0) throw new InvalidOperationException("Max days per year must be greater than zero.");
        if (!string.IsNullOrWhiteSpace(dto.Category) && !Categories.Contains(dto.Category)) throw new InvalidOperationException("Category is not allowed.");
        if (await db.LeaveTypes.AnyAsync(row => row.CompanyId == CompanyId && row.Code == code && (id == null || row.PublicId != id), cancellationToken))
            throw new InvalidOperationException("A leave type with this code already exists.");

        LeaveType row;
        if (id is Guid publicId)
            row = await RequireLeaveTypeAsync(publicId, cancellationToken);
        else
        {
            row = new LeaveType { PublicId = Guid.NewGuid(), CompanyId = CompanyId, AccrualFrequency = "Yearly", HoursPerDay = 8, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.LeaveTypes.Add(row);
        }
        row.Code = code;
        row.Name = name;
        row.MaxDaysPerYear = dto.MaxDaysPerYear;
        row.Category = Blank(dto.Category);
        row.Description = Blank(dto.Description);
        row.IsPaid = dto.IsPaid;
        row.IsCarryForward = dto.IsCarryForward;
        row.RequiresApproval = dto.RequiresApproval;
        row.IsEncashable = dto.IsEncashable;
        row.IsActive = dto.IsActive;
        row.RequiresMedicalCertificate = dto.RequiresMedicalCertificate;
        row.MedicalCertAdjacentToHoliday = dto.MedicalCertAdjacentToHoliday;
        row.MedicalCertSandwich = dto.MedicalCertSandwich;
        row.MedicalCertMinDays = dto.MedicalCertMinDays;
        row.IsDescriptionMandatory = dto.IsDescriptionMandatory;
        row.AdvanceNoticeValue = dto.AdvanceNoticeValue;
        row.AdvanceNoticeUnit = string.IsNullOrWhiteSpace(dto.AdvanceNoticeUnit) ? null : dto.AdvanceNoticeUnit.Trim();
        row.LateSubmissionGraceDays = dto.LateSubmissionGraceDays;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return MapType(row);
    }

    public async Task DeleteLeaveTypeAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: false);
        var row = await RequireLeaveTypeAsync(id, cancellationToken);
        if (await db.LeaveRequests.AnyAsync(item => item.LeaveTypeId == row.Id, cancellationToken) || await db.LeavePolicyItems.AnyAsync(item => item.LeaveTypeId == row.Id, cancellationToken))
            throw new InvalidOperationException("Leave type is used by requests or policies.");
        Mark(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<PolicyRowDto>> SearchPoliciesAsync(TimeListFilter request, CancellationToken cancellationToken)
    {
        var query = db.LeavePolicies.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (request.Year is int year) query = query.Where(row => row.PolicyYear == year);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Code.Contains(term) || row.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.PolicyYear).ThenBy(row => row.Code).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = page.Select(row => row.Id).ToList();
        var items = await db.LeavePolicyItems.AsNoTracking().Where(row => ids.Contains(row.LeavePolicyId)).GroupBy(row => row.LeavePolicyId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken);
        var assignments = await db.LeavePolicyAssignments.AsNoTracking().Where(row => ids.Contains(row.LeavePolicyId)).GroupBy(row => row.LeavePolicyId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken);
        var rows = page.Select(row => new PolicyRowDto(row.PublicId, row.Code, row.Name, row.PolicyYear, items.FirstOrDefault(item => item.Key == row.Id)?.Count ?? 0, assignments.FirstOrDefault(item => item.Key == row.Id)?.Count ?? 0, row.IsDefault, row.IsActive)).ToList();
        return PagedResult<PolicyRowDto>.Create(rows, total, request.PageNumber, request.PageSize);
    }

    public async Task<PolicyDetailDto> GetPolicyAsync(Guid id, CancellationToken cancellationToken) =>
        await MapPolicyAsync(await RequirePolicyAsync(id, cancellationToken), cancellationToken);

    public async Task<PolicyDetailDto> SavePolicyAsync(Guid? id, SavePolicyDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(id is null, attendance: false);
        var code = Required(dto.Code, "Code").ToUpperInvariant();
        var name = Required(dto.Name, "Name");
        if (dto.Year is < 2000 or > 2100) throw new InvalidOperationException("Year is not valid.");
        if (dto.Items.Count == 0) throw new InvalidOperationException("Add at least one leave entitlement.");
        if (dto.Items.Select(item => item.LeaveTypeId).Distinct().Count() != dto.Items.Count) throw new InvalidOperationException("Each leave type can appear only once in a policy.");
        if (await db.LeavePolicies.AnyAsync(row => row.CompanyId == CompanyId && row.Code == code && row.PolicyYear == dto.Year && (id == null || row.PublicId != id), cancellationToken))
            throw new InvalidOperationException("A policy with this code already exists for the year.");

        LeavePolicy row;
        if (id is Guid publicId)
            row = await RequirePolicyAsync(publicId, cancellationToken);
        else
        {
            row = new LeavePolicy { PublicId = Guid.NewGuid(), CompanyId = CompanyId, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.LeavePolicies.Add(row);
        }
        row.Code = code;
        row.Name = name;
        row.Description = Blank(dto.Description);
        row.PolicyYear = (short)dto.Year;
        row.IsDefault = dto.IsDefault;
        row.IsActive = dto.IsActive;
        row.ApprovalJson = SerializePolicyApproval(dto.Approval);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        if (dto.IsDefault)
        {
            var others = await db.LeavePolicies.Where(item => item.CompanyId == CompanyId && item.PolicyYear == dto.Year && item.IsDefault && item.PublicId != row.PublicId).ToListAsync(cancellationToken);
            foreach (var other in others) other.IsDefault = false;
        }
        await db.SaveChangesAsync(cancellationToken);
        await ReplacePolicyItemsAsync(row, dto.Items, cancellationToken);
        await SyncPolicyAsync(row, cancellationToken);
        return await MapPolicyAsync(row, cancellationToken);
    }

    public async Task DeletePolicyAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: false);
        var row = await RequirePolicyAsync(id, cancellationToken);
        var items = await db.LeavePolicyItems.Where(item => item.LeavePolicyId == row.Id).ToListAsync(cancellationToken);
        var assignments = await db.LeavePolicyAssignments.Where(item => item.LeavePolicyId == row.Id).ToListAsync(cancellationToken);
        foreach (var item in items) Mark(item);
        foreach (var assignment in assignments) Mark(assignment);
        Mark(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PolicyAssignmentDto> AddPolicyAssignmentAsync(Guid policyId, SavePolicyAssignmentDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: true, attendance: false);
        var policy = await RequirePolicyAsync(policyId, cancellationToken);
        var type = Required(dto.TargetType, "Assign by");
        var key = (dto.TargetKey ?? "").Trim();
        var row = new LeavePolicyAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            LeavePolicyId = policy.Id,
            PolicyYear = policy.PolicyYear,
            Priority = await db.LeavePolicyAssignments.Where(item => item.LeavePolicyId == policy.Id).Select(item => (int?)item.Priority).MaxAsync(cancellationToken) + 1 ?? 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
            IsActive = true
        };
        string label;
        if (type.Equals("Company", StringComparison.OrdinalIgnoreCase))
        {
            row.TargetType = "Company";
            label = "All Employees";
        }
        else if (type.Equals("Branch", StringComparison.OrdinalIgnoreCase) || type.Equals("Location", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Length == 0) throw new InvalidOperationException("Location is required.");
            var branch = await RequireBranchAsync(Guid.Parse(key), cancellationToken);
            row.TargetType = "Branch";
            row.BranchId = branch.Id;
            label = Coded(branch.Code, branch.Name);
        }
        else if (type.Equals("EmploymentType", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Length == 0) throw new InvalidOperationException("Employment type is required.");
            row.TargetType = "EmploymentType";
            row.EmploymentType = key;
            label = key;
        }
        else if (type.Equals("Department", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Length == 0) throw new InvalidOperationException("Department is required.");
            var department = await RequireDepartmentAsync(Guid.Parse(key), cancellationToken);
            row.TargetType = "Department";
            row.DepartmentId = department.Id;
            label = Coded(department.Code, department.Name);
        }
        else if (type.Equals("Employee", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Length == 0) throw new InvalidOperationException("Employee is required.");
            var employee = await RequireEmployeeAsync(Guid.Parse(key), cancellationToken);
            row.TargetType = "Employee";
            row.EmployeeId = employee.Id;
            label = Coded(employee.EmployeeCode, employee.FirstName + " " + employee.LastName);
        }
        else throw new InvalidOperationException("Assignment type is not allowed.");

        if (await db.LeavePolicyAssignments.AnyAsync(item =>
                item.LeavePolicyId == policy.Id
                && item.TargetType == row.TargetType
                && item.EmploymentType == row.EmploymentType
                && item.BranchId == row.BranchId
                && item.DepartmentId == row.DepartmentId
                && item.EmployeeId == row.EmployeeId,
                cancellationToken))
            throw new InvalidOperationException("That group is already assigned.");
        db.LeavePolicyAssignments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await SyncPolicyAsync(policy, cancellationToken);
        return new PolicyAssignmentDto(row.PublicId, row.TargetType, label, row.Priority);
    }

    public async Task DeletePolicyAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        RequireDelete(attendance: false);
        var row = await db.LeavePolicyAssignments.FirstOrDefaultAsync(item => item.PublicId == assignmentId && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment was not found.");
        Mark(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SyncBalancesResultDto> SyncBalancesAsync(int year, CancellationToken cancellationToken)
    {
        RequireWrite(create: false, attendance: false);
        var policies = await db.LeavePolicies.Where(row => row.CompanyId == CompanyId && row.PolicyYear == year && row.IsActive).ToListAsync(cancellationToken);
        var updated = 0;
        foreach (var policy in policies)
            updated += await SyncPolicyAsync(policy, cancellationToken);
        return new SyncBalancesResultDto(updated, $"Updated {updated} leave balance row(s) for {year}.");
    }

    async Task<WorkCalendar> SaveCalendarAsync(Shift shift, SaveCalendarDto? dto, CancellationToken cancellationToken)
    {
        dto ??= new SaveCalendarDto();
        if (dto.EffectiveFrom == default || dto.EffectiveTo == default) throw new InvalidOperationException("Effective from and to are required.");
        if (dto.EffectiveTo < dto.EffectiveFrom) throw new InvalidOperationException("Effective to cannot be earlier than effective from.");
        var calendar = await db.WorkCalendars.FirstOrDefaultAsync(row => row.ShiftId == shift.Id, cancellationToken);
        if (calendar is null)
        {
            calendar = new WorkCalendar { PublicId = Guid.NewGuid(), CompanyId = CompanyId, ShiftId = shift.Id, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.WorkCalendars.Add(calendar);
        }
        calendar.Name = string.IsNullOrWhiteSpace(dto.Name) ? shift.Name : dto.Name.Trim();
        calendar.BranchId = dto.BranchId is Guid branchId && branchId != Guid.Empty ? (await RequireBranchAsync(branchId, cancellationToken)).Id : null;
        calendar.IsActive = dto.IsActive;
        calendar.EffectiveFrom = dto.EffectiveFrom;
        calendar.EffectiveTo = dto.EffectiveTo;
        calendar.TimeZoneId = string.IsNullOrWhiteSpace(dto.TimeZoneId) ? "India Standard Time" : dto.TimeZoneId.Trim();
        calendar.Location = Blank(dto.Location);
        calendar.Description = Blank(dto.Description);
        calendar.ModifiedDate = DateTime.UtcNow;
        calendar.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);

        var days = dto.Days.Count == 7 ? dto.Days : DefaultDays(shift);
        var existingDays = await db.WorkCalendarDays.Where(row => row.WorkCalendarId == calendar.Id).ToListAsync(cancellationToken);
        foreach (var day in existingDays) day.IsDeleted = true;
        foreach (var day in days)
        {
            if (day.Weekday is < 0 or > 6) throw new InvalidOperationException("Weekday must be between 0 and 6.");
            if (!DayTypes.Contains(day.DayType)) throw new InvalidOperationException("Day status is not allowed.");
            db.WorkCalendarDays.Add(new WorkCalendarDay
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                WorkCalendarId = calendar.Id,
                Weekday = (byte)day.Weekday,
                DayType = day.DayType,
                StartTime = string.IsNullOrWhiteSpace(day.StartTime) ? null : ParseClock(day.StartTime, "Start"),
                EndTime = string.IsNullOrWhiteSpace(day.EndTime) ? null : ParseClock(day.EndTime, "End"),
                ShiftId = shift.Id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        var rules = await db.WorkCalendarWeeks.Where(row => row.WorkCalendarId == calendar.Id).ToListAsync(cancellationToken);
        foreach (var rule in rules) rule.IsDeleted = true;
        foreach (var rule in dto.WeekRules)
        {
            if (rule.WeekNumber is < 1 or > 5 || rule.Weekday is < 0 or > 6) throw new InvalidOperationException("Week rules must use week 1 to 5 and a valid weekday.");
            if (!DayTypes.Contains(rule.DayType)) throw new InvalidOperationException("Day status is not allowed.");
            db.WorkCalendarWeeks.Add(new WorkCalendarWeek
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                WorkCalendarId = calendar.Id,
                WeekNumber = (byte)rule.WeekNumber,
                Weekday = (byte)rule.Weekday,
                DayType = rule.DayType,
                StartTime = string.IsNullOrWhiteSpace(rule.StartTime) ? null : ParseClock(rule.StartTime, "Start"),
                EndTime = string.IsNullOrWhiteSpace(rule.EndTime) ? null : ParseClock(rule.EndTime, "End"),
                ShiftId = shift.Id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        return calendar;
    }

    async Task ReplaceHolidayDepartmentsAsync(Holiday holiday, SaveHolidayDto dto, CancellationToken cancellationToken)
    {
        var links = await db.HolidayDepartments.Where(row => row.HolidayId == holiday.Id).ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            link.IsDeleted = true;
            link.DeletedDate = DateTime.UtcNow;
            link.DeletedBy = currentUser.UserId;
        }
        if (!dto.AppliesToAllDepartments)
        {
            foreach (var publicId in dto.DepartmentIds.Distinct())
            {
                var department = await RequireDepartmentAsync(publicId, cancellationToken);
                db.HolidayDepartments.Add(new HolidayDepartment
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = CompanyId,
                    HolidayId = holiday.Id,
                    DepartmentId = department.Id,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task ReplacePolicyItemsAsync(LeavePolicy policy, List<SavePolicyItemDto> items, CancellationToken cancellationToken)
    {
        var existing = await db.LeavePolicyItems.Where(row => row.LeavePolicyId == policy.Id).ToListAsync(cancellationToken);
        foreach (var item in existing) Mark(item);
        foreach (var item in items)
        {
            if (item.EntitledDays < 0) throw new InvalidOperationException("Entitled days must be zero or greater.");
            if (!Accruals.Contains(item.AccrualFrequency)) throw new InvalidOperationException("Accrual frequency is not allowed.");
            var type = await RequireLeaveTypeAsync(item.LeaveTypeId, cancellationToken);
            db.LeavePolicyItems.Add(new LeavePolicyItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                LeavePolicyId = policy.Id,
                LeaveTypeId = type.Id,
                EntitledDays = item.EntitledDays,
                AccrualFrequency = item.AccrualFrequency,
                IsCarryForward = item.IsCarryForward,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
                IsActive = true
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<int> SyncPolicyAsync(LeavePolicy policy, CancellationToken cancellationToken)
    {
        var items = await db.LeavePolicyItems.AsNoTracking().Where(row => row.LeavePolicyId == policy.Id && row.IsActive).ToListAsync(cancellationToken);
        var assignments = await db.LeavePolicyAssignments.AsNoTracking().Where(row => row.LeavePolicyId == policy.Id && row.IsActive).ToListAsync(cancellationToken);
        if (items.Count == 0 || assignments.Count == 0) return 0;
        var employees = await db.Employees.AsNoTracking().Where(row => row.CompanyId == CompanyId && row.IsActive)
            .Select(row => new { row.Id, row.DepartmentId, row.EmploymentType }).ToListAsync(cancellationToken);
        var matched = new HashSet<long>();
        foreach (var assignment in assignments)
        {
            foreach (var employee in employees)
            {
                var hit = assignment.TargetType == "EmploymentType" && employee.EmploymentType == assignment.EmploymentType
                    || assignment.TargetType == "Department" && employee.DepartmentId == assignment.DepartmentId
                    || assignment.TargetType == "Employee" && employee.Id == assignment.EmployeeId;
                if (hit) matched.Add(employee.Id);
            }
        }
        var typeIds = items.Select(row => row.LeaveTypeId).ToList();
        var balances = await db.LeaveBalances.Where(row => row.CompanyId == CompanyId && row.BalanceYear == policy.PolicyYear && matched.Contains(row.EmployeeId) && typeIds.Contains(row.LeaveTypeId)).ToListAsync(cancellationToken);
        var updated = 0;
        foreach (var employeeId in matched)
        {
            foreach (var item in items)
            {
                var balance = balances.FirstOrDefault(row => row.EmployeeId == employeeId && row.LeaveTypeId == item.LeaveTypeId);
                if (balance is null)
                {
                    balance = new LeaveBalance
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = CompanyId,
                        EmployeeId = employeeId,
                        LeaveTypeId = item.LeaveTypeId,
                        BalanceYear = policy.PolicyYear,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId
                    };
                    db.LeaveBalances.Add(balance);
                    balances.Add(balance);
                }
                balance.EntitledDays = item.EntitledDays;
                balance.RemainingDays = item.EntitledDays + balance.CarriedForwardDays - balance.UsedDays;
                balance.ModifiedDate = DateTime.UtcNow;
                balance.ModifiedBy = currentUser.UserId;
                updated++;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return updated;
    }

    IQueryable<Holiday> HolidayQuery(TimeListFilter request)
    {
        var query = db.Holidays.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (request.Year is int year) query = query.Where(row => row.HolidayDate.Year == year || (row.HolidayEndDate != null && row.HolidayEndDate.Value.Year == year));
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (bool.TryParse(request.IsOptional, out var optional)) query = query.Where(row => row.IsOptional == optional);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Name.Contains(term) || (row.Description ?? "").Contains(term));
        }
        if (request.DepartmentId is Guid departmentId && departmentId != Guid.Empty)
        {
            var departmentPk = db.Departments.Where(row => row.PublicId == departmentId && row.CompanyId == CompanyId).Select(row => row.Id);
            query = query.Where(row => row.AppliesToAllDepartments || db.HolidayDepartments.Any(link => link.HolidayId == row.Id && departmentPk.Contains(link.DepartmentId)));
        }
        return query;
    }

    async Task<ShiftDetailDto> MapShiftAsync(Shift shift, WorkCalendar? calendar, CancellationToken cancellationToken)
    {
        CalendarDetailDto? detail = null;
        if (calendar is not null)
        {
            var dayRows = await db.WorkCalendarDays.AsNoTracking().Where(row => row.WorkCalendarId == calendar.Id).OrderBy(row => row.Weekday).ToListAsync(cancellationToken);
            var days = dayRows.Select(row => new CalendarDayDto(row.Weekday, row.DayType, row.StartTime is TimeOnly start ? Clock(start) : null, row.EndTime is TimeOnly end ? Clock(end) : null)).ToList();
            var ruleRows = await db.WorkCalendarWeeks.AsNoTracking().Where(row => row.WorkCalendarId == calendar.Id).OrderBy(row => row.WeekNumber).ThenBy(row => row.Weekday).ToListAsync(cancellationToken);
            var rules = ruleRows.Select(row => new WeekRuleDto(row.WeekNumber, row.Weekday, row.DayType, row.StartTime is TimeOnly start ? Clock(start) : null, row.EndTime is TimeOnly end ? Clock(end) : null)).ToList();
            var assignments = await AssignmentLabelsAsync(calendar.Id, cancellationToken);
            Guid? branchPublic = calendar.BranchId is long branchId
                ? await db.Branches.AsNoTracking().Where(row => row.Id == branchId).Select(row => (Guid?)row.PublicId).FirstOrDefaultAsync(cancellationToken)
                : null;
            detail = new CalendarDetailDto(calendar.PublicId, calendar.Name, branchPublic, calendar.IsActive, calendar.EffectiveFrom, calendar.EffectiveTo, calendar.TimeZoneId, calendar.Location, calendar.Description, days, rules, assignments);
        }
        return new ShiftDetailDto(shift.PublicId, shift.Code, shift.Name, Clock(shift.StartTime), Clock(shift.EndTime), shift.GraceMinutes, shift.BreakMinutes, shift.IsNightShift, shift.IsActive, detail is not null, detail);
    }

    async Task<IReadOnlyList<CalendarAssignmentDto>> AssignmentLabelsAsync(long calendarId, CancellationToken cancellationToken)
    {
        var rows = await db.WorkCalendarAssignments.AsNoTracking().Where(row => row.WorkCalendarId == calendarId).ToListAsync(cancellationToken);
        var result = new List<CalendarAssignmentDto>();
        foreach (var row in rows)
        {
            var label = row.AssignmentType switch
            {
                "Branch" => await db.Branches.Where(item => item.Id == row.BranchId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Branch",
                "Department" => await db.Departments.Where(item => item.Id == row.DepartmentId).Select(item => item.Code + " - " + item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Department",
                "Employee" => await db.Employees.Where(item => item.Id == row.EmployeeId).Select(item => item.EmployeeCode + " - " + item.FirstName + " " + item.LastName).FirstOrDefaultAsync(cancellationToken) ?? "Employee",
                _ => await db.Companies.Where(item => item.Id == row.CompanyId).Select(item => item.Code + " - " + item.Name).FirstAsync(cancellationToken)
            };
            result.Add(new CalendarAssignmentDto(row.PublicId, row.AssignmentType, label));
        }
        return result;
    }

    async Task<HolidayDetailDto> MapHolidayAsync(Holiday row, CancellationToken cancellationToken)
    {
        var departmentIds = await (
            from link in db.HolidayDepartments.AsNoTracking()
            join department in db.Departments.AsNoTracking() on link.DepartmentId equals department.Id
            where link.HolidayId == row.Id
            select department.PublicId).ToListAsync(cancellationToken);
        Guid? branch = row.BranchId is long branchId ? await db.Branches.Where(item => item.Id == branchId).Select(item => (Guid?)item.PublicId).FirstOrDefaultAsync(cancellationToken) : null;
        Guid? shift = row.ShiftId is long shiftId ? await db.Shifts.Where(item => item.Id == shiftId).Select(item => (Guid?)item.PublicId).FirstOrDefaultAsync(cancellationToken) : null;
        return new HolidayDetailDto(row.PublicId, row.Name, row.HolidayDate, row.HolidayEndDate ?? row.HolidayDate, row.IsOptional, row.IsActive, row.Description, row.AppliesToAllDepartments, departmentIds, branch, shift);
    }

    async Task<PolicyDetailDto> MapPolicyAsync(LeavePolicy row, CancellationToken cancellationToken)
    {
        var items = await (
            from item in db.LeavePolicyItems.AsNoTracking()
            join type in db.LeaveTypes.AsNoTracking() on item.LeaveTypeId equals type.Id
            where item.LeavePolicyId == row.Id
            orderby type.Code
            select new PolicyItemDto(type.PublicId, type.Code, type.Name, item.EntitledDays, item.AccrualFrequency, item.IsCarryForward)).ToListAsync(cancellationToken);
        var assignments = await db.LeavePolicyAssignments.AsNoTracking().Where(item => item.LeavePolicyId == row.Id).OrderBy(item => item.Priority).ToListAsync(cancellationToken);
        var labels = new List<PolicyAssignmentDto>();
        foreach (var assignment in assignments)
        {
            var label = assignment.TargetType switch
            {
                "Company" => "All Employees",
                "Branch" => await db.Branches.Where(item => item.Id == assignment.BranchId).Select(item => (item.Code ?? "") + " - " + item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Location",
                "Department" => await db.Departments.Where(item => item.Id == assignment.DepartmentId).Select(item => item.Code + " - " + item.Name).FirstOrDefaultAsync(cancellationToken) ?? "Department",
                "Employee" => await db.Employees.Where(item => item.Id == assignment.EmployeeId).Select(item => item.EmployeeCode + " - " + item.FirstName + " " + item.LastName).FirstOrDefaultAsync(cancellationToken) ?? "Employee",
                _ => assignment.EmploymentType ?? "Employment type"
            };
            labels.Add(new PolicyAssignmentDto(assignment.PublicId, assignment.TargetType, label, assignment.Priority));
        }
        return new PolicyDetailDto(
            row.PublicId, row.Code, row.Name, row.PolicyYear, row.Description, row.IsDefault, row.IsActive,
            ParsePolicyApproval(row.ApprovalJson), items, labels);
    }

    static PolicyApprovalDto ParsePolicyApproval(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new PolicyApprovalDto(true, true, false);
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            static bool Flag(System.Text.Json.JsonElement source, string name, bool fallback) =>
                source.TryGetProperty(name, out var value) && value.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False
                    ? value.GetBoolean()
                    : fallback;
            return new PolicyApprovalDto(
                Flag(root, "required", true),
                Flag(root, "managerApproval", true),
                Flag(root, "hrApproval", false));
        }
        catch
        {
            return new PolicyApprovalDto(true, true, false);
        }
    }

    static string SerializePolicyApproval(PolicyApprovalDto? approval)
    {
        var value = approval ?? new PolicyApprovalDto(true, true, false);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            required = value.Required,
            managerApproval = value.ManagerApproval,
            hrApproval = value.HrApproval,
        });
    }

    async Task SoftChildrenAsync(long calendarId, CancellationToken cancellationToken)
    {
        foreach (var day in await db.WorkCalendarDays.Where(row => row.WorkCalendarId == calendarId).ToListAsync(cancellationToken))
            day.IsDeleted = true;
        foreach (var week in await db.WorkCalendarWeeks.Where(row => row.WorkCalendarId == calendarId).ToListAsync(cancellationToken))
            week.IsDeleted = true;
        foreach (var assignment in await db.WorkCalendarAssignments.Where(row => row.WorkCalendarId == calendarId).ToListAsync(cancellationToken))
        {
            assignment.IsDeleted = true;
            assignment.DeletedDate = DateTime.UtcNow;
            assignment.DeletedBy = currentUser.UserId;
        }
    }

    async Task<Shift> RequireShiftAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Shifts.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new KeyNotFoundException("Shift was not found.");

    async Task<LeaveType> RequireLeaveTypeAsync(Guid id, CancellationToken cancellationToken) =>
        await db.LeaveTypes.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new KeyNotFoundException("Leave type was not found.");

    async Task<LeavePolicy> RequirePolicyAsync(Guid id, CancellationToken cancellationToken) =>
        await db.LeavePolicies.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new KeyNotFoundException("Leave policy was not found.");

    async Task<Branch> RequireBranchAsync(Guid? id, CancellationToken cancellationToken) =>
        await db.Branches.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new InvalidOperationException("Branch was not found.");

    async Task<Department> RequireDepartmentAsync(Guid? id, CancellationToken cancellationToken) =>
        await db.Departments.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new InvalidOperationException("Department was not found.");

    async Task<Employee> RequireEmployeeAsync(Guid? id, CancellationToken cancellationToken) =>
        await db.Employees.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken) ?? throw new InvalidOperationException("Employee was not found.");

    static List<CalendarDayDto> DefaultDays(Shift shift) =>
        Enumerable.Range(0, 7).Select(day => new CalendarDayDto(day, day is 0 or 6 ? "WeekOff" : "Working", day is 0 or 6 ? null : Clock(shift.StartTime), day is 0 or 6 ? null : Clock(shift.EndTime))).ToList();

    static string? WeekOffOf(IReadOnlyList<CalendarDayDto>? days)
    {
        if (days is null || days.Count == 0) return "Saturday,Sunday";
        var names = days.Where(day => day.DayType == "WeekOff" && day.Weekday is >= 0 and <= 6).Select(day => WeekdayNames[day.Weekday]);
        var text = string.Join(",", names);
        return string.IsNullOrEmpty(text) ? null : text;
    }

    static LeaveTypeDetailDto MapType(LeaveType row) => new(
        row.PublicId, row.Code, row.Name, row.MaxDaysPerYear, row.Category, row.Description, row.IsPaid, row.IsCarryForward,
        row.RequiresApproval, row.IsEncashable, row.IsActive, row.RequiresMedicalCertificate, row.MedicalCertAdjacentToHoliday,
        row.MedicalCertSandwich, row.MedicalCertMinDays);

    void Mark(Shift row) => Stamp(row);
    void Mark(WorkCalendar row) => Stamp(row);
    void Mark(Holiday row) => Stamp(row);
    void Mark(LeaveType row) => Stamp(row);
    void Mark(LeavePolicy row) => Stamp(row);
    void Mark(LeavePolicyItem row) => Stamp(row);
    void Mark(LeavePolicyAssignment row) => Stamp(row);

    void Stamp(dynamic row)
    {
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
    }

    void RequireWrite(bool create, bool attendance)
    {
        if (CanManageTimeMasters()) return;
        var permission = attendance
            ? create ? Permissions.Attendance.Create : Permissions.Attendance.Edit
            : create ? Permissions.Leave.Create : Permissions.Leave.Edit;
        var legacyWrite = attendance ? "attendance.write" : "leave.write";
        if (HasPermission(permission)
            || HasPermission(Permissions.Settings.Edit)
            || HasPermission(Permissions.Settings.Create)
            || HasPermission(legacyWrite)
            || HasPermission("settings.write"))
            return;
        throw new InvalidOperationException("You cannot change time master records.");
    }

    void RequireDelete(bool attendance)
    {
        if (CanManageTimeMasters()) return;
        var permission = attendance ? Permissions.Attendance.Delete : Permissions.Leave.Delete;
        var legacyWrite = attendance ? "attendance.write" : "leave.write";
        if (HasPermission(permission)
            || HasPermission(Permissions.Settings.Delete)
            || HasPermission(legacyWrite)
            || HasPermission("settings.write"))
            return;
        throw new InvalidOperationException("You cannot delete time master records.");
    }

    /// <summary>
    /// HR Admin / Super Admin already reach Time Masters via People Settings nav; allow write even when
    /// the role pack still carries legacy leave.write / attendance.write codes instead of Leave.Edit.
    /// </summary>
    bool CanManageTimeMasters() =>
        currentUser.IsSystemAdmin
        || currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));

    bool HasPermission(string code) =>
        currentUser.Permissions.Contains(code)
        || currentUser.Permissions.Any(item => string.Equals(item, code, StringComparison.OrdinalIgnoreCase));

    static bool? ActiveOf(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null : status.Equals("Active", StringComparison.OrdinalIgnoreCase) ? true : status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? false : null;

    static string Required(string? value, string label)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0) throw new InvalidOperationException($"{label} is required.");
        return text;
    }

    static string? Blank(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    static string Clock(TimeOnly value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    static TimeOnly ParseClock(string value, string label)
    {
        if (!TimeOnly.TryParseExact(value.Trim(), ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new InvalidOperationException($"{label} is not a valid time.");
        return time;
    }

    static DateOnly ParseDay(string value)
    {
        var text = value.Trim().Trim('"');
        if (DateOnly.TryParseExact(text, ["dd/MM/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return day;
        throw new FormatException($"Date '{text}' is not valid.");
    }

    static string Coded(string? code, string name) => string.IsNullOrWhiteSpace(code) ? name : $"{code} - {name}";

    static string Csv(string? value)
    {
        var text = value ?? "";
        return text.Contains(',') || text.Contains('"') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}
