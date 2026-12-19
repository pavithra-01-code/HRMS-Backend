using Hrms.Controllers.Base;
using Hrms.Models.Attendance;
using Hrms.Models.Break;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Attendance;

[Authorize]
[Route("api/v{version:apiVersion}/me/attendance")]
public sealed class MyAttendanceController(IMyAttendanceService attendance, IBreakManagementService breaks) : ApiControllerBase
{
    [HttpGet("daily")]
    public async Task<IActionResult> Daily([FromQuery] DateOnly anchor, CancellationToken cancellationToken) =>
        OkData(await attendance.GetBoardAsync(anchor == default ? DateOnly.FromDateTime(DateTime.Today) : anchor, cancellationToken));

    [HttpGet("team")]
    public async Task<IActionResult> Team([FromQuery] DateOnly date, CancellationToken cancellationToken) =>
        OkData(await attendance.GetTeamAsync(date == default ? DateOnly.FromDateTime(DateTime.Today) : date, cancellationToken));

    [HttpGet("requests")]
    public async Task<IActionResult> Requests(CancellationToken cancellationToken) =>
        OkData(await attendance.GetRequestsAsync(cancellationToken));

    [HttpGet("reasons")]
    public async Task<IActionResult> Reasons(CancellationToken cancellationToken) =>
        OkData(await attendance.GetReasonsAsync(cancellationToken));

    [HttpGet("request-rules")]
    public async Task<IActionResult> RequestRules(CancellationToken cancellationToken) =>
        OkData(await attendance.GetRequestRulesAsync(cancellationToken));

    [HttpGet("effective-policy")]
    public async Task<IActionResult> EffectivePolicy(
        [FromQuery] string requestType,
        [FromQuery] DateOnly asOf,
        CancellationToken cancellationToken) =>
        OkData(await attendance.GetEffectivePolicyAsync(requestType, asOf, cancellationToken));

    [HttpPost("requests")]
    public async Task<IActionResult> Submit([FromBody] SubmitAttendanceRequestDto dto, CancellationToken cancellationToken) =>
        OkData(await attendance.SubmitAsync(dto, cancellationToken), "Regularization submitted.");

    [HttpPost("check-in")]
    public async Task<IActionResult> CheckIn([FromBody] DailyPunchActionDto dto, CancellationToken cancellationToken) =>
        OkData(await attendance.CheckInAsync(dto, cancellationToken), "Checked in.");

    [HttpPost("check-out")]
    public async Task<IActionResult> CheckOut([FromBody] DailyPunchActionDto dto, CancellationToken cancellationToken) =>
        OkData(await attendance.CheckOutAsync(dto, cancellationToken), "Checked out.");

    [HttpGet("breaks/today")]
    public async Task<IActionResult> BreaksToday(CancellationToken cancellationToken) =>
        OkData(await breaks.GetTodayAsync(cancellationToken));

    [HttpGet("breaks/day")]
    public async Task<IActionResult> BreaksDay([FromQuery] DateOnly date, CancellationToken cancellationToken) =>
        OkData(await breaks.GetDayAsync(date, cancellationToken));

    [HttpPost("breaks/start")]
    public async Task<IActionResult> StartBreak([FromBody] StartBreakDto dto, CancellationToken cancellationToken) =>
        OkData(await breaks.StartBreakAsync(dto, cancellationToken), "Break started.");

    [HttpPost("breaks/end")]
    public async Task<IActionResult> EndBreak([FromBody] EndBreakDto dto, CancellationToken cancellationToken) =>
        OkData(await breaks.EndBreakAsync(dto, cancellationToken), "Break ended.");

    [HttpGet("breaks/history")]
    public async Task<IActionResult> BreakHistory([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkData(await breaks.GetHistoryAsync(page, pageSize, cancellationToken));

    [HttpGet("day-detail")]
    public async Task<IActionResult> DayDetail([FromQuery] DateOnly date, CancellationToken cancellationToken) =>
        OkData(await attendance.GetDayDetailAsync(date == default ? DateOnly.FromDateTime(DateTime.Today) : date, cancellationToken));

    [HttpPost("event-notes")]
    public async Task<IActionResult> UpsertEventNote([FromBody] SaveAttendanceEventNoteDto dto, CancellationToken cancellationToken) =>
        OkData(await attendance.UpsertEventNoteAsync(dto, cancellationToken), "Note saved.");

    [HttpDelete("event-notes/{noteId:guid}")]
    public async Task<IActionResult> DeleteEventNote(Guid noteId, CancellationToken cancellationToken)
    {
        await attendance.DeleteEventNoteAsync(noteId, cancellationToken);
        return OkData(true, "Note deleted.");
    }
}
