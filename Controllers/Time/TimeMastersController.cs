using Hrms.Controllers.Base;
using Hrms.Models.Break;
using Hrms.Models.Time;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Time;

[Authorize]
[Route("api/v{version:apiVersion}/time-masters")]
public sealed class TimeMastersController(
    ITimeMasterService time,
    IAttendanceRequestPolicyService attendanceRequestPolicies,
    IBreakManagementService breaks) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await time.GetLookupsAsync(cancellationToken));

    [HttpGet("shifts/filter")]
    public async Task<IActionResult> Shifts([FromQuery] TimeListFilter request, CancellationToken cancellationToken) =>
        OkData(await time.SearchShiftsAsync(request, cancellationToken));

    [HttpGet("shifts/{id:guid}")]
    public async Task<IActionResult> Shift(Guid id, CancellationToken cancellationToken) =>
        OkData(await time.GetShiftAsync(id, cancellationToken));

    [HttpPost("shifts")]
    public async Task<IActionResult> CreateShift([FromBody] SaveShiftDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveShiftAsync(null, dto, cancellationToken), "Shift saved.");

    [HttpPut("shifts/{id:guid}")]
    public async Task<IActionResult> UpdateShift(Guid id, [FromBody] SaveShiftDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveShiftAsync(id, dto, cancellationToken), "Shift saved.");

    [HttpDelete("shifts/{id:guid}")]
    public async Task<IActionResult> DeleteShift(Guid id, CancellationToken cancellationToken)
    {
        await time.DeleteShiftAsync(id, cancellationToken);
        return OkData(true, "Shift deleted.");
    }

    [HttpPost("shifts/{id:guid}/assignments")]
    public async Task<IActionResult> AddShiftAssignment(Guid id, [FromBody] SaveAssignmentDto dto, CancellationToken cancellationToken) =>
        OkData(await time.AddShiftAssignmentAsync(id, dto, cancellationToken), "Assignment added.");

    [HttpDelete("shift-assignments/{id:guid}")]
    public async Task<IActionResult> DeleteShiftAssignment(Guid id, CancellationToken cancellationToken)
    {
        await time.DeleteShiftAssignmentAsync(id, cancellationToken);
        return OkData(true, "Assignment removed.");
    }

    [HttpGet("holidays/filter")]
    public async Task<IActionResult> Holidays([FromQuery] TimeListFilter request, CancellationToken cancellationToken) =>
        OkData(await time.SearchHolidaysAsync(request, cancellationToken));

    [HttpGet("holidays/export")]
    public async Task<IActionResult> ExportHolidays([FromQuery] TimeListFilter request, CancellationToken cancellationToken)
    {
        var file = await time.ExportHolidaysAsync(request, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("holidays/template")]
    public async Task<IActionResult> HolidayTemplate(CancellationToken cancellationToken)
    {
        var file = await time.HolidayTemplateAsync(cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("holidays/import")]
    public async Task<IActionResult> ImportHolidays(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) throw new InvalidOperationException("Choose a CSV file to import.");
        await using var stream = file.OpenReadStream();
        return OkData(await time.ImportHolidaysAsync(stream, cancellationToken), "Holidays imported.");
    }

    [HttpGet("holidays/{id:guid}")]
    public async Task<IActionResult> Holiday(Guid id, CancellationToken cancellationToken) =>
        OkData(await time.GetHolidayAsync(id, cancellationToken));

    [HttpPost("holidays")]
    public async Task<IActionResult> CreateHoliday([FromBody] SaveHolidayDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveHolidayAsync(null, dto, cancellationToken), "Holiday saved.");

    [HttpPut("holidays/{id:guid}")]
    public async Task<IActionResult> UpdateHoliday(Guid id, [FromBody] SaveHolidayDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveHolidayAsync(id, dto, cancellationToken), "Holiday saved.");

    [HttpDelete("holidays/{id:guid}")]
    public async Task<IActionResult> DeleteHoliday(Guid id, CancellationToken cancellationToken)
    {
        await time.DeleteHolidayAsync(id, cancellationToken);
        return OkData(true, "Holiday deleted.");
    }

    [HttpGet("leave-summary")]
    public async Task<IActionResult> LeaveSummary(CancellationToken cancellationToken) =>
        OkData(await time.GetLeaveSummaryAsync(cancellationToken));

    [HttpGet("leave-types/filter")]
    public async Task<IActionResult> LeaveTypes([FromQuery] TimeListFilter request, CancellationToken cancellationToken) =>
        OkData(await time.SearchLeaveTypesAsync(request, cancellationToken));

    [HttpGet("leave-types/{id:guid}")]
    public async Task<IActionResult> LeaveType(Guid id, CancellationToken cancellationToken) =>
        OkData(await time.GetLeaveTypeAsync(id, cancellationToken));

    [HttpPost("leave-types")]
    public async Task<IActionResult> CreateLeaveType([FromBody] SaveLeaveTypeDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveLeaveTypeAsync(null, dto, cancellationToken), "Leave type saved.");

    [HttpPut("leave-types/{id:guid}")]
    public async Task<IActionResult> UpdateLeaveType(Guid id, [FromBody] SaveLeaveTypeDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SaveLeaveTypeAsync(id, dto, cancellationToken), "Leave type saved.");

    [HttpDelete("leave-types/{id:guid}")]
    public async Task<IActionResult> DeleteLeaveType(Guid id, CancellationToken cancellationToken)
    {
        await time.DeleteLeaveTypeAsync(id, cancellationToken);
        return OkData(true, "Leave type deleted.");
    }

    [HttpGet("leave-policies/filter")]
    public async Task<IActionResult> Policies([FromQuery] TimeListFilter request, CancellationToken cancellationToken) =>
        OkData(await time.SearchPoliciesAsync(request, cancellationToken));

    [HttpGet("leave-policies/{id:guid}")]
    public async Task<IActionResult> Policy(Guid id, CancellationToken cancellationToken) =>
        OkData(await time.GetPolicyAsync(id, cancellationToken));

    [HttpPost("leave-policies")]
    public async Task<IActionResult> CreatePolicy([FromBody] SavePolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SavePolicyAsync(null, dto, cancellationToken), "Policy saved.");

    [HttpPut("leave-policies/{id:guid}")]
    public async Task<IActionResult> UpdatePolicy(Guid id, [FromBody] SavePolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await time.SavePolicyAsync(id, dto, cancellationToken), "Policy saved.");

    [HttpDelete("leave-policies/{id:guid}")]
    public async Task<IActionResult> DeletePolicy(Guid id, CancellationToken cancellationToken)
    {
        await time.DeletePolicyAsync(id, cancellationToken);
        return OkData(true, "Policy deleted.");
    }

    [HttpPost("leave-policies/{id:guid}/assignments")]
    public async Task<IActionResult> AddPolicyAssignment(Guid id, [FromBody] SavePolicyAssignmentDto dto, CancellationToken cancellationToken) =>
        OkData(await time.AddPolicyAssignmentAsync(id, dto, cancellationToken), "Policy assigned.");

    [HttpDelete("policy-assignments/{id:guid}")]
    public async Task<IActionResult> DeletePolicyAssignment(Guid id, CancellationToken cancellationToken)
    {
        await time.DeletePolicyAssignmentAsync(id, cancellationToken);
        return OkData(true, "Assignment removed.");
    }

    [HttpPost("leave-policies/sync")]
    public async Task<IActionResult> Sync([FromQuery] int year, CancellationToken cancellationToken) =>
        OkData(await time.SyncBalancesAsync(year, cancellationToken));

    [HttpGet("attendance-request-policies/filter")]
    public async Task<IActionResult> AttendanceRequestPolicies(
        [FromQuery] AttendanceRequestPolicyListFilter request,
        CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.SearchAsync(request, cancellationToken));

    [HttpGet("attendance-request-policies/{id:guid}")]
    public async Task<IActionResult> AttendanceRequestPolicy(Guid id, CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.GetAsync(id, cancellationToken));

    [HttpPost("attendance-request-policies")]
    public async Task<IActionResult> CreateAttendanceRequestPolicy(
        [FromBody] SaveAttendanceRequestPolicyDto dto,
        CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.SaveAsync(null, dto, cancellationToken), "Policy saved.");

    [HttpPut("attendance-request-policies/{id:guid}")]
    public async Task<IActionResult> UpdateAttendanceRequestPolicy(
        Guid id,
        [FromBody] SaveAttendanceRequestPolicyDto dto,
        CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.SaveAsync(id, dto, cancellationToken), "Policy saved.");

    [HttpDelete("attendance-request-policies/{id:guid}")]
    public async Task<IActionResult> DeleteAttendanceRequestPolicy(Guid id, CancellationToken cancellationToken)
    {
        await attendanceRequestPolicies.DeleteAsync(id, cancellationToken);
        return OkData(true, "Policy deleted.");
    }

    [HttpPost("attendance-request-policies/{id:guid}/duplicate")]
    public async Task<IActionResult> DuplicateAttendanceRequestPolicy(Guid id, CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.DuplicateAsync(id, cancellationToken), "Policy duplicated.");

    [HttpPost("attendance-request-policies/{id:guid}/assignments")]
    public async Task<IActionResult> AddAttendanceRequestPolicyAssignment(
        Guid id,
        [FromBody] SaveAttendanceRequestPolicyAssignmentDto dto,
        CancellationToken cancellationToken) =>
        OkData(await attendanceRequestPolicies.AddAssignmentAsync(id, dto, cancellationToken), "Policy assigned.");

    [HttpDelete("attendance-request-policy-assignments/{id:guid}")]
    public async Task<IActionResult> DeleteAttendanceRequestPolicyAssignment(Guid id, CancellationToken cancellationToken)
    {
        await attendanceRequestPolicies.DeleteAssignmentAsync(id, cancellationToken);
        return OkData(true, "Assignment removed.");
    }

    [HttpGet("break-configurations")]
    public async Task<IActionResult> BreakConfigurations([FromQuery] Guid? shiftId, CancellationToken cancellationToken) =>
        OkData(await breaks.ListConfigurationsAsync(shiftId, cancellationToken));

    [HttpGet("break-configurations/{id:guid}")]
    public async Task<IActionResult> BreakConfiguration(Guid id, CancellationToken cancellationToken) =>
        OkData(await breaks.GetConfigurationAsync(id, cancellationToken));

    [HttpPost("break-configurations")]
    public async Task<IActionResult> CreateBreakConfiguration([FromBody] SaveBreakConfigurationDto dto, CancellationToken cancellationToken) =>
        OkData(await breaks.SaveConfigurationAsync(null, dto, cancellationToken), "Break configuration saved.");

    [HttpPut("break-configurations/{id:guid}")]
    public async Task<IActionResult> UpdateBreakConfiguration(Guid id, [FromBody] SaveBreakConfigurationDto dto, CancellationToken cancellationToken) =>
        OkData(await breaks.SaveConfigurationAsync(id, dto, cancellationToken), "Break configuration saved.");

    [HttpPatch("break-configurations/{id:guid}/status")]
    public async Task<IActionResult> BreakConfigurationStatus(Guid id, [FromBody] BreakStatusDto dto, CancellationToken cancellationToken)
    {
        await breaks.SetStatusAsync(id, dto.IsActive, cancellationToken);
        return OkData(true, dto.IsActive ? "Break activated." : "Break deactivated.");
    }

    [HttpDelete("break-configurations/{id:guid}")]
    public async Task<IActionResult> DeleteBreakConfiguration(Guid id, CancellationToken cancellationToken)
    {
        await breaks.DeleteConfigurationAsync(id, cancellationToken);
        return OkData(true, "Break configuration deleted.");
    }

    [HttpPost("break-configurations/copy")]
    public async Task<IActionResult> CopyBreakConfigurations([FromBody] CopyBreakConfigurationDto dto, CancellationToken cancellationToken) =>
        OkData(await breaks.CopyToShiftAsync(dto, cancellationToken), "Break configuration copied.");

    [HttpPost("break-configurations/seed-defaults")]
    public async Task<IActionResult> SeedBreakDefaults([FromQuery] Guid shiftId, CancellationToken cancellationToken) =>
        OkData(await breaks.SeedDefaultsAsync(shiftId, cancellationToken), "Default breaks created.");
}
