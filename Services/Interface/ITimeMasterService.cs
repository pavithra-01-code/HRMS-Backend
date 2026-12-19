using Hrms.Models.Common;
using Hrms.Models.Time;

namespace Hrms.Services.Interface;

public interface ITimeMasterService
{
    Task<TimeLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PagedResult<ShiftRowDto>> SearchShiftsAsync(TimeListFilter request, CancellationToken cancellationToken);
    Task<ShiftDetailDto> GetShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<ShiftDetailDto> SaveShiftAsync(Guid? id, SaveShiftDto dto, CancellationToken cancellationToken);
    Task DeleteShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<CalendarAssignmentDto> AddShiftAssignmentAsync(Guid shiftId, SaveAssignmentDto dto, CancellationToken cancellationToken);
    Task DeleteShiftAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<PagedResult<HolidayRowDto>> SearchHolidaysAsync(TimeListFilter request, CancellationToken cancellationToken);
    Task<HolidayDetailDto> GetHolidayAsync(Guid id, CancellationToken cancellationToken);
    Task<HolidayDetailDto> SaveHolidayAsync(Guid? id, SaveHolidayDto dto, CancellationToken cancellationToken);
    Task DeleteHolidayAsync(Guid id, CancellationToken cancellationToken);
    Task<TimeFileDto> ExportHolidaysAsync(TimeListFilter request, CancellationToken cancellationToken);
    Task<TimeFileDto> HolidayTemplateAsync(CancellationToken cancellationToken);
    Task<HolidayImportResultDto> ImportHolidaysAsync(Stream content, CancellationToken cancellationToken);
    Task<LeaveSummaryDto> GetLeaveSummaryAsync(CancellationToken cancellationToken);
    Task<PagedResult<LeaveTypeRowDto>> SearchLeaveTypesAsync(TimeListFilter request, CancellationToken cancellationToken);
    Task<LeaveTypeDetailDto> GetLeaveTypeAsync(Guid id, CancellationToken cancellationToken);
    Task<LeaveTypeDetailDto> SaveLeaveTypeAsync(Guid? id, SaveLeaveTypeDto dto, CancellationToken cancellationToken);
    Task DeleteLeaveTypeAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<PolicyRowDto>> SearchPoliciesAsync(TimeListFilter request, CancellationToken cancellationToken);
    Task<PolicyDetailDto> GetPolicyAsync(Guid id, CancellationToken cancellationToken);
    Task<PolicyDetailDto> SavePolicyAsync(Guid? id, SavePolicyDto dto, CancellationToken cancellationToken);
    Task DeletePolicyAsync(Guid id, CancellationToken cancellationToken);
    Task<PolicyAssignmentDto> AddPolicyAssignmentAsync(Guid policyId, SavePolicyAssignmentDto dto, CancellationToken cancellationToken);
    Task DeletePolicyAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<SyncBalancesResultDto> SyncBalancesAsync(int year, CancellationToken cancellationToken);
}
