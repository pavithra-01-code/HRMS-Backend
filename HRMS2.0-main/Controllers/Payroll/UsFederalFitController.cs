#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax.Us;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// US Federal Income Tax withholding (FIT) + Form W-4 UAT APIs.
/// Preview/sandbox only — does not post payroll, FICA, FUTA, or mutate YTD.
/// Payroll adapter remains inactive.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-tax/us")]
public sealed class UsFederalFitController(
    IUsFederalFitEngine engine,
    ICurrentUserService currentUser) : ApiControllerBase
{
    [HttpGet("source")]
    public async Task<IActionResult> Source(CancellationToken cancellationToken) =>
        OkData(await engine.GetSourceInfoAsync(cancellationToken));

    [HttpPost("tables/seed-2026")]
    public async Task<IActionResult> Seed2026(CancellationToken cancellationToken)
    {
        try { return OkData(await engine.SeedOfficial2026DraftAsync(cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("tables")]
    public async Task<IActionResult> ListTables([FromQuery] int? taxYear, CancellationToken cancellationToken) =>
        OkData(await engine.ListTableSetsAsync(taxYear, cancellationToken));

    [HttpGet("tables/{publicId:guid}")]
    public async Task<IActionResult> GetTable(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await engine.GetTableSetAsync(publicId, cancellationToken);
        return row is null ? Fail("Table set not found.") : OkData(row);
    }

    [HttpPost("tables/{publicId:guid}/approve-uat")]
    public async Task<IActionResult> ApproveUat(Guid publicId, CancellationToken cancellationToken)
    {
        try
        {
            await engine.ApproveTableSetForUatAsync(publicId, cancellationToken);
            return OkData(new { approvedForUat = true, publicId });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("w4")]
    public async Task<IActionResult> UpsertW4([FromBody] EmployeeFormW4Upsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertW4Async(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("w4/{publicId:guid}/submit")]
    public async Task<IActionResult> SubmitW4(Guid publicId, [FromBody] EmployeeFormW4SubmitRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.SubmitW4Async(publicId, request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("w4")]
    public async Task<IActionResult> ListW4([FromQuery] long employeeId, [FromQuery] int? taxYear, CancellationToken cancellationToken) =>
        OkData(await engine.ListW4Async(employeeId, taxYear, cancellationToken));

    [HttpGet("w4/{publicId:guid}")]
    public async Task<IActionResult> GetW4(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await engine.GetW4Async(publicId, cancellationToken);
        return row is null ? Fail("W-4 not found.") : OkData(row);
    }

    [HttpGet("earning-treatments")]
    public async Task<IActionResult> ListTreatments(CancellationToken cancellationToken) =>
        OkData(await engine.ListTreatmentsAsync(cancellationToken));

    [HttpPut("earning-treatments")]
    public async Task<IActionResult> UpsertTreatments([FromBody] List<UsFitEarningTreatmentUpsert> items, CancellationToken cancellationToken)
    {
        try
        {
            await engine.UpsertTreatmentsAsync(items, cancellationToken);
            return OkData(new { saved = items.Count });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] UsFitPreviewRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await engine.PreviewAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }
}
