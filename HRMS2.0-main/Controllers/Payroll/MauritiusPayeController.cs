#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Mauritius PAYE + EDF + Fair Share UAT APIs.
/// Preview/sandbox only — does not post payroll, CSG, NSF, or mutate YTD.
/// Payroll adapter remains inactive.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-tax/mauritius")]
public sealed class MauritiusPayeController(
    IMauritiusPayeEngine engine,
    ICurrentUserService currentUser) : ApiControllerBase
{
    [HttpGet("source")]
    public async Task<IActionResult> Source(CancellationToken cancellationToken) =>
        OkData(await engine.GetSourceInfoAsync(cancellationToken));

    [HttpPost("rules/seed-2026-27")]
    public async Task<IActionResult> Seed202627(CancellationToken cancellationToken)
    {
        try { return OkData(await engine.SeedOfficial202627DraftAsync(cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("rules")]
    public async Task<IActionResult> ListRules([FromQuery] string? incomeYearCode, CancellationToken cancellationToken) =>
        OkData(await engine.ListRuleConfigsAsync(incomeYearCode, cancellationToken));

    [HttpPost("rules/{publicId:guid}/approve-uat")]
    public async Task<IActionResult> ApproveUat(Guid publicId, CancellationToken cancellationToken)
    {
        try
        {
            await engine.ApproveRuleConfigForUatAsync(publicId, cancellationToken);
            return OkData(new { approvedForUat = true, publicId });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("edf")]
    public async Task<IActionResult> UpsertEdf([FromBody] MauritiusEdfUpsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertEdfAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("edf/{publicId:guid}/submit")]
    public async Task<IActionResult> SubmitEdf(Guid publicId, [FromBody] MauritiusEdfSubmitBody body, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.SubmitEdfAsync(publicId, body.EmployeeCertified, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("edf")]
    public async Task<IActionResult> ListEdf([FromQuery] long employeeId, [FromQuery] string? incomeYearCode, CancellationToken cancellationToken) =>
        OkData(await engine.ListEdfAsync(employeeId, incomeYearCode, cancellationToken));

    [HttpGet("earning-treatments")]
    public async Task<IActionResult> ListTreatments(CancellationToken cancellationToken) =>
        OkData(await engine.ListTreatmentsAsync(cancellationToken));

    [HttpPut("earning-treatments")]
    public async Task<IActionResult> UpsertTreatments([FromBody] List<MauritiusTreatmentUpsert> items, CancellationToken cancellationToken)
    {
        try
        {
            await engine.UpsertTreatmentsAsync(items, cancellationToken);
            return OkData(new { saved = items.Count });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] MauritiusPayePreviewRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await engine.PreviewAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("return-preview")]
    public async Task<IActionResult> ReturnPreview([FromBody] MauritiusReturnPreviewRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await engine.PreviewMonthlyReturnAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }
}

public sealed class MauritiusEdfSubmitBody
{
    public bool EmployeeCertified { get; set; }
}
