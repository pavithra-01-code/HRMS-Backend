#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax.India;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// India Salary Tax V2 preview, declarations, elections and shadow comparison.
/// Does not mutate India TDS V1, payroll releases or payslips.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-tax/india")]
public sealed class IndiaGlobalTaxController(
    IIndiaSalaryTaxEngine engine,
    ICurrentUserService currentUser) : ApiControllerBase
{
    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] IndiaTaxPreviewRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await engine.PreviewAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("shadow-compare")]
    public async Task<IActionResult> ShadowCompare([FromBody] IndiaShadowCompareRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await engine.ShadowCompareAsync(request, currentUser.UserId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("shadow")]
    public async Task<IActionResult> ListShadow([FromQuery] long? employeeId, CancellationToken cancellationToken) =>
        OkData(await engine.ListShadowAsync(employeeId, cancellationToken));

    [HttpGet("rulesets/{versionPublicId:guid}/config")]
    public async Task<IActionResult> LoadConfig(Guid versionPublicId, CancellationToken cancellationToken)
    {
        try
        {
            var companyId = currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
            return OkData(await engine.LoadRuleSetConfigAsync(versionPublicId, companyId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPut("rulesets/{versionPublicId:guid}/statutory-parameters")]
    public async Task<IActionResult> UpsertStatutory(Guid versionPublicId, [FromBody] List<IndiaRegimeStatutoryUpsert> regimes, CancellationToken cancellationToken)
    {
        try
        {
            var companyId = currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
            await engine.UpsertStatutoryParametersAsync(versionPublicId, companyId, regimes, cancellationToken);
            return OkData(new { saved = regimes.Count });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPut("rulesets/{versionPublicId:guid}/deduction-categories")]
    public async Task<IActionResult> UpsertCategories(Guid versionPublicId, [FromBody] List<IndiaDeductionCategoryUpsert> categories, CancellationToken cancellationToken)
    {
        try
        {
            var companyId = currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
            await engine.ReplaceDeductionCategoriesAsync(versionPublicId, companyId, categories, cancellationToken);
            return OkData(new { saved = categories.Count });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("elections")]
    public async Task<IActionResult> UpsertElection([FromBody] EmployeeTaxElectionUpsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertElectionAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("declarations")]
    public async Task<IActionResult> UpsertDeclaration([FromBody] EmployeeTaxDeclarationUpsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertDeclarationAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("declarations/{declarationPublicId:guid}/review")]
    public async Task<IActionResult> ReviewDeclaration(Guid declarationPublicId, [FromBody] ReviewDeclarationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.ReviewDeclarationAsync(declarationPublicId, request.Approve, request.Notes, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("previous-employer")]
    public async Task<IActionResult> PreviousEmployer([FromBody] EmployeePreviousEmployerUpsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertPreviousEmployerAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("legal-period")]
    public IActionResult LegalPeriod([FromQuery] DateOnly? asOf)
    {
        var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return OkData(new
        {
            paymentDate = date,
            taxPeriodCode = IndiaTaxLegalPeriod.ResolveTaxPeriodCode(date),
            legalFrameworkCode = IndiaTaxLegalPeriod.ResolveLegalFramework(date),
            withholdingSection = IndiaTaxLegalPeriod.ResolveWithholdingSection(date),
            act2025InForceFrom = IndiaTaxLegalPeriod.Act2025InForceFrom,
            note = "Employer withholding for payments on/after 1 Apr 2026 uses Income-tax Act, 2025 s.392(1). Live payroll remains on IndiaTdsV1 until authorized migration."
        });
    }
}

public sealed class ReviewDeclarationRequest
{
    public bool Approve { get; set; }
    public string? Notes { get; set; }
}
