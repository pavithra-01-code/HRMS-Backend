using Hrms.Models.Attendance;
using Hrms.Models.Time;
using Hrms.Services.Implementation.Attendance;

namespace Hrms.Services.Interface;

public interface IMyAttendanceService
{
    Task<DailyBoardDto> GetBoardAsync(DateOnly anchor, CancellationToken cancellationToken);
    Task<TeamAttendanceDto> GetTeamAsync(DateOnly date, CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRequestDto>> GetRequestsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceReasonOptionDto>> GetReasonsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRequestRuleDto>> GetRequestRulesAsync(CancellationToken cancellationToken);
    Task<EffectiveAttendanceRequestPolicyDto?> GetEffectivePolicyAsync(string requestType, DateOnly asOf, CancellationToken cancellationToken);
    Task<AttendanceRequestDto> SubmitAsync(SubmitAttendanceRequestDto dto, CancellationToken cancellationToken);
    Task<DailyBoardDto> CheckInAsync(DailyPunchActionDto dto, CancellationToken cancellationToken);
    Task<DailyBoardDto> CheckOutAsync(DailyPunchActionDto dto, CancellationToken cancellationToken);
    Task<AttendanceDayDetailDto> GetDayDetailAsync(DateOnly date, CancellationToken cancellationToken);
    Task<AttendanceEventNoteDto> UpsertEventNoteAsync(SaveAttendanceEventNoteDto dto, CancellationToken cancellationToken);
    Task DeleteEventNoteAsync(Guid noteId, CancellationToken cancellationToken);
}
