#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.GlobalOnboarding;

/// <summary>
/// Isolated Global Onboarding configuration APIs.
/// Completely decoupled from existing `/api/v1/candidate-onboardings` and `/api/v1/employee-onboardings`.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-onboarding")]
public sealed class GlobalOnboardingController(IGlobalOnboardingService service) : ApiControllerBase
{
    [HttpGet("countries")]
    public async Task<IActionResult> Countries(CancellationToken cancellationToken) =>
        OkData(await service.GetCountriesAsync(cancellationToken));

    [HttpGet("stage-library")]
    public async Task<IActionResult> StageLibrary(CancellationToken cancellationToken) =>
        OkData(await service.GetStageLibraryAsync(cancellationToken));

    [HttpGet("configurations")]
    public async Task<IActionResult> Configurations(
        [FromQuery] string? category,
        [FromQuery] string? countryCode,
        [FromQuery] long? companyId,
        [FromQuery] string? legalEntity,
        [FromQuery] string? employeeType,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        CancellationToken cancellationToken) =>
        OkData(await service.ListConfigurationsAsync(
            new GobPackListFilterDto(category, countryCode, companyId, legalEntity, employeeType, status, search, sortBy, sortDir),
            cancellationToken));

    [HttpGet("configurations/facets")]
    public async Task<IActionResult> ConfigurationFacets(CancellationToken cancellationToken) =>
        OkData(await service.GetPackFacetsAsync(cancellationToken));

    [HttpGet("templates")]
    public IActionResult Templates() =>
        OkData(service.GetStarterTemplates());

    [HttpPost("templates/{templateCode}/use")]
    public async Task<IActionResult> UseTemplate(
        string templateCode,
        [FromBody] UseGobTemplateDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.UseStarterTemplateAsync(templateCode, dto, cancellationToken), "Onboarding pack created from starter template.");

    [HttpPost("templates/import")]
    public async Task<IActionResult> ImportTemplate(
        [FromBody] ImportGobTemplateDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ImportTemplateAsync(dto, cancellationToken), "Onboarding pack imported as draft.");

    [HttpGet("configurations/{id:guid}")]
    public async Task<IActionResult> ConfigurationById(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.GetConfigurationByIdAsync(id, cancellationToken));

    [HttpGet("configurations/{countryCode:alpha:minlength(2):maxlength(10)}")]
    public async Task<IActionResult> ConfigurationByCountry(string countryCode, CancellationToken cancellationToken) =>
        OkData(await service.GetConfigurationByCountryAsync(countryCode, cancellationToken));

    [HttpPost("configurations")]
    public async Task<IActionResult> CreateConfiguration(
        [FromBody] CreateGobConfigurationDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.CreateConfigurationAsync(dto, cancellationToken), "Onboarding pack created.");

    [HttpPut("configurations/{id:guid}")]
    public async Task<IActionResult> UpdateConfiguration(
        Guid id,
        [FromBody] UpdateGobConfigurationDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.UpdateConfigurationAsync(id, dto, cancellationToken), "Onboarding pack updated.");

    [HttpPost("configurations/{id:guid}/clone")]
    public async Task<IActionResult> CloneConfiguration(
        Guid id,
        [FromBody] CloneGobConfigurationDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.CloneConfigurationAsync(id, dto, cancellationToken), "Onboarding pack cloned.");

    [HttpPost("configurations/{id:guid}/stages")]
    public async Task<IActionResult> AddStage(
        Guid id,
        [FromBody] CreateGobStageDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.AddStageAsync(id, dto, cancellationToken), "Stage added to workflow.");

    [HttpPut("configurations/{id:guid}/stages/{stageId:guid}")]
    public async Task<IActionResult> UpdateStage(
        Guid id,
        Guid stageId,
        [FromBody] UpdateGobStageDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.UpdateStageAsync(id, stageId, dto, cancellationToken), "Stage configuration saved.");

    [HttpGet("configurations/{id:guid}/stages/{stageId:guid}/configuration")]
    public async Task<IActionResult> GetStageConfiguration(
        Guid id,
        Guid stageId,
        CancellationToken cancellationToken) =>
        OkData(await service.GetStageConfigurationAsync(id, stageId, cancellationToken));

    [HttpPut("configurations/{id:guid}/stages/{stageId:guid}/configuration")]
    public async Task<IActionResult> SaveStageConfiguration(
        Guid id,
        Guid stageId,
        [FromBody] SaveGobStageConfigurationDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.SaveStageConfigurationAsync(id, stageId, dto, cancellationToken), "Stage configuration saved.");

    [HttpPost("configurations/{id:guid}/stages/{stageId:guid}/validate")]
    public async Task<IActionResult> ValidateStageConfiguration(
        Guid id,
        Guid stageId,
        CancellationToken cancellationToken) =>
        OkData(await service.ValidateStageConfigurationAsync(id, stageId, cancellationToken));

    [HttpPost("configurations/{id:guid}/stages/{stageId:guid}/duplicate")]
    public async Task<IActionResult> DuplicateStage(
        Guid id,
        Guid stageId,
        CancellationToken cancellationToken) =>
        OkData(await service.DuplicateStageAsync(id, stageId, cancellationToken), "Stage duplicated.");

    [HttpDelete("configurations/{id:guid}/stages/{stageId:guid}")]
    public async Task<IActionResult> DeleteStage(
        Guid id,
        Guid stageId,
        CancellationToken cancellationToken) =>
        OkData(await service.DeleteStageAsync(id, stageId, cancellationToken), "Stage removed.");

    [HttpPost("configurations/{id:guid}/reorder")]
    public async Task<IActionResult> Reorder(
        Guid id,
        [FromBody] ReorderGobStagesDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ReorderStagesAsync(id, dto, cancellationToken), "Stage order updated.");

    [HttpPost("configurations/{id:guid}/reset")]
    public async Task<IActionResult> Reset(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.ResetConfigurationAsync(id, cancellationToken), "Workflow reset to default starter template.");

    [HttpPost("configurations/{id:guid}/sync-legacy-mapping")]
    public async Task<IActionResult> SyncLegacyMapping(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.SyncLegacyMappingAsync(id, cancellationToken), "Legacy onboarding mapping synced.");

    [HttpPost("configurations/{id:guid}/validate")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.ValidateConfigurationAsync(id, cancellationToken));

    [HttpPost("configurations/{id:guid}/publish")]
    public async Task<IActionResult> Publish(
        Guid id,
        [FromBody] PublishGobConfigurationDto? dto,
        CancellationToken cancellationToken) =>
        OkData(await service.PublishConfigurationAsync(id, dto, cancellationToken), "Onboarding flow published.");

    [HttpGet("configurations/{id:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.PreviewConfigurationAsync(id, cancellationToken));

    [HttpGet("configurations/{id:guid}/versions")]
    public async Task<IActionResult> Versions(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.ListVersionsAsync(id, cancellationToken));

    [HttpGet("configurations/{id:guid}/audit")]
    public async Task<IActionResult> Audit(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.ListAuditLogsAsync(id, cancellationToken));

    [HttpPost("configurations/{id:guid}/archive")]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.ArchiveConfigurationAsync(id, cancellationToken), "Onboarding pack archived.");

    [HttpPost("configurations/{id:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken) =>
        OkData(await service.RestoreConfigurationAsync(id, cancellationToken), "Onboarding pack restored.");

    [HttpPost("configurations/{id:guid}/versions/{versionId:guid}/restore-draft")]
    public async Task<IActionResult> RestoreVersionToDraft(
        Guid id,
        Guid versionId,
        CancellationToken cancellationToken) =>
        OkData(await service.RestoreVersionToDraftAsync(id, versionId, cancellationToken), "Published version restored into editable draft.");

    [HttpDelete("configurations/{id:guid}")]
    public async Task<IActionResult> DeleteDraft(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteDraftConfigurationAsync(id, cancellationToken);
        return OkData(new { deleted = true, id }, "Draft onboarding pack deleted.");
    }
}
