#nullable enable
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.DBContext;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public interface IGlobalOnboardingService
{
    Task<IReadOnlyList<GobCountryOptionDto>> GetCountriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GobStageLibraryItemDto>> GetStageLibraryAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GobConfigurationSummaryDto>> ListConfigurationsAsync(GobPackListFilterDto filter, CancellationToken cancellationToken);
    Task<GobPackFacetsDto> GetPackFacetsAsync(CancellationToken cancellationToken);
    IReadOnlyList<GobStarterTemplateDto> GetStarterTemplates();
    Task<GobConfigurationDetailDto> UseStarterTemplateAsync(string templateCode, UseGobTemplateDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> ImportTemplateAsync(ImportGobTemplateDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> GetConfigurationByCountryAsync(string countryCode, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> GetConfigurationByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> CreateConfigurationAsync(CreateGobConfigurationDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> UpdateConfigurationAsync(Guid id, UpdateGobConfigurationDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> CloneConfigurationAsync(Guid id, CloneGobConfigurationDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> ArchiveConfigurationAsync(Guid id, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> RestoreConfigurationAsync(Guid id, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> RestoreVersionToDraftAsync(Guid configurationId, Guid versionId, CancellationToken cancellationToken);
    Task DeleteDraftConfigurationAsync(Guid id, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> AddStageAsync(Guid configurationId, CreateGobStageDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> UpdateStageAsync(Guid configurationId, Guid stageId, UpdateGobStageDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> DuplicateStageAsync(Guid configurationId, Guid stageId, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> DeleteStageAsync(Guid configurationId, Guid stageId, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> ReorderStagesAsync(Guid configurationId, ReorderGobStagesDto dto, CancellationToken cancellationToken);
    Task<GobConfigurationDetailDto> ResetConfigurationAsync(Guid configurationId, CancellationToken cancellationToken);
    Task<GobLegacySyncResultDto> SyncLegacyMappingAsync(Guid configurationId, CancellationToken cancellationToken);
    Task<GobValidationResultDto> ValidateConfigurationAsync(Guid configurationId, CancellationToken cancellationToken);
    Task<GobPublishResultDto> PublishConfigurationAsync(Guid configurationId, PublishGobConfigurationDto? dto, CancellationToken cancellationToken);
    Task<GobStageConfigurationResponseDto> GetStageConfigurationAsync(Guid configurationId, Guid stageId, CancellationToken cancellationToken);
    Task<GobStageConfigurationResponseDto> SaveStageConfigurationAsync(Guid configurationId, Guid stageId, SaveGobStageConfigurationDto dto, CancellationToken cancellationToken);
    Task<GobValidationResultDto> ValidateStageConfigurationAsync(Guid configurationId, Guid stageId, CancellationToken cancellationToken);
    Task<GobFlowPreviewDto> PreviewConfigurationAsync(Guid configurationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GobVersionDto>> ListVersionsAsync(Guid configurationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GobAuditLogDto>> ListAuditLogsAsync(Guid configurationId, CancellationToken cancellationToken);
}

public sealed partial class GlobalOnboardingService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IGlobalOnboardingService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    [GeneratedRegex("[^A-Z0-9]+", RegexOptions.Compiled)]
    private static partial Regex CodeSanitizerRegex();

    public async Task<IReadOnlyList<GobCountryOptionDto>> GetCountriesAsync(CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStarterCountriesSeededAsync(companyId, cancellationToken);
        var sessionCountry = SessionCountryFilterOrNull();

        var configs = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted)
            .Include(c => c.Stages.Where(s => !s.IsDeleted))
            .OrderByDescending(c => c.IsDefault)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        if (sessionCountry is not null)
            configs = configs.Where(c => c.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();

        var byCountry = configs
            .GroupBy(c => c.CountryCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var results = new List<GobCountryOptionDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var starter in GlobalOnboardingStarterData.Countries)
        {
            if (sessionCountry is not null
                && !starter.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase))
                continue;

            seen.Add(starter.CountryCode);
            byCountry.TryGetValue(starter.CountryCode, out var list);
            var primary = list?.FirstOrDefault(x => x.IsDefault) ?? list?.FirstOrDefault();
            var stages = primary?.Stages.Where(s => !s.IsDeleted).ToList() ?? [];
            results.Add(new GobCountryOptionDto(
                starter.CountryCode,
                starter.CountryName,
                starter.RegionLabel,
                list?.Count ?? 0,
                primary?.PublicId,
                primary?.Status ?? "Draft",
                stages.Count(s => s.IsEnabled),
                stages.Count,
                primary?.PublishedVersionNumber));
        }

        foreach (var (code, list) in byCountry.OrderBy(kv => kv.Key))
        {
            if (seen.Contains(code)) continue;
            var primary = list.FirstOrDefault(x => x.IsDefault) ?? list.First();
            var stages = primary.Stages.Where(s => !s.IsDeleted).ToList();
            results.Add(new GobCountryOptionDto(
                primary.CountryCode,
                primary.CountryName,
                "International",
                list.Count,
                primary.PublicId,
                primary.Status,
                stages.Count(s => s.IsEnabled),
                stages.Count,
                primary.PublishedVersionNumber));
        }

        return results;
    }

    public async Task<IReadOnlyList<GobStageLibraryItemDto>> GetStageLibraryAsync(CancellationToken cancellationToken)
    {
        await EnsureStageLibrarySeededAsync(cancellationToken);

        var items = await db.GobStageLibraryItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(item => !item.IsDeleted && item.IsActive)
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);

        return items.Select(MapLibraryItem).ToList();
    }

    public async Task<IReadOnlyList<GobConfigurationSummaryDto>> ListConfigurationsAsync(
        GobPackListFilterDto filter,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStarterCountriesSeededAsync(companyId, cancellationToken);

        var effectiveCompanyId = filter.CompanyId is long reqCid && reqCid == companyId ? reqCid : companyId;

        var companyName = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Id == effectiveCompanyId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "Company";

        var query = db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.CompanyId == effectiveCompanyId && !c.IsDeleted)
            .Include(c => c.Stages.Where(s => !s.IsDeleted))
            .AsQueryable();

        var sessionCountry = SessionCountryFilterOrNull();
        if (sessionCountry is not null)
            query = query.Where(c => c.CountryCode == sessionCountry);

        // Category tab filter
        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var cat = filter.Category.Trim().ToLowerInvariant();
            if (cat == "india")
                query = query.Where(c => c.CountryCode == "IN");
            else if (cat == "uae")
                query = query.Where(c => c.CountryCode == "AE");
            else if (cat == "other")
                query = query.Where(c => c.CountryCode != "IN" && c.CountryCode != "AE");
        }

        if (!string.IsNullOrWhiteSpace(filter.CountryCode))
        {
            var cc = NormalizeCountryCode(filter.CountryCode);
            EnsureCountryInSession(cc);
            query = query.Where(c => c.CountryCode == cc);
        }

        if (!string.IsNullOrWhiteSpace(filter.LegalEntity))
        {
            var le = filter.LegalEntity.Trim();
            query = query.Where(c => c.LegalEntityName != null && c.LegalEntityName == le);
        }

        if (!string.IsNullOrWhiteSpace(filter.EmployeeType))
        {
            var et = filter.EmployeeType.Trim();
            query = query.Where(c => c.EmployeeTypeScope != null && c.EmployeeTypeScope == et);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var st = filter.Status.Trim();
            query = query.Where(c => c.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(c =>
                c.Name.Contains(term)
                || c.Code.Contains(term)
                || c.CountryName.Contains(term)
                || (c.Description != null && c.Description.Contains(term))
                || (c.LegalEntityName != null && c.LegalEntityName.Contains(term))
                || (c.EmployeeTypeScope != null && c.EmployeeTypeScope.Contains(term)));
        }

        var list = await query.ToListAsync(cancellationToken);

        var configIds = list.Select(c => c.Id).ToList();
        var assignedCounts = configIds.Count == 0
            ? new Dictionary<long, int>()
            : await db.GobCandidateAssignments
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.CompanyId == companyId && !a.IsDeleted && configIds.Contains(a.ConfigurationId))
                .GroupBy(a => a.ConfigurationId)
                .Select(g => new { ConfigurationId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ConfigurationId, x => x.Count, cancellationToken);

        var mapped = list.Select(c =>
        {
            var stages = c.Stages.Where(s => !s.IsDeleted).ToList();
            return new GobConfigurationSummaryDto(
                c.PublicId,
                c.Code,
                c.Name,
                c.Description,
                c.CountryCode,
                c.CountryName,
                c.CompanyId,
                companyName,
                c.LegalEntityName,
                c.DepartmentScope,
                c.EmployeeTypeScope,
                c.JobRoleScope,
                c.WorkLocationScope,
                c.Status,
                c.CurrentVersionNumber,
                c.PublishedVersionNumber,
                c.PublishedAtUtc,
                c.IsDefault,
                stages.Count(s => s.IsEnabled),
                stages.Count,
                AssignedCandidateCount: assignedCounts.GetValueOrDefault(c.Id, 0),
                c.ModifiedDate ?? c.CreatedDate);
        });

        var desc = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        mapped = (filter.SortBy ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "name" => desc ? mapped.OrderByDescending(x => x.Name) : mapped.OrderBy(x => x.Name),
            "code" => desc ? mapped.OrderByDescending(x => x.Code) : mapped.OrderBy(x => x.Code),
            "country" => desc ? mapped.OrderByDescending(x => x.CountryName) : mapped.OrderBy(x => x.CountryName),
            "stages" => desc ? mapped.OrderByDescending(x => x.TotalStageCount) : mapped.OrderBy(x => x.TotalStageCount),
            "status" => desc ? mapped.OrderByDescending(x => x.Status) : mapped.OrderBy(x => x.Status),
            "updated" => desc ? mapped.OrderByDescending(x => x.ModifiedOrCreatedUtc) : mapped.OrderBy(x => x.ModifiedOrCreatedUtc),
            _ => mapped
                .OrderByDescending(x => x.Status == "Published")
                .ThenByDescending(x => x.IsDefault)
                .ThenByDescending(x => x.ModifiedOrCreatedUtc),
        };

        return mapped.ToList();
    }

    public async Task<GobPackFacetsDto> GetPackFacetsAsync(CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStarterCountriesSeededAsync(companyId, cancellationToken);
        var sessionCountry = SessionCountryFilterOrNull();

        var configs = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted)
            .Select(c => new
            {
                c.CountryCode,
                c.CountryName,
                c.LegalEntityName,
                c.EmployeeTypeScope,
                c.Status,
            })
            .ToListAsync(cancellationToken);

        if (sessionCountry is not null)
            configs = configs.Where(c => c.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();

        var company = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Id == companyId)
            .Select(c => new { c.Id, c.Name })
            .FirstOrDefaultAsync(cancellationToken);

        var allCount = configs.Count;
        var indiaCount = configs.Count(c => c.CountryCode.Equals("IN", StringComparison.OrdinalIgnoreCase));
        var uaeCount = configs.Count(c => c.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase));
        var otherCount = allCount - indiaCount - uaeCount;

        var countries = configs
            .GroupBy(c => c.CountryCode.ToUpperInvariant())
            .Select(g => new GobFilterOptionDto(g.Key, g.First().CountryName))
            .OrderBy(x => x.Label)
            .ToList();

        var companies = company is not null
            ? new List<GobFilterOptionDto> { new(company.Id.ToString(), company.Name) }
            : [];

        var legalEntities = configs
            .Where(c => !string.IsNullOrWhiteSpace(c.LegalEntityName))
            .Select(c => c.LegalEntityName!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var employeeTypes = configs
            .Where(c => !string.IsNullOrWhiteSpace(c.EmployeeTypeScope))
            .Select(c => c.EmployeeTypeScope!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var statuses = new[] { "Draft", "Published", "Archived" }
            .Concat(configs.Select(c => c.Status))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new GobPackFacetsDto(
            allCount,
            indiaCount,
            uaeCount,
            otherCount,
            countries,
            companies,
            legalEntities,
            employeeTypes,
            statuses);
    }

    public IReadOnlyList<GobStarterTemplateDto> GetStarterTemplates()
    {
        var sessionCountry = SessionCountryFilterOrNull();
        return GlobalOnboardingStarterData.Templates
            .Where(t => sessionCountry is null
                || t.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase))
            .Select(t => new GobStarterTemplateDto(
                t.TemplateCode,
                t.Name,
                t.Description,
                t.CountryCode,
                t.CountryName,
                t.CategoryLabel,
                t.Stages.Count,
                t.Stages.Select(s => new GobStarterTemplateStageDto(
                    s.StageCode,
                    s.Name,
                    s.Description,
                    s.StageType,
                    s.Category,
                    s.IconKey,
                    s.IsMandatory,
                    s.IsConditional,
                    s.ConditionSummary,
                    s.StageOwner)).ToList()))
            .ToList();
    }

    public async Task<GobConfigurationDetailDto> UseStarterTemplateAsync(
        string templateCode,
        UseGobTemplateDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Pack name is required.");

        var template = GlobalOnboardingStarterData.FindTemplate(templateCode)
            ?? throw new KeyNotFoundException($"Starter template '{templateCode}' was not found.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStageLibrarySeededAsync(cancellationToken);

        var targetCountryCode = string.IsNullOrWhiteSpace(dto.CountryCode)
            ? template.CountryCode
            : NormalizeCountryCode(dto.CountryCode);
        var targetCountryName = !string.IsNullOrWhiteSpace(dto.CountryName)
            ? dto.CountryName.Trim()
            : template.CountryName;

        var code = await AllocateUniquePackCodeAsync(
            companyId,
            string.IsNullOrWhiteSpace(dto.Code) ? $"GOB-{targetCountryCode}-{SanitizeCode(dto.Name)}" : dto.Code,
            cancellationToken);

        var now = DateTime.UtcNow;
        var config = new GobOnboardingConfiguration
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = code,
            Name = dto.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? template.Description : dto.Description.Trim(),
            CountryCode = targetCountryCode,
            CountryName = targetCountryName,
            LegalEntityName = dto.LegalEntityName?.Trim(),
            DepartmentScope = dto.DepartmentScope?.Trim(),
            EmployeeTypeScope = dto.EmployeeTypeScope?.Trim(),
            Status = "Draft",
            CurrentVersionNumber = 1,
            IsDefault = false,
            CreatedDate = now,
            CreatedBy = currentUser.UserId,
            IsActive = true,
            IsDeleted = false,
        };

        db.GobOnboardingConfigurations.Add(config);
        await db.SaveChangesAsync(cancellationToken);

        var libraryItems = await db.GobStageLibraryItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted)
            .ToListAsync(cancellationToken);

        var order = 1;
        foreach (var seed in template.Stages)
        {
            var matchedLibrary = libraryItems.FirstOrDefault(l =>
                l.StageType.Equals(seed.StageType, StringComparison.OrdinalIgnoreCase));

            db.GobConfigurationStages.Add(new GobConfigurationStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ConfigurationId = config.Id,
                StageLibraryItemId = matchedLibrary?.Id,
                StageCode = seed.StageCode,
                Name = seed.Name,
                Description = seed.Description,
                StageType = seed.StageType,
                Category = seed.Category,
                IconKey = seed.IconKey,
                SortOrder = order++,
                IsEnabled = true,
                IsMandatory = seed.IsMandatory,
                IsConditional = seed.IsConditional,
                ConditionSummary = seed.ConditionSummary,
                CandidateVisible = seed.CandidateVisible,
                StageOwner = seed.StageOwner,
                Instructions = seed.Instructions,
                ConfigJson = string.IsNullOrWhiteSpace(seed.ConfigJson) || seed.ConfigJson == "{}"
                    ? GlobalOnboardingStarterData.SerializeStarterConfig(config.CountryCode, seed.StageCode, seed.Instructions)
                    : seed.ConfigJson,
                IsCustom = false,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
                IsDeleted = false,
            });
        }

        await WriteAuditAsync(
            companyId,
            config.Id,
            "TemplateUsed",
            $"Created draft pack '{config.Name}' ({config.Code}) from starter template '{template.Name}'.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> ImportTemplateAsync(
        ImportGobTemplateDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Pack name is required for import.");

        if (string.IsNullOrWhiteSpace(dto.CountryCode))
            throw new ArgumentException("Country code is required for import.");

        // If importing from a built-in starter template code without custom stages, delegate cleanly
        if (!string.IsNullOrWhiteSpace(dto.SourceTemplateCode) && (dto.Stages is null || dto.Stages.Count == 0))
        {
            return await UseStarterTemplateAsync(
                dto.SourceTemplateCode,
                new UseGobTemplateDto(
                    dto.Name,
                    dto.Code,
                    dto.CountryCode,
                    dto.CountryName,
                    dto.Description,
                    dto.LegalEntityName,
                    dto.DepartmentScope,
                    dto.EmployeeTypeScope),
                cancellationToken);
        }

        if (dto.Stages is null || dto.Stages.Count == 0)
            throw new ArgumentException("Import requires either a valid starter template or at least one stage definition.");

        if (dto.Stages.Count > 50)
            throw new ArgumentException("Imported pack cannot exceed 50 stages.");

        // Validate stage names & duplicate codes
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var st in dto.Stages)
        {
            if (string.IsNullOrWhiteSpace(st.Name))
                throw new ArgumentException("Every imported stage must include a non-empty stage name.");

            if (!string.IsNullOrWhiteSpace(st.StageCode))
            {
                var cleanCode = SanitizeCode(st.StageCode);
                if (!seenCodes.Add(cleanCode))
                    throw new ArgumentException($"Duplicate stage code '{cleanCode}' detected in imported template.");
            }

            if (!string.IsNullOrWhiteSpace(st.ConfigJson))
            {
                try { JsonDocument.Parse(st.ConfigJson); }
                catch (JsonException) { throw new ArgumentException($"Invalid ConfigJson on imported stage '{st.Name}'."); }
            }
        }

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStageLibrarySeededAsync(cancellationToken);

        var countryCode = NormalizeCountryCode(dto.CountryCode);
        var starter = GlobalOnboardingStarterData.FindCountry(countryCode);
        var countryName = !string.IsNullOrWhiteSpace(dto.CountryName)
            ? dto.CountryName.Trim()
            : starter?.CountryName ?? countryCode;

        var code = await AllocateUniquePackCodeAsync(
            companyId,
            string.IsNullOrWhiteSpace(dto.Code) ? $"GOB-{countryCode}-{SanitizeCode(dto.Name)}" : dto.Code,
            cancellationToken);

        var now = DateTime.UtcNow;
        var config = new GobOnboardingConfiguration
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = code,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            CountryCode = countryCode,
            CountryName = countryName,
            LegalEntityName = dto.LegalEntityName?.Trim(),
            DepartmentScope = dto.DepartmentScope?.Trim(),
            EmployeeTypeScope = dto.EmployeeTypeScope?.Trim(),
            Status = "Draft",
            CurrentVersionNumber = 1,
            IsDefault = false,
            CreatedDate = now,
            CreatedBy = currentUser.UserId,
            IsActive = true,
            IsDeleted = false,
        };

        db.GobOnboardingConfigurations.Add(config);
        await db.SaveChangesAsync(cancellationToken);

        var allocatedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var order = 1;
        foreach (var st in dto.Stages)
        {
            var stageCode = AllocateUniqueStageCode(
                string.IsNullOrWhiteSpace(st.StageCode) ? st.Name : st.StageCode,
                allocatedCodes);
            allocatedCodes.Add(stageCode);

            db.GobConfigurationStages.Add(new GobConfigurationStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ConfigurationId = config.Id,
                StageCode = stageCode,
                Name = st.Name.Trim(),
                Description = (st.Description ?? string.Empty).Trim(),
                StageType = string.IsNullOrWhiteSpace(st.StageType) ? "Custom Step" : st.StageType.Trim(),
                Category = string.IsNullOrWhiteSpace(st.Category) ? "Custom" : st.Category.Trim(),
                IconKey = string.IsNullOrWhiteSpace(st.IconKey) ? "layers" : st.IconKey.Trim(),
                SortOrder = order++,
                IsEnabled = st.IsEnabled,
                IsMandatory = st.IsMandatory,
                IsConditional = st.IsConditional,
                ConditionSummary = st.IsConditional ? st.ConditionSummary?.Trim() : null,
                CandidateVisible = st.CandidateVisible,
                StageOwner = string.IsNullOrWhiteSpace(st.StageOwner) ? "HR Admin" : st.StageOwner.Trim(),
                Instructions = st.Instructions?.Trim(),
                ConfigJson = string.IsNullOrWhiteSpace(st.ConfigJson) ? "{}" : st.ConfigJson,
                IsCustom = false,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
                IsDeleted = false,
            });
        }

        await WriteAuditAsync(
            companyId,
            config.Id,
            "TemplateImported",
            $"Imported onboarding pack '{config.Name}' ({config.Code}) with {dto.Stages.Count} stages.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> GetConfigurationByCountryAsync(
        string countryCode,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStarterCountriesSeededAsync(companyId, cancellationToken);

        var normalized = NormalizeCountryCode(countryCode);
        EnsureCountryInSession(normalized);
        var config = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted && c.CountryCode == normalized)
            .OrderByDescending(c => c.IsDefault)
            .ThenBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config is null)
            throw new KeyNotFoundException($"No Global Onboarding configuration found for country '{normalized}'.");

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> GetConfigurationByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(id, companyId, cancellationToken);
        EnsureCountryInSession(config.CountryCode);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> CreateConfigurationAsync(
        CreateGobConfigurationDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Pack name is required.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        await EnsureStageLibrarySeededAsync(cancellationToken);

        var countryCode = NormalizeCountryCode(dto.CountryCode);
        var starter = GlobalOnboardingStarterData.FindCountry(countryCode);
        var countryName = !string.IsNullOrWhiteSpace(dto.CountryName)
            ? dto.CountryName.Trim()
            : starter?.CountryName ?? countryCode;

        var code = await AllocateUniquePackCodeAsync(
            companyId,
            string.IsNullOrWhiteSpace(dto.Code) ? $"GOB-{countryCode}-{SanitizeCode(dto.Name)}" : dto.Code,
            cancellationToken);

        var hasDefaultForCountry = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AnyAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.CountryCode == countryCode && c.IsDefault, cancellationToken);

        var now = DateTime.UtcNow;
        var config = new GobOnboardingConfiguration
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = code,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            CountryCode = countryCode,
            CountryName = countryName,
            LegalEntityName = dto.LegalEntityName?.Trim(),
            DepartmentScope = dto.DepartmentScope?.Trim(),
            EmployeeTypeScope = dto.EmployeeTypeScope?.Trim(),
            JobRoleScope = dto.JobRoleScope?.Trim(),
            WorkLocationScope = dto.WorkLocationScope?.Trim(),
            Status = "Draft",
            CurrentVersionNumber = 1,
            IsDefault = !hasDefaultForCountry,
            CreatedDate = now,
            CreatedBy = currentUser.UserId,
            IsActive = true,
            IsDeleted = false,
        };

        db.GobOnboardingConfigurations.Add(config);
        await db.SaveChangesAsync(cancellationToken);

        if (dto.CloneFromConfigurationId is Guid cloneFromId)
        {
            var source = await RequireConfigurationAsync(cloneFromId, companyId, cancellationToken);
            var sourceStages = await db.GobConfigurationStages
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.ConfigurationId == source.Id && !s.IsDeleted)
                .OrderBy(s => s.SortOrder)
                .ToListAsync(cancellationToken);

            foreach (var src in sourceStages)
            {
                db.GobConfigurationStages.Add(CloneStageEntity(src, companyId, config.Id, now));
            }
        }
        else if (dto.SeedStarterStages && starter is not null)
        {
            await SeedStarterStagesForConfigAsync(config, starter, cancellationToken);
        }

        await WriteAuditAsync(companyId, config.Id, "ConfigurationCreated", $"Created onboarding pack '{config.Name}' ({config.CountryName}).", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> UpdateConfigurationAsync(
        Guid id,
        UpdateGobConfigurationDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Pack name is required.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(id, companyId, cancellationToken);

        config.Name = dto.Name.Trim();
        config.Description = dto.Description?.Trim();
        config.LegalEntityName = dto.LegalEntityName?.Trim();
        config.DepartmentScope = dto.DepartmentScope?.Trim();
        config.EmployeeTypeScope = dto.EmployeeTypeScope?.Trim();
        config.JobRoleScope = dto.JobRoleScope?.Trim();
        config.WorkLocationScope = dto.WorkLocationScope?.Trim();
        if (dto.MetadataJson is not null)
            config.MetadataJson = dto.MetadataJson;
        config.ModifiedDate = DateTime.UtcNow;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(companyId, config.Id, "ConfigurationUpdated", $"Updated pack metadata for '{config.Name}'.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> CloneConfigurationAsync(
        Guid id,
        CloneGobConfigurationDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var source = await RequireConfigurationAsync(id, companyId, cancellationToken);

        var targetName = string.IsNullOrWhiteSpace(dto.Name)
            ? $"{source.Name} (Copy)"
            : dto.Name.Trim();

        return await CreateConfigurationAsync(new CreateGobConfigurationDto(
            Name: targetName,
            Code: dto.Code,
            Description: source.Description,
            CountryCode: string.IsNullOrWhiteSpace(dto.CountryCode) ? source.CountryCode : dto.CountryCode,
            CountryName: string.IsNullOrWhiteSpace(dto.CountryName) ? source.CountryName : dto.CountryName,
            LegalEntityName: dto.LegalEntityName ?? source.LegalEntityName,
            DepartmentScope: dto.DepartmentScope ?? source.DepartmentScope,
            EmployeeTypeScope: dto.EmployeeTypeScope ?? source.EmployeeTypeScope,
            JobRoleScope: source.JobRoleScope,
            WorkLocationScope: source.WorkLocationScope,
            SeedStarterStages: false,
            CloneFromConfigurationId: source.PublicId), cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> ArchiveConfigurationAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(id, companyId, cancellationToken);

        if (string.Equals(config.Status, "Archived", StringComparison.OrdinalIgnoreCase))
            return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);

        config.Status = "Archived";
        config.IsActive = false;
        config.ModifiedDate = DateTime.UtcNow;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(
            companyId,
            config.Id,
            "ConfigurationArchived",
            $"Archived onboarding pack '{config.Name}' ({config.Code}).",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> RestoreConfigurationAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(id, companyId, cancellationToken);

        if (!string.Equals(config.Status, "Archived", StringComparison.OrdinalIgnoreCase))
            return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);

        config.Status = config.PublishedVersionNumber.HasValue ? "Published" : "Draft";
        config.IsActive = true;
        config.ModifiedDate = DateTime.UtcNow;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(
            companyId,
            config.Id,
            "ConfigurationRestored",
            $"Restored onboarding pack '{config.Name}' ({config.Code}) to {config.Status}.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> RestoreVersionToDraftAsync(
        Guid configurationId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var version = await db.GobConfigurationVersions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.PublicId == versionId && v.ConfigurationId == config.Id && !v.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Published version was not found.");

        using var doc = JsonDocument.Parse(version.SnapshotJson);
        if (!doc.RootElement.TryGetProperty("stages", out var stagesEl) || stagesEl.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Selected version snapshot does not contain stage definitions.");

        var restoredStages = JsonSerializer.Deserialize<List<GobStageDto>>(stagesEl.GetRawText(), JsonOptions) ?? [];

        var existingStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var existing in existingStages)
        {
            existing.IsDeleted = true;
            existing.ModifiedDate = now;
            existing.ModifiedBy = currentUser.UserId;
        }

        var order = 1;
        foreach (var st in restoredStages.OrderBy(s => s.SortOrder))
        {
            db.GobConfigurationStages.Add(new GobConfigurationStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ConfigurationId = config.Id,
                StageCode = st.StageCode,
                Name = st.Name,
                Description = st.Description,
                StageType = st.StageType,
                Category = st.Category,
                IconKey = st.IconKey,
                SortOrder = order++,
                IsEnabled = st.IsEnabled,
                IsMandatory = st.IsMandatory,
                IsConditional = st.IsConditional,
                ConditionSummary = st.ConditionSummary,
                CandidateVisible = st.CandidateVisible,
                StageOwner = st.StageOwner,
                Instructions = st.Instructions,
                ConfigJson = string.IsNullOrWhiteSpace(st.ConfigJson) ? "{}" : st.ConfigJson,
                IsCustom = st.IsCustom,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
                IsDeleted = false,
            });
        }

        config.Status = "Draft";
        config.CurrentVersionNumber = Math.Max(config.CurrentVersionNumber, (config.PublishedVersionNumber ?? 0) + 1);
        config.ModifiedDate = now;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(
            companyId,
            config.Id,
            "VersionRestoredToDraft",
            $"Restored published version v{version.VersionNumber} into editable draft v{config.CurrentVersionNumber}.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task DeleteDraftConfigurationAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(id, companyId, cancellationToken);

        if (string.Equals(config.Status, "Published", StringComparison.OrdinalIgnoreCase) || config.PublishedVersionNumber.HasValue)
            throw new InvalidOperationException("Published onboarding packs cannot be deleted. Archive the pack instead to preserve history.");

        var now = DateTime.UtcNow;
        config.IsDeleted = true;
        config.IsActive = false;
        config.ModifiedDate = now;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(
            companyId,
            config.Id,
            "ConfigurationDeleted",
            $"Deleted draft onboarding pack '{config.Name}' ({config.Code}).",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> AddStageAsync(
        Guid configurationId,
        CreateGobStageDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Stage name is required.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var existingStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        GobStageLibraryItem? libraryItem = null;
        if (dto.StageLibraryItemId is Guid libPublicId)
        {
            libraryItem = await db.GobStageLibraryItems
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.PublicId == libPublicId && !item.IsDeleted, cancellationToken);
        }

        var isCustom = dto.IsCustom
            || string.Equals(dto.StageType, "Custom Step", StringComparison.OrdinalIgnoreCase)
            || string.Equals(libraryItem?.Code, "CUSTOM_STEP", StringComparison.OrdinalIgnoreCase);

        var baseCode = !string.IsNullOrWhiteSpace(dto.StageCode)
            ? SanitizeCode(dto.StageCode)
            : SanitizeCode(dto.Name);

        if (string.IsNullOrWhiteSpace(baseCode))
            baseCode = "STAGE";

        var existingCodes = new HashSet<string>(existingStages.Select(s => s.StageCode), StringComparer.OrdinalIgnoreCase);

        if (!isCustom && libraryItem is { AllowMultiple: false } && existingCodes.Contains(baseCode))
            throw new InvalidOperationException($"Stage '{dto.Name}' already exists in this workflow. Duplicate or edit the existing stage instead.");

        var uniqueCode = AllocateUniqueStageCode(baseCode, existingCodes);

        var insertOrder = dto.InsertAtOrder is int pos && pos >= 1 && pos <= existingStages.Count + 1
            ? pos
            : existingStages.Count + 1;

        foreach (var existing in existingStages.Where(s => s.SortOrder >= insertOrder))
        {
            existing.SortOrder += 1;
        }

        var now = DateTime.UtcNow;
        var stage = new GobConfigurationStage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ConfigurationId = config.Id,
            StageLibraryItemId = libraryItem?.Id,
            StageCode = uniqueCode,
            Name = dto.Name.Trim(),
            Description = (dto.Description ?? libraryItem?.Description ?? string.Empty).Trim(),
            StageType = string.IsNullOrWhiteSpace(dto.StageType) ? (libraryItem?.StageType ?? "Custom Step") : dto.StageType.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? (libraryItem?.Category ?? "Custom") : dto.Category.Trim(),
            IconKey = string.IsNullOrWhiteSpace(dto.IconKey) ? (libraryItem?.IconKey ?? "layers") : dto.IconKey.Trim(),
            SortOrder = insertOrder,
            IsEnabled = dto.IsEnabled,
            IsMandatory = dto.IsMandatory,
            IsConditional = dto.IsConditional,
            ConditionSummary = dto.ConditionSummary?.Trim(),
            CandidateVisible = dto.CandidateVisible,
            StageOwner = string.IsNullOrWhiteSpace(dto.StageOwner) ? (libraryItem?.DefaultOwner ?? "HR Admin") : dto.StageOwner.Trim(),
            Instructions = dto.Instructions?.Trim(),
            ConfigJson = string.IsNullOrWhiteSpace(dto.ConfigJson) ? (libraryItem?.DefaultConfigJson ?? "{}") : dto.ConfigJson,
            IsCustom = isCustom,
            CreatedDate = now,
            CreatedBy = currentUser.UserId,
            IsDeleted = false,
        };

        db.GobConfigurationStages.Add(stage);
        MarkDraftModified(config, now);

        await WriteAuditAsync(companyId, config.Id, "StageAdded", $"Added stage '{stage.Name}' ({stage.StageType}) to '{config.Name}'.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> UpdateStageAsync(
        Guid configurationId,
        Guid stageId,
        UpdateGobStageDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stage = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.ConfigurationId == config.Id && s.PublicId == stageId && !s.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        if (dto.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Stage name cannot be empty.");
            stage.Name = dto.Name.Trim();
        }
        if (dto.Description is not null) stage.Description = dto.Description.Trim();
        if (dto.StageType is not null && !string.IsNullOrWhiteSpace(dto.StageType)) stage.StageType = dto.StageType.Trim();
        if (dto.Category is not null && !string.IsNullOrWhiteSpace(dto.Category)) stage.Category = dto.Category.Trim();
        if (dto.IconKey is not null && !string.IsNullOrWhiteSpace(dto.IconKey)) stage.IconKey = dto.IconKey.Trim();
        if (dto.IsEnabled.HasValue) stage.IsEnabled = dto.IsEnabled.Value;
        if (dto.IsMandatory.HasValue) stage.IsMandatory = dto.IsMandatory.Value;
        if (dto.IsConditional.HasValue) stage.IsConditional = dto.IsConditional.Value;
        if (dto.ConditionSummary is not null) stage.ConditionSummary = string.IsNullOrWhiteSpace(dto.ConditionSummary) ? null : dto.ConditionSummary.Trim();
        if (dto.CandidateVisible.HasValue) stage.CandidateVisible = dto.CandidateVisible.Value;
        if (dto.StageOwner is not null && !string.IsNullOrWhiteSpace(dto.StageOwner)) stage.StageOwner = dto.StageOwner.Trim();
        if (dto.Instructions is not null) stage.Instructions = string.IsNullOrWhiteSpace(dto.Instructions) ? null : dto.Instructions.Trim();
        if (dto.ConfigJson is not null && !string.IsNullOrWhiteSpace(dto.ConfigJson)) stage.ConfigJson = dto.ConfigJson;

        var now = DateTime.UtcNow;
        stage.ModifiedDate = now;
        stage.ModifiedBy = currentUser.UserId;
        MarkDraftModified(config, now);

        await WriteAuditAsync(companyId, config.Id, "StageUpdated", $"Updated stage '{stage.Name}' (Enabled: {stage.IsEnabled}).", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> DuplicateStageAsync(
        Guid configurationId,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var source = stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var existingCodes = new HashSet<string>(stages.Select(s => s.StageCode), StringComparer.OrdinalIgnoreCase);
        var newCode = AllocateUniqueStageCode($"{source.StageCode}_COPY", existingCodes);
        var insertOrder = source.SortOrder + 1;

        foreach (var s in stages.Where(s => s.SortOrder >= insertOrder))
            s.SortOrder += 1;

        var now = DateTime.UtcNow;
        var copy = CloneStageEntity(source, companyId, config.Id, now);
        copy.StageCode = newCode;
        copy.Name = $"{source.Name} (Copy)";
        copy.SortOrder = insertOrder;
        copy.IsCustom = true;

        db.GobConfigurationStages.Add(copy);
        MarkDraftModified(config, now);

        await WriteAuditAsync(companyId, config.Id, "StageDuplicated", $"Duplicated stage '{source.Name}' as '{copy.Name}'.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> DeleteStageAsync(
        Guid configurationId,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var target = stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var now = DateTime.UtcNow;
        target.IsDeleted = true;
        target.ModifiedDate = now;
        target.ModifiedBy = currentUser.UserId;

        var order = 1;
        foreach (var remaining in stages.Where(s => s.Id != target.Id))
            remaining.SortOrder = order++;

        MarkDraftModified(config, now);
        await WriteAuditAsync(companyId, config.Id, "StageRemoved", $"Removed stage '{target.Name}' from '{config.Name}'.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> ReorderStagesAsync(
        Guid configurationId,
        ReorderGobStagesDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        if (dto.OrderedStageIds is null || dto.OrderedStageIds.Count == 0)
            throw new ArgumentException("OrderedStageIds cannot be empty.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var byPublicId = stages.ToDictionary(s => s.PublicId);
        var order = 1;
        var touched = new HashSet<Guid>();

        foreach (var publicId in dto.OrderedStageIds)
        {
            if (byPublicId.TryGetValue(publicId, out var stage) && touched.Add(publicId))
            {
                stage.SortOrder = order++;
                stage.ModifiedDate = DateTime.UtcNow;
                stage.ModifiedBy = currentUser.UserId;
            }
        }

        // Preserve any stages omitted from payload at the end in their existing relative order
        foreach (var remaining in stages.Where(s => !touched.Contains(s.PublicId)))
        {
            remaining.SortOrder = order++;
        }

        MarkDraftModified(config, DateTime.UtcNow);
        await WriteAuditAsync(companyId, config.Id, "StagesReordered", $"Reordered {stages.Count} stages in '{config.Name}'.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public async Task<GobConfigurationDetailDto> ResetConfigurationAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var starter = GlobalOnboardingStarterData.FindCountry(config.CountryCode)
            ?? throw new InvalidOperationException($"No default starter template is available for country '{config.CountryCode}'.");

        await EnsureStageLibrarySeededAsync(cancellationToken);

        var existingStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var stage in existingStages)
        {
            stage.IsDeleted = true;
            stage.ModifiedDate = now;
            stage.ModifiedBy = currentUser.UserId;
        }

        await SeedStarterStagesForConfigAsync(config, starter, cancellationToken);
        MarkDraftModified(config, now);

        // Published historical versions in GobConfigurationVersion are intentionally preserved untouched.
        await WriteAuditAsync(companyId, config.Id, "ConfigurationReset", $"Reset draft workflow for '{config.Name}' ({config.CountryName}) back to starter template.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
    }

    public readonly record struct GobLegacySyncCounts(
        int StagesAdded,
        int StagesUpdated,
        int SectionsAdded,
        int FieldsAdded,
        int DocumentsAdded)
    {
        public bool HasAnyChange =>
            StagesAdded > 0 || StagesUpdated > 0 || SectionsAdded > 0 || FieldsAdded > 0 || DocumentsAdded > 0;
    }

    public async Task<GobLegacySyncResultDto> SyncLegacyMappingAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        await EnsureStageLibrarySeededAsync(cancellationToken);

        var counts = await SyncConfigurationWithLegacyStarterAsync(db, config, currentUser.UserId, cancellationToken);
        if (counts.HasAnyChange)
        {
            MarkDraftModified(config, DateTime.UtcNow);
            await WriteAuditAsync(
                companyId,
                config.Id,
                "LegacyMappingSynced",
                $"Idempotently synced legacy onboarding mapping for '{config.Name}': +{counts.StagesAdded} stage(s), {counts.StagesUpdated} updated, +{counts.SectionsAdded} section(s), +{counts.FieldsAdded} field(s), +{counts.DocumentsAdded} document(s).",
                cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        var detail = await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
        var summary = counts.HasAnyChange
            ? $"Synced legacy flow: +{counts.StagesAdded} stage(s), +{counts.SectionsAdded} section(s), +{counts.FieldsAdded} field(s), +{counts.DocumentsAdded} document(s) ({counts.StagesUpdated} stage(s) updated)."
            : "Already up to date with the legacy onboarding flow (no missing stages, sections, fields, or documents).";

        return new GobLegacySyncResultDto(
            detail,
            counts.StagesAdded,
            counts.StagesUpdated,
            counts.SectionsAdded,
            counts.FieldsAdded,
            counts.DocumentsAdded,
            summary);
    }

    /// <summary>
    /// Idempotently merges missing stages, form sections, fields, documents, and capabilities from
    /// GlobalOnboardingStarterData into an existing configuration without duplicating entries or erasing custom HR fields.
    /// </summary>
    public static async Task<GobLegacySyncCounts> SyncConfigurationWithLegacyStarterAsync(
        HrmsDbContext db,
        GobOnboardingConfiguration config,
        long? actorUserId,
        CancellationToken cancellationToken)
    {
        var starter = GlobalOnboardingStarterData.FindCountry(config.CountryCode);
        if (starter is null)
            return default;

        var existingStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

        var libraryItems = await db.GobStageLibraryItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted)
            .ToListAsync(cancellationToken);

        var legacyPolicies = await db.CandidateOnboardingPolicies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.CompanyId == config.CompanyId && !p.IsDeleted && p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var legacyVideos = await db.CandidateOnboardingVideos
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.CompanyId == config.CompanyId && !v.IsDeleted && v.IsActive)
            .OrderBy(v => v.DisplayOrder)
            .ThenBy(v => v.Id)
            .ToListAsync(cancellationToken);

        var legacyQuiz = await db.CandidateOnboardingQuizzes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(q => q.CompanyId == config.CompanyId && !q.IsDeleted && q.IsActive)
            .OrderByDescending(q => q.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var isIndia = config.CountryCode.Equals("IN", StringComparison.OrdinalIgnoreCase);

        int stagesAdded = 0;
        int stagesUpdated = 0;
        int sectionsAdded = 0;
        int fieldsAdded = 0;
        int documentsAdded = 0;

        var byCode = existingStages
            .GroupBy(s => s.StageCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // 1. Add missing starter stages (e.g., PHOTO_CAPTURE, ESIGN on upgraded India packs)
        var newlyAddedStages = new List<(StarterStageSeed Seed, GobConfigurationStage Entity)>();
        foreach (var seed in starter.Stages)
        {
            if (byCode.ContainsKey(seed.StageCode))
                continue;

            var matchedLibrary = libraryItems.FirstOrDefault(l =>
                l.StageType.Equals(seed.StageType, StringComparison.OrdinalIgnoreCase)
                || l.Code.Equals(seed.StageCode, StringComparison.OrdinalIgnoreCase));

            var starterCfg = GlobalOnboardingStarterData.BuildStarterStageConfig(
                config.CountryCode,
                seed.StageCode,
                seed.Instructions,
                seed.StageType);

            if ((seed.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("POLICIES", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("VIDEOS", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("QUIZ", StringComparison.OrdinalIgnoreCase))
                && (legacyPolicies.Count > 0 || legacyVideos.Count > 0 || legacyQuiz is not null))
            {
                starterCfg = GlobalOnboardingLegacyMappingAdapter.ApplyCompanyLegacyInductionCatalog(
                    starterCfg,
                    legacyPolicies,
                    legacyVideos,
                    legacyQuiz);
            }

            var entity = new GobConfigurationStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = config.CompanyId,
                ConfigurationId = config.Id,
                StageLibraryItemId = matchedLibrary?.Id,
                StageCode = seed.StageCode,
                Name = seed.Name,
                Description = seed.Description,
                StageType = seed.StageType,
                Category = seed.Category,
                IconKey = seed.IconKey,
                SortOrder = existingStages.Count + newlyAddedStages.Count + 1,
                // India Induction is HR-optional once Policies/Videos/Quiz are dedicated stages.
                IsEnabled = !(isIndia && seed.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)),
                IsMandatory = seed.IsMandatory,
                IsConditional = seed.IsConditional,
                ConditionSummary = seed.ConditionSummary,
                CandidateVisible = seed.CandidateVisible,
                StageOwner = seed.StageOwner,
                Instructions = seed.Instructions,
                ConfigJson = JsonSerializer.Serialize(starterCfg, JsonOptions),
                IsCustom = false,
                CreatedDate = now,
                CreatedBy = actorUserId,
                IsDeleted = false,
            };

            db.GobConfigurationStages.Add(entity);
            existingStages.Add(entity);
            byCode[seed.StageCode] = entity;
            newlyAddedStages.Add((seed, entity));
            stagesAdded++;
        }

        // Re-align SortOrder from starter when enablement stages (Policies/Videos/Quiz/Photo/eSign) were added.
        if (newlyAddedStages.Count > 0)
        {
            var starterOrderMap = starter.Stages
                .Select((s, idx) => (s.StageCode, idx))
                .ToDictionary(x => x.StageCode, x => x.idx, StringComparer.OrdinalIgnoreCase);

            var orderedExisting = existingStages
                .OrderBy(s => starterOrderMap.GetValueOrDefault(s.StageCode, 500 + s.SortOrder))
                .ThenBy(s => s.SortOrder)
                .ThenBy(s => s.Id)
                .ToList();

            for (int i = 0; i < orderedExisting.Count; i++)
            {
                orderedExisting[i].SortOrder = i + 1;
            }
        }

        var hasDedicatedPhotoStage = byCode.ContainsKey("PHOTO_CAPTURE");
        var hasDedicatedESignStage = byCode.ContainsKey("ESIGN");
        var hasDedicatedPoliciesStage = byCode.ContainsKey("POLICIES");
        var hasDedicatedVideosStage = byCode.ContainsKey("VIDEOS");
        var hasDedicatedQuizStage = byCode.ContainsKey("QUIZ");

        // 2. Idempotently merge missing sections, fields, documents, and capabilities into existing stages
        foreach (var seed in starter.Stages)
        {
            if (!byCode.TryGetValue(seed.StageCode, out var stage))
                continue;
            if (newlyAddedStages.Any(n => n.Entity == stage))
                continue; // freshly created with complete starter config

            bool stageChanged = false;

            if (isIndia && seed.StageCode.Equals("EMPLOYMENT", StringComparison.OrdinalIgnoreCase)
                && stage.Name.Equals("Employment", StringComparison.OrdinalIgnoreCase))
            {
                stage.Name = "Experience";
                stageChanged = true;
            }
            if (isIndia && seed.StageCode.Equals("FINAL_CHECKLIST", StringComparison.OrdinalIgnoreCase)
                && stage.Name.Equals("Final Checklist", StringComparison.OrdinalIgnoreCase))
            {
                stage.Name = "Acknowledgement";
                stageChanged = true;
            }

            // Education & Experience forms live inside Candidate Registration — keep these stages HR-only.
            // Induction is always HR-only (never blocks candidate final submit).
            // CIBIL is candidate-facing (upload between Identity and Policies); HR still clears score later.
            if (seed.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase))
            {
                if (stage.CandidateVisible)
                {
                    stage.CandidateVisible = false;
                    stageChanged = true;
                }
                if (stage.IsMandatory)
                {
                    stage.IsMandatory = false;
                    stageChanged = true;
                }
                if (!string.Equals(stage.StageOwner, seed.StageOwner, StringComparison.Ordinal))
                {
                    stage.StageOwner = seed.StageOwner;
                    stageChanged = true;
                }
            }
            else if ((seed.StageCode.Equals("EDUCATION", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("EMPLOYMENT", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("CREDIT_CHECK_CIBIL", StringComparison.OrdinalIgnoreCase))
                && (stage.CandidateVisible != seed.CandidateVisible
                    || !string.Equals(stage.StageOwner, seed.StageOwner, StringComparison.Ordinal)
                    || (seed.StageCode.Equals("CREDIT_CHECK_CIBIL", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(stage.Instructions, seed.Instructions, StringComparison.Ordinal))))
            {
                stage.CandidateVisible = seed.CandidateVisible;
                stage.StageOwner = seed.StageOwner;
                if (seed.StageCode.Equals("CREDIT_CHECK_CIBIL", StringComparison.OrdinalIgnoreCase))
                    stage.Instructions = seed.Instructions;
                stageChanged = true;
            }

            if ((seed.StageCode.Equals("POLICIES", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("VIDEOS", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("QUIZ", StringComparison.OrdinalIgnoreCase))
                && !string.Equals(stage.IconKey, seed.IconKey, StringComparison.OrdinalIgnoreCase))
            {
                stage.IconKey = seed.IconKey;
                stageChanged = true;
            }

            GobStructuredStageConfigDto? currentCfg = null;
            if (!string.IsNullOrWhiteSpace(stage.ConfigJson) && stage.ConfigJson.Trim() != "{}")
            {
                try { currentCfg = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(stage.ConfigJson, JsonOptions); }
                catch (JsonException) { currentCfg = null; }
            }

            var starterCfg = GlobalOnboardingStarterData.BuildStarterStageConfig(
                config.CountryCode,
                seed.StageCode,
                stage.Instructions ?? seed.Instructions,
                stage.StageType);

            if ((seed.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("POLICIES", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("VIDEOS", StringComparison.OrdinalIgnoreCase)
                    || seed.StageCode.Equals("QUIZ", StringComparison.OrdinalIgnoreCase))
                && (legacyPolicies.Count > 0 || legacyVideos.Count > 0 || legacyQuiz is not null))
            {
                starterCfg = GlobalOnboardingLegacyMappingAdapter.ApplyCompanyLegacyInductionCatalog(
                    starterCfg,
                    legacyPolicies,
                    legacyVideos,
                    legacyQuiz);
            }

            if (currentCfg is null)
            {
                stage.ConfigJson = JsonSerializer.Serialize(starterCfg, JsonOptions);
                stage.ModifiedDate = now;
                stage.ModifiedBy = actorUserId;
                sectionsAdded += starterCfg.FormSectionConfigs?.Count ?? 0;
                fieldsAdded += starterCfg.FormFields?.Count ?? 0;
                documentsAdded += starterCfg.Documents?.Count ?? 0;
                stagesUpdated++;
                continue;
            }

            var (mergedCfg, secDelta, fldDelta, docDelta, capChanged) = MergeLegacyStageConfig(
                currentCfg,
                starterCfg,
                seed.StageCode,
                stage.StageType,
                isIndia,
                hasDedicatedPhotoStage,
                hasDedicatedESignStage,
                hasDedicatedPoliciesStage,
                hasDedicatedVideosStage,
                hasDedicatedQuizStage);
            if (secDelta > 0 || fldDelta > 0 || docDelta > 0 || capChanged)
            {
                stage.ConfigJson = JsonSerializer.Serialize(mergedCfg, JsonOptions);
                stageChanged = true;
                sectionsAdded += secDelta;
                fieldsAdded += fldDelta;
                documentsAdded += docDelta;
            }

            // Keep India CIBIL candidate-editable + mandatory report upload even on older pack JSON.
            if (isIndia && seed.StageCode.Equals("CREDIT_CHECK_CIBIL", StringComparison.OrdinalIgnoreCase))
            {
                var cfgForCibil = mergedCfg;
                try
                {
                    if (!string.IsNullOrWhiteSpace(stage.ConfigJson) && stage.ConfigJson.Trim() != "{}")
                        cfgForCibil = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(stage.ConfigJson, JsonOptions) ?? mergedCfg;
                }
                catch (JsonException)
                {
                    cfgForCibil = mergedCfg;
                }

                var basic = cfgForCibil.Basic ?? starterCfg.Basic ?? new GobStageBasicSettingsDto();
                var docs = (cfgForCibil.Documents ?? []).ToList();
                var report = docs.FirstOrDefault(d => d.Code.Equals("CIBIL_REPORT", StringComparison.OrdinalIgnoreCase));
                var cibilPatched = false;
                if (basic.CandidateEditable != true)
                {
                    basic = basic with { CandidateEditable = true };
                    cibilPatched = true;
                }
                if (report is not null && (!report.Mandatory || report.MinFiles < 1 || !report.CandidateUpload))
                {
                    var idx = docs.FindIndex(d => d.Code.Equals("CIBIL_REPORT", StringComparison.OrdinalIgnoreCase));
                    docs[idx] = report with
                    {
                        Mandatory = true,
                        Condition = "Always",
                        CandidateUpload = true,
                        MinFiles = Math.Max(1, report.MinFiles),
                    };
                    cibilPatched = true;
                }
                else if (report is null)
                {
                    var starterReport = (starterCfg.Documents ?? [])
                        .FirstOrDefault(d => d.Code.Equals("CIBIL_REPORT", StringComparison.OrdinalIgnoreCase));
                    if (starterReport is not null)
                    {
                        docs.Add(starterReport);
                        documentsAdded++;
                        cibilPatched = true;
                    }
                }

                if (cibilPatched)
                {
                    stage.ConfigJson = JsonSerializer.Serialize(
                        cfgForCibil with { Basic = basic, Documents = docs },
                        JsonOptions);
                    stageChanged = true;
                }
            }

            if (stageChanged)
            {
                stage.ModifiedDate = now;
                stage.ModifiedBy = actorUserId;
                stagesUpdated++;
            }
        }

        // Prefer Experience (EMPLOYMENT) before Education in pack SortOrder so Assign Pack
        // and candidate journey sync both show the rearranged order.
        if (AlignEmploymentBeforeEducationSortOrder(existingStages, now, actorUserId))
            stagesUpdated++;

        // Keep India journey order aligned with starter (Identity → CIBIL → Policies …).
        if (isIndia && AlignStagesToStarterSortOrder(existingStages, starter, now, actorUserId))
            stagesUpdated++;

        return new GobLegacySyncCounts(stagesAdded, stagesUpdated, sectionsAdded, fieldsAdded, documentsAdded);
    }

    /// <summary>
    /// Swaps SortOrder of EDUCATION and EMPLOYMENT when Education currently precedes Experience.
    /// </summary>
    private static bool AlignEmploymentBeforeEducationSortOrder(
        IList<GobConfigurationStage> stages,
        DateTime now,
        long? actorUserId)
    {
        var education = stages.FirstOrDefault(s => s.StageCode.Equals("EDUCATION", StringComparison.OrdinalIgnoreCase));
        var employment = stages.FirstOrDefault(s => s.StageCode.Equals("EMPLOYMENT", StringComparison.OrdinalIgnoreCase));
        if (education is null || employment is null)
            return false;
        if (employment.SortOrder < education.SortOrder)
            return false;

        (education.SortOrder, employment.SortOrder) = (employment.SortOrder, education.SortOrder);
        education.ModifiedDate = now;
        education.ModifiedBy = actorUserId;
        employment.ModifiedDate = now;
        employment.ModifiedBy = actorUserId;
        return true;
    }

    /// <summary>
    /// Re-sequences known starter stage codes to starter order while preserving non-starter stages at the end.
    /// </summary>
    private static bool AlignStagesToStarterSortOrder(
        IList<GobConfigurationStage> stages,
        StarterCountrySeed starter,
        DateTime now,
        long? actorUserId)
    {
        var starterOrder = starter.Stages
            .Select((s, idx) => (s.StageCode, idx))
            .ToDictionary(x => x.StageCode, x => x.idx, StringComparer.OrdinalIgnoreCase);

        var ordered = stages
            .OrderBy(s => starterOrder.GetValueOrDefault(s.StageCode, 500 + s.SortOrder))
            .ThenBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToList();

        var changed = false;
        for (var i = 0; i < ordered.Count; i++)
        {
            var expected = i + 1;
            if (ordered[i].SortOrder == expected) continue;
            ordered[i].SortOrder = expected;
            ordered[i].ModifiedDate = now;
            ordered[i].ModifiedBy = actorUserId;
            changed = true;
        }

        return changed;
    }

    public static (GobStructuredStageConfigDto Merged, int SectionsAdded, int FieldsAdded, int DocumentsAdded, bool CapabilitiesChanged)
        MergeLegacyStageConfig(
            GobStructuredStageConfigDto current,
            GobStructuredStageConfigDto starter,
            string stageCode,
            string stageType,
            bool isIndia,
            bool hasDedicatedPhotoStage,
            bool hasDedicatedESignStage,
            bool hasDedicatedPoliciesStage = false,
            bool hasDedicatedVideosStage = false,
            bool hasDedicatedQuizStage = false)
    {
        int secAdded = 0;
        int fldAdded = 0;
        int docAdded = 0;
        bool capChanged = false;

        // 1. Merge FormSectionConfigs by canonical key / title (preserving custom sections)
        var existingSections = (current.FormSectionConfigs ?? []).ToList();
        var existingFields = (current.FormFields ?? []).ToList();

        // Remove Experience Status tab from Candidate Registration (fresher lives on Experience section UI).
        if (stageCode.Equals("CANDIDATE_REGISTRATION", StringComparison.OrdinalIgnoreCase))
        {
            var removedStatus = existingSections.RemoveAll(s =>
                NormalizeSyncKey(s.Key) == "experiencestatus"
                || NormalizeSyncKey(s.Title) == "experiencestatus");
            var removedFresher = existingFields.RemoveAll(f =>
                f.Code.Equals("IS_FRESHER", StringComparison.OrdinalIgnoreCase)
                || NormalizeSyncKey(f.Section) == "experiencestatus");
            if (removedStatus > 0 || removedFresher > 0)
                capChanged = true;
        }

        // Capture any implicit sections referenced only in FormSections / FormFields
        var sectionTitlesSet = new HashSet<string>(
            existingSections.Select(s => NormalizeSyncKey(s.Title)),
            StringComparer.OrdinalIgnoreCase);
        var sectionKeysSet = new HashSet<string>(
            existingSections.Select(s => NormalizeSyncKey(s.Key)),
            StringComparer.OrdinalIgnoreCase);

        // Map legacy/starter section title aliases -> canonical starter section title
        var starterSections = (starter.FormSectionConfigs ?? []).ToList();
        var starterTitleByAlias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ss in starterSections)
        {
            starterTitleByAlias[NormalizeSyncKey(ss.Title)] = ss.Title;
            starterTitleByAlias[NormalizeSyncKey(ss.Key)] = ss.Title;
        }
        starterTitleByAlias["basicinformation"] = "Basic Info";
        starterTitleByAlias["contactdetails"] = "Contact";
        starterTitleByAlias["otherinformation"] = "Other";
        starterTitleByAlias["emergencycontact"] = "Emergency Contacts";
        starterTitleByAlias["educationqualifications"] = "Education";
        starterTitleByAlias["educationrecords"] = "Education";
        starterTitleByAlias["employmenthistory"] = "Experience";
        starterTitleByAlias["employmentrecords"] = "Experience";
        starterTitleByAlias["workexperience"] = "Experience";
        starterTitleByAlias["experience"] = "Experience";
        starterTitleByAlias["indiastatutoryidentitynumbers"] = "Aadhaar";

        // Determine canonical section map for existing sections
        var existingAliasToTitle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var es in existingSections)
        {
            existingAliasToTitle[NormalizeSyncKey(es.Title)] = es.Title;
            existingAliasToTitle[NormalizeSyncKey(es.Key)] = es.Title;
            if (starterTitleByAlias.TryGetValue(NormalizeSyncKey(es.Title), out var mapped)
                || starterTitleByAlias.TryGetValue(NormalizeSyncKey(es.Key), out mapped))
            {
                existingAliasToTitle[NormalizeSyncKey(mapped)] = es.Title;
            }
        }

        int nextSecOrder = existingSections.Count > 0 ? existingSections.Max(s => s.SortOrder) + 1 : 1;
        foreach (var ss in starterSections)
        {
            var normTitle = NormalizeSyncKey(ss.Title);
            var normKey = NormalizeSyncKey(ss.Key);
            if (sectionTitlesSet.Contains(normTitle) || sectionKeysSet.Contains(normKey) || existingAliasToTitle.ContainsKey(normTitle))
                continue;

            // Avoid adding redundant sections if equivalent already exists under alias
            existingSections.Add(ss with { SortOrder = nextSecOrder++ });
            sectionTitlesSet.Add(normTitle);
            sectionKeysSet.Add(normKey);
            existingAliasToTitle[normTitle] = ss.Title;
            existingAliasToTitle[normKey] = ss.Title;
            secAdded++;
        }

        // Keep Candidate Registration tab order aligned with starter (Education & Experience before Skills).
        for (int i = 0; i < existingSections.Count; i++)
        {
            var es = existingSections[i];
            var starterMatch = starterSections.FirstOrDefault(ss =>
                NormalizeSyncKey(ss.Title) == NormalizeSyncKey(es.Title)
                || NormalizeSyncKey(ss.Key) == NormalizeSyncKey(es.Key));
            if (starterMatch is null || es.SortOrder == starterMatch.SortOrder)
                continue;
            existingSections[i] = es with { SortOrder = starterMatch.SortOrder };
            capChanged = true;
        }

        // 2. Merge FormFields (preserving all custom fields like "Age", never duplicating equivalent codes/labels)
        var existingFieldLookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingGlobalNonRepeatableCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var repeatableTitleSet = existingSections.Where(s => s.Repeatable)
            .Select(s => NormalizeSyncKey(s.Title))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var ss in starterSections.Where(s => s.Repeatable))
            repeatableTitleSet.Add(NormalizeSyncKey(ss.Title));

        for (int i = 0; i < existingFields.Count; i++)
        {
            var ef = existingFields[i];
            // If HR manually created fields under generic "General" section and they match a starter field, move them into that starter section
            if (NormalizeSyncKey(ef.Section) == "general")
            {
                var matchedStarter = (starter.FormFields ?? []).FirstOrDefault(sf => FieldsEquivalent(ef, sf));
                if (matchedStarter is not null)
                {
                    var targetSec = existingAliasToTitle.TryGetValue(NormalizeSyncKey(matchedStarter.Section), out var t)
                        ? t
                        : matchedStarter.Section;
                    ef = ef with { Section = targetSec };
                    existingFields[i] = ef;
                    capChanged = true;
                }
            }

            var canonSec = NormalizeSyncKey(ef.Section);
            foreach (var alias in GetFieldCodeAliases(ef.Code))
            {
                existingFieldLookup.Add($"{canonSec}::{alias}");
                if (!repeatableTitleSet.Contains(canonSec))
                    existingGlobalNonRepeatableCodes.Add(alias);
            }
            existingFieldLookup.Add($"{canonSec}::lbl::{NormalizeSyncKey(ef.Label)}");
            if (!repeatableTitleSet.Contains(canonSec))
                existingGlobalNonRepeatableCodes.Add($"lbl::{NormalizeSyncKey(ef.Label)}");
        }

        int nextFieldOrder = existingFields.Count > 0 ? existingFields.Max(f => f.SortOrder) + 1 : 1;
        var existingFieldIds = new HashSet<string>(existingFields.Select(f => f.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var sf in starter.FormFields ?? [])
        {
            var targetSectionTitle = existingAliasToTitle.TryGetValue(NormalizeSyncKey(sf.Section), out var existingTitle)
                ? existingTitle
                : sf.Section;
            var canonTargetSec = NormalizeSyncKey(targetSectionTitle);
            bool isRepeatableSec = repeatableTitleSet.Contains(canonTargetSec);

            bool alreadyExists = GetFieldCodeAliases(sf.Code).Any(alias =>
                existingFieldLookup.Contains($"{canonTargetSec}::{alias}")
                || (!isRepeatableSec && existingGlobalNonRepeatableCodes.Contains(alias)))
                || existingFieldLookup.Contains($"{canonTargetSec}::lbl::{NormalizeSyncKey(sf.Label)}")
                || (!isRepeatableSec && existingGlobalNonRepeatableCodes.Contains($"lbl::{NormalizeSyncKey(sf.Label)}"));

            if (alreadyExists)
                continue;

            var fieldId = existingFieldIds.Contains(sf.Id) ? $"{sf.Id}-{Guid.NewGuid():N}"[..18] : sf.Id;
            existingFieldIds.Add(fieldId);
            existingFields.Add(sf with { Id = fieldId, Section = targetSectionTitle, SortOrder = nextFieldOrder++ });
            foreach (var alias in GetFieldCodeAliases(sf.Code))
            {
                existingFieldLookup.Add($"{canonTargetSec}::{alias}");
                if (!isRepeatableSec)
                    existingGlobalNonRepeatableCodes.Add(alias);
            }
            fldAdded++;
        }

        // Remove empty "General" section config if all fields were cleanly homed into structured sections
        if (existingSections.Any(s => NormalizeSyncKey(s.Title) == "general")
            && !existingFields.Any(f => NormalizeSyncKey(f.Section) == "general")
            && existingSections.Count > 1)
        {
            existingSections.RemoveAll(s => NormalizeSyncKey(s.Title) == "general");
            capChanged = true;
        }

        // 3. Merge Documents by canonical code (preserving existing custom documents)
        var existingDocs = (current.Documents ?? []).ToList();
        var existingDocCodes = new HashSet<string>(
            existingDocs.SelectMany(d => GetDocCodeAliases(d.Code)),
            StringComparer.OrdinalIgnoreCase);
        var existingDocIds = new HashSet<string>(existingDocs.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);
        int nextDocOrder = existingDocs.Count > 0 ? existingDocs.Max(d => d.SortOrder) + 1 : 1;

        foreach (var sd in starter.Documents ?? [])
        {
            if (GetDocCodeAliases(sd.Code).Any(a => existingDocCodes.Contains(a)))
                continue;

            var docId = existingDocIds.Contains(sd.Id) ? $"{sd.Id}-{Guid.NewGuid():N}"[..18] : sd.Id;
            existingDocIds.Add(docId);
            existingDocs.Add(sd with { Id = docId, SortOrder = nextDocOrder++ });
            foreach (var a in GetDocCodeAliases(sd.Code))
                existingDocCodes.Add(a);
            docAdded++;
        }

        // 4. Merge Capabilities (avoiding duplicate Photo/eSign on India once dedicated stages exist)
        var caps = current.Capabilities ?? new GobStageCapabilitiesConfigDto();
        var starterCaps = starter.Capabilities;

        if (isIndia && stageCode.Equals("CANDIDATE_REGISTRATION", StringComparison.OrdinalIgnoreCase) && hasDedicatedPhotoStage)
        {
            if (caps.Photo?.Enabled == true)
            {
                caps = caps with { Photo = caps.Photo with { Enabled = false, Required = false } };
                capChanged = true;
            }
        }
        if (isIndia && stageCode.Equals("FINAL_CHECKLIST", StringComparison.OrdinalIgnoreCase) && hasDedicatedESignStage)
        {
            if (caps.ESign?.Enabled == true)
            {
                caps = caps with { ESign = caps.ESign with { Enabled = false, Required = false } };
                capChanged = true;
            }
        }
        if (stageCode.Equals("PHOTO_CAPTURE", StringComparison.OrdinalIgnoreCase) && caps.Photo is null && starterCaps?.Photo is not null)
        {
            caps = caps with { Photo = starterCaps.Photo };
            capChanged = true;
        }
        if (stageCode.Equals("ESIGN", StringComparison.OrdinalIgnoreCase) && caps.ESign is null && starterCaps?.ESign is not null)
        {
            caps = caps with { ESign = starterCaps.ESign };
            capChanged = true;
        }
        if (stageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase) && starterCaps is not null)
        {
            // India: Policies/Videos/Quiz are dedicated stages — keep Induction acknowledgement-only.
            if (isIndia && (hasDedicatedPoliciesStage || hasDedicatedVideosStage || hasDedicatedQuizStage))
            {
                if (caps.Policies?.Enabled == true)
                {
                    caps = caps with { Policies = caps.Policies with { Enabled = false, Required = false } };
                    capChanged = true;
                }
                if (caps.Videos?.Enabled == true)
                {
                    caps = caps with { Videos = caps.Videos with { Enabled = false, Required = false } };
                    capChanged = true;
                }
                if (caps.Quiz?.Enabled == true)
                {
                    caps = caps with { Quiz = caps.Quiz with { Enabled = false, Required = false } };
                    capChanged = true;
                }
            }
            else
            {
                if (caps.Policies is null && starterCaps.Policies is not null) { caps = caps with { Policies = starterCaps.Policies }; capChanged = true; }
                if (caps.Videos is null && starterCaps.Videos is not null) { caps = caps with { Videos = starterCaps.Videos }; capChanged = true; }
                if (caps.Quiz is null && starterCaps.Quiz is not null) { caps = caps with { Quiz = starterCaps.Quiz }; capChanged = true; }
            }
        }
        if (stageCode.Equals("POLICIES", StringComparison.OrdinalIgnoreCase) && caps.Policies is null && starterCaps?.Policies is not null)
        {
            caps = caps with { Policies = starterCaps.Policies };
            capChanged = true;
        }
        if (stageCode.Equals("VIDEOS", StringComparison.OrdinalIgnoreCase) && caps.Videos is null && starterCaps?.Videos is not null)
        {
            caps = caps with { Videos = starterCaps.Videos };
            capChanged = true;
        }
        if (stageCode.Equals("QUIZ", StringComparison.OrdinalIgnoreCase) && caps.Quiz is null && starterCaps?.Quiz is not null)
        {
            caps = caps with { Quiz = starterCaps.Quiz };
            capChanged = true;
        }

        // Reconcile FormSections string list cleanly
        var sectionTitles = existingSections
            .OrderBy(s => s.SortOrder)
            .Select(s => s.Title)
            .Concat(existingFields.Select(f => f.Section))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var merged = current with
        {
            FormSections = sectionTitles,
            FormSectionConfigs = existingSections,
            FormFields = existingFields,
            Documents = existingDocs,
            Capabilities = caps,
        };

        // Keep explicit Activities[] synchronized when capabilities/forms/docs changed
        if (secAdded > 0 || fldAdded > 0 || docAdded > 0 || capChanged)
        {
            var refreshedActivities = GlobalOnboardingRuntimeHelpers.ResolveStageActivities(
                stageCode,
                stageType,
                merged with { Activities = null },
                candidateOnly: false);
            merged = merged with { Activities = refreshedActivities };
        }

        return (merged, secAdded, fldAdded, docAdded, capChanged);
    }

    private static string NormalizeSyncKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return new string(value.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    private static bool FieldsEquivalent(GobFormFieldDto a, GobFormFieldDto b)
    {
        var aAliases = GetFieldCodeAliases(a.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (GetFieldCodeAliases(b.Code).Any(aAliases.Contains))
            return true;
        return NormalizeSyncKey(a.Label) == NormalizeSyncKey(b.Label);
    }

    private static IEnumerable<string> GetFieldCodeAliases(string? code)
    {
        var norm = NormalizeSyncKey(code);
        if (string.IsNullOrEmpty(norm)) yield break;
        yield return norm;

        switch (norm)
        {
            case "dob":
            case "dateofbirth":
            case "familydob":
                yield return "dob";
                yield return "dateofbirth";
                break;
            case "phone":
            case "phonenumber":
            case "mobilenumber":
            case "mobile":
            case "referencephone":
            case "emergencyphone":
                yield return "phone";
                yield return "phonenumber";
                break;
            case "contactphone":
            case "familycontact":
                yield return "contactphone";
                yield return "familycontact";
                break;
            case "ifsc":
            case "ifsccode":
            case "bankroutingcode":
                yield return "ifsc";
                yield return "bankroutingcode";
                break;
            case "sameaspresentaddress":
            case "sameaspermanent":
                yield return "sameaspresentaddress";
                yield return "sameaspermanent";
                break;
            case "country":
            case "countryofresidence":
                yield return "country";
                yield return "countryofresidence";
                break;
            case "relationship":
            case "familyrelationship":
            case "emergencyrelationship":
                yield return "relationship";
                break;
            case "gender":
            case "familygender":
                yield return "gender";
                break;
            case "occupation":
            case "familyoccupation":
                yield return "occupation";
                break;
            case "organization":
            case "referenceorganization":
                yield return "organization";
                break;
            case "designation":
            case "referencedesignation":
            case "jobtitle":
                yield return "designation";
                yield return "jobtitle";
                break;
            case "email":
            case "referenceemail":
            case "emergencyemail":
                yield return "email";
                break;
            case "contactname":
            case "emergencyname":
                yield return "contactname";
                yield return "emergencyname";
                break;
            case "qualification":
            case "educationtype":
                yield return "qualification";
                yield return "educationtype";
                break;
            case "specialisation":
            case "specialization":
                yield return "specialisation";
                yield return "specialization";
                break;
            case "endyear":
            case "passingyear":
                yield return "endyear";
                yield return "passingyear";
                break;
            case "percentage":
            case "percentagecgpa":
            case "percentagegrade":
                yield return "percentage";
                yield return "percentagecgpa";
                break;
            case "companyname":
            case "employername":
                yield return "companyname";
                yield return "employername";
                break;
            case "location":
            case "worklocation":
                yield return "location";
                yield return "worklocation";
                break;
            case "reasonforleaving":
            case "leavingreason":
                yield return "reasonforleaving";
                yield return "leavingreason";
                break;
        }
    }

    private static IEnumerable<string> GetDocCodeAliases(string? code)
    {
        var norm = NormalizeSyncKey(code);
        if (string.IsNullOrEmpty(norm)) yield break;
        yield return norm;

        switch (norm)
        {
            case "aadhaarcopy":
            case "aadhaarcard":
                yield return "aadhaarcopy";
                yield return "aadhaarcard";
                break;
            case "passportcopy":
            case "passport":
                yield return "passportcopy";
                yield return "passport";
                break;
            case "uancopy":
            case "uancard":
                yield return "uancopy";
                yield return "uancard";
                break;
            case "visadocument":
            case "visacopy":
                yield return "visadocument";
                yield return "visacopy";
                break;
            case "educationcertificate":
            case "degreecertificate":
                yield return "educationcertificate";
                yield return "degreecertificate";
                break;
            case "experiencerelieving":
            case "relievingletter":
            case "experiencecertificate":
                yield return "experiencerelieving";
                yield return "relievingletter";
                break;
        }
    }

    public async Task<GobValidationResultDto> ValidateConfigurationAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        return EvaluateValidation(config, stages);
    }

    public async Task<GobPublishResultDto> PublishConfigurationAsync(
        Guid configurationId,
        PublishGobConfigurationDto? dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var validation = EvaluateValidation(config, stages);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors.FirstOrDefault()?.Message ?? "Configuration failed validation.";
            throw new InvalidOperationException($"Cannot publish onboarding flow: {firstError}");
        }

        var nextVersion = (config.PublishedVersionNumber ?? 0) + 1;
        var now = DateTime.UtcNow;
        var actorName = await ResolveActorNameAsync(cancellationToken);

        var snapshot = new
        {
            config.PublicId,
            config.Code,
            config.Name,
            config.CountryCode,
            config.CountryName,
            config.LegalEntityName,
            config.DepartmentScope,
            config.EmployeeTypeScope,
            VersionNumber = nextVersion,
            PublishedAtUtc = now,
            Stages = stages.Select(s =>
            {
                var hydrated = DeserializeOrHydrateStageConfig(config.CountryCode, s);
                var mapped = MapStage(s);
                return mapped with { ConfigJson = JsonSerializer.Serialize(hydrated, JsonOptions) };
            }).ToList(),
        };

        var version = new GobConfigurationVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ConfigurationId = config.Id,
            VersionNumber = nextVersion,
            Status = "Published",
            SnapshotJson = JsonSerializer.Serialize(snapshot, JsonOptions),
            ChangeSummary = string.IsNullOrWhiteSpace(dto?.ChangeSummary)
                ? $"Published v{nextVersion} with {stages.Count(s => s.IsEnabled)} active stages."
                : dto!.ChangeSummary!.Trim(),
            PublishedAtUtc = now,
            PublishedBy = currentUser.UserId,
            PublishedByName = actorName,
            CreatedDate = now,
            IsDeleted = false,
        };

        db.GobConfigurationVersions.Add(version);

        config.Status = "Published";
        config.PublishedVersionNumber = nextVersion;
        config.CurrentVersionNumber = nextVersion;
        config.PublishedAtUtc = now;
        config.PublishedBy = currentUser.UserId;
        config.ModifiedDate = now;
        config.ModifiedBy = currentUser.UserId;

        await WriteAuditAsync(companyId, config.Id, "ConfigurationPublished", $"Published '{config.Name}' as v{nextVersion} ({stages.Count(s => s.IsEnabled)} active stages).", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var detail = await BuildDetailDtoAsync(config.Id, companyId, cancellationToken);
        return new GobPublishResultDto(detail, MapVersion(version), validation);
    }

    public async Task<GobStageConfigurationResponseDto> GetStageConfigurationAsync(
        Guid configurationId,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stage = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.ConfigurationId == config.Id && s.PublicId == stageId && !s.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var structured = DeserializeOrHydrateStageConfig(config.CountryCode, stage);
        return BuildStageConfigResponse(config.PublicId, stage, structured);
    }

    public async Task<GobStageConfigurationResponseDto> SaveStageConfigurationAsync(
        Guid configurationId,
        Guid stageId,
        SaveGobStageConfigurationDto dto,
        CancellationToken cancellationToken)
    {
        EnsureCandidateFlowConfigureAccess();
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var allStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var stage = allStages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var validation = EvaluateStageValidation(stage, dto.Config, allStages);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors.FirstOrDefault()?.Message ?? "Stage configuration failed validation.";
            throw new ArgumentException(firstError);
        }

        var cibilRuleErrors = CibilEligibilityRuleEvaluator.Validate(dto.Config.Capabilities?.Verification?.CibilRuleEngine);
        if (cibilRuleErrors.Count > 0)
            throw new ArgumentException(cibilRuleErrors[0]);

        // Keep legacy AutoClearMinScore synchronized with the rule engine threshold for CREDIT stages.
        if (dto.Config.Capabilities?.Verification?.CibilRuleEngine is { Enabled: true } engine
            && (dto.Config.Capabilities.Verification.Checks?.Count ?? 0) > 0)
        {
            var checks = dto.Config.Capabilities.Verification.Checks!.ToList();
            var primary = checks[0];
            checks[0] = primary with
            {
                AutoClearMinScore = engine.ClearScoreThreshold,
                AllowZeroScoreClear = string.Equals(engine.ZeroScoreHandling, "Clear", StringComparison.OrdinalIgnoreCase),
                RequireMdApprovalOnException = engine.MdExceptionRequired,
            };
            dto = dto with
            {
                Config = dto.Config with
                {
                    Capabilities = dto.Config.Capabilities with
                    {
                        Verification = dto.Config.Capabilities.Verification with { Checks = checks },
                    },
                },
            };
        }

        if (!string.IsNullOrWhiteSpace(dto.Name)) stage.Name = dto.Name.Trim();
        if (dto.Description is not null) stage.Description = dto.Description.Trim();
        if (!string.IsNullOrWhiteSpace(dto.StageType)) stage.StageType = dto.StageType.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Category)) stage.Category = dto.Category.Trim();
        if (!string.IsNullOrWhiteSpace(dto.IconKey)) stage.IconKey = dto.IconKey.Trim();
        if (dto.IsEnabled.HasValue) stage.IsEnabled = dto.IsEnabled.Value;
        if (dto.IsMandatory.HasValue) stage.IsMandatory = dto.IsMandatory.Value;
        if (dto.IsConditional.HasValue) stage.IsConditional = dto.IsConditional.Value;
        if (dto.ConditionSummary is not null)
            stage.ConditionSummary = string.IsNullOrWhiteSpace(dto.ConditionSummary) ? null : dto.ConditionSummary.Trim();
        if (dto.CandidateVisible.HasValue) stage.CandidateVisible = dto.CandidateVisible.Value;
        if (!string.IsNullOrWhiteSpace(dto.StageOwner)) stage.StageOwner = dto.StageOwner.Trim();
        if (dto.Instructions is not null)
            stage.Instructions = string.IsNullOrWhiteSpace(dto.Instructions) ? null : dto.Instructions.Trim();

        // Sync condition summary from structured conditions if provided
        if (dto.Config.Conditions is { Rules.Count: > 0 })
        {
            stage.IsConditional = true;
            if (!string.IsNullOrWhiteSpace(dto.Config.Conditions.Summary))
                stage.ConditionSummary = dto.Config.Conditions.Summary.Trim();
        }

        // Sync instructions from structured instructions.DuringStage if present
        if (!string.IsNullOrWhiteSpace(dto.Config.Instructions?.DuringStage))
            stage.Instructions = dto.Config.Instructions!.DuringStage!.Trim();

        stage.ConfigJson = JsonSerializer.Serialize(dto.Config, JsonOptions);
        stage.ModifiedDate = DateTime.UtcNow;
        stage.ModifiedBy = currentUser.UserId;

        config.ModifiedDate = DateTime.UtcNow;
        config.ModifiedBy = currentUser.UserId;

        var docCount = dto.Config.Documents?.Count ?? 0;
        var fieldCount = dto.Config.FormFields?.Count ?? 0;
        await WriteAuditAsync(
            companyId,
            config.Id,
            "StageConfigured",
            $"Saved configuration for stage '{stage.Name}' ({docCount} documents, {fieldCount} form fields).",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return BuildStageConfigResponse(config.PublicId, stage, dto.Config);
    }

    public async Task<GobValidationResultDto> ValidateStageConfigurationAsync(
        Guid configurationId,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var allStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var stage = allStages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var structured = DeserializeOrHydrateStageConfig(config.CountryCode, stage);
        return EvaluateStageValidation(stage, structured, allStages);
    }

    private static readonly HashSet<string> AllowedDocFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "PDF", "JPG", "JPEG", "PNG", "WEBP", "DOC", "DOCX",
    };

    private static GobStructuredStageConfigDto DeserializeOrHydrateStageConfig(string countryCode, GobConfigurationStage stage)
    {
        if (!string.IsNullOrWhiteSpace(stage.ConfigJson) && stage.ConfigJson.Trim() != "{}")
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(stage.ConfigJson, JsonOptions);
                if (parsed is not null)
                {
                    var starter = GlobalOnboardingStarterData.BuildStarterStageConfig(countryCode, stage.StageCode, stage.Instructions, stage.StageType);
                    var needsInductionKitForms =
                        stage.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)
                        && (parsed.FormFields is null || parsed.FormFields.Count == 0
                            || !parsed.FormFields.Any(f =>
                                f.Code.Equals("POST_APPLIED_FOR", StringComparison.OrdinalIgnoreCase)
                                || f.Code.Equals("JOINING_DATE", StringComparison.OrdinalIgnoreCase)));
                    var hydrated = parsed with
                    {
                        Basic = parsed.Basic ?? starter.Basic,
                        Documents = (parsed.Documents is { Count: > 0 } ? parsed.Documents : null) ?? starter.Documents,
                        FormFields = needsInductionKitForms
                            ? (starter.FormFields ?? [])
                            : (parsed.FormFields ?? starter.FormFields ?? []),
                        FormSections = needsInductionKitForms
                            ? (starter.FormSections ?? ["General"])
                            : (parsed.FormSections is { Count: > 0 } ? parsed.FormSections : (starter.FormSections ?? ["General"])),
                        FormSectionConfigs = needsInductionKitForms
                            ? starter.FormSectionConfigs
                            : (parsed.FormSectionConfigs ?? starter.FormSectionConfigs),
                        ValidationRules = parsed.ValidationRules ?? [],
                        Conditions = parsed.Conditions ?? starter.Conditions,
                        Dependencies = parsed.Dependencies ?? starter.Dependencies,
                        Approvals = parsed.Approvals ?? starter.Approvals,
                        Instructions = parsed.Instructions ?? starter.Instructions,
                        DocumentRules = parsed.DocumentRules ?? starter.DocumentRules,
                        CompletionCriteria = parsed.CompletionCriteria ?? starter.CompletionCriteria,
                        Capabilities = parsed.Capabilities ?? starter.Capabilities,
                    };
                    var resolvedActivities = parsed.Activities is { Count: > 0 }
                        ? parsed.Activities
                        : GlobalOnboardingRuntimeHelpers.ResolveStageActivities(stage.StageCode, stage.StageType, hydrated, candidateOnly: false);
                    return hydrated with { Activities = resolvedActivities };
                }
            }
            catch (JsonException)
            {
                // Fall back to hydrated starter config
            }
        }

        return GlobalOnboardingStarterData.BuildStarterStageConfig(countryCode, stage.StageCode, stage.Instructions, stage.StageType);
    }

    private static GobStageConfigurationResponseDto BuildStageConfigResponse(
        Guid configurationPublicId,
        GobConfigurationStage stage,
        GobStructuredStageConfigDto config) => new(
            configurationPublicId,
            stage.PublicId,
            stage.StageCode,
            stage.Name,
            stage.Description,
            stage.StageType,
            stage.Category,
            stage.IconKey,
            stage.SortOrder,
            stage.IsEnabled,
            stage.IsMandatory,
            stage.IsConditional,
            stage.ConditionSummary,
            stage.CandidateVisible,
            stage.StageOwner,
            stage.Instructions,
            config);

    public static GobValidationResultDto EvaluateStageValidation(
        GobConfigurationStage stage,
        GobStructuredStageConfigDto cfg,
        IReadOnlyList<GobConfigurationStage> allStages)
    {
        var errors = new List<GobValidationIssueDto>();
        var warnings = new List<GobValidationIssueDto>();

        // 1. Validate Documents
        var docCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var doc in cfg.Documents ?? [])
        {
            if (string.IsNullOrWhiteSpace(doc.Name))
                errors.Add(new("DOC_NAME_REQUIRED", "Error", "Every document requirement must have a name.", stage.PublicId, stage.Name));

            var cleanDocCode = SanitizeCode(string.IsNullOrWhiteSpace(doc.Code) ? doc.Name : doc.Code);
            if (!string.IsNullOrWhiteSpace(cleanDocCode) && !docCodes.Add(cleanDocCode))
                errors.Add(new("DOC_DUPLICATE_CODE", "Error", $"Duplicate document code '{cleanDocCode}' in stage '{stage.Name}'.", stage.PublicId, stage.Name));

            if (doc.MaxSizeMb < 1 || doc.MaxSizeMb > 50)
                errors.Add(new("DOC_MAX_SIZE_INVALID", "Error", $"Document '{doc.Name}' max size must be between 1 MB and 50 MB.", stage.PublicId, stage.Name));

            var formats = doc.AllowedFormats ?? [];
            if (formats.Count == 0)
                errors.Add(new("DOC_FORMATS_REQUIRED", "Error", $"Document '{doc.Name}' must allow at least one file format.", stage.PublicId, stage.Name));
            else
            {
                var invalid = formats.FirstOrDefault(f => !AllowedDocFormats.Contains(f.Trim()));
                if (invalid is not null)
                    errors.Add(new("DOC_FORMAT_UNSUPPORTED", "Error", $"Unsupported file format '{invalid}' on document '{doc.Name}'.", stage.PublicId, stage.Name));
            }
        }

        // 2. Validate Form Fields (uniqueness scoped per repeatable section; flat sections share top-level namespace)
        var repeatableSectionTitles = (cfg.FormSectionConfigs ?? [])
            .Where(s => s.Repeatable)
            .Select(s => s.Title.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var fieldCodesByScope = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in cfg.FormFields ?? [])
        {
            if (string.IsNullOrWhiteSpace(field.Label))
                errors.Add(new("FIELD_LABEL_REQUIRED", "Error", "Every form field must have a label.", stage.PublicId, stage.Name));

            var cleanFieldCode = SanitizeCode(string.IsNullOrWhiteSpace(field.Code) ? field.Label : field.Code);
            var sectionTitle = (field.Section ?? string.Empty).Trim();
            var scope = repeatableSectionTitles.Contains(sectionTitle) ? sectionTitle : "__TOP__";
            if (!string.IsNullOrWhiteSpace(cleanFieldCode) && !fieldCodesByScope.Add($"{scope}::{cleanFieldCode}"))
            {
                var scopeMsg = scope == "__TOP__"
                    ? $"Duplicate form field code '{cleanFieldCode}'."
                    : $"Duplicate form field code '{cleanFieldCode}' in section '{sectionTitle}'.";
                errors.Add(new("FIELD_DUPLICATE_CODE", "Error", scopeMsg, stage.PublicId, stage.Name));
            }

            if (!string.IsNullOrWhiteSpace(field.RegexPattern))
            {
                if (field.RegexPattern.Length > 200)
                    errors.Add(new("FIELD_REGEX_TOO_LONG", "Error", $"Regex pattern on '{field.Label}' exceeds 200 characters.", stage.PublicId, stage.Name));
                else
                {
                    try { _ = new Regex(field.RegexPattern, RegexOptions.None, TimeSpan.FromMilliseconds(100)); }
                    catch (ArgumentException) { errors.Add(new("FIELD_REGEX_INVALID", "Error", $"Invalid regex pattern on field '{field.Label}'.", stage.PublicId, stage.Name)); }
                }
            }
        }

        // 3. Validate Validation Rules
        foreach (var rule in cfg.ValidationRules ?? [])
        {
            if (rule.Enabled && string.Equals(rule.RuleType, "Regex", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(rule.Value))
            {
                try { _ = new Regex(rule.Value, RegexOptions.None, TimeSpan.FromMilliseconds(100)); }
                catch (ArgumentException) { errors.Add(new("RULE_REGEX_INVALID", "Error", $"Invalid regex pattern in validation rule '{rule.Name}'.", stage.PublicId, stage.Name)); }
            }
        }

        // 4. Validate Dependencies (self & circular check)
        var depIds = cfg.Dependencies?.DependsOnStageIds ?? [];
        var stageByPublicId = allStages.ToDictionary(s => s.PublicId);
        foreach (var depId in depIds)
        {
            if (depId == stage.PublicId)
            {
                errors.Add(new("SELF_DEPENDENCY", "Error", $"Stage '{stage.Name}' cannot depend on itself.", stage.PublicId, stage.Name));
                continue;
            }
            if (!stageByPublicId.TryGetValue(depId, out var depStage))
            {
                errors.Add(new("MISSING_DEPENDENCY", "Error", "Stage references a dependency that no longer exists in this pack.", stage.PublicId, stage.Name));
                continue;
            }
            if (!depStage.IsEnabled)
                warnings.Add(new("DISABLED_DEPENDENCY", "Warning", $"Stage depends on disabled stage '{depStage.Name}'.", stage.PublicId, stage.Name));
        }

        // Detect cycle via DFS
        if (depIds.Count > 0 && HasDependencyCycle(stage.PublicId, depIds, allStages))
            errors.Add(new("CIRCULAR_DEPENDENCY", "Error", $"Circular dependency detected involving stage '{stage.Name}'.", stage.PublicId, stage.Name));

        // 5. Approvals warning
        if (cfg.Approvals is { ApprovalRequired: true } && (cfg.Approvals.Approvers is null || cfg.Approvals.Approvers.Count == 0))
            warnings.Add(new("APPROVERS_EMPTY", "Warning", "Approval is enabled but no approver role has been added yet.", stage.PublicId, stage.Name));

        // 6. Document Rules & Completion Criteria validation
        if (cfg.DocumentRules is { DefaultMaxFileSizeMb: < 1 or > 50 })
            errors.Add(new("DOC_RULES_MAX_SIZE", "Error", "Default maximum file size must be between 1 MB and 50 MB.", stage.PublicId, stage.Name));

        if (cfg.CompletionCriteria is { RequireQuizPass: true } cc && (cc.MinQuizScorePercent is null or < 1 or > 100))
            errors.Add(new("COMPLETION_QUIZ_SCORE", "Error", "Minimum quiz passing score must be between 1% and 100%.", stage.PublicId, stage.Name));

        // 7. Validate Enabled Optional Capabilities
        var caps = cfg.Capabilities;
        if (caps is not null)
        {
            if (caps.Policies is { Enabled: true } polCap)
            {
                var policies = polCap.Policies ?? [];
                if (policies.Count == 0)
                    errors.Add(new("CAP_POLICIES_EMPTY", "Error", $"Policies capability is enabled on '{stage.Name}' but no policies are configured.", stage.PublicId, stage.Name));
                foreach (var p in policies)
                {
                    if (string.IsNullOrWhiteSpace(p.Title))
                        errors.Add(new("CAP_POLICY_TITLE_REQUIRED", "Error", $"A policy item in '{stage.Name}' is missing a title.", stage.PublicId, stage.Name));
                    if (string.IsNullOrWhiteSpace(p.Content) && p.LinkedPolicyGuid is null)
                        errors.Add(new("CAP_POLICY_CONTENT_REQUIRED", "Error", $"Policy '{p.Title}' in '{stage.Name}' must have policy text or a linked HRMS policy.", stage.PublicId, stage.Name));
                }
            }

            if (caps.Videos is { Enabled: true } vidCap)
            {
                var videos = vidCap.Videos ?? [];
                if (videos.Count == 0)
                    errors.Add(new("CAP_VIDEOS_EMPTY", "Error", $"Videos capability is enabled on '{stage.Name}' but no videos are configured.", stage.PublicId, stage.Name));
                foreach (var v in videos)
                {
                    if (string.IsNullOrWhiteSpace(v.Title))
                        errors.Add(new("CAP_VIDEO_TITLE_REQUIRED", "Error", $"A video item in '{stage.Name}' is missing a title.", stage.PublicId, stage.Name));
                    if (string.IsNullOrWhiteSpace(v.VideoUrl) && v.LinkedVideoGuid is null)
                        errors.Add(new("CAP_VIDEO_URL_REQUIRED", "Error", $"Video '{v.Title}' in '{stage.Name}' must have a video URL or linked HRMS video.", stage.PublicId, stage.Name));
                    if (v.MinWatchPercent is < 1 or > 100)
                        errors.Add(new("CAP_VIDEO_WATCH_INVALID", "Error", $"Video '{v.Title}' minimum watch percentage must be between 1 and 100.", stage.PublicId, stage.Name));
                }
            }

            if (caps.Quiz is { Enabled: true } quizCap)
            {
                if (quizCap.PassingScorePercent is < 1 or > 100)
                    errors.Add(new("CAP_QUIZ_PASSING_INVALID", "Error", $"Quiz passing score on '{stage.Name}' must be between 1% and 100%.", stage.PublicId, stage.Name));
                if (quizCap.MaxAttempts is < 1 or > 20)
                    errors.Add(new("CAP_QUIZ_ATTEMPTS_INVALID", "Error", $"Quiz max attempts on '{stage.Name}' must be between 1 and 20.", stage.PublicId, stage.Name));
                var qs = quizCap.Questions ?? [];
                if (qs.Count == 0 && quizCap.LinkedQuizGuid is null)
                    errors.Add(new("CAP_QUIZ_QUESTIONS_EMPTY", "Error", $"Quiz capability is enabled on '{stage.Name}' but no questions are configured.", stage.PublicId, stage.Name));
                foreach (var q in qs)
                {
                    if (string.IsNullOrWhiteSpace(q.Prompt))
                        errors.Add(new("CAP_QUIZ_PROMPT_REQUIRED", "Error", $"A quiz question in '{stage.Name}' is missing its prompt.", stage.PublicId, stage.Name));
                    if (q.Options is null || q.Options.Count < 2)
                        errors.Add(new("CAP_QUIZ_OPTIONS_MIN", "Error", $"Quiz question '{q.Prompt}' must have at least 2 answer options.", stage.PublicId, stage.Name));
                    else if (q.CorrectOptionIndex < 0 || q.CorrectOptionIndex >= q.Options.Count)
                        errors.Add(new("CAP_QUIZ_ANSWER_INVALID", "Error", $"Quiz question '{q.Prompt}' has an out-of-range correct option index.", stage.PublicId, stage.Name));
                }
            }

            if (caps.Photo is { Enabled: true } photoCap && photoCap.MaxSizeMb is < 1 or > 25)
                errors.Add(new("CAP_PHOTO_SIZE_INVALID", "Error", $"Photo max file size on '{stage.Name}' must be between 1 MB and 25 MB.", stage.PublicId, stage.Name));

            if (caps.Tasks is { Enabled: true } taskCap && (taskCap.Tasks is null || taskCap.Tasks.Count == 0))
                warnings.Add(new("CAP_TASKS_EMPTY", "Warning", $"Task Management capability is enabled on '{stage.Name}' with no tasks defined yet.", stage.PublicId, stage.Name));

            if (caps.Verification is { Enabled: true } verCap && (verCap.Checks is null || verCap.Checks.Count == 0))
                warnings.Add(new("CAP_VERIFICATION_EMPTY", "Warning", $"Verification capability is enabled on '{stage.Name}' with no checks defined yet.", stage.PublicId, stage.Name));
        }

        // 8. Validate Stage-to-Activity Mappings (types, missing prerequisites, circular activity dependencies)
        foreach (var issue in GlobalOnboardingRuntimeHelpers.ValidateStageActivities(cfg, stage.PublicId, stage.Name))
        {
            if (issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase))
                errors.Add(issue);
            else
                warnings.Add(issue);
        }

        return new GobValidationResultDto(
            IsValid: errors.Count == 0,
            ActiveStageCount: allStages.Count(s => s.IsEnabled),
            DisabledStageCount: allStages.Count(s => !s.IsEnabled),
            Errors: errors,
            Warnings: warnings);
    }

    private static bool HasDependencyCycle(
        Guid startStageId,
        IReadOnlyList<Guid> overrideDepsForStart,
        IReadOnlyList<GobConfigurationStage> allStages)
    {
        var graph = new Dictionary<Guid, List<Guid>>();
        foreach (var st in allStages)
        {
            if (st.PublicId == startStageId)
            {
                graph[st.PublicId] = overrideDepsForStart.ToList();
                continue;
            }
            var deps = new List<Guid>();
            if (!string.IsNullOrWhiteSpace(st.ConfigJson) && st.ConfigJson.Trim() != "{}")
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(st.ConfigJson, JsonOptions);
                    if (parsed?.Dependencies?.DependsOnStageIds is { Count: > 0 } ids)
                        deps.AddRange(ids);
                }
                catch (JsonException) { }
            }
            graph[st.PublicId] = deps;
        }

        var visited = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        foreach (var next in overrideDepsForStart)
            stack.Push(next);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == startStageId) return true;
            if (!visited.Add(current)) continue;
            if (graph.TryGetValue(current, out var neighbors))
            {
                foreach (var n in neighbors)
                    stack.Push(n);
            }
        }
        return false;
    }

    public async Task<GobFlowPreviewDto> PreviewConfigurationAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == config.Id && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        var active = stages.Where(s => s.IsEnabled).Select(MapStage).ToList();
        var disabled = stages.Where(s => !s.IsEnabled).Select(MapStage).ToList();

        var stageDetails = new List<GobFlowPreviewStageDetailDto>();
        foreach (var st in stages.Where(s => s.IsEnabled))
        {
            GobStructuredStageConfigDto parsed;
            if (!string.IsNullOrWhiteSpace(st.ConfigJson) && st.ConfigJson.Trim() != "{}")
            {
                parsed = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(st.ConfigJson, JsonOptions)
                    ?? GlobalOnboardingStarterData.BuildStarterStageConfig(config.CountryCode, st.StageCode, st.Instructions);
            }
            else
            {
                parsed = GlobalOnboardingStarterData.BuildStarterStageConfig(config.CountryCode, st.StageCode, st.Instructions);
            }

            var resolvedActivities = GlobalOnboardingRuntimeHelpers.ResolveStageActivities(
                st.StageCode, st.StageType, parsed, candidateOnly: false);

            var sections = GlobalOnboardingRuntimeHelpers.ResolveFormSections(parsed);
            var enabledFields = (parsed.FormFields ?? []).Count(f => f.Enabled);
            var enabledDocs = (parsed.Documents ?? []).Count(d => d.Enabled);

            stageDetails.Add(new GobFlowPreviewStageDetailDto(
                st.PublicId,
                enabledFields > 0 ? sections.Count : 0,
                enabledFields,
                enabledDocs,
                resolvedActivities.Select(a => new GobFlowPreviewActivityDto(
                    a.ActivityCode,
                    a.ActivityType,
                    a.DisplayName,
                    a.Mandatory,
                    a.IsCore,
                    a.SortOrder,
                    a.DependsOnActivityCodes)).ToList()));
        }

        return new GobFlowPreviewDto(
            config.PublicId,
            config.Code,
            config.Name,
            config.CountryCode,
            config.CountryName,
            config.Status,
            config.CurrentVersionNumber,
            config.PublishedVersionNumber,
            active.Count,
            disabled.Count,
            active,
            disabled,
            stageDetails);
    }

    public async Task<IReadOnlyList<GobVersionDto>> ListVersionsAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var stageCount = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(s => s.ConfigurationId == config.Id && !s.IsDeleted, cancellationToken);

        var versionRows = await db.GobConfigurationVersions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.ConfigurationId == config.Id && !v.IsDeleted)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new
            {
                v.PublicId,
                v.VersionNumber,
                v.Status,
                v.ChangeSummary,
                v.PublishedAtUtc,
                v.PublishedByName,
            })
            .ToListAsync(cancellationToken);

        return versionRows
            .Select(v => new GobVersionDto(
                v.PublicId,
                v.VersionNumber,
                v.Status,
                v.ChangeSummary,
                v.PublishedAtUtc,
                v.PublishedByName,
                v.VersionNumber == config.CurrentVersionNumber
                || v.VersionNumber == config.PublishedVersionNumber
                    ? stageCount
                    : 0))
            .ToList();
    }

    public async Task<IReadOnlyList<GobAuditLogDto>> ListAuditLogsAsync(
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var config = await RequireConfigurationAsync(configurationId, companyId, cancellationToken);

        var logs = await db.GobAuditLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.ConfigurationId == config.Id)
            .OrderByDescending(l => l.CreatedDate)
            .Take(50)
            .ToListAsync(cancellationToken);

        return logs.Select(MapAudit).ToList();
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Internal helpers
    // ─────────────────────────────────────────────────────────────────────────────

    private async Task<long> ResolveCompanyIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.CompanyId is long cid && cid > 0)
            return cid;

        var fallback = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (fallback <= 0)
            throw new InvalidOperationException("No active company context is available for Global Onboarding.");

        return fallback;
    }

    /// <summary>
    /// Non-admin sessions are bound to JWT CountryCode (entity session). Null = system admin / unbound admin view.
    /// </summary>
    private string? SessionCountryFilterOrNull()
    {
        if (currentUser.IsSystemAdmin)
            return null;
        if (currentUser.Roles.Any(r => r.Contains("Super Admin", StringComparison.OrdinalIgnoreCase)))
            return null;
        if (string.IsNullOrWhiteSpace(currentUser.CountryCode))
            throw new UnauthorizedAccessException("Active legal entity country is required.");
        return currentUser.CountryCode.Trim().ToUpperInvariant();
    }

    private void EnsureCountryInSession(string countryCode)
    {
        var sessionCountry = SessionCountryFilterOrNull();
        if (sessionCountry is null) return;
        if (!countryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Onboarding configuration is outside the active legal entity country.");
    }

    private void EnsureCandidateFlowConfigureAccess()
    {
        if (currentUser.IsSystemAdmin)
            return;
        if (currentUser.Roles.Any(r => r.Contains("Super Admin", StringComparison.OrdinalIgnoreCase)))
            return;
        if (currentUser.Permissions.Contains(Hrms.Constant.Permissions.GlobalOnboarding.Configure)
            || currentUser.Permissions.Contains("global-onboarding.configure"))
            return;
        throw new UnauthorizedAccessException("Candidate Flow Configuration is restricted to Super Admin.");
    }

    private async Task EnsureStageLibrarySeededAsync(CancellationToken cancellationToken)
    {
        await SeedLock.WaitAsync(cancellationToken);
        try
        {
            await EnsureStageLibrarySeededCoreAsync(cancellationToken);
        }
        finally
        {
            SeedLock.Release();
        }
    }

    private async Task EnsureStageLibrarySeededCoreAsync(CancellationToken cancellationToken)
    {
        var existingCodes = await db.GobStageLibraryItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted)
            .Select(i => i.Code)
            .ToListAsync(cancellationToken);

        var set = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var missing = GlobalOnboardingStarterData.BuildStageLibrary()
            .Where(item => !set.Contains(item.Code))
            .ToList();

        if (missing.Count > 0)
        {
            db.GobStageLibraryItems.AddRange(missing);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task EnsureStarterCountriesSeededAsync(long companyId, CancellationToken cancellationToken)
    {
        await SeedLock.WaitAsync(cancellationToken);
        try
        {
            await EnsureStageLibrarySeededCoreAsync(cancellationToken);

            var existingCountryCodes = await db.GobOnboardingConfigurations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId && !c.IsDeleted)
                .Select(c => c.CountryCode)
                .ToListAsync(cancellationToken);

            var existingSet = new HashSet<string>(existingCountryCodes, StringComparer.OrdinalIgnoreCase);
            var seededAny = false;

            foreach (var starter in GlobalOnboardingStarterData.Countries)
            {
                if (existingSet.Contains(starter.CountryCode))
                    continue;

                var now = DateTime.UtcNow;
                var code = await AllocateUniquePackCodeAsync(companyId, starter.DefaultPackCode, cancellationToken);
                var config = new GobOnboardingConfiguration
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    Code = code,
                    Name = starter.DefaultPackName,
                    Description = starter.DefaultPackDescription,
                    CountryCode = starter.CountryCode,
                    CountryName = starter.CountryName,
                    Status = "Draft",
                    CurrentVersionNumber = 1,
                    IsDefault = true,
                    CreatedDate = now,
                    CreatedBy = currentUser.UserId,
                    IsActive = true,
                    IsDeleted = false,
                };

                db.GobOnboardingConfigurations.Add(config);
                await db.SaveChangesAsync(cancellationToken);

                await SeedStarterStagesForConfigAsync(config, starter, cancellationToken);
                await WriteAuditAsync(companyId, config.Id, "StarterSeeded", $"Initialized starter Global Onboarding pack for {starter.CountryName}.", cancellationToken);
                seededAny = true;
            }

            if (seededAny)
                await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            SeedLock.Release();
        }
    }

    private async Task SeedStarterStagesForConfigAsync(
        GobOnboardingConfiguration config,
        StarterCountrySeed starter,
        CancellationToken cancellationToken)
    {
        var libraryByType = await db.GobStageLibraryItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted)
            .ToListAsync(cancellationToken);

        // Read-only lookup of existing company legacy Induction catalog (policies, videos, quiz).
        // Never mutates legacy tables; seamlessly falls back to starter defaults if empty.
        var legacyPolicies = await db.CandidateOnboardingPolicies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.CompanyId == config.CompanyId && !p.IsDeleted && p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var legacyVideos = await db.CandidateOnboardingVideos
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.CompanyId == config.CompanyId && !v.IsDeleted && v.IsActive)
            .OrderBy(v => v.DisplayOrder)
            .ThenBy(v => v.Id)
            .ToListAsync(cancellationToken);

        var legacyQuiz = await db.CandidateOnboardingQuizzes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(q => q.CompanyId == config.CompanyId && !q.IsDeleted && q.IsActive)
            .OrderByDescending(q => q.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var order = 1;
        foreach (var seed in starter.Stages)
        {
            var matchedLibrary = libraryByType.FirstOrDefault(l =>
                l.StageType.Equals(seed.StageType, StringComparison.OrdinalIgnoreCase));

            string configJson;
            if (!string.IsNullOrWhiteSpace(seed.ConfigJson) && seed.ConfigJson != "{}")
            {
                configJson = seed.ConfigJson;
            }
            else
            {
                var starterCfg = GlobalOnboardingStarterData.BuildStarterStageConfig(
                    config.CountryCode,
                    seed.StageCode,
                    seed.Instructions,
                    seed.StageType);

                if (seed.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase) &&
                    (legacyPolicies.Count > 0 || legacyVideos.Count > 0 || legacyQuiz is not null))
                {
                    starterCfg = GlobalOnboardingLegacyMappingAdapter.ApplyCompanyLegacyInductionCatalog(
                        starterCfg,
                        legacyPolicies,
                        legacyVideos,
                        legacyQuiz);
                }

                configJson = JsonSerializer.Serialize(starterCfg, JsonOptions);
            }

            db.GobConfigurationStages.Add(new GobConfigurationStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = config.CompanyId,
                ConfigurationId = config.Id,
                StageLibraryItemId = matchedLibrary?.Id,
                StageCode = seed.StageCode,
                Name = seed.Name,
                Description = seed.Description,
                StageType = seed.StageType,
                Category = seed.Category,
                IconKey = seed.IconKey,
                SortOrder = order++,
                IsEnabled = true,
                IsMandatory = seed.IsMandatory,
                IsConditional = seed.IsConditional,
                ConditionSummary = seed.ConditionSummary,
                CandidateVisible = seed.CandidateVisible,
                StageOwner = seed.StageOwner,
                Instructions = seed.Instructions,
                ConfigJson = configJson,
                IsCustom = false,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
                IsDeleted = false,
            });
        }
    }

    private async Task<GobOnboardingConfiguration> RequireConfigurationAsync(
        Guid publicId,
        long companyId,
        CancellationToken cancellationToken)
    {
        var config = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.PublicId == publicId && c.CompanyId == companyId && !c.IsDeleted, cancellationToken);

        return config ?? throw new KeyNotFoundException("Global Onboarding configuration was not found.");
    }

    private async Task<GobConfigurationDetailDto> BuildDetailDtoAsync(
        long configurationId,
        long companyId,
        CancellationToken cancellationToken)
    {
        var config = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(c => c.Id == configurationId && c.CompanyId == companyId, cancellationToken);

        var stages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == configurationId && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

        // Project without SnapshotJson — full pack snapshots are multi‑MB and were causing
        // 30s+ reads → client abort → TaskCanceledException on ToListAsync.
        var versionRows = await db.GobConfigurationVersions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.ConfigurationId == configurationId && !v.IsDeleted)
            .OrderByDescending(v => v.VersionNumber)
            .Take(15)
            .Select(v => new
            {
                v.PublicId,
                v.VersionNumber,
                v.Status,
                v.ChangeSummary,
                v.PublishedAtUtc,
                v.PublishedByName,
            })
            .ToListAsync(cancellationToken);

        var audit = await db.GobAuditLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.CompanyId == companyId && a.ConfigurationId == configurationId)
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new
            {
                a.PublicId,
                a.Action,
                a.ActorName,
                a.Summary,
                a.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        var currentStageCount = stages.Count;
        var versions = versionRows
            .Select(v => new GobVersionDto(
                v.PublicId,
                v.VersionNumber,
                v.Status,
                v.ChangeSummary,
                v.PublishedAtUtc,
                v.PublishedByName,
                v.VersionNumber == config.CurrentVersionNumber
                || v.VersionNumber == config.PublishedVersionNumber
                    ? currentStageCount
                    : 0))
            .ToList();

        return new GobConfigurationDetailDto(
            config.PublicId,
            config.Code,
            config.Name,
            config.Description,
            config.CountryCode,
            config.CountryName,
            config.LegalEntityName,
            config.DepartmentScope,
            config.EmployeeTypeScope,
            config.JobRoleScope,
            config.WorkLocationScope,
            config.Status,
            config.CurrentVersionNumber,
            config.PublishedVersionNumber,
            config.PublishedAtUtc,
            config.IsDefault,
            config.MetadataJson,
            stages.Select(MapStage).ToList(),
            versions,
            audit.Select(a => new GobAuditLogDto(
                a.PublicId,
                a.Action,
                a.ActorName,
                a.Summary,
                a.CreatedDate)).ToList());
    }

    private static GobValidationResultDto EvaluateValidation(
        GobOnboardingConfiguration config,
        IReadOnlyList<GobConfigurationStage> stages)
    {
        var errors = new List<GobValidationIssueDto>();
        var warnings = new List<GobValidationIssueDto>();

        var activeStages = stages.Where(s => s.IsEnabled).ToList();
        var disabledStages = stages.Where(s => !s.IsEnabled).ToList();

        if (stages.Count == 0)
        {
            errors.Add(new GobValidationIssueDto("NO_STAGES", "Error", "Add at least one onboarding stage before publishing."));
        }
        else if (activeStages.Count == 0)
        {
            errors.Add(new GobValidationIssueDto("NO_ACTIVE_STAGES", "Error", "Enable at least one onboarding stage before publishing."));
        }

        var codeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var stage in stages)
        {
            codeCounts[stage.StageCode] = codeCounts.GetValueOrDefault(stage.StageCode) + 1;

            if (string.IsNullOrWhiteSpace(stage.Name))
            {
                errors.Add(new GobValidationIssueDto("STAGE_NAME_MISSING", "Error", "A stage is missing a name.", stage.PublicId, stage.StageCode));
            }

            if (stage.IsEnabled && string.IsNullOrWhiteSpace(stage.Description))
            {
                warnings.Add(new GobValidationIssueDto("STAGE_DESC_EMPTY", "Warning", $"Stage '{stage.Name}' has no description.", stage.PublicId, stage.Name));
            }

            if (stage.IsEnabled && stage.IsConditional && string.IsNullOrWhiteSpace(stage.ConditionSummary))
            {
                warnings.Add(new GobValidationIssueDto("CONDITION_SUMMARY_MISSING", "Warning", $"Conditional stage '{stage.Name}' has no condition summary configured.", stage.PublicId, stage.Name));
            }

            if (stage.IsEnabled)
            {
                var structured = DeserializeOrHydrateStageConfig(config.CountryCode, stage);
                var stageRes = EvaluateStageValidation(stage, structured, stages);
                errors.AddRange(stageRes.Errors);
                warnings.AddRange(stageRes.Warnings);
            }
        }

        foreach (var dup in codeCounts.Where(kv => kv.Value > 1))
        {
            errors.Add(new GobValidationIssueDto("DUPLICATE_STAGE_CODE", "Error", $"Duplicate stage code '{dup.Key}' detected in workflow."));
        }

        if (activeStages.Count > 0 && !activeStages.Any(s => s.IsMandatory))
        {
            warnings.Add(new GobValidationIssueDto("NO_MANDATORY_STAGE", "Warning", "No active stage is marked as Mandatory."));
        }

        if (activeStages.Count > 0 && !activeStages.Any(s => s.CandidateVisible))
        {
            warnings.Add(new GobValidationIssueDto("NO_CANDIDATE_VISIBLE_STAGE", "Warning", "None of the active stages are visible to candidates."));
        }

        if (disabledStages.Count > 0)
        {
            warnings.Add(new GobValidationIssueDto("DISABLED_STAGES_PRESENT", "Warning", $"{disabledStages.Count} stage(s) are currently disabled and will be skipped at runtime."));
        }

        if (config.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase)
            && !activeStages.Any(s => s.StageCode.Contains("IDENTITY", StringComparison.OrdinalIgnoreCase)))
        {
            warnings.Add(new GobValidationIssueDto("UAE_IDENTITY_DISABLED", "Warning", "Identity Documents stage is disabled for UAE flow."));
        }

        return new GobValidationResultDto(
            IsValid: errors.Count == 0,
            ActiveStageCount: activeStages.Count,
            DisabledStageCount: disabledStages.Count,
            Errors: errors,
            Warnings: warnings);
    }

    private void MarkDraftModified(GobOnboardingConfiguration config, DateTime now)
    {
        if (string.Equals(config.Status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            config.Status = "Draft";
            config.CurrentVersionNumber = (config.PublishedVersionNumber ?? config.CurrentVersionNumber) + 1;
        }
        config.ModifiedDate = now;
        config.ModifiedBy = currentUser.UserId;
    }

    private async Task WriteAuditAsync(
        long companyId,
        long? configurationId,
        string action,
        string summary,
        CancellationToken cancellationToken)
    {
        var actorName = await ResolveActorNameAsync(cancellationToken);
        db.GobAuditLogs.Add(new GobAuditLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ConfigurationId = configurationId,
            Action = action,
            ActorName = actorName,
            ActorUserId = currentUser.UserId,
            Summary = summary,
            CreatedDate = DateTime.UtcNow,
        });
    }

    private async Task<string> ResolveActorNameAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is long uid && uid > 0)
        {
            var user = await db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => new { u.FirstName, u.LastName, u.Email })
                .FirstOrDefaultAsync(cancellationToken);

            if (user is not null)
            {
                var full = $"{user.FirstName} {user.LastName}".Trim();
                if (!string.IsNullOrWhiteSpace(full))
                    return full;
                if (!string.IsNullOrWhiteSpace(user.Email))
                    return user.Email;
            }
        }
        return "HR Admin";
    }

    private async Task<string> AllocateUniquePackCodeAsync(long companyId, string requestedCode, CancellationToken cancellationToken)
    {
        var baseCode = SanitizeCode(requestedCode);
        if (baseCode.Length > 48) baseCode = baseCode[..48];
        if (string.IsNullOrWhiteSpace(baseCode)) baseCode = "GOB-PACK";

        var existing = await db.GobOnboardingConfigurations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted)
            .Select(c => c.Code)
            .ToListAsync(cancellationToken);

        var set = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        if (!set.Contains(baseCode)) return baseCode;

        for (var i = 2; i <= 999; i++)
        {
            var candidate = $"{baseCode}-{i:D2}";
            if (!set.Contains(candidate)) return candidate;
        }
        return $"{baseCode}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    private static string AllocateUniqueStageCode(string baseCode, HashSet<string> existing)
    {
        var clean = SanitizeCode(baseCode);
        if (clean.Length > 64) clean = clean[..64];
        if (string.IsNullOrWhiteSpace(clean)) clean = "STAGE";
        if (!existing.Contains(clean)) return clean;

        for (var i = 2; i <= 999; i++)
        {
            var candidate = $"{clean}_{i:D2}";
            if (!existing.Contains(candidate)) return candidate;
        }
        return $"{clean}_{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
    }

    private static string NormalizeCountryCode(string? raw)
    {
        var trimmed = (raw ?? string.Empty).Trim().ToUpperInvariant();
        if (trimmed is "INDIA" or "IND" or "IN") return "IN";
        if (trimmed is "UAE" or "UNITED ARAB EMIRATES" or "DUBAI" or "AE") return "AE";
        return string.IsNullOrWhiteSpace(trimmed) ? "IN" : trimmed[..Math.Min(trimmed.Length, 10)];
    }

    private static string SanitizeCode(string? raw)
    {
        var upper = (raw ?? string.Empty).Trim().ToUpperInvariant();
        return CodeSanitizerRegex().Replace(upper, "_").Trim('_');
    }

    private static GobConfigurationStage CloneStageEntity(
        GobConfigurationStage src,
        long companyId,
        long targetConfigId,
        DateTime now) => new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ConfigurationId = targetConfigId,
            StageLibraryItemId = src.StageLibraryItemId,
            StageCode = src.StageCode,
            Name = src.Name,
            Description = src.Description,
            StageType = src.StageType,
            Category = src.Category,
            IconKey = src.IconKey,
            SortOrder = src.SortOrder,
            IsEnabled = src.IsEnabled,
            IsMandatory = src.IsMandatory,
            IsConditional = src.IsConditional,
            ConditionSummary = src.ConditionSummary,
            CandidateVisible = src.CandidateVisible,
            StageOwner = src.StageOwner,
            Instructions = src.Instructions,
            ConfigJson = src.ConfigJson,
            IsCustom = src.IsCustom,
            CreatedDate = now,
            IsDeleted = false,
        };

    private static GobStageLibraryItemDto MapLibraryItem(GobStageLibraryItem item) => new(
        item.PublicId,
        item.Code,
        item.Name,
        item.Description,
        item.Category,
        item.StageType,
        item.IconKey,
        item.DefaultMandatory,
        item.DefaultCandidateVisible,
        item.DefaultOwner,
        item.DefaultConditional,
        item.AllowMultiple,
        item.SortOrder,
        item.DefaultConfigJson);

    private static GobStageDto MapStage(GobConfigurationStage stage) => new(
        stage.PublicId,
        stage.StageCode,
        stage.Name,
        stage.Description,
        stage.StageType,
        stage.Category,
        stage.IconKey,
        stage.SortOrder,
        stage.IsEnabled,
        stage.IsMandatory,
        stage.IsConditional,
        stage.ConditionSummary,
        stage.CandidateVisible,
        stage.StageOwner,
        stage.Instructions,
        stage.ConfigJson,
        stage.IsCustom,
        stage.StageLibraryItem?.PublicId);

    private static GobVersionDto MapVersion(GobConfigurationVersion version)
    {
        var stageCount = 0;
        if (!string.IsNullOrWhiteSpace(version.SnapshotJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(version.SnapshotJson);
                if (doc.RootElement.TryGetProperty("stages", out var stagesEl) && stagesEl.ValueKind == JsonValueKind.Array)
                    stageCount = stagesEl.GetArrayLength();
            }
            catch (JsonException)
            {
                // Ignore malformed historical snapshot count
            }
        }

        return new GobVersionDto(
            version.PublicId,
            version.VersionNumber,
            version.Status,
            version.ChangeSummary,
            version.PublishedAtUtc,
            version.PublishedByName,
            stageCount);
    }

    private static GobAuditLogDto MapAudit(GobAuditLog log) => new(
        log.PublicId,
        log.Action,
        log.ActorName,
        log.Summary,
        log.CreatedDate);
}
