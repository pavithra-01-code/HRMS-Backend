#nullable enable
using Hrms.Controllers.Base;
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Controllers.Payroll;

/// <summary>Global Tax V2 configuration + sandbox APIs. Does not mutate India TDS V1 or live payroll.</summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-tax")]
public sealed class GlobalTaxController(
    ICompanyTaxRouteResolver routeResolver,
    IGlobalPayrollTaxEngine taxEngine,
    IGlobalTaxConfigurationService configuration,
    ICurrentUserService currentUser,
    HrmsDbContext db) : ApiControllerBase
{
    [HttpGet("route")]
    public async Task<IActionResult> GetRoute([FromQuery] DateOnly? asOf, [FromQuery] string? countryCode, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Company context is required.");
        var decision = await routeResolver.ResolveAsync(companyId, asOf ?? DateOnly.FromDateTime(DateTime.UtcNow), countryCode, cancellationToken);
        return OkData(decision);
    }

    [HttpGet("programs")]
    public async Task<IActionResult> Programs([FromQuery] string? countryCode, CancellationToken cancellationToken)
    {
        try
        {
            var query = db.GlobalTaxPrograms.AsNoTracking().Where(row => !row.IsDeleted);
            if (!string.IsNullOrWhiteSpace(countryCode))
                query = query.Where(row => row.CountryCode == countryCode);
            var rows = await query
                .OrderBy(row => row.CountryCode).ThenBy(row => row.ProgramCode)
                .Select(row => new
                {
                    row.PublicId,
                    row.CountryCode,
                    row.ProgramCode,
                    row.Name,
                    row.ProgramKind,
                    row.StrategyCode,
                    row.IsImplemented,
                    row.IsActive,
                    row.SourceUrl,
                    row.LegalReference
                })
                .ToListAsync(cancellationToken);
            return OkData(rows);
        }
        catch (Exception ex)
        {
            return OkData(Array.Empty<object>(), $"Global tax catalog unavailable until additive schema is applied: {ex.GetType().Name}");
        }
    }

    [HttpGet("countries")]
    public async Task<IActionResult> Countries(CancellationToken cancellationToken) =>
        OkData(await configuration.ListCountriesAsync(cancellationToken));

    [HttpGet("jurisdictions")]
    public async Task<IActionResult> Jurisdictions([FromQuery] string? countryCode, CancellationToken cancellationToken) =>
        OkData(await configuration.ListJurisdictionsAsync(countryCode, cancellationToken));

    [HttpPost("jurisdictions")]
    public async Task<IActionResult> UpsertJurisdiction([FromBody] UpsertJurisdictionRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.UpsertJurisdictionAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("periods")]
    public async Task<IActionResult> Periods([FromQuery] string? countryCode, CancellationToken cancellationToken) =>
        OkData(await configuration.ListPeriodsAsync(countryCode, cancellationToken));

    [HttpPost("periods")]
    public async Task<IActionResult> UpsertPeriod([FromBody] UpsertPeriodRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.UpsertPeriodAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("frameworks")]
    public async Task<IActionResult> Frameworks([FromQuery] string? countryCode, CancellationToken cancellationToken) =>
        OkData(await configuration.ListFrameworksAsync(countryCode, cancellationToken));

    [HttpPost("frameworks")]
    public async Task<IActionResult> UpsertFramework([FromBody] UpsertFrameworkRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.UpsertFrameworkAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("sources")]
    public async Task<IActionResult> Sources([FromQuery] string? countryCode, CancellationToken cancellationToken) =>
        OkData(await configuration.ListSourcesAsync(countryCode, cancellationToken));

    [HttpPost("sources")]
    public async Task<IActionResult> UpsertSource([FromBody] UpsertSourceReferenceRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.UpsertSourceAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("rulesets")]
    public async Task<IActionResult> RuleSets(CancellationToken cancellationToken) =>
        OkData(await configuration.ListRuleSetsAsync(cancellationToken));

    [HttpPost("rulesets")]
    public async Task<IActionResult> CreateRuleSet([FromBody] CreateRuleSetRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.CreateRuleSetAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("rulesets/{ruleSetPublicId:guid}/versions")]
    public async Task<IActionResult> ListVersions(Guid ruleSetPublicId, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.ListVersionsAsync(ruleSetPublicId, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("versions/{versionPublicId:guid}")]
    public async Task<IActionResult> GetVersion(Guid versionPublicId, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.GetVersionAsync(versionPublicId, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPut("versions/{versionPublicId:guid}/brackets")]
    public async Task<IActionResult> ReplaceBrackets(Guid versionPublicId, [FromBody] ReplaceBracketsRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.ReplaceBracketsAsync(versionPublicId, request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/clone")]
    public async Task<IActionResult> CloneVersion(Guid versionPublicId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.CreateNewVersionAsync(versionPublicId, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/validate")]
    public async Task<IActionResult> ValidateVersion(Guid versionPublicId, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.ValidateVersionAsync(versionPublicId, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/submit")]
    public async Task<IActionResult> Submit(Guid versionPublicId, [FromBody] WorkflowActionRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.SubmitAsync(versionPublicId, request ?? new WorkflowActionRequest(), userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid versionPublicId, [FromBody] WorkflowActionRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.ApproveAsync(versionPublicId, request ?? new WorkflowActionRequest(), userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/reject")]
    public async Task<IActionResult> Reject(Guid versionPublicId, [FromBody] WorkflowActionRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.RejectAsync(versionPublicId, request ?? new WorkflowActionRequest(), userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("versions/{versionPublicId:guid}/activate")]
    public async Task<IActionResult> Activate(Guid versionPublicId, [FromBody] WorkflowActionRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.ActivateAsync(versionPublicId, request ?? new WorkflowActionRequest(), userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("versions/compare")]
    public async Task<IActionResult> Compare([FromQuery] Guid left, [FromQuery] Guid right, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.CompareVersionsAsync(left, right, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("earning-treatments")]
    public async Task<IActionResult> EarningTreatments([FromQuery] string countryCode, [FromQuery] string programCode, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.ListEarningTreatmentsAsync(countryCode, programCode, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPut("earning-treatments")]
    public async Task<IActionResult> ReplaceEarningTreatments([FromBody] ReplaceEarningTreatmentsRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.ReplaceEarningTreatmentsAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("registrations")]
    public async Task<IActionResult> Registrations(CancellationToken cancellationToken) =>
        OkData(await configuration.ListRegistrationsAsync(cancellationToken));

    [HttpPost("registrations")]
    public async Task<IActionResult> UpsertRegistration([FromBody] UpsertCompanyRegistrationRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.UpsertRegistrationAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("company-configs")]
    public async Task<IActionResult> CompanyConfigs(CancellationToken cancellationToken) =>
        OkData(await configuration.ListCompanyConfigsAsync(cancellationToken));

    [HttpPost("company-configs/adopt")]
    public async Task<IActionResult> AdoptConfig([FromBody] AdoptCompanyConfigRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await configuration.AdoptConfigurationAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("audit")]
    public async Task<IActionResult> Audit([FromQuery] Guid? subjectPublicId, CancellationToken cancellationToken) =>
        OkData(await configuration.ListAuditAsync(subjectPublicId, cancellationToken));

    /// <summary>Configuration sandbox using draft/saved brackets only. Never posts payroll.</summary>
    [HttpPost("config-sandbox")]
    public async Task<IActionResult> ConfigSandbox([FromBody] SandboxRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await configuration.RunSandboxAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    /// <summary>Engine simulate — blocked for IndiaTdsV1 companies. Prefer config-sandbox for Stage 1.</summary>
    [HttpPost("simulate")]
    public async Task<IActionResult> Simulate([FromBody] GlobalTaxSimulateRequest request, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Company context is required.");
        var asOf = request.PeriodStart == default ? DateOnly.FromDateTime(DateTime.UtcNow) : request.PeriodStart;
        var route = await routeResolver.ResolveAsync(companyId, asOf, request.CountryCode, cancellationToken);
        if (route.UsesLegacyIndiaTds)
        {
            return OkData(new
            {
                route,
                results = Array.Empty<object>(),
                message = "Company is on India TDS V1. Simulation of GlobalTaxV2 is blocked to protect live withholding. Use /config-sandbox for draft bracket validation instead."
            });
        }

        var context = new PayrollTaxContext(
            companyId,
            request.EmployeeId,
            route.CountryCode,
            request.LegalEntityCode,
            request.CurrencyCode ?? "INR",
            asOf,
            request.PeriodEnd == default ? asOf.AddMonths(1).AddDays(-1) : request.PeriodEnd,
            request.PayrollFrequency ?? "Monthly",
            route.TaxPeriodCode,
            route.EngineVersion,
            route.LegalFrameworkVersion,
            route.RuleSetRevision,
            request.ComponentAmounts ?? new Dictionary<string, decimal>(),
            request.ComponentTaxTreatment ?? new Dictionary<string, string>(),
            request.ApprovedDeduction,
            request.TaxRegime,
            request.YtdTaxableCommitted,
            request.YtdWithheldCommitted,
            request.PreviousEmployerIncome,
            request.PreviousEmployerTax,
            IsPreview: true);

        var results = await taxEngine.CalculateAsync(context, cancellationToken);
        return OkData(new { route, results });
    }
}

public sealed class GlobalTaxSimulateRequest
{
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string? CountryCode { get; set; }
    public string? LegalEntityCode { get; set; }
    public string? CurrencyCode { get; set; }
    public string? PayrollFrequency { get; set; }
    public long EmployeeId { get; set; }
    public Dictionary<string, decimal>? ComponentAmounts { get; set; }
    public Dictionary<string, string>? ComponentTaxTreatment { get; set; }
    public decimal? ApprovedDeduction { get; set; }
    public string? TaxRegime { get; set; }
    public decimal YtdTaxableCommitted { get; set; }
    public decimal YtdWithheldCommitted { get; set; }
    public decimal PreviousEmployerIncome { get; set; }
    public decimal PreviousEmployerTax { get; set; }
}
