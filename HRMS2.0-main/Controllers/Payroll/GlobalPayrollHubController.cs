#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Global Payroll Configuration Hub APIs. Independent of India V1 payroll-ops endpoints.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-payroll")]
public sealed class GlobalPayrollHubController(
    IGlobalPayrollHubService hub,
    IGlobalPayrollCountryPackService countryPacks,
    IGlobalPayrollConfigurationTemplateService templates,
    IGlobalPayrollConfigurationProfileService configurationProfiles,
    IGlobalPayrollComponentService components,
    IGlobalPayrollFormulaService formulas,
    IGlobalPayrollStatutoryRuleService statutoryRules,
    IGlobalPayrollPolicyService payrollPolicies,
    IGlobalPayrollSalaryStructureService salaryStructures,
    IGlobalPayrollEmployeePayrollSetupService employeePayrollSetup,
    IGlobalPayrollPaymentRevealService paymentReveal,
    IGlobalPayrollCalculationSettingsService calculationSettings,
    IGlobalPayrollPayslipTemplateService payslipTemplates,
    IGlobalPayrollTimeMastersMappingService timeMastersMapping,
    IGlobalPayrollRunService payrollRuns,
    IGlobalPayrollPayslipService payslips,
    IGlobalPayrollReportService reports,
    IGlobalPayrollDemoPackageService demoPackages,
    IGlobalPayrollIndiaConfigurationMapper indiaConfigurationMapper,
    IGlobalPayrollUaeConfigurationMapper uaeConfigurationMapper) : ApiControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) =>
        OkData(await hub.GetDashboardAsync(cancellationToken));

    [HttpGet("organizations/summary")]
    public async Task<IActionResult> OrganizationSummary(CancellationToken cancellationToken) =>
        OkData(await hub.GetOrganizationDashboardAsync(cancellationToken));

    [HttpGet("organizations")]
    public async Task<IActionResult> Organizations(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? countryCode,
        CancellationToken cancellationToken) =>
        OkData(await hub.ListOrganizationsAsync(search, status, countryCode, cancellationToken));

    [HttpGet("organizations/{id:guid}")]
    public async Task<IActionResult> Organization(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.GetOrganizationAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("organizations/{id:guid}/summary")]
    public async Task<IActionResult> OrganizationDetailSummary(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var detail = await hub.GetOrganizationAsync(id, cancellationToken);
            return OkData(new
            {
                detail.Id,
                detail.LegalEntityCount,
                detail.CountriesCovered,
                detail.DefaultCurrencyCode,
                detail.ConfiguredSectionCount,
                detail.PendingSectionCount,
                detail.PercentComplete,
                detail.ReadinessMessage,
            });
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("organizations/{id:guid}/legal-entities")]
    public async Task<IActionResult> OrganizationLegalEntities(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.ListOrganizationLegalEntitiesAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("organizations")]
    public async Task<IActionResult> CreateOrganization(
        [FromBody] SaveGlobalPayrollOrganizationDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.SaveOrganizationAsync(dto, cancellationToken), "Organization created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("organizations/{id:guid}")]
    public async Task<IActionResult> UpdateOrganization(
        Guid id,
        [FromBody] SaveGlobalPayrollOrganizationDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await hub.SaveOrganizationAsync(dto, cancellationToken), "Organization updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("legal-entities")]
    public async Task<IActionResult> LegalEntities(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? configurationStatus,
        CancellationToken cancellationToken) =>
        OkData(await hub.ListLegalEntitiesAsync(search, countryCode, configurationStatus, cancellationToken));

    [HttpGet("legal-entities/{id:guid}")]
    public async Task<IActionResult> LegalEntity(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.GetLegalEntityAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("legal-entities")]
    public async Task<IActionResult> CreateLegalEntity(
        [FromBody] SaveGlobalPayrollLegalEntityDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.SaveLegalEntityAsync(dto, cancellationToken), "Legal entity created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("legal-entities/{id:guid}")]
    public async Task<IActionResult> UpdateLegalEntity(
        Guid id,
        [FromBody] SaveGlobalPayrollLegalEntityDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await hub.SaveLegalEntityAsync(dto, cancellationToken), "Legal entity updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("legal-entities/{id:guid}/configuration-readiness")]
    public async Task<IActionResult> ConfigurationReadiness(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await hub.GetConfigurationReadinessAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("legal-entities/{id:guid}/configuration-summary")]
    public async Task<IActionResult> ConfigurationSummary(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var detail = await hub.GetLegalEntityAsync(id, cancellationToken);
            return OkData(detail.Readiness);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("country-packs/summary")]
    public async Task<IActionResult> CountryPackSummary(CancellationToken cancellationToken) =>
        OkData(await countryPacks.GetSummaryAsync(cancellationToken));

    [HttpGet("country-packs")]
    public async Task<IActionResult> CountryPacks(
        [FromQuery] string? search,
        [FromQuery] string? region,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await countryPacks.ListAsync(search, region, status, cancellationToken));

    [HttpGet("country-packs/{id:guid}")]
    public async Task<IActionResult> CountryPack(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs")]
    public async Task<IActionResult> CreateCountryPack(
        [FromBody] SaveGlobalPayrollCountryPackDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.SaveAsync(dto, cancellationToken), "Country pack created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpPut("country-packs/{id:guid}")]
    public async Task<IActionResult> UpdateCountryPack(
        Guid id,
        [FromBody] SaveGlobalPayrollCountryPackDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await countryPacks.SaveAsync(dto, cancellationToken), "Country pack updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("country-packs/{id:guid}/versions")]
    public async Task<IActionResult> CountryPackVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs/{id:guid}/versions")]
    public async Task<IActionResult> CreateCountryPackVersion(
        Guid id,
        [FromBody] CreateCountryPackVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("country-packs/{id:guid}/employee-field-schema")]
    public async Task<IActionResult> GetCountryPackEmployeeFieldSchema(
        Guid id,
        [FromQuery] Guid? versionId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.GetEmployeeFieldSchemaAsync(id, versionId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("country-packs/{id:guid}/employee-field-schema")]
    public async Task<IActionResult> SaveCountryPackEmployeeFieldSchema(
        Guid id,
        [FromBody] SaveCountryPackEmployeeFieldSchemaDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await countryPacks.SaveEmployeeFieldSchemaAsync(id, dto, cancellationToken),
                "Employee field schema saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs/{id:guid}/validate")]
    public async Task<IActionResult> ValidateCountryPack(
        Guid id,
        [FromBody] CountryPackLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await countryPacks.ValidateAsync(id, dto ?? new CountryPackLifecycleActionDto(), cancellationToken);
            return OkData(await countryPacks.GetAsync(id, cancellationToken), "Country pack validated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs/{id:guid}/approve")]
    public async Task<IActionResult> ApproveCountryPack(
        Guid id,
        [FromBody] CountryPackLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await countryPacks.ApproveAsync(id, dto ?? new CountryPackLifecycleActionDto(), cancellationToken);
            return OkData(await countryPacks.GetAsync(id, cancellationToken), "Country pack approved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs/{id:guid}/publish")]
    public async Task<IActionResult> PublishCountryPack(
        Guid id,
        [FromBody] CountryPackLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await countryPacks.PublishAsync(id, dto ?? new CountryPackLifecycleActionDto(), cancellationToken);
            return OkData(await countryPacks.GetAsync(id, cancellationToken), "Country pack published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("country-packs/{id:guid}/legal-entities")]
    public async Task<IActionResult> CountryPackLegalEntities(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await countryPacks.ListAssignedLegalEntitiesAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("country-packs/{id:guid}/assign")]
    public async Task<IActionResult> AssignCountryPack(
        Guid id,
        [FromBody] AssignCountryPackDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await countryPacks.AssignAsync(id, dto, cancellationToken);
            return OkData(await countryPacks.GetAsync(id, cancellationToken), "Country pack assigned.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("countries")]
    public async Task<IActionResult> Countries(CancellationToken cancellationToken) =>
        OkData(await hub.ListCountryOptionsAsync(cancellationToken));

    [HttpGet("configuration-templates/summary")]
    public async Task<IActionResult> ConfigurationTemplateSummary(CancellationToken cancellationToken) =>
        OkData(await templates.GetSummaryAsync(cancellationToken));

    [HttpGet("configuration-templates")]
    public async Task<IActionResult> ConfigurationTemplates(
        [FromQuery] string? search,
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? legalEntityId,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await templates.ListAsync(search, organizationId, legalEntityId, countryCode, status, cancellationToken));

    [HttpGet("configuration-templates/{id:guid}")]
    public async Task<IActionResult> ConfigurationTemplate(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates")]
    public async Task<IActionResult> CreateConfigurationTemplate(
        [FromBody] SaveGlobalPayrollConfigurationTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.SaveAsync(dto, cancellationToken), "Configuration template created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("configuration-templates/{id:guid}")]
    public async Task<IActionResult> UpdateConfigurationTemplate(
        Guid id,
        [FromBody] SaveGlobalPayrollConfigurationTemplateDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await templates.SaveAsync(dto, cancellationToken), "Configuration template updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/duplicate")]
    public async Task<IActionResult> DuplicateConfigurationTemplate(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.DuplicateAsync(id, cancellationToken), "Configuration template duplicated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("configuration-templates/{id:guid}/versions")]
    public async Task<IActionResult> ConfigurationTemplateVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/versions")]
    public async Task<IActionResult> CreateConfigurationTemplateVersion(
        Guid id,
        [FromBody] CreateTemplateVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("configuration-templates/{id:guid}/configuration")]
    public async Task<IActionResult> GetConfigurationTemplateConfiguration(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.GetConfigurationAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("configuration-templates/{id:guid}/configuration")]
    public async Task<IActionResult> SaveConfigurationTemplateConfiguration(
        Guid id,
        [FromBody] SaveGlobalPayrollTemplateConfigurationDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.SaveConfigurationAsync(id, dto, cancellationToken), "Template configuration saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/validate")]
    public async Task<IActionResult> ValidateConfigurationTemplate(
        Guid id,
        [FromBody] TemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            var validation = await templates.ValidateAsync(id, dto ?? new TemplateLifecycleActionDto(), cancellationToken);
            return OkData(validation, validation.Errors.Count > 0 ? "Validation completed with errors." : "Template validated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/approve")]
    public async Task<IActionResult> ApproveConfigurationTemplate(
        Guid id,
        [FromBody] TemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await templates.ApproveAsync(id, dto ?? new TemplateLifecycleActionDto(), cancellationToken);
            return OkData(await templates.GetAsync(id, cancellationToken), "Template approved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/publish")]
    public async Task<IActionResult> PublishConfigurationTemplate(
        Guid id,
        [FromBody] TemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await templates.PublishAsync(id, dto ?? new TemplateLifecycleActionDto(), cancellationToken);
            return OkData(await templates.GetAsync(id, cancellationToken), "Template published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/archive")]
    public async Task<IActionResult> ArchiveConfigurationTemplate(
        Guid id,
        [FromBody] TemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await templates.ArchiveAsync(id, dto ?? new TemplateLifecycleActionDto(), cancellationToken);
            return OkData(await templates.GetAsync(id, cancellationToken), "Template archived.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("configuration-templates/{id:guid}/assignments")]
    public async Task<IActionResult> ConfigurationTemplateAssignments(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await templates.ListAssignmentsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-templates/{id:guid}/assign")]
    public async Task<IActionResult> AssignConfigurationTemplate(
        Guid id,
        [FromBody] AssignTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await templates.AssignAsync(id, dto, cancellationToken);
            return OkData(await templates.GetAsync(id, cancellationToken), "Template assigned.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("configuration-profiles/summary")]
    public async Task<IActionResult> ConfigurationProfileSummary(CancellationToken cancellationToken) =>
        OkData(await configurationProfiles.GetSummaryAsync(cancellationToken));

    [HttpGet("configuration-profiles")]
    public async Task<IActionResult> ConfigurationProfiles(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? legalEntityId,
        [FromQuery] Guid? countryPackId,
        [FromQuery] Guid? configurationTemplateId,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await configurationProfiles.ListAsync(
            organizationId,
            legalEntityId,
            countryPackId,
            configurationTemplateId,
            status,
            cancellationToken));

    [HttpGet("configuration-profiles/{id:guid}")]
    public async Task<IActionResult> ConfigurationProfile(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await configurationProfiles.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-profiles/resolve")]
    public async Task<IActionResult> ResolveConfigurationProfile(
        [FromBody] ResolveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken cancellationToken) =>
        OkData(await configurationProfiles.ResolveAsync(dto, cancellationToken));

    [HttpPost("configuration-profiles")]
    public async Task<IActionResult> CreateConfigurationProfile(
        [FromBody] SaveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await configurationProfiles.SaveAsync(dto, cancellationToken), "Configuration profile saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("configuration-profiles/{id:guid}")]
    public async Task<IActionResult> UpdateConfigurationProfile(
        Guid id,
        [FromBody] SaveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await configurationProfiles.SaveAsync(dto, cancellationToken), "Configuration profile updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-profiles/{id:guid}/validate")]
    public async Task<IActionResult> ValidateConfigurationProfile(
        Guid id,
        [FromBody] ConfigurationProfileLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            var validation = await configurationProfiles.ValidateAsync(
                id,
                dto ?? new ConfigurationProfileLifecycleActionDto(),
                cancellationToken);
            return OkData(
                validation,
                validation.Errors.Count > 0 ? "Validation completed with errors." : "Configuration profile validated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("configuration-profiles/{id:guid}/publish")]
    public async Task<IActionResult> PublishConfigurationProfile(
        Guid id,
        [FromBody] ConfigurationProfileLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await configurationProfiles.PublishAsync(
                    id,
                    dto ?? new ConfigurationProfileLifecycleActionDto(),
                    cancellationToken),
                "Configuration profile published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("components/summary")]
    public async Task<IActionResult> ComponentSummary(CancellationToken cancellationToken) =>
        OkData(await components.GetSummaryAsync(cancellationToken));

    [HttpGet("components")]
    public async Task<IActionResult> Components(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] string? status,
        [FromQuery] string? countryCode,
        CancellationToken cancellationToken) =>
        OkData(await components.ListAsync(search, category, status, countryCode, cancellationToken));

    [HttpGet("components/{id:guid}")]
    public async Task<IActionResult> Component(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("components/seed-uae")]
    public async Task<IActionResult> SeedUaeComponents(CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await components.SeedUaeCatalogAsync(cancellationToken),
                "UAE (Dubai) payroll component catalogue synced.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("components")]
    public async Task<IActionResult> CreateComponent(
        [FromBody] SaveGlobalPayrollComponentDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.SaveAsync(dto, cancellationToken), "Component created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("components/{id:guid}")]
    public async Task<IActionResult> UpdateComponent(
        Guid id,
        [FromBody] SaveGlobalPayrollComponentDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await components.SaveAsync(dto, cancellationToken), "Component updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("components/{id:guid}/duplicate")]
    public async Task<IActionResult> DuplicateComponent(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.DuplicateAsync(id, cancellationToken), "Component duplicated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("components/{id:guid}/activate")]
    public async Task<IActionResult> ActivateComponent(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.ActivateAsync(id, cancellationToken), "Component activated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("components/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateComponent(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.DeactivateAsync(id, cancellationToken), "Component deactivated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("components/{id:guid}/versions")]
    public async Task<IActionResult> ComponentVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("components/{id:guid}/versions")]
    public async Task<IActionResult> CreateComponentVersion(
        Guid id,
        [FromBody] CreateComponentVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await components.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("formulas")]
    public async Task<IActionResult> Formulas(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        [FromQuery] string? formulaType,
        CancellationToken cancellationToken) =>
        OkData(await formulas.ListAsync(
            new FormulaListParams
            {
                Search = search,
                CountryCode = countryCode,
                Status = status,
                FormulaType = formulaType,
            },
            cancellationToken));

    [HttpGet("formulas/variables")]
    public async Task<IActionResult> FormulaVariables(
        [FromQuery] string? countryCode,
        CancellationToken cancellationToken) =>
        OkData(await formulas.ListVariablesAsync(countryCode, cancellationToken));

    [HttpGet("formulas/functions")]
    public async Task<IActionResult> FormulaFunctions(CancellationToken cancellationToken) =>
        OkData(await formulas.ListFunctionsAsync(cancellationToken));

    [HttpGet("formulas/{id:guid}")]
    public async Task<IActionResult> Formula(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("formulas/seed-uae")]
    public async Task<IActionResult> SeedUaeCalculationConfig(CancellationToken cancellationToken)
    {
        try
        {
            var (sCreated, sSkipped, sCodes) = await statutoryRules.SeedUaeStatutoryRulesAsync(cancellationToken);
            var (fCreated, fSkipped, fCodes) = await formulas.SeedUaeFormulasAsync(cancellationToken);
            var result = new SeedUaeCalculationConfigResultDto(
                fCreated,
                fSkipped,
                sCreated,
                sSkipped,
                fCodes,
                sCodes);
            return OkData(result, "UAE calculation formulas and statutory rules seeded in Draft status.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("formulas")]
    public async Task<IActionResult> CreateFormula(
        [FromBody] SaveGlobalPayrollFormulaDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.SaveAsync(dto, cancellationToken), "Formula saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("formulas/{id:guid}")]
    public async Task<IActionResult> UpdateFormula(
        Guid id,
        [FromBody] SaveGlobalPayrollFormulaDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await formulas.SaveAsync(dto, cancellationToken), "Formula updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("formulas/{id:guid}/versions")]
    public async Task<IActionResult> FormulaVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("formulas/{id:guid}/versions")]
    public async Task<IActionResult> CreateFormulaVersion(
        Guid id,
        [FromBody] CreateFormulaVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.CreateVersionAsync(id, dto, cancellationToken), "Formula version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("formulas/validate")]
    public async Task<IActionResult> ValidateFormula(
        [FromBody] ValidateFormulaDto dto,
        CancellationToken cancellationToken) =>
        OkData(await formulas.ValidateAsync(dto, cancellationToken));

    [HttpPost("formulas/{id:guid}/publish")]
    public async Task<IActionResult> PublishFormula(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.PublishAsync(id, cancellationToken), "Formula published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("formulas/test-run")]
    public async Task<IActionResult> FormulaTestRun(
        [FromBody] FormulaTestRunDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await formulas.TestRunAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    // ── Phase 7: Statutory Rules ──────────────────────────────────────────

    [HttpGet("statutory-rules/summary")]
    public async Task<IActionResult> StatutoryRuleSummary(CancellationToken cancellationToken) =>
        OkData(await statutoryRules.GetSummaryAsync(cancellationToken));

    [HttpGet("statutory-rules")]
    public async Task<IActionResult> StatutoryRules(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        [FromQuery] string? ruleType,
        CancellationToken cancellationToken) =>
        OkData(await statutoryRules.ListAsync(search, countryCode, status, ruleType, cancellationToken));

    [HttpGet("statutory-rules/{id:guid}")]
    public async Task<IActionResult> StatutoryRule(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("statutory-rules")]
    public async Task<IActionResult> CreateStatutoryRule(
        [FromBody] SaveGlobalPayrollStatutoryRuleDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.SaveAsync(dto, cancellationToken), "Statutory rule created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("statutory-rules/{id:guid}")]
    public async Task<IActionResult> UpdateStatutoryRule(
        Guid id,
        [FromBody] SaveGlobalPayrollStatutoryRuleDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await statutoryRules.SaveAsync(dto, cancellationToken), "Statutory rule updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("statutory-rules/{id:guid}/versions")]
    public async Task<IActionResult> StatutoryRuleVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("statutory-rules/{id:guid}/versions")]
    public async Task<IActionResult> CreateStatutoryRuleVersion(
        Guid id,
        [FromBody] CreateStatutoryRuleVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("statutory-rules/validate")]
    public async Task<IActionResult> ValidateStatutoryRule(
        [FromBody] ValidateStatutoryRuleDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.ValidateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("statutory-rules/{id:guid}/publish")]
    public async Task<IActionResult> PublishStatutoryRule(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.PublishAsync(id, cancellationToken), "Statutory rule published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("statutory-rules/simulate")]
    public async Task<IActionResult> SimulateStatutoryRule(
        [FromBody] SimulateStatutoryRuleDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await statutoryRules.SimulateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    // ── Phase 13: Calculation Settings ────────────────────────────────────

    [HttpGet("calculation-settings")]
    public async Task<IActionResult> ListCalculationSettings(
        [FromQuery] Guid? configurationProfileId,
        [FromQuery] Guid? legalEntityId,
        CancellationToken cancellationToken) =>
        OkData(await calculationSettings.ListAsync(
            configurationProfileId, legalEntityId, cancellationToken));

    [HttpGet("calculation-settings/{id:guid}")]
    public async Task<IActionResult> GetCalculationSettings(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await calculationSettings.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("calculation-settings/by-profile/{configurationProfileId:guid}")]
    public async Task<IActionResult> GetCalculationSettingsByProfile(
        Guid configurationProfileId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await calculationSettings.GetByProfileAsync(
                configurationProfileId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("calculation-settings")]
    public async Task<IActionResult> SaveCalculationSettings(
        [FromBody] SaveGlobalPayrollCalculationSettingsDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await calculationSettings.SaveDraftAsync(dto, cancellationToken),
                "Calculation Settings draft saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("calculation-settings/{id:guid}/versions")]
    public async Task<IActionResult> CalculationSettingsVersions(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await calculationSettings.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("calculation-settings/{id:guid}/versions")]
    public async Task<IActionResult> CreateCalculationSettingsVersion(
        Guid id,
        [FromBody] CreateCalculationSettingsVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await calculationSettings.CreateVersionAsync(id, dto, cancellationToken),
                "Draft version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("calculation-settings/{id:guid}/validate")]
    public async Task<IActionResult> ValidateCalculationSettings(
        Guid id,
        [FromBody] CalculationSettingsLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await calculationSettings.ValidateAsync(id, dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("calculation-settings/{id:guid}/publish")]
    public async Task<IActionResult> PublishCalculationSettings(
        Guid id,
        [FromBody] CalculationSettingsLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await calculationSettings.PublishAsync(id, dto, cancellationToken),
                "Calculation Settings published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("calculation-settings/simulate")]
    public async Task<IActionResult> SimulateCalculationSettings(
        [FromBody] SimulateCalculationSettingsDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await calculationSettings.SimulateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("calculation-settings/resolve/{configurationProfileId:guid}")]
    public async Task<IActionResult> ResolveCalculationSettings(
        Guid configurationProfileId,
        [FromQuery] DateOnly? asOf,
        CancellationToken cancellationToken) =>
        OkData(await calculationSettings.ResolveForProfileAsync(
            configurationProfileId, asOf, cancellationToken));

    // ── Payslip Template Designer ─────────────────────────────────────────

    [HttpGet("payslip-templates")]
    public async Task<IActionResult> ListPayslipTemplates(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? legalEntityId,
        [FromQuery] Guid? configurationProfileId,
        CancellationToken cancellationToken) =>
        OkData(await payslipTemplates.ListAsync(
            search, countryCode, status, organizationId, legalEntityId,
            configurationProfileId, cancellationToken));

    [HttpGet("payslip-templates/bindings")]
    public async Task<IActionResult> PayslipTemplateBindings(
        [FromQuery] Guid? configurationProfileId,
        [FromQuery] string? countryCode,
        CancellationToken cancellationToken) =>
        OkData(await payslipTemplates.GetFieldBindingsAsync(
            configurationProfileId, countryCode, cancellationToken));

    [HttpGet("payslip-templates/resolve/{configurationProfileId:guid}")]
    public async Task<IActionResult> ResolvePayslipTemplate(
        Guid configurationProfileId,
        [FromQuery] DateOnly? asOf,
        CancellationToken cancellationToken) =>
        OkData(await payslipTemplates.ResolveForProfileAsync(
            configurationProfileId, asOf, cancellationToken));

    [HttpGet("payslip-templates/{id:guid}")]
    public async Task<IActionResult> GetPayslipTemplate(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslipTemplates.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates")]
    public async Task<IActionResult> CreatePayslipTemplate(
        [FromBody] SaveGlobalPayrollPayslipTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            dto.Id = null;
            return OkData(
                await payslipTemplates.SaveDraftAsync(dto, cancellationToken),
                "Payslip template draft created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("payslip-templates/{id:guid}")]
    public async Task<IActionResult> SavePayslipTemplate(
        Guid id,
        [FromBody] SaveGlobalPayrollPayslipTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            dto.Id = id;
            return OkData(
                await payslipTemplates.SaveDraftAsync(dto, cancellationToken),
                "Payslip template draft saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/duplicate")]
    public async Task<IActionResult> DuplicatePayslipTemplate(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await payslipTemplates.DuplicateAsync(id, cancellationToken),
                "Payslip template duplicated.");
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("payslip-templates/{id:guid}/versions")]
    public async Task<IActionResult> PayslipTemplateVersions(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslipTemplates.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/versions")]
    public async Task<IActionResult> CreatePayslipTemplateVersion(
        Guid id,
        [FromBody] CreatePayslipTemplateVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await payslipTemplates.CreateVersionAsync(id, dto, cancellationToken),
                "Draft version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/validate")]
    public async Task<IActionResult> ValidatePayslipTemplate(
        Guid id,
        [FromBody] PayslipTemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslipTemplates.ValidateAsync(id, dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/publish")]
    public async Task<IActionResult> PublishPayslipTemplate(
        Guid id,
        [FromBody] PayslipTemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await payslipTemplates.PublishAsync(id, dto, cancellationToken),
                "Payslip template published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivatePayslipTemplate(
        Guid id,
        [FromBody] PayslipTemplateLifecycleActionDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await payslipTemplates.DeactivateAsync(id, dto, cancellationToken),
                "Payslip template deactivated.");
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/preview")]
    public async Task<IActionResult> PreviewPayslipTemplate(
        Guid id,
        [FromBody] PreviewPayslipTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslipTemplates.PreviewAsync(id, dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslip-templates/{id:guid}/preview-pdf")]
    public async Task<IActionResult> PreviewPayslipTemplatePdf(
        Guid id,
        [FromBody] PreviewPayslipTemplateDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            var (content, fileName, contentType) =
                await payslipTemplates.PreviewPdfAsync(id, dto, cancellationToken);
            return File(content, contentType, fileName);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    // ── Phase 8: Payroll Policies ─────────────────────────────────────────

    [HttpGet("payroll-policies/summary")]
    public async Task<IActionResult> PayrollPolicySummary(CancellationToken cancellationToken) =>
        OkData(await payrollPolicies.GetSummaryAsync(cancellationToken));

    [HttpGet("payroll-policies")]
    public async Task<IActionResult> PayrollPolicies(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await payrollPolicies.ListAsync(search, countryCode, status, cancellationToken));

    [HttpGet("payroll-policies/{id:guid}")]
    public async Task<IActionResult> PayrollPolicy(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payroll-policies")]
    public async Task<IActionResult> CreatePayrollPolicy(
        [FromBody] SaveGlobalPayrollPolicyDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.SaveAsync(dto, cancellationToken), "Payroll policy created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("payroll-policies/{id:guid}")]
    public async Task<IActionResult> UpdatePayrollPolicy(
        Guid id,
        [FromBody] SaveGlobalPayrollPolicyDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await payrollPolicies.SaveAsync(dto, cancellationToken), "Payroll policy updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("payroll-policies/{id:guid}/versions")]
    public async Task<IActionResult> PayrollPolicyVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payroll-policies/{id:guid}/versions")]
    public async Task<IActionResult> CreatePayrollPolicyVersion(
        Guid id,
        [FromBody] CreatePayrollPolicyVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payroll-policies/validate")]
    public async Task<IActionResult> ValidatePayrollPolicy(
        [FromBody] ValidatePayrollPolicyDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.ValidateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payroll-policies/{id:guid}/publish")]
    public async Task<IActionResult> PublishPayrollPolicy(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollPolicies.PublishAsync(id, cancellationToken), "Payroll policy published.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    // ── Phase 9: Salary Structures ────────────────────────────────────────

    [HttpGet("salary-structures/summary")]
    public async Task<IActionResult> SalaryStructureSummary(CancellationToken cancellationToken) =>
        OkData(await salaryStructures.GetSummaryAsync(cancellationToken));

    [HttpGet("salary-structures")]
    public async Task<IActionResult> SalaryStructures(
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        [FromQuery] string? employeeCategory,
        [FromQuery] Guid? legalEntityId,
        CancellationToken cancellationToken) =>
        OkData(await salaryStructures.ListAsync(
            search, countryCode, status, cancellationToken, employeeCategory, legalEntityId));

    [HttpGet("employee-categories")]
    public IActionResult EmployeeCategories() =>
        OkData(GlobalPayrollEmployeeCategoryCatalog.All);

    [HttpGet("salary-structures/{id:guid}")]
    public async Task<IActionResult> SalaryStructure(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures")]
    public async Task<IActionResult> CreateSalaryStructure(
        [FromBody] SaveGlobalPayrollSalaryStructureDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.SaveAsync(dto, cancellationToken), "Salary structure created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("salary-structures/{id:guid}")]
    public async Task<IActionResult> UpdateSalaryStructure(
        Guid id,
        [FromBody] SaveGlobalPayrollSalaryStructureDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(await salaryStructures.SaveAsync(dto, cancellationToken), "Salary structure updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("salary-structures/{id:guid}/versions")]
    public async Task<IActionResult> SalaryStructureVersions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.ListVersionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/{id:guid}/versions")]
    public async Task<IActionResult> CreateSalaryStructureVersion(
        Guid id,
        [FromBody] CreateSalaryStructureVersionDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.CreateVersionAsync(id, dto, cancellationToken), "Version created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/validate")]
    public async Task<IActionResult> ValidateSalaryStructure(
        [FromBody] ValidateSalaryStructureDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.ValidateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/{id:guid}/publish")]
    public async Task<IActionResult> PublishSalaryStructure(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.PublishAsync(id, cancellationToken), "Salary structure published.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail("Publish was canceled (request timed out or aborted). Please try again.", StatusCodes.Status408RequestTimeout);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/simulate")]
    public async Task<IActionResult> SimulateSalaryStructure(
        [FromBody] SimulateSalaryStructureDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.SimulateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/{id:guid}/retire")]
    public async Task<IActionResult> RetireSalaryStructure(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await salaryStructures.RetireAsync(id, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("salary-structures/seed-uae")]
    public async Task<IActionResult> SeedUaeSalaryStructures(CancellationToken cancellationToken)
    {
        try
        {
            await components.SeedUaeCatalogAsync(cancellationToken);
            await statutoryRules.SeedUaeStatutoryRulesAsync(cancellationToken);
            await formulas.SeedUaeFormulasAsync(cancellationToken);
            return OkData(await salaryStructures.SeedUaeStructuresAsync(cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    // ── Phase 10: Employee Payroll Setup ──────────────────────────────────

    [HttpGet("employee-payroll-setup/summary")]
    public async Task<IActionResult> EmployeePayrollSetupSummary(
        [FromQuery] Guid? legalEntityId,
        [FromQuery] Guid? organizationId,
        CancellationToken cancellationToken) =>
        OkData(await employeePayrollSetup.GetSummaryAsync(
            legalEntityId, organizationId, cancellationToken));

    [HttpGet("employee-payroll-setup")]
    public async Task<IActionResult> EmployeePayrollSetups(
        [FromQuery] Guid? legalEntityId,
        [FromQuery] Guid? organizationId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await employeePayrollSetup.ListAsync(
            legalEntityId, organizationId, search, status, cancellationToken));

    [HttpGet("employee-payroll-setup/employees")]
    public async Task<IActionResult> EmployeePayrollSetupEmployees(
        [FromQuery] string? search,
        [FromQuery] Guid? legalEntityId,
        [FromQuery] Guid? organizationId,
        CancellationToken cancellationToken) =>
        OkData(await employeePayrollSetup.ListEligibleEmployeesAsync(
            search, legalEntityId, organizationId, cancellationToken));

    [HttpPost("employee-payroll-setup/preview")]
    public async Task<IActionResult> PreviewEmployeePayrollSalary(
        [FromBody] PreviewGlobalPayrollEmployeeSalaryDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await employeePayrollSetup.PreviewSalaryAsync(dto, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet("employee-payroll-setup/{id:guid}")]
    public async Task<IActionResult> EmployeePayrollSetup(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await employeePayrollSetup.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("employee-payroll-setup")]
    public async Task<IActionResult> CreateEmployeePayrollSetup(
        [FromBody] SaveGlobalPayrollEmployeePayrollSetupDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await employeePayrollSetup.SaveAsync(dto, cancellationToken),
                "Employee payroll setup saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPut("employee-payroll-setup/{id:guid}")]
    public async Task<IActionResult> UpdateEmployeePayrollSetup(
        Guid id,
        [FromBody] SaveGlobalPayrollEmployeePayrollSetupDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(
                await employeePayrollSetup.SaveAsync(dto, cancellationToken),
                "Employee payroll setup updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("employee-payroll-setup/bulk-assign")]
    public async Task<IActionResult> BulkAssignEmployeePayrollSetup(
        [FromBody] BulkAssignEmployeePayrollSetupDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await employeePayrollSetup.BulkAssignAsync(dto, cancellationToken),
                "Bulk assign completed.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("employee-payroll-setup/{id:guid}/revise")]
    public async Task<IActionResult> ReviseEmployeePayrollSetup(
        Guid id,
        [FromBody] ReviseEmployeePayrollSetupDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await employeePayrollSetup.ReviseAsync(id, dto, cancellationToken),
                "Employee payroll setup revised.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("employee-payroll-setup/{id:guid}/validate")]
    public async Task<IActionResult> ValidateEmployeePayrollSetup(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await employeePayrollSetup.ValidateEligibilityAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("employee-payroll-setup/field-schema")]
    public async Task<IActionResult> EmployeePayrollSetupFieldSchema(
        [FromQuery] string countryCode,
        [FromQuery] Guid? configurationProfileId,
        CancellationToken cancellationToken) =>
        OkData(await employeePayrollSetup.GetFieldSchemaAsync(
            countryCode, configurationProfileId, cancellationToken));

    [HttpGet("employee-payroll-setup/resolve-profile/{configurationProfileId:guid}")]
    public async Task<IActionResult> ResolveEmployeePayrollConfigurationProfile(
        Guid configurationProfileId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await employeePayrollSetup.ResolveConfigurationProfileAsync(
                configurationProfileId, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("employee-payroll-setup/import/template")]
    public async Task<IActionResult> EmployeePayrollSetupImportTemplate(
        [FromQuery] string countryCode = "IN",
        [FromQuery] Guid? configurationProfileId = null,
        CancellationToken cancellationToken = default)
    {
        var bytes = await employeePayrollSetup.DownloadImportTemplateAsync(
            countryCode, configurationProfileId, cancellationToken);
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"employee-payroll-import-{countryCode}.xlsx");
    }

    [HttpPost("employee-payroll-setup/import/preview")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> EmployeePayrollSetupImportPreview(
        IFormFile file,
        [FromQuery] Guid organizationId,
        [FromQuery] Guid legalEntityId,
        [FromQuery] Guid? configurationProfileId,
        [FromQuery] string countryCode = "IN",
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            return Fail("Upload an Excel file.", StatusCodes.Status400BadRequest);
        try
        {
            await using var stream = file.OpenReadStream();
            return OkData(
                await employeePayrollSetup.PreviewImportAsync(
                    stream,
                    file.FileName,
                    organizationId,
                    legalEntityId,
                    configurationProfileId,
                    countryCode,
                    cancellationToken),
                "Import preview ready.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("employee-payroll-setup/import/confirm")]
    public async Task<IActionResult> EmployeePayrollSetupImportConfirm(
        [FromBody] ConfirmEmployeePayrollImportDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await employeePayrollSetup.ConfirmImportAsync(dto, cancellationToken),
                "Import confirmed.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("employee-payroll-setup/import/history")]
    public async Task<IActionResult> EmployeePayrollSetupImportHistory(
        CancellationToken cancellationToken) =>
        OkData(await employeePayrollSetup.ListImportHistoryAsync(cancellationToken));

    [HttpGet("employee-payroll-setup/import/{batchId:guid}/errors")]
    public async Task<IActionResult> EmployeePayrollSetupImportErrors(
        Guid batchId,
        CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await employeePayrollSetup.DownloadImportErrorsAsync(batchId, cancellationToken);
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"employee-payroll-import-errors-{batchId:N}.xlsx");
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("employee-payroll-setup/{id:guid}/payment/reveal")]
    public async Task<IActionResult> RevealEmployeePayrollPayment(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await paymentReveal.RevealAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    // ── Phase 11: Time Masters Mapping ────────────────────────────────────
    // Mapping config only — payroll consumes approved attendance snapshots and does NOT recalculate attendance.

    [HttpGet("time-masters-mapping/defaults")]
    public async Task<IActionResult> TimeMastersMappingDefaults(CancellationToken cancellationToken) =>
        OkData(await timeMastersMapping.GetDefaultMappingAsync(cancellationToken));

    [HttpGet("time-masters-mapping")]
    public async Task<IActionResult> TimeMastersMappingForLegalEntity(
        [FromQuery] Guid legalEntityId,
        [FromQuery] Guid? profileId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await timeMastersMapping.GetForLegalEntityAsync(
                legalEntityId, profileId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("time-masters-mapping/{id:guid}")]
    public async Task<IActionResult> TimeMastersMapping(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await timeMastersMapping.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("time-masters-mapping")]
    public async Task<IActionResult> SaveTimeMastersMapping(
        [FromBody] SaveGlobalPayrollTimeMastersMappingDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await timeMastersMapping.SaveAsync(dto, cancellationToken),
                "Time Masters mapping saved.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPut("time-masters-mapping/{id:guid}")]
    public async Task<IActionResult> UpdateTimeMastersMapping(
        Guid id,
        [FromBody] SaveGlobalPayrollTimeMastersMappingDto dto,
        CancellationToken cancellationToken)
    {
        dto.Id = id;
        try
        {
            return OkData(
                await timeMastersMapping.SaveAsync(dto, cancellationToken),
                "Time Masters mapping updated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    // ── Phase 13: Payroll Run Desk ────────────────────────────────────────

    [HttpGet("runs")]
    public async Task<IActionResult> ListPayrollRuns(
        [FromQuery] Guid? legalEntityId,
        [FromQuery] string? status,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        [FromQuery] string? frequency,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.ListAsync(
                legalEntityId, status, periodStart, periodEnd, frequency, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("runs/summary")]
    public async Task<IActionResult> GetPayrollRunSummary(
        [FromQuery] Guid? legalEntityId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.GetSummaryAsync(legalEntityId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("runs/eligible-employees")]
    public async Task<IActionResult> ListPayrollRunEligibleEmployees(
        [FromQuery] Guid legalEntityId,
        [FromQuery] Guid? profileId,
        [FromQuery] string? payrollGroup,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.ListEligibleEmployeesAsync(
                legalEntityId, profileId, payrollGroup, search, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("runs/{id:guid}/exceptions")]
    public async Task<IActionResult> GetPayrollRunExceptions(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.GetExceptionsAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("runs/{id:guid}/pre-payroll-checklist")]
    public async Task<IActionResult> GetPayrollRunPreChecklist(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.GetPrePayrollChecklistAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("runs/{id:guid}/lines/{lineId:guid}")]
    public async Task<IActionResult> GetPayrollRunLine(
        Guid id,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.GetLineDetailAsync(id, lineId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("runs/{id:guid}/refresh-attendance")]
    public async Task<IActionResult> RefreshRunAttendance(
        Guid id,
        [FromBody] RefreshAttendanceDto? dto,
        CancellationToken cancellationToken) =>
        await RunLifecycleAsync(
            id,
            () => payrollRuns.RefreshAttendanceAsync(id, dto?.RevisionReason, cancellationToken),
            "Attendance refreshed.");

    [HttpGet("runs/{id:guid}")]
    public async Task<IActionResult> GetPayrollRun(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("runs")]
    public async Task<IActionResult> CreatePayrollRun(
        [FromBody] CreateGlobalPayrollRunDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payrollRuns.CreateAsync(dto, cancellationToken), "Payroll run created.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("runs/{id:guid}/fetch-attendance")]
    public async Task<IActionResult> FetchRunAttendance(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.FetchAttendanceAsync(id, cancellationToken), "Attendance fetched.");

    [HttpPost("runs/{id:guid}/approve-attendance")]
    public async Task<IActionResult> ApproveRunAttendance(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.ApproveAttendanceAsync(id, cancellationToken), "Attendance approved.");

    [HttpPost("runs/{id:guid}/calculate")]
    public async Task<IActionResult> CalculatePayrollRun(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.CalculateAsync(id, cancellationToken), "Calculation completed.");

    [HttpPost("runs/{id:guid}/verify-hr")]
    public async Task<IActionResult> VerifyPayrollRunHr(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.VerifyHrAsync(id, cancellationToken), "HR verified.");

    [HttpPost("runs/{id:guid}/approve-finance")]
    public async Task<IActionResult> ApprovePayrollRunFinance(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.ApproveFinanceAsync(id, cancellationToken), "Finance approved.");

    [HttpPost("runs/{id:guid}/lock")]
    public async Task<IActionResult> LockPayrollRun(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.LockAsync(id, cancellationToken), "Payroll run locked.");

    [HttpPost("runs/{id:guid}/release")]
    public async Task<IActionResult> ReleasePayrollRun(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.ReleaseAsync(id, cancellationToken), "Payroll run released.");

    [HttpPost("runs/{id:guid}/reprocess")]
    public async Task<IActionResult> ReprocessPayrollRun(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.ReprocessAsync(id, cancellationToken), "Payroll run reprocessed.");

    [HttpPut("runs/{id:guid}")]
    public async Task<IActionResult> UpdatePayrollRun(
        Guid id,
        [FromBody] UpdateGlobalPayrollRunDto dto,
        CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.UpdateAsync(id, dto, cancellationToken), "Payroll run updated.");

    [HttpDelete("runs/{id:guid}")]
    public async Task<IActionResult> DeletePayrollRun(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await payrollRuns.DeleteAsync(id, cancellationToken);
            return OkData(new { deleted = true }, "Payroll run deleted.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("runs/{id:guid}/send-back")]
    public async Task<IActionResult> SendBackPayrollRun(Guid id, CancellationToken cancellationToken) =>
        await RunLifecycleAsync(id, () => payrollRuns.SendBackAsync(id, cancellationToken), "Payroll run sent back.");

    [HttpPut("runs/{id:guid}/lines/{lineId:guid}")]
    public async Task<IActionResult> UpdatePayrollRunLine(
        Guid id,
        Guid lineId,
        [FromBody] UpdateGlobalPayrollRunLineDto dto,
        CancellationToken cancellationToken) =>
        await RunLifecycleAsync(
            id,
            () => payrollRuns.UpdateLineAsync(id, lineId, dto, cancellationToken),
            "Payroll run line updated.");

    [HttpGet("runs/{id:guid}/export")]
    public async Task<IActionResult> ExportPayrollRunSummary(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var (fileName, content) = await payrollRuns.ExportCsvAsync(id, cancellationToken);
            return File(content, "text/csv", fileName);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("runs/{id:guid}/controlled-adjustment")]
    public async Task<IActionResult> SetPayrollRunControlledAdjustment(
        Guid id,
        [FromBody] GlobalPayrollRunLifecycleDto dto,
        CancellationToken cancellationToken) =>
        await RunLifecycleAsync(
            id,
            () => payrollRuns.SetControlledAdjustmentAsync(id, dto, cancellationToken),
            "Controlled adjustment updated.");

    async Task<IActionResult> RunLifecycleAsync(
        Guid id,
        Func<Task<GlobalPayrollRunDetailDto>> action,
        string successMessage)
    {
        try
        {
            return OkData(await action(), successMessage);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    // ── Phase 14: Payslips ────────────────────────────────────────────────

    [HttpGet("payslips")]
    public async Task<IActionResult> ListPayslips(
        [FromQuery] Guid? runId,
        [FromQuery] Guid? employeeId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslips.ListAsync(runId, employeeId, status, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("payslips/{id:guid}")]
    public async Task<IActionResult> GetPayslip(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslips.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("payslips/generate")]
    public async Task<IActionResult> GeneratePayslips(
        [FromBody] GenerateGlobalPayrollPayslipsDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslips.GenerateAsync(dto, cancellationToken), "Payslips generated.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("payslips/release-run/{runId:guid}")]
    public async Task<IActionResult> ReleaseRunPayslips(
        Guid runId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await payslips.ReleaseForRunAsync(runId, cancellationToken),
                "Payslips released.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("payslips/{id:guid}/release")]
    public async Task<IActionResult> ReleasePayslip(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await payslips.MarkReleasedAsync(id, cancellationToken), "Payslip released.");
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("payslips/{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPayslipPdf(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var file = await payslips.DownloadPdfAsync(id, cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    // ── Phase 15: Reports & Audit ─────────────────────────────────────────

    [HttpGet("reports/register")]
    public async Task<IActionResult> PayrollRegister(
        [FromQuery] Guid runId,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(format)
                && !string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
            {
                var file = await reports.ExportRegisterAsync(runId, format, cancellationToken);
                return File(file.Content, file.ContentType, file.FileName);
            }

            return OkData(await reports.GetRegisterAsync(runId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("reports/variance")]
    public async Task<IActionResult> PayrollVariance(
        [FromQuery] Guid runId,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await reports.GetVarianceSummaryAsync(runId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("reports/audit")]
    public async Task<IActionResult> PayrollAuditTrail(
        [FromQuery] Guid? runId,
        [FromQuery] int take = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return OkData(await reports.GetAuditTrailAsync(runId, take, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("reports/traces")]
    public async Task<IActionResult> PayrollCalculationTraces(
        [FromQuery] Guid? runId,
        [FromQuery] Guid? employeeId,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await reports.GetCalculationTracesAsync(
                runId, employeeId, periodStart, periodEnd, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("demo-packages")]
    public IActionResult ListDemoPackages() =>
        OkData(demoPackages.ListPackages());

    [HttpPost("demo-packages/preview")]
    public async Task<IActionResult> PreviewDemoPackage(
        [FromBody] DemoPackagePreviewRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await demoPackages.PreviewAsync(request, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("demo-packages/install")]
    public async Task<IActionResult> InstallDemoPackage(
        [FromBody] DemoPackageInstallRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await demoPackages.InstallAsync(request, cancellationToken), "Demo package installed.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet("demo-packages/installations")]
    public async Task<IActionResult> ListDemoPackageInstallations(CancellationToken cancellationToken) =>
        OkData(await demoPackages.ListInstallationsAsync(cancellationToken));

    /// <summary>
    /// Preview mapping of India V1 (pay.*) configuration into Global Payroll (gp.*) Draft records.
    /// Idempotent — existing gp codes are reported as Existing and will not be overwritten.
    /// </summary>
    [HttpGet("india-mapping/preview")]
    public async Task<IActionResult> PreviewIndiaConfigurationMapping(CancellationToken cancellationToken) =>
        OkData(await indiaConfigurationMapper.PreviewAsync(null, cancellationToken));

    /// <summary>
    /// Apply India V1 → Global Payroll configuration mapping as Draft (skip existing codes).
    /// Does not modify India V1 tables.
    /// </summary>
    [HttpPost("india-mapping/apply")]
    public async Task<IActionResult> ApplyIndiaConfigurationMapping(
        [FromBody] IndiaConfigurationMapRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await indiaConfigurationMapper.MapAsync(request, cancellationToken),
                "India payroll configuration mapped to Global Payroll (Draft).");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Preview mapping of Dubai/UAE payroll configuration catalog into Global Payroll (gp.*) Draft records.
    /// Idempotent — existing gp codes are reported as Existing and will not be overwritten.
    /// </summary>
    [HttpGet("uae-mapping/preview")]
    public async Task<IActionResult> PreviewUaeConfigurationMapping(CancellationToken cancellationToken) =>
        OkData(await uaeConfigurationMapper.PreviewAsync(null, cancellationToken));

    /// <summary>
    /// Apply Dubai/UAE → Global Payroll configuration mapping as Draft (skip existing codes).
    /// Does not modify India V1 tables.
    /// </summary>
    [HttpPost("uae-mapping/apply")]
    public async Task<IActionResult> ApplyUaeConfigurationMapping(
        [FromBody] UaeConfigurationMapRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await uaeConfigurationMapper.MapAsync(request, cancellationToken),
                "UAE payroll configuration mapped to Global Payroll (Draft).");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
    }
}
