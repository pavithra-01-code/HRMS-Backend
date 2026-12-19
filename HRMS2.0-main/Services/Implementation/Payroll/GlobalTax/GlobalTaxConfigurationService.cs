#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

public interface IGlobalTaxConfigurationService
{
    Task<IReadOnlyList<GlobalTaxCountryDto>> ListCountriesAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalTaxJurisdictionDto>> ListJurisdictionsAsync(string? countryCode, CancellationToken ct);
    Task<GlobalTaxJurisdictionDto> UpsertJurisdictionAsync(UpsertJurisdictionRequest request, CancellationToken ct);
    Task<IReadOnlyList<GlobalTaxPeriodDto>> ListPeriodsAsync(string? countryCode, CancellationToken ct);
    Task<GlobalTaxPeriodDto> UpsertPeriodAsync(UpsertPeriodRequest request, CancellationToken ct);
    Task<IReadOnlyList<GlobalTaxFrameworkDto>> ListFrameworksAsync(string? countryCode, CancellationToken ct);
    Task<GlobalTaxFrameworkDto> UpsertFrameworkAsync(UpsertFrameworkRequest request, CancellationToken ct);
    Task<IReadOnlyList<RuleSetSummaryDto>> ListRuleSetsAsync(CancellationToken ct);
    Task<RuleSetVersionDto> CreateRuleSetAsync(CreateRuleSetRequest request, long actorUserId, CancellationToken ct);
    Task<RuleSetVersionDto> GetVersionAsync(Guid versionPublicId, CancellationToken ct);
    Task<IReadOnlyList<RuleSetVersionDto>> ListVersionsAsync(Guid ruleSetPublicId, CancellationToken ct);
    Task<RuleSetVersionDto> ReplaceBracketsAsync(Guid versionPublicId, ReplaceBracketsRequest request, CancellationToken ct);
    Task<IReadOnlyList<EarningTreatmentDto>> ListEarningTreatmentsAsync(string countryCode, string programCode, CancellationToken ct);
    Task<IReadOnlyList<EarningTreatmentDto>> ReplaceEarningTreatmentsAsync(ReplaceEarningTreatmentsRequest request, CancellationToken ct);
    Task<RuleSetVersionDto> CreateNewVersionAsync(Guid sourceVersionPublicId, long actorUserId, CancellationToken ct);
    Task<RuleSetVersionDto> SubmitAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct);
    Task<RuleSetVersionDto> ApproveAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct);
    Task<RuleSetVersionDto> RejectAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct);
    Task<RuleSetVersionDto> ActivateAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct);
    Task<IReadOnlyList<CompanyRegistrationDto>> ListRegistrationsAsync(CancellationToken ct);
    Task<CompanyRegistrationDto> UpsertRegistrationAsync(UpsertCompanyRegistrationRequest request, CancellationToken ct);
    Task<IReadOnlyList<CompanyTaxConfigDto>> ListCompanyConfigsAsync(CancellationToken ct);
    Task<CompanyTaxConfigDto> AdoptConfigurationAsync(AdoptCompanyConfigRequest request, long actorUserId, CancellationToken ct);
    Task<object> RunSandboxAsync(SandboxRequest request, CancellationToken ct);
    Task<IReadOnlyList<ApprovalHistoryDto>> ListAuditAsync(Guid? subjectPublicId, CancellationToken ct);
    Task<VersionCompareDto> CompareVersionsAsync(Guid leftPublicId, Guid rightPublicId, CancellationToken ct);
    Task<IReadOnlyList<SourceReferenceDto>> ListSourcesAsync(string? countryCode, CancellationToken ct);
    Task<SourceReferenceDto> UpsertSourceAsync(UpsertSourceReferenceRequest request, CancellationToken ct);
    Task<IReadOnlyList<string>> ValidateVersionAsync(Guid versionPublicId, CancellationToken ct);
}

public sealed class GlobalTaxConfigurationService(HrmsDbContext db, ICurrentUserCompanyScope scope) : IGlobalTaxConfigurationService
{
    const bool RequireMakerChecker = true;

    long RequireCompany() => scope.CompanyId;

    public async Task<IReadOnlyList<GlobalTaxCountryDto>> ListCountriesAsync(CancellationToken ct)
    {
        return await db.GlobalTaxCountries.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .OrderBy(row => row.CountryCode)
            .Select(row => new GlobalTaxCountryDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                Name = row.Name,
                IsActive = row.IsActive
            })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<GlobalTaxJurisdictionDto>> ListJurisdictionsAsync(string? countryCode, CancellationToken ct)
    {
        var query = db.GlobalTaxJurisdictions.AsNoTracking().Where(row => !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(countryCode))
            query = query.Where(row => row.CountryCode == countryCode);
        return await query.OrderBy(row => row.CountryCode).ThenBy(row => row.JurisdictionCode)
            .Select(row => new GlobalTaxJurisdictionDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                JurisdictionCode = row.JurisdictionCode,
                Name = row.Name,
                LevelCode = row.LevelCode,
                IsSupported = row.IsSupported,
                SupportNotes = row.SupportNotes
            })
            .ToListAsync(ct);
    }

    public async Task<GlobalTaxJurisdictionDto> UpsertJurisdictionAsync(UpsertJurisdictionRequest request, CancellationToken ct)
    {
        ValidateCountryCode(request.CountryCode);
        if (string.IsNullOrWhiteSpace(request.JurisdictionCode) || string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("JurisdictionCode and Name are required.");

        var code = request.JurisdictionCode.Trim().ToUpperInvariant();
        var country = request.CountryCode.Trim().ToUpperInvariant();
        var row = await db.GlobalTaxJurisdictions
            .FirstOrDefaultAsync(item => !item.IsDeleted && item.CountryCode == country && item.JurisdictionCode == code, ct);
        if (row is null)
        {
            row = new GlobalTaxJurisdiction
            {
                PublicId = Guid.NewGuid(),
                CountryCode = country,
                JurisdictionCode = code,
                CreatedDate = DateTime.UtcNow
            };
            db.GlobalTaxJurisdictions.Add(row);
        }

        row.Name = request.Name.Trim();
        row.LevelCode = string.IsNullOrWhiteSpace(request.LevelCode) ? "National" : request.LevelCode.Trim();
        row.IsSupported = request.IsSupported;
        row.SupportNotes = request.SupportNotes?.Trim();
        await db.SaveChangesAsync(ct);
        return (await ListJurisdictionsAsync(country, ct)).First(item => item.PublicId == row.PublicId);
    }

    public async Task<IReadOnlyList<GlobalTaxPeriodDto>> ListPeriodsAsync(string? countryCode, CancellationToken ct)
    {
        var query = db.GlobalTaxPeriods.AsNoTracking().Where(row => !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(countryCode))
            query = query.Where(row => row.CountryCode == countryCode);
        return await query.OrderByDescending(row => row.StartDate)
            .Select(row => new GlobalTaxPeriodDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                PeriodCode = row.PeriodCode,
                Name = row.Name,
                StartDate = row.StartDate,
                EndDate = row.EndDate,
                IsActive = row.IsActive
            })
            .ToListAsync(ct);
    }

    public async Task<GlobalTaxPeriodDto> UpsertPeriodAsync(UpsertPeriodRequest request, CancellationToken ct)
    {
        ValidateCountryCode(request.CountryCode);
        if (request.EndDate < request.StartDate)
            throw new InvalidOperationException("Period EndDate must be on or after StartDate.");
        if (string.IsNullOrWhiteSpace(request.PeriodCode) || string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("PeriodCode and Name are required.");

        var country = request.CountryCode.Trim().ToUpperInvariant();
        var code = request.PeriodCode.Trim();
        var row = await db.GlobalTaxPeriods
            .FirstOrDefaultAsync(item => !item.IsDeleted && item.CountryCode == country && item.PeriodCode == code, ct);
        if (row is null)
        {
            row = new GlobalTaxPeriod
            {
                PublicId = Guid.NewGuid(),
                CountryCode = country,
                PeriodCode = code,
                CreatedDate = DateTime.UtcNow
            };
            db.GlobalTaxPeriods.Add(row);
        }

        row.Name = request.Name.Trim();
        row.StartDate = request.StartDate;
        row.EndDate = request.EndDate;
        row.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return (await ListPeriodsAsync(country, ct)).First(item => item.PublicId == row.PublicId);
    }

    public async Task<IReadOnlyList<GlobalTaxFrameworkDto>> ListFrameworksAsync(string? countryCode, CancellationToken ct)
    {
        var query = db.GlobalTaxFrameworkVersions.AsNoTracking().Where(row => !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(countryCode))
            query = query.Where(row => row.CountryCode == countryCode);
        return await query.OrderBy(row => row.CountryCode).ThenBy(row => row.FrameworkCode).ThenBy(row => row.VersionCode)
            .Select(row => new GlobalTaxFrameworkDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                FrameworkCode = row.FrameworkCode,
                VersionCode = row.VersionCode,
                LegalReference = row.LegalReference,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo,
                ApprovalStatus = row.ApprovalStatus
            })
            .ToListAsync(ct);
    }

    public async Task<GlobalTaxFrameworkDto> UpsertFrameworkAsync(UpsertFrameworkRequest request, CancellationToken ct)
    {
        ValidateCountryCode(request.CountryCode);
        if (request.EffectiveTo is DateOnly to && to < request.EffectiveFrom)
            throw new InvalidOperationException("Framework EffectiveTo must be on or after EffectiveFrom.");
        if (string.IsNullOrWhiteSpace(request.FrameworkCode) || string.IsNullOrWhiteSpace(request.VersionCode))
            throw new InvalidOperationException("FrameworkCode and VersionCode are required.");

        var country = request.CountryCode.Trim().ToUpperInvariant();
        var framework = request.FrameworkCode.Trim();
        var version = request.VersionCode.Trim();
        var row = await db.GlobalTaxFrameworkVersions.FirstOrDefaultAsync(
            item => !item.IsDeleted && item.CountryCode == country && item.FrameworkCode == framework && item.VersionCode == version, ct);
        if (row is null)
        {
            row = new GlobalTaxFrameworkVersion
            {
                PublicId = Guid.NewGuid(),
                CountryCode = country,
                FrameworkCode = framework,
                VersionCode = version,
                ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
                CreatedDate = DateTime.UtcNow
            };
            db.GlobalTaxFrameworkVersions.Add(row);
        }
        else if (row.ApprovalStatus is GlobalTaxRuleSetStatuses.Approved or GlobalTaxRuleSetStatuses.Active)
        {
            throw new InvalidOperationException("Approved/Active legal frameworks are immutable. Create a new VersionCode.");
        }

        row.LegalReference = request.LegalReference?.Trim();
        row.EffectiveFrom = request.EffectiveFrom;
        row.EffectiveTo = request.EffectiveTo;
        await db.SaveChangesAsync(ct);
        return (await ListFrameworksAsync(country, ct)).First(item => item.PublicId == row.PublicId);
    }

    public async Task<IReadOnlyList<RuleSetSummaryDto>> ListRuleSetsAsync(CancellationToken ct)
    {
        var companyId = RequireCompany();
        var sets = await db.GlobalTaxRuleSets.AsNoTracking()
            .Where(row => !row.IsDeleted && row.CompanyId == companyId)
            .OrderBy(row => row.CountryCode).ThenBy(row => row.ProgramCode).ThenBy(row => row.RuleSetCode)
            .ToListAsync(ct);
        var ids = sets.Select(row => row.Id).ToList();
        var versions = await db.GlobalTaxRuleSetVersions.AsNoTracking()
            .Where(row => !row.IsDeleted && ids.Contains(row.GlobalTaxRuleSetId))
            .ToListAsync(ct);

        return sets.Select(set =>
        {
            var setVersions = versions.Where(row => row.GlobalTaxRuleSetId == set.Id)
                .OrderByDescending(row => row.CreatedDate).ToList();
            return new RuleSetSummaryDto
            {
                PublicId = set.PublicId,
                CountryCode = set.CountryCode,
                ProgramCode = set.ProgramCode,
                RuleSetCode = set.RuleSetCode,
                Name = set.Name,
                VersionCount = setVersions.Count,
                LatestStatus = setVersions.FirstOrDefault()?.ApprovalStatus
            };
        }).ToList();
    }

    public async Task<RuleSetVersionDto> CreateRuleSetAsync(CreateRuleSetRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        ValidateCountryCode(request.CountryCode);
        ValidateCurrency(request.CurrencyCode);
        if (string.IsNullOrWhiteSpace(request.ProgramCode) || string.IsNullOrWhiteSpace(request.RuleSetCode) || string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("ProgramCode, RuleSetCode and Name are required.");
        if (request.EffectiveTo is DateOnly to && to < request.EffectiveFrom)
            throw new InvalidOperationException("EffectiveTo must be on or after EffectiveFrom.");

        var country = request.CountryCode.Trim().ToUpperInvariant();
        var program = request.ProgramCode.Trim().ToUpperInvariant();
        await EnsureProgramExistsAsync(country, program, ct);

        var exists = await db.GlobalTaxRuleSets.AnyAsync(
            row => !row.IsDeleted && row.CompanyId == companyId && row.CountryCode == country
                   && row.ProgramCode == program && row.RuleSetCode == request.RuleSetCode.Trim(), ct);
        if (exists)
            throw new InvalidOperationException("A RuleSet with this code already exists for the company.");

        var periodId = await ResolvePeriodIdAsync(request.PeriodPublicId, country, ct);
        var frameworkId = await ResolveFrameworkIdAsync(request.FrameworkPublicId, country, ct);
        var jurisdictionId = await ResolveJurisdictionIdAsync(request.JurisdictionPublicId, country, ct);

        var ruleSet = new GlobalTaxRuleSet
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CountryCode = country,
            ProgramCode = program,
            RuleSetCode = request.RuleSetCode.Trim(),
            Name = request.Name.Trim(),
            CreatedDate = DateTime.UtcNow
        };
        db.GlobalTaxRuleSets.Add(ruleSet);
        await db.SaveChangesAsync(ct);

        var version = new GlobalTaxRuleSetVersion
        {
            PublicId = Guid.NewGuid(),
            GlobalTaxRuleSetId = ruleSet.Id,
            GlobalTaxPeriodId = periodId,
            GlobalTaxFrameworkVersionId = frameworkId,
            GlobalTaxJurisdictionId = jurisdictionId,
            RevisionCode = "v1",
            ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
            IsImmutable = false,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            SourceUrl = request.SourceUrl?.Trim(),
            LegalReference = request.LegalReference?.Trim(),
            Notes = request.Notes?.Trim(),
            CreatedBy = actorUserId,
            CreatedDate = DateTime.UtcNow
        };
        db.GlobalTaxRuleSetVersions.Add(version);
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "Created", actorUserId, request.Notes, ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<RuleSetVersionDto> GetVersionAsync(Guid versionPublicId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found for this company.");
        return await MapVersionAsync(version, ct);
    }

    public async Task<IReadOnlyList<RuleSetVersionDto>> ListVersionsAsync(Guid ruleSetPublicId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var ruleSet = await db.GlobalTaxRuleSets.AsNoTracking()
            .FirstOrDefaultAsync(row => !row.IsDeleted && row.PublicId == ruleSetPublicId && row.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("RuleSet not found for this company.");
        var versions = await db.GlobalTaxRuleSetVersions.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetId == ruleSet.Id)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(ct);
        var result = new List<RuleSetVersionDto>();
        foreach (var version in versions)
            result.Add(await MapVersionAsync(version, ct));
        return result;
    }

    public async Task<RuleSetVersionDto> ReplaceBracketsAsync(Guid versionPublicId, ReplaceBracketsRequest request, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found for this company.");
        EnsureEditable(version);

        var drafts = (request.Brackets ?? [])
            .Select(row => new TaxBracketDraft(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder))
            .ToList();
        var errors = GlobalTaxBracketIntegrity.Validate(drafts);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var existing = await db.GlobalTaxBrackets
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Id)
            .ToListAsync(ct);
        foreach (var row in existing)
            row.IsDeleted = true;

        var order = 1;
        foreach (var bracket in drafts.OrderBy(row => row.SortOrder).ThenBy(row => row.FromInclusive))
        {
            db.GlobalTaxBrackets.Add(new GlobalTaxBracket
            {
                PublicId = Guid.NewGuid(),
                GlobalTaxRuleSetVersionId = version.Id,
                SortOrder = order++,
                FromInclusive = decimal.Round(bracket.FromInclusive, 2, MidpointRounding.AwayFromZero),
                ToInclusive = bracket.ToInclusive is decimal to
                    ? decimal.Round(to, 2, MidpointRounding.AwayFromZero)
                    : null,
                RatePercent = decimal.Round(bracket.RatePercent, 4, MidpointRounding.AwayFromZero),
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "BracketsReplaced", scope.UserId, null, ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<IReadOnlyList<EarningTreatmentDto>> ListEarningTreatmentsAsync(string countryCode, string programCode, CancellationToken ct)
    {
        var companyId = RequireCompany();
        ValidateCountryCode(countryCode);
        return await db.GlobalTaxEarningTreatments.AsNoTracking()
            .Where(row => !row.IsDeleted && row.CompanyId == companyId
                          && row.CountryCode == countryCode.Trim().ToUpperInvariant()
                          && row.ProgramCode == programCode.Trim().ToUpperInvariant())
            .OrderBy(row => row.ComponentCode)
            .Select(row => new EarningTreatmentDto
            {
                PublicId = row.PublicId,
                ComponentCode = row.ComponentCode,
                TreatmentCode = row.TreatmentCode,
                TaxablePercent = row.TaxablePercent,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo
            })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EarningTreatmentDto>> ReplaceEarningTreatmentsAsync(ReplaceEarningTreatmentsRequest request, CancellationToken ct)
    {
        var companyId = RequireCompany();
        ValidateCountryCode(request.CountryCode);
        var country = request.CountryCode.Trim().ToUpperInvariant();
        var program = request.ProgramCode.Trim().ToUpperInvariant();
        ValidateTreatments(request.Treatments);

        var existing = await db.GlobalTaxEarningTreatments
            .Where(row => !row.IsDeleted && row.CompanyId == companyId && row.CountryCode == country && row.ProgramCode == program)
            .ToListAsync(ct);
        foreach (var row in existing)
            row.IsDeleted = true;

        foreach (var item in request.Treatments)
        {
            db.GlobalTaxEarningTreatments.Add(new GlobalTaxEarningTreatment
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CountryCode = country,
                ProgramCode = program,
                ComponentCode = item.ComponentCode.Trim().ToUpperInvariant(),
                TreatmentCode = item.TreatmentCode.Trim(),
                TaxablePercent = item.TaxablePercent,
                EffectiveFrom = item.EffectiveFrom,
                EffectiveTo = item.EffectiveTo,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "EarningTreatment", Guid.Empty, "Replaced", scope.UserId,
            $"{country}/{program}: {request.Treatments.Count} mappings", ct);
        return await ListEarningTreatmentsAsync(country, program, ct);
    }

    public async Task<RuleSetVersionDto> CreateNewVersionAsync(Guid sourceVersionPublicId, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var source = await LoadOwnedVersionTrackedAsync(sourceVersionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("Source version not found.");
        var siblings = await db.GlobalTaxRuleSetVersions
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetId == source.GlobalTaxRuleSetId)
            .Select(row => row.RevisionCode)
            .ToListAsync(ct);
        var next = NextRevision(siblings);

        var clone = new GlobalTaxRuleSetVersion
        {
            PublicId = Guid.NewGuid(),
            GlobalTaxRuleSetId = source.GlobalTaxRuleSetId,
            GlobalTaxFrameworkVersionId = source.GlobalTaxFrameworkVersionId,
            GlobalTaxPeriodId = source.GlobalTaxPeriodId,
            GlobalTaxJurisdictionId = source.GlobalTaxJurisdictionId,
            RevisionCode = next,
            ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
            IsImmutable = false,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            CurrencyCode = source.CurrencyCode,
            SourceUrl = source.SourceUrl,
            LegalReference = source.LegalReference,
            Notes = $"Cloned from {source.RevisionCode}",
            CreatedBy = actorUserId,
            CreatedDate = DateTime.UtcNow
        };
        db.GlobalTaxRuleSetVersions.Add(clone);
        await db.SaveChangesAsync(ct);

        var brackets = await db.GlobalTaxBrackets.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == source.Id)
            .ToListAsync(ct);
        foreach (var bracket in brackets)
        {
            db.GlobalTaxBrackets.Add(new GlobalTaxBracket
            {
                PublicId = Guid.NewGuid(),
                GlobalTaxRuleSetVersionId = clone.Id,
                SortOrder = bracket.SortOrder,
                FromInclusive = bracket.FromInclusive,
                ToInclusive = bracket.ToInclusive,
                RatePercent = bracket.RatePercent,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", clone.PublicId, "VersionCloned", actorUserId, $"from {source.PublicId}", ct);
        return await GetVersionAsync(clone.PublicId, ct);
    }

    public async Task<RuleSetVersionDto> SubmitAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found.");
        var bracketErrors = await ValidateBracketsForVersionAsync(version.Id, ct);
        var errors = GlobalTaxRuleSetWorkflow.CanSubmit(version.ApprovalStatus, version.SourceUrl, version.EffectiveFrom, version.EffectiveTo, bracketErrors);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        version.ApprovalStatus = GlobalTaxRuleSetStatuses.Submitted;
        version.SubmittedBy = actorUserId;
        version.SubmittedAt = DateTime.UtcNow;
        version.Notes = request.Notes?.Trim() ?? version.Notes;
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "Submitted", actorUserId, request.Notes, ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<RuleSetVersionDto> ApproveAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found.");
        var errors = GlobalTaxRuleSetWorkflow.CanApprove(version.ApprovalStatus, version.SubmittedBy, actorUserId, RequireMakerChecker);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        version.ApprovalStatus = GlobalTaxRuleSetStatuses.Approved;
        version.IsImmutable = true;
        version.ApprovedBy = actorUserId;
        version.ApprovedAt = DateTime.UtcNow;
        version.Notes = request.Notes?.Trim() ?? version.Notes;
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "Approved", actorUserId, request.Notes, ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<RuleSetVersionDto> RejectAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found.");
        var errors = GlobalTaxRuleSetWorkflow.CanReject(version.ApprovalStatus, version.SubmittedBy, actorUserId, RequireMakerChecker);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        version.ApprovalStatus = GlobalTaxRuleSetStatuses.Rejected;
        version.IsImmutable = false;
        version.RejectedBy = actorUserId;
        version.RejectedAt = DateTime.UtcNow;
        version.Notes = request.Notes?.Trim() ?? version.Notes;
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "Rejected", actorUserId, request.Notes, ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<RuleSetVersionDto> ActivateAsync(Guid versionPublicId, WorkflowActionRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found.");
        var errors = GlobalTaxRuleSetWorkflow.CanActivate(version.ApprovalStatus, version.SourceUrl, version.EffectiveFrom, version.EffectiveTo);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        // Prevent duplicate Active for same ruleset + period.
        if (version.GlobalTaxPeriodId is long periodId)
        {
            var others = await db.GlobalTaxRuleSetVersions
                .Where(row => !row.IsDeleted
                              && row.GlobalTaxRuleSetId == version.GlobalTaxRuleSetId
                              && row.GlobalTaxPeriodId == periodId
                              && row.ApprovalStatus == GlobalTaxRuleSetStatuses.Active
                              && row.Id != version.Id)
                .ToListAsync(ct);
            foreach (var other in others)
            {
                other.ApprovalStatus = GlobalTaxRuleSetStatuses.Superseded;
                other.IsImmutable = true;
            }
        }

        version.ApprovalStatus = GlobalTaxRuleSetStatuses.Active;
        version.IsImmutable = true;
        version.ActivatedBy = actorUserId;
        version.ActivatedAt = DateTime.UtcNow;
        version.Notes = request.Notes?.Trim() ?? version.Notes;
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "RuleSetVersion", version.PublicId, "Activated", actorUserId,
            "Configuration Active for V2 workspace only — does not switch CompanyTaxRoute or live payroll.", ct);
        return await GetVersionAsync(version.PublicId, ct);
    }

    public async Task<IReadOnlyList<CompanyRegistrationDto>> ListRegistrationsAsync(CancellationToken ct)
    {
        var companyId = RequireCompany();
        return await db.CompanyTaxRegistrations.AsNoTracking()
            .Where(row => !row.IsDeleted && row.CompanyId == companyId)
            .OrderBy(row => row.CountryCode).ThenBy(row => row.ProgramCode)
            .Select(row => new CompanyRegistrationDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                ProgramCode = row.ProgramCode,
                RegistrationNumber = row.RegistrationNumber,
                AuthorityName = row.AuthorityName,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo
            })
            .ToListAsync(ct);
    }

    public async Task<CompanyRegistrationDto> UpsertRegistrationAsync(UpsertCompanyRegistrationRequest request, CancellationToken ct)
    {
        var companyId = RequireCompany();
        ValidateCountryCode(request.CountryCode);
        if (string.IsNullOrWhiteSpace(request.RegistrationNumber))
            throw new InvalidOperationException("RegistrationNumber is required.");
        if (request.EffectiveTo is DateOnly to && to < request.EffectiveFrom)
            throw new InvalidOperationException("EffectiveTo must be on or after EffectiveFrom.");

        var country = request.CountryCode.Trim().ToUpperInvariant();
        var program = request.ProgramCode.Trim().ToUpperInvariant();
        var row = await db.CompanyTaxRegistrations.FirstOrDefaultAsync(
            item => !item.IsDeleted && item.CompanyId == companyId && item.CountryCode == country
                    && item.ProgramCode == program && item.EffectiveFrom == request.EffectiveFrom, ct);
        if (row is null)
        {
            row = new CompanyTaxRegistration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CountryCode = country,
                ProgramCode = program,
                EffectiveFrom = request.EffectiveFrom,
                CreatedDate = DateTime.UtcNow
            };
            db.CompanyTaxRegistrations.Add(row);
        }

        row.RegistrationNumber = request.RegistrationNumber.Trim();
        row.AuthorityName = request.AuthorityName?.Trim();
        row.EffectiveTo = request.EffectiveTo;
        await db.SaveChangesAsync(ct);
        return (await ListRegistrationsAsync(ct)).First(item => item.PublicId == row.PublicId);
    }

    public async Task<IReadOnlyList<CompanyTaxConfigDto>> ListCompanyConfigsAsync(CancellationToken ct)
    {
        var companyId = RequireCompany();
        return await db.CompanyTaxConfigurations.AsNoTracking()
            .Where(row => !row.IsDeleted && row.CompanyId == companyId)
            .OrderBy(row => row.CountryCode).ThenBy(row => row.ProgramCode)
            .Select(row => new CompanyTaxConfigDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                ProgramCode = row.ProgramCode,
                FeatureEnabled = row.FeatureEnabled,
                ConfigJson = row.ConfigJson
            })
            .ToListAsync(ct);
    }

    public async Task<CompanyTaxConfigDto> AdoptConfigurationAsync(AdoptCompanyConfigRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        ValidateCountryCode(request.CountryCode);
        var country = request.CountryCode.Trim().ToUpperInvariant();
        var program = request.ProgramCode.Trim().ToUpperInvariant();

        if (request.AdoptedRuleSetVersionPublicId is Guid versionId)
        {
            var version = await LoadOwnedVersionAsync(versionId, companyId, ct)
                ?? throw new InvalidOperationException("Adopted RuleSet version not found for this company.");
            if (version.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Approved or GlobalTaxRuleSetStatuses.Active))
                throw new InvalidOperationException("Only Approved or Active RuleSet versions can be adopted.");
        }

        var row = await db.CompanyTaxConfigurations.FirstOrDefaultAsync(
            item => !item.IsDeleted && item.CompanyId == companyId && item.CountryCode == country && item.ProgramCode == program, ct);
        if (row is null)
        {
            row = new CompanyTaxConfiguration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CountryCode = country,
                ProgramCode = program,
                // Stage 1: adoption never enables live V2 withholding.
                FeatureEnabled = false,
                CreatedDate = DateTime.UtcNow
            };
            db.CompanyTaxConfigurations.Add(row);
        }

        row.FeatureEnabled = false;
        row.ConfigJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            adoptedRuleSetVersionPublicId = request.AdoptedRuleSetVersionPublicId,
            notes = request.Notes,
            adoptedAt = DateTime.UtcNow,
            payrollImpact = "none — CompanyTaxRoute / IndiaTdsV1 unchanged"
        });
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(companyId, "CompanyTaxConfiguration", row.PublicId, "Adopted", actorUserId, request.Notes, ct);
        return (await ListCompanyConfigsAsync(ct)).First(item => item.PublicId == row.PublicId);
    }

    public async Task<object> RunSandboxAsync(SandboxRequest request, CancellationToken ct)
    {
        var companyId = RequireCompany();
        List<SandboxBracketInput> brackets;
        string currency = request.CurrencyCode?.Trim().ToUpperInvariant() ?? "INR";

        if (request.DraftBrackets is { Count: > 0 })
        {
            brackets = request.DraftBrackets
                .Select(row => new SandboxBracketInput(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder))
                .ToList();
        }
        else if (request.RuleSetVersionPublicId is Guid versionId)
        {
            var version = await LoadOwnedVersionAsync(versionId, companyId, ct)
                ?? throw new InvalidOperationException("RuleSet version not found.");
            currency = version.CurrencyCode;
            var rows = await db.GlobalTaxBrackets.AsNoTracking()
                .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Id)
                .OrderBy(row => row.SortOrder)
                .ToListAsync(ct);
            brackets = rows.Select(row => new SandboxBracketInput(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder)).ToList();
        }
        else
        {
            throw new InvalidOperationException("Provide DraftBrackets or RuleSetVersionPublicId for sandbox.");
        }

        var components = (request.Components ?? [])
            .Select(row => new SandboxComponentInput(row.ComponentCode, row.Amount, row.TreatmentCode, row.TaxablePercent))
            .ToList();

        var result = GlobalTaxConfigSandbox.Calculate(components, brackets, currency);
        return new
        {
            result.TaxableBase,
            result.AnnualTax,
            result.CurrencyCode,
            result.Trace,
            result.ValidationErrors,
            result.UsedDraftBracketsOnly,
            payrollImpact = "none",
            note = "Sandbox uses draft/saved bracket data only. Live India TDS V1 and payroll are untouched."
        };
    }

    public async Task<IReadOnlyList<ApprovalHistoryDto>> ListAuditAsync(Guid? subjectPublicId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var query = db.GlobalTaxApprovalHistories.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (subjectPublicId is Guid id && id != Guid.Empty)
            query = query.Where(row => row.SubjectPublicId == id);
        return await query.OrderByDescending(row => row.CreatedDate)
            .Take(200)
            .Select(row => new ApprovalHistoryDto
            {
                PublicId = row.PublicId,
                SubjectType = row.SubjectType,
                SubjectPublicId = row.SubjectPublicId,
                Action = row.Action,
                ActorUserId = row.ActorUserId,
                Notes = row.Notes,
                CreatedDate = row.CreatedDate
            })
            .ToListAsync(ct);
    }

    public async Task<VersionCompareDto> CompareVersionsAsync(Guid leftPublicId, Guid rightPublicId, CancellationToken ct)
    {
        var left = await GetVersionAsync(leftPublicId, ct);
        var right = await GetVersionAsync(rightPublicId, ct);
        var diffs = new List<string>();
        if (left.ApprovalStatus != right.ApprovalStatus)
            diffs.Add($"Status: {left.ApprovalStatus} → {right.ApprovalStatus}");
        if (left.CurrencyCode != right.CurrencyCode)
            diffs.Add($"Currency: {left.CurrencyCode} → {right.CurrencyCode}");
        if (left.EffectiveFrom != right.EffectiveFrom || left.EffectiveTo != right.EffectiveTo)
            diffs.Add($"Effective: {left.EffectiveFrom:yyyy-MM-dd}..{left.EffectiveTo} → {right.EffectiveFrom:yyyy-MM-dd}..{right.EffectiveTo}");
        if (!string.Equals(left.SourceUrl, right.SourceUrl, StringComparison.Ordinal))
            diffs.Add("Source URL differs.");
        if (!string.Equals(left.LegalReference, right.LegalReference, StringComparison.Ordinal))
            diffs.Add("Legal reference differs.");
        if (left.Brackets.Count != right.Brackets.Count)
            diffs.Add($"Bracket count: {left.Brackets.Count} → {right.Brackets.Count}");
        else
        {
            for (var i = 0; i < left.Brackets.Count; i++)
            {
                var a = left.Brackets.OrderBy(row => row.SortOrder).ElementAt(i);
                var b = right.Brackets.OrderBy(row => row.SortOrder).ElementAt(i);
                if (a.FromInclusive != b.FromInclusive || a.ToInclusive != b.ToInclusive || a.RatePercent != b.RatePercent)
                    diffs.Add($"Bracket #{i + 1} differs: {a.FromInclusive}-{a.ToInclusive}@{a.RatePercent}% vs {b.FromInclusive}-{b.ToInclusive}@{b.RatePercent}%");
            }
        }

        if (diffs.Count == 0)
            diffs.Add("No differences detected.");
        return new VersionCompareDto { Left = left, Right = right, Differences = diffs };
    }

    public async Task<IReadOnlyList<SourceReferenceDto>> ListSourcesAsync(string? countryCode, CancellationToken ct)
    {
        var query = db.GlobalTaxSourceReferences.AsNoTracking().Where(row => !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(countryCode))
            query = query.Where(row => row.CountryCode == countryCode);
        return await query.OrderByDescending(row => row.RetrievedAt)
            .Select(row => new SourceReferenceDto
            {
                PublicId = row.PublicId,
                CountryCode = row.CountryCode,
                ProgramCode = row.ProgramCode,
                Title = row.Title,
                SourceUrl = row.SourceUrl,
                AuthorityName = row.AuthorityName,
                PublicationDate = row.PublicationDate,
                LegalReference = row.LegalReference
            })
            .ToListAsync(ct);
    }

    public async Task<SourceReferenceDto> UpsertSourceAsync(UpsertSourceReferenceRequest request, CancellationToken ct)
    {
        ValidateCountryCode(request.CountryCode);
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.SourceUrl))
            throw new InvalidOperationException("Title and SourceUrl are required.");
        if (!Uri.TryCreate(request.SourceUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("SourceUrl must be an absolute http/https URL.");

        var row = new GlobalTaxSourceReference
        {
            PublicId = Guid.NewGuid(),
            CountryCode = request.CountryCode.Trim().ToUpperInvariant(),
            ProgramCode = request.ProgramCode.Trim().ToUpperInvariant(),
            Title = request.Title.Trim(),
            SourceUrl = request.SourceUrl.Trim(),
            AuthorityName = request.AuthorityName?.Trim(),
            PublicationDate = request.PublicationDate,
            RetrievedAt = DateTime.UtcNow,
            LegalReference = request.LegalReference?.Trim(),
            CreatedDate = DateTime.UtcNow
        };
        db.GlobalTaxSourceReferences.Add(row);
        await db.SaveChangesAsync(ct);
        return new SourceReferenceDto
        {
            PublicId = row.PublicId,
            CountryCode = row.CountryCode,
            ProgramCode = row.ProgramCode,
            Title = row.Title,
            SourceUrl = row.SourceUrl,
            AuthorityName = row.AuthorityName,
            PublicationDate = row.PublicationDate,
            LegalReference = row.LegalReference
        };
    }

    public async Task<IReadOnlyList<string>> ValidateVersionAsync(Guid versionPublicId, CancellationToken ct)
    {
        var companyId = RequireCompany();
        var version = await LoadOwnedVersionAsync(versionPublicId, companyId, ct)
            ?? throw new InvalidOperationException("RuleSet version not found.");
        var errors = new List<string>();
        errors.AddRange(await ValidateBracketsForVersionAsync(version.Id, ct));
        if (string.IsNullOrWhiteSpace(version.SourceUrl))
            errors.Add("Source URL is missing.");
        if (version.EffectiveTo is DateOnly to && to < version.EffectiveFrom)
            errors.Add("Effective dates are invalid.");
        ValidateCurrency(version.CurrencyCode);
        if (version.GlobalTaxPeriodId is null)
            errors.Add("Tax period is required.");
        return errors;
    }

    async Task<RuleSetVersionDto> MapVersionAsync(GlobalTaxRuleSetVersion version, CancellationToken ct)
    {
        var ruleSet = await db.GlobalTaxRuleSets.AsNoTracking().FirstAsync(row => row.Id == version.GlobalTaxRuleSetId, ct);
        var brackets = await db.GlobalTaxBrackets.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Id)
            .OrderBy(row => row.SortOrder)
            .Select(row => new TaxBracketDto
            {
                PublicId = row.PublicId,
                SortOrder = row.SortOrder,
                FromInclusive = row.FromInclusive,
                ToInclusive = row.ToInclusive,
                RatePercent = row.RatePercent
            })
            .ToListAsync(ct);

        string? periodCode = null;
        Guid? periodPublicId = null;
        if (version.GlobalTaxPeriodId is long periodId)
        {
            var period = await db.GlobalTaxPeriods.AsNoTracking().FirstOrDefaultAsync(row => row.Id == periodId, ct);
            periodCode = period?.PeriodCode;
            periodPublicId = period?.PublicId;
        }

        string? frameworkLabel = null;
        Guid? frameworkPublicId = null;
        if (version.GlobalTaxFrameworkVersionId is long frameworkId)
        {
            var framework = await db.GlobalTaxFrameworkVersions.AsNoTracking().FirstOrDefaultAsync(row => row.Id == frameworkId, ct);
            if (framework is not null)
            {
                frameworkLabel = $"{framework.FrameworkCode}/{framework.VersionCode}";
                frameworkPublicId = framework.PublicId;
            }
        }

        string? jurisdictionCode = null;
        Guid? jurisdictionPublicId = null;
        if (version.GlobalTaxJurisdictionId is long jurisdictionId)
        {
            var jurisdiction = await db.GlobalTaxJurisdictions.AsNoTracking().FirstOrDefaultAsync(row => row.Id == jurisdictionId, ct);
            jurisdictionCode = jurisdiction?.JurisdictionCode;
            jurisdictionPublicId = jurisdiction?.PublicId;
        }

        return new RuleSetVersionDto
        {
            PublicId = version.PublicId,
            RuleSetPublicId = ruleSet.PublicId,
            RevisionCode = version.RevisionCode,
            ApprovalStatus = version.ApprovalStatus,
            IsImmutable = version.IsImmutable,
            EffectiveFrom = version.EffectiveFrom,
            EffectiveTo = version.EffectiveTo,
            CurrencyCode = version.CurrencyCode,
            SourceUrl = version.SourceUrl,
            LegalReference = version.LegalReference,
            Notes = version.Notes,
            PeriodPublicId = periodPublicId,
            PeriodCode = periodCode,
            FrameworkPublicId = frameworkPublicId,
            FrameworkLabel = frameworkLabel,
            JurisdictionPublicId = jurisdictionPublicId,
            JurisdictionCode = jurisdictionCode,
            SubmittedBy = version.SubmittedBy,
            ApprovedBy = version.ApprovedBy,
            ActivatedBy = version.ActivatedBy,
            Brackets = brackets
        };
    }

    async Task<GlobalTaxRuleSetVersion?> LoadOwnedVersionAsync(Guid publicId, long companyId, CancellationToken ct)
    {
        return await (
            from version in db.GlobalTaxRuleSetVersions.AsNoTracking()
            join set in db.GlobalTaxRuleSets.AsNoTracking() on version.GlobalTaxRuleSetId equals set.Id
            where !version.IsDeleted && !set.IsDeleted && version.PublicId == publicId && set.CompanyId == companyId
            select version).FirstOrDefaultAsync(ct);
    }

    async Task<GlobalTaxRuleSetVersion?> LoadOwnedVersionTrackedAsync(Guid publicId, long companyId, CancellationToken ct)
    {
        var id = await (
            from version in db.GlobalTaxRuleSetVersions.AsNoTracking()
            join set in db.GlobalTaxRuleSets.AsNoTracking() on version.GlobalTaxRuleSetId equals set.Id
            where !version.IsDeleted && !set.IsDeleted && version.PublicId == publicId && set.CompanyId == companyId
            select version.Id).FirstOrDefaultAsync(ct);
        if (id == 0) return null;
        return await db.GlobalTaxRuleSetVersions.FirstAsync(row => row.Id == id, ct);
    }

    async Task<IReadOnlyList<string>> ValidateBracketsForVersionAsync(long versionId, CancellationToken ct)
    {
        var brackets = await db.GlobalTaxBrackets.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == versionId)
            .Select(row => new TaxBracketDraft(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder))
            .ToListAsync(ct);
        return GlobalTaxBracketIntegrity.Validate(brackets);
    }

    async Task WriteAuditAsync(long companyId, string subjectType, Guid subjectPublicId, string action, long? actorUserId, string? notes, CancellationToken ct)
    {
        db.GlobalTaxApprovalHistories.Add(new GlobalTaxApprovalHistory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            SubjectType = subjectType,
            SubjectPublicId = subjectPublicId,
            Action = action,
            ActorUserId = actorUserId,
            Notes = notes,
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    async Task EnsureProgramExistsAsync(string country, string program, CancellationToken ct)
    {
        var exists = await db.GlobalTaxPrograms.AsNoTracking()
            .AnyAsync(row => !row.IsDeleted && row.CountryCode == country && row.ProgramCode == program, ct);
        if (!exists)
            throw new InvalidOperationException($"Unknown tax program {country}/{program}. Catalog row required.");
    }

    async Task<long?> ResolvePeriodIdAsync(Guid? publicId, string country, CancellationToken ct)
    {
        if (publicId is null) return null;
        var row = await db.GlobalTaxPeriods.AsNoTracking()
            .FirstOrDefaultAsync(item => !item.IsDeleted && item.PublicId == publicId && item.CountryCode == country, ct)
            ?? throw new InvalidOperationException("Tax period not found for country.");
        return row.Id;
    }

    async Task<long?> ResolveFrameworkIdAsync(Guid? publicId, string country, CancellationToken ct)
    {
        if (publicId is null) return null;
        var row = await db.GlobalTaxFrameworkVersions.AsNoTracking()
            .FirstOrDefaultAsync(item => !item.IsDeleted && item.PublicId == publicId && item.CountryCode == country, ct)
            ?? throw new InvalidOperationException("Legal framework not found for country.");
        return row.Id;
    }

    async Task<long?> ResolveJurisdictionIdAsync(Guid? publicId, string country, CancellationToken ct)
    {
        if (publicId is null) return null;
        var row = await db.GlobalTaxJurisdictions.AsNoTracking()
            .FirstOrDefaultAsync(item => !item.IsDeleted && item.PublicId == publicId && item.CountryCode == country, ct)
            ?? throw new InvalidOperationException("Jurisdiction not found for country.");
        return row.Id;
    }

    static void EnsureEditable(GlobalTaxRuleSetVersion version)
    {
        if (version.IsImmutable || !GlobalTaxRuleSetStatuses.IsEditable(version.ApprovalStatus))
            throw new InvalidOperationException($"Version '{version.RevisionCode}' is {version.ApprovalStatus} and immutable. Create a new version to change brackets.");
    }

    static void ValidateCountryCode(string countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Trim().Length != 3)
            throw new InvalidOperationException("CountryCode must be a 3-letter ISO code.");
    }

    static void ValidateCurrency(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new InvalidOperationException("CurrencyCode must be a 3-letter ISO code.");
    }

    static void ValidateTreatments(IReadOnlyList<EarningTreatmentDto> treatments)
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Taxable", "Exempt", "PartiallyTaxable", "Conditional", "Perquisite" };
        foreach (var item in treatments)
        {
            if (string.IsNullOrWhiteSpace(item.ComponentCode))
                throw new InvalidOperationException("ComponentCode is required.");
            if (!allowed.Contains(item.TreatmentCode))
                throw new InvalidOperationException($"Unsupported treatment '{item.TreatmentCode}'.");
            if (item.TreatmentCode is "PartiallyTaxable" or "Conditional")
            {
                if (item.TaxablePercent is null || item.TaxablePercent < 0 || item.TaxablePercent > 100)
                    throw new InvalidOperationException($"{item.ComponentCode}: TaxablePercent 0–100 required for conditional treatment.");
            }
            if (item.EffectiveTo is DateOnly to && to < item.EffectiveFrom)
                throw new InvalidOperationException($"{item.ComponentCode}: EffectiveTo must be on or after EffectiveFrom.");
        }
    }

    static string NextRevision(IReadOnlyList<string> existing)
    {
        var max = 0;
        foreach (var code in existing)
        {
            if (code.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(code[1..], out var n))
                max = Math.Max(max, n);
        }
        return $"v{max + 1}";
    }
}

/// <summary>Company-scoped accessor shared by Global Tax configuration APIs.</summary>
public interface ICurrentUserCompanyScope
{
    long CompanyId { get; }
    long? UserId { get; }
    bool IsSystemAdmin { get; }
    IReadOnlyList<string> Roles { get; }
    IReadOnlySet<string> Permissions { get; }
}

public sealed class CurrentUserCompanyScope(Hrms.Services.Interface.ICurrentUserService currentUser) : ICurrentUserCompanyScope
{
    public long CompanyId => currentUser.CompanyId
        ?? throw new InvalidOperationException("Company context is required.");
    public long? UserId => currentUser.UserId;
    public bool IsSystemAdmin => currentUser.IsSystemAdmin;
    public IReadOnlyList<string> Roles => currentUser.Roles;
    public IReadOnlySet<string> Permissions => currentUser.Permissions;
}
