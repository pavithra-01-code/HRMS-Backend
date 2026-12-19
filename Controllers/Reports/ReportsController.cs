using Hrms.Controllers.Base;
using Hrms.Models.Reports;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Reports;

[Authorize]
[Route("api/v{version:apiVersion}/reports")]
public sealed class ReportsController(IReportsService reports) : ApiControllerBase
{
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken) =>
        OkData(await reports.OverviewAsync(cancellationToken));

    [HttpPost("filings/{filingId:guid}/file")]
    public async Task<IActionResult> File(Guid filingId, [FromBody] FileFilingRequestDto dto, CancellationToken cancellationToken) =>
        OkData(await reports.FileAsync(filingId, dto, cancellationToken), "Filing recorded.");

    [HttpGet("library/{reportKey}/run")]
    public async Task<IActionResult> RunLibrary(string reportKey, CancellationToken cancellationToken) =>
        OkData(await reports.RunLibraryAsync(reportKey, cancellationToken));

    [HttpGet("builder/sources")]
    public async Task<IActionResult> BuilderSources(CancellationToken cancellationToken) =>
        OkData(await reports.BuilderSourcesAsync(cancellationToken));

    [HttpPost("builder/preview")]
    public async Task<IActionResult> BuilderPreview([FromBody] BuilderConfigDto config, CancellationToken cancellationToken) =>
        OkData(await reports.PreviewBuilderAsync(config, cancellationToken));

    [HttpPost("builder/run")]
    public async Task<IActionResult> BuilderRun([FromBody] BuilderConfigDto config, CancellationToken cancellationToken) =>
        OkData(await reports.RunBuilderAsync(config, cancellationToken));

    [HttpGet("custom")]
    public async Task<IActionResult> CustomReports(CancellationToken cancellationToken) =>
        OkData(await reports.CustomReportsAsync(cancellationToken));

    [HttpPost("custom")]
    public async Task<IActionResult> SaveCustom([FromBody] SaveCustomReportDto dto, CancellationToken cancellationToken) =>
        OkData(await reports.SaveCustomReportAsync(dto, cancellationToken), "Report saved.");

    [HttpDelete("custom/{reportId:guid}")]
    public async Task<IActionResult> DeleteCustom(Guid reportId, CancellationToken cancellationToken)
    {
        await reports.DeleteCustomReportAsync(reportId, cancellationToken);
        return OkData(true, "Report deleted.");
    }

    [HttpPost("custom/{reportId:guid}/run")]
    public async Task<IActionResult> RunCustom(Guid reportId, CancellationToken cancellationToken) =>
        OkData(await reports.RunCustomReportAsync(reportId, cancellationToken));
}
