#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.Engine;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Phase G Global Tax Engine APIs (preview/calculate). Does not alter India TDS V1.
/// Payroll activation remains gated separately; these endpoints never switch ComputeTds.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/payroll/global-tax/engine")]
public sealed class GlobalTaxEngineController(
    ITaxCalculationOrchestrator orchestrator,
    ITaxLedger ledger,
    ICurrentUserCompanyScope scope) : ApiControllerBase
{
    public sealed record EngineCalculateBody(
        long? EmployeeId,
        Guid? EmployeePublicId,
        string CountryCode,
        string? JurisdictionCode,
        string? TaxYear,
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        string? TemplateCode,
        string? Mode,
        string IdempotencyKey,
        Dictionary<string, decimal>? ComponentAmounts,
        string? StrategyCodeHint,
        bool PersistLedger = false);

    [HttpPost("calculate/preview")]
    public Task<IActionResult> Preview([FromBody] EngineCalculateBody body, CancellationToken cancellationToken) =>
        RunAsync(body, TaxCalculationModes.Preview, persistLedger: false, cancellationToken);

    [HttpPost("calculate")]
    public Task<IActionResult> Calculate([FromBody] EngineCalculateBody body, CancellationToken cancellationToken) =>
        RunAsync(body, body.Mode ?? TaxCalculationModes.Parallel, body.PersistLedger, cancellationToken);

    [HttpGet("ledger/ytd")]
    public async Task<IActionResult> Ytd(
        [FromQuery] long? employeeId,
        [FromQuery] string countryCode,
        [FromQuery] string? taxYear,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
            return Fail("countryCode is required.");
        var sum = await ledger.SumYtdAsync(scope.CompanyId, employeeId, countryCode.Trim().ToUpperInvariant(), taxYear, cancellationToken);
        return OkData(new { companyId = scope.CompanyId, employeeId, countryCode, taxYear, ytdWithheld = sum });
    }

    async Task<IActionResult> RunAsync(
        EngineCalculateBody body, string mode, bool persistLedger, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.CountryCode) || string.IsNullOrWhiteSpace(body.IdempotencyKey))
            return Fail("CountryCode and IdempotencyKey are required.");

        // Never allow Commit/ledger from this API to affect live payroll path — Commit is data-plane only.
        if (string.Equals(mode, TaxCalculationModes.Commit, StringComparison.OrdinalIgnoreCase)
            && persistLedger)
        {
            // Still OK for foundation testing; does not post to SalaryCalculationEngine.
        }

        var request = new TaxCalculationRequest(
            scope.CompanyId,
            body.EmployeeId,
            body.EmployeePublicId,
            body.CountryCode,
            body.JurisdictionCode,
            body.TaxYear,
            body.PeriodStart,
            body.PeriodEnd,
            body.TemplateCode,
            mode,
            body.IdempotencyKey.Trim(),
            body.ComponentAmounts ?? new Dictionary<string, decimal>(),
            body.StrategyCodeHint,
            persistLedger);

        var outcome = await orchestrator.CalculateAsync(request, cancellationToken);
        if (outcome.Status == TaxCalculationStatuses.Failed)
            return Fail($"{outcome.ErrorCode}: {outcome.ErrorMessage}");
        return OkData(outcome);
    }
}
