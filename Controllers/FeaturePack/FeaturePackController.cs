using Hrms.Controllers.Base;
using Hrms.Services.Implementation.FeaturePack;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.FeaturePack;

[Authorize]
[Route("api/v{version:apiVersion}/feature-pack")]
public sealed class FeaturePackController(IFeaturePackService features) : ApiControllerBase
{
    [HttpGet("attendance-submission")]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) =>
        OkData(await features.GetSettingsAsync(cancellationToken));

    [HttpPut("attendance-submission/{requestType}")]
    public async Task<IActionResult> SaveSetting(string requestType, [FromBody] AttendanceSettingWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await features.SaveSettingAsync(requestType, dto, cancellationToken), "Attendance submission saved.");

    [HttpGet("vendor-punches")]
    public async Task<IActionResult> VendorPunches(CancellationToken cancellationToken) =>
        OkData(await features.RecentVendorPunchesAsync(cancellationToken));

    [HttpPost("vendor-punches")]
    public async Task<IActionResult> QueueVendor([FromBody] List<VendorPunchLineDto> lines, CancellationToken cancellationToken) =>
        OkData(await features.QueueVendorPunchesAsync(lines, cancellationToken));

    [HttpGet("screenings/{invitationId:guid}")]
    public async Task<IActionResult> Screenings(Guid invitationId, CancellationToken cancellationToken) =>
        OkData(await features.ListScreeningsAsync(invitationId, cancellationToken));

    [HttpPost("screenings/{invitationId:guid}")]
    public async Task<IActionResult> RunScreening(Guid invitationId, [FromBody] ScreeningWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await features.RunScreeningAsync(invitationId, dto, cancellationToken), "Screening saved.");

    [HttpGet("workforce-operations")]
    public async Task<IActionResult> Operations(CancellationToken cancellationToken) =>
        OkData(await features.ListOperationsAsync(cancellationToken));

    [HttpPost("workforce-operations")]
    public async Task<IActionResult> SaveOperation([FromBody] WorkforceWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await features.SaveOperationAsync(dto, cancellationToken), "Workforce operation saved.");

    [HttpPost("workforce-operations/{id:guid}/{status}")]
    public async Task<IActionResult> Decide(Guid id, string status, CancellationToken cancellationToken) =>
        OkData(await features.DecideOperationAsync(id, status, cancellationToken), "Workforce operation updated.");

    [HttpGet("leave-balances/export")]
    public async Task<IActionResult> ExportBalances([FromQuery] int year, CancellationToken cancellationToken)
    {
        var csv = await features.ExportBalancesCsvAsync(year == 0 ? DateTime.Today.Year : year, cancellationToken);
        return File(global::System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", $"leave-balances-{year}.csv");
    }

    [HttpPost("leave-balances/import")]
    public async Task<IActionResult> ImportBalances([FromBody] CsvBody body, CancellationToken cancellationToken) =>
        OkData(await features.ImportBalancesCsvAsync(body.Csv ?? "", body.Year, cancellationToken));

    public sealed record CsvBody(string? Csv, int Year);
}
