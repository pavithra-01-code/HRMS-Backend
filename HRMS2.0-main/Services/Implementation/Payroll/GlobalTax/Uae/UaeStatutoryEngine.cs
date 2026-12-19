#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Uae;

public interface IUaeStatutoryEngine
{
    Task<UaeSourceInfoDto> GetSourceInfoAsync(CancellationToken ct);
    Task<IReadOnlyList<UaeRuleConfigDto>> SeedOfficialDraftsAsync(CancellationToken ct);
    Task<IReadOnlyList<UaeRuleConfigDto>> ListRuleConfigsAsync(CancellationToken ct);
    Task ApproveRuleConfigForUatAsync(Guid publicId, CancellationToken ct);
    Task<UaeEmployeeProfileDto> UpsertProfileAsync(UaeEmployeeProfileUpsert request, long actorUserId, CancellationToken ct);
    Task<UaeEmployeeProfileDto> ApproveProfileAsync(Guid publicId, long actorUserId, CancellationToken ct);
    Task<IReadOnlyList<UaeEmployeeProfileDto>> ListProfilesAsync(long employeeId, CancellationToken ct);
    Task<UaeStatutoryResult> PreviewAsync(UaePreviewRequest request, CancellationToken ct);
}

public sealed class UaeSourceInfoDto
{
    public string RetrievedNote { get; set; } = UaeOfficialConfig.RetrievedNote;
    public string TaxationUrl { get; set; } = UaeOfficialConfig.TaxationUrl;
    public string GpssaLaw57Url { get; set; } = UaeOfficialConfig.GpssaLaw57Url;
    public string GccOverviewUrl { get; set; } = UaeOfficialConfig.GpssaGccOverviewUrl;
    public string EosBenefitsUrl { get; set; } = UaeOfficialConfig.EosBenefitsUrl;
    public string Cabinet96Url { get; set; } = UaeOfficialConfig.Cabinet96Url;
    public bool AdapterIsActive { get; set; }
    public string ScopeNote { get; set; } =
        "UAE statutory sandbox: no personal income tax; GPSSA/legacy/GCC/EOSG/savings are separate programs. Live payroll not connected. DIFC/ADGM/Abu Dhabi PF/Sharjah SSF inactive until configured.";
}

public sealed class UaeRuleConfigDto
{
    public Guid PublicId { get; set; }
    public string ConfigCode { get; set; } = "";
    public string AuthorityCode { get; set; } = "";
    public string ApprovalStatus { get; set; } = "";
    public bool RequiresLegalReview { get; set; }
    public string SourceUrl { get; set; } = "";
    public string? Notes { get; set; }
}

public sealed class UaeEmployeeProfileUpsert
{
    public Guid? PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string EmirateCode { get; set; } = "AE-DXB";
    public string JurisdictionCode { get; set; } = "AE-DXB";
    public string NationalityCode { get; set; } = "AE";
    public string EmployerSector { get; set; } = "Private";
    public string AuthorityCode { get; set; } = UaeAuthorityCodes.Gpssa;
    public string PensionCohort { get; set; } = UaePensionCohorts.Unknown;
    public DateOnly? FirstInsuredDate { get; set; }
    public string? PensionRegistrationRef { get; set; }
    public string? RegistrationLast4 { get; set; }
    public string? GccHomeCountryCode { get; set; }
    public string? GccRegistrationRef { get; set; }
    public string EndOfServiceRegime { get; set; } = "Awaiting";
    public string? SavingsFundProvider { get; set; }
    public DateOnly? SavingsEnrollmentDate { get; set; }
    public bool IsEmployerEnrolledInSavings { get; set; }
    public bool IsEmployeeInSavingsScheme { get; set; }
    public string EmploymentPattern { get; set; } = "FullTime";
    public decimal? WorkingHoursFraction { get; set; } = 1m;
    public string? EvidenceRef { get; set; }
    public DateOnly EffectiveFrom { get; set; }
}

public sealed class UaeEmployeeProfileDto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string EmirateCode { get; set; } = "";
    public string JurisdictionCode { get; set; } = "";
    public string NationalityCode { get; set; } = "";
    public string EmployerSector { get; set; } = "";
    public string AuthorityCode { get; set; } = "";
    public string PensionCohort { get; set; } = "";
    public DateOnly? FirstInsuredDate { get; set; }
    public string? RegistrationMasked { get; set; }
    public string? GccHomeCountryCode { get; set; }
    public string EndOfServiceRegime { get; set; } = "";
    public bool IsEmployerEnrolledInSavings { get; set; }
    public bool IsEmployeeInSavingsScheme { get; set; }
    public string EmploymentPattern { get; set; } = "";
    public decimal? WorkingHoursFraction { get; set; }
    public string Status { get; set; } = "";
}

public sealed class UaePreviewRequest
{
    public long EmployeeId { get; set; }
    public string ProgramCode { get; set; } = UaeProgramCodes.NoPit;
    public Guid? ProfilePublicId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal ContributionSalary { get; set; }
    public decimal LastBasicMonthlyWage { get; set; }
    public decimal TotalSalaryForVoluntaryCap { get; set; }
    public DateOnly? ServiceStart { get; set; }
    public DateOnly? ServiceEnd { get; set; }
    public int UnpaidAbsenceDays { get; set; }
    public decimal PreviousGratuitySettlement { get; set; }
    public decimal VoluntaryEmployeePercent { get; set; }
    public bool PersistPreviewSnapshot { get; set; } = true;
}

public sealed class UaeStatutoryEngine(HrmsDbContext db, ICurrentUserCompanyScope scope) : IUaeStatutoryEngine
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public Task<UaeSourceInfoDto> GetSourceInfoAsync(CancellationToken ct) =>
        Task.FromResult(new UaeSourceInfoDto { AdapterIsActive = false });

    public async Task<IReadOnlyList<UaeRuleConfigDto>> SeedOfficialDraftsAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var seeds = new (string Code, string Auth, string Url, string Legal, object Params, string Notes)[]
        {
            ("GPSSA_LAW57", UaeAuthorityCodes.Gpssa, UaeOfficialConfig.GpssaLaw57Url, "Federal Law 57/2023 Art.4", UaeOfficialConfig.Law57(), "Draft Law 57 rates"),
            ("LEGACY_LAW7", UaeAuthorityCodes.Gpssa, UaeOfficialConfig.GpssaContributionNewsUrl, "Federal Law 7/1999", UaeOfficialConfig.Legacy1999(), "Draft legacy rates"),
            ("GCC_RATES", UaeAuthorityCodes.Gpssa, UaeOfficialConfig.GpssaGccOverviewUrl, "GCC protection extension", UaeOfficialConfig.GccRates(), "Home-country rate table — RequiresLegalReview"),
            ("EOSG", UaeAuthorityCodes.Awaiting, UaeOfficialConfig.DecreeLaw33Url, "Decree-Law 33/2021 Art.51", UaeOfficialConfig.Eosg(), "Draft EOSG params"),
            ("SAVINGS96", UaeAuthorityCodes.Awaiting, UaeOfficialConfig.Cabinet96Url, "Cabinet Res. 96/2023", UaeOfficialConfig.Savings96(), "Draft savings rates")
        };

        var result = new List<UaeRuleConfigDto>();
        foreach (var s in seeds)
        {
            var existing = await db.UaeStatutoryRuleConfigs
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.ConfigCode == s.Code && (x.CompanyId == null || x.CompanyId == companyId), ct);
            if (existing is not null)
            {
                result.Add(MapRule(existing));
                continue;
            }

            var entity = new UaeStatutoryRuleConfig
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                ConfigCode = s.Code,
                AuthorityCode = s.Auth,
                JurisdictionCode = "AE-NAT",
                SourceUrl = s.Url,
                LegalReference = s.Legal,
                ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
                RequiresLegalReview = true,
                EffectiveFrom = new DateOnly(2023, 10, 31),
                ParametersJson = JsonSerializer.Serialize(s.Params, JsonOptions),
                Notes = s.Notes + " — RequiresLegalReview; sandbox only.",
                CreatedDate = DateTime.UtcNow
            };
            db.UaeStatutoryRuleConfigs.Add(entity);
            result.Add(MapRule(entity));
        }
        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<IReadOnlyList<UaeRuleConfigDto>> ListRuleConfigsAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var rows = await db.UaeStatutoryRuleConfigs.AsNoTracking()
            .Where(x => !x.IsDeleted && (x.CompanyId == null || x.CompanyId == companyId))
            .OrderBy(x => x.ConfigCode)
            .ToListAsync(ct);
        return rows.Select(MapRule).ToList();
    }

    public async Task ApproveRuleConfigForUatAsync(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var row = await db.UaeStatutoryRuleConfigs
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("RuleConfig not found.");
        if (row.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Draft or "ApprovedForUat"))
            throw new InvalidOperationException($"Cannot mark UAT-approved from '{row.ApprovalStatus}'.");
        row.ApprovalStatus = "ApprovedForUat";
        row.Notes = (row.Notes ?? "") + " | ApprovedForUat — still RequiresLegalReview.";
        await db.SaveChangesAsync(ct);
    }

    public async Task<UaeEmployeeProfileDto> UpsertProfileAsync(UaeEmployeeProfileUpsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (request.EmployeeId <= 0) throw new InvalidOperationException("EmployeeId required.");
        if (!string.IsNullOrEmpty(request.RegistrationLast4)
            && (request.RegistrationLast4.Length != 4 || !request.RegistrationLast4.All(char.IsDigit)))
            throw new InvalidOperationException("RegistrationLast4 must be 4 digits when provided.");

        // Unsupported jurisdictions stay draftable but calculation will block.
        UaeEmployeeStatutoryProfile entity;
        if (request.PublicId is Guid pid)
        {
            entity = await db.UaeEmployeeStatutoryProfiles
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == pid && x.CompanyId == companyId, ct)
                ?? throw new InvalidOperationException("Profile not found.");
            if (entity.Status is not ("Draft" or "Rejected"))
                throw new InvalidOperationException("Approved profiles are immutable — create a superseding draft.");
        }
        else
        {
            entity = new UaeEmployeeStatutoryProfile
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                CreatedBy = actorUserId,
                CreatedDate = DateTime.UtcNow,
                Status = "Draft"
            };
            db.UaeEmployeeStatutoryProfiles.Add(entity);
        }

        entity.EmirateCode = request.EmirateCode;
        entity.JurisdictionCode = request.JurisdictionCode;
        entity.NationalityCode = request.NationalityCode.ToUpperInvariant();
        entity.EmployerSector = request.EmployerSector;
        entity.AuthorityCode = request.AuthorityCode;
        entity.PensionCohort = request.PensionCohort;
        entity.FirstInsuredDate = request.FirstInsuredDate;
        entity.PensionRegistrationRef = request.PensionRegistrationRef;
        entity.RegistrationLast4 = request.RegistrationLast4;
        entity.GccHomeCountryCode = request.GccHomeCountryCode?.ToUpperInvariant();
        entity.GccRegistrationRef = request.GccRegistrationRef;
        entity.EndOfServiceRegime = request.EndOfServiceRegime;
        entity.SavingsFundProvider = request.SavingsFundProvider;
        entity.SavingsEnrollmentDate = request.SavingsEnrollmentDate;
        entity.IsEmployerEnrolledInSavings = request.IsEmployerEnrolledInSavings;
        entity.IsEmployeeInSavingsScheme = request.IsEmployeeInSavingsScheme;
        entity.EmploymentPattern = request.EmploymentPattern;
        entity.WorkingHoursFraction = request.WorkingHoursFraction ?? 1m;
        entity.EvidenceRef = request.EvidenceRef;
        entity.EffectiveFrom = request.EffectiveFrom;
        await db.SaveChangesAsync(ct);
        return MapProfile(entity);
    }

    public async Task<UaeEmployeeProfileDto> ApproveProfileAsync(Guid publicId, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var entity = await db.UaeEmployeeStatutoryProfiles
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("Profile not found.");
        if (entity.Status != "Draft") throw new InvalidOperationException("Only Draft profiles can be approved.");
        if (entity.PensionCohort == UaePensionCohorts.Unknown && entity.EndOfServiceRegime == "Awaiting")
            throw new InvalidOperationException("Cannot approve Unknown/Awaiting without authorized classification.");

        entity.Status = "Approved";
        entity.ApprovedBy = actorUserId;
        entity.ApprovedAt = DateTime.UtcNow;
        entity.SnapshotJson = JsonSerializer.Serialize(MapProfile(entity), JsonOptions);
        await db.SaveChangesAsync(ct);
        return MapProfile(entity);
    }

    public async Task<IReadOnlyList<UaeEmployeeProfileDto>> ListProfilesAsync(long employeeId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var rows = await db.UaeEmployeeStatutoryProfiles.AsNoTracking()
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == employeeId)
            .OrderByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);
        return rows.Select(MapProfile).ToList();
    }

    public async Task<UaeStatutoryResult> PreviewAsync(UaePreviewRequest request, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var profile = await ResolveProfileAsync(request, companyId, ct);
        var result = request.ProgramCode switch
        {
            UaeProgramCodes.NoPit => UaeNoPersonalIncomeTaxCalculator.Calculate(),
            UaeProgramCodes.GpssaPension => GpSsaPensionCalculator.CalculateLaw57(
                request.ContributionSalary, profile.EmployerSector, profile.AuthorityCode, profile.NationalityCode,
                profile.FirstInsuredDate, profile.PensionCohort,
                !string.IsNullOrWhiteSpace(profile.PensionRegistrationRef) || !string.IsNullOrWhiteSpace(profile.RegistrationLast4),
                UaeOfficialConfig.Law57(), true),
            UaeProgramCodes.LegacyPension => GpSsaPensionCalculator.CalculateLegacy(
                request.ContributionSalary, profile.EmployerSector, profile.AuthorityCode, profile.NationalityCode,
                profile.FirstInsuredDate, profile.PensionCohort,
                !string.IsNullOrWhiteSpace(profile.PensionRegistrationRef) || !string.IsNullOrWhiteSpace(profile.RegistrationLast4),
                UaeOfficialConfig.Legacy1999(), true),
            UaeProgramCodes.GccSocialInsurance => UaeGccSocialInsuranceCalculator.Calculate(
                request.ContributionSalary,
                profile.GccHomeCountryCode ?? "",
                profile.AuthorityCode,
                !string.IsNullOrWhiteSpace(profile.GccRegistrationRef),
                UaeOfficialConfig.Law57().EmployerRatePercent,
                UaeOfficialConfig.GccRates(),
                true),
            UaeProgramCodes.EosGratuity => UaeEndOfServiceGratuityCalculator.Calculate(
                request.LastBasicMonthlyWage,
                request.ServiceStart ?? request.PeriodStart,
                request.ServiceEnd ?? request.PeriodEnd,
                request.UnpaidAbsenceDays,
                request.PreviousGratuitySettlement,
                profile.NationalityCode,
                profile.EndOfServiceRegime,
                profile.JurisdictionCode,
                profile.WorkingHoursFraction ?? 1m,
                UaeOfficialConfig.Eosg()),
            UaeProgramCodes.EosSavings => UaeEndOfServiceSavingsCalculator.Calculate(
                request.LastBasicMonthlyWage,
                request.TotalSalaryForVoluntaryCap > 0 ? request.TotalSalaryForVoluntaryCap : request.LastBasicMonthlyWage,
                request.ServiceStart ?? profile.EffectiveFrom,
                request.PeriodEnd,
                profile.IsEmployerEnrolledInSavings,
                profile.IsEmployeeInSavingsScheme,
                request.VoluntaryEmployeePercent,
                profile.WorkingHoursFraction ?? 1m,
                UaeOfficialConfig.Savings96()),
            _ => new UaeStatutoryResult(request.ProgramCode, "Unsupported", false, 0, 0, 0, 0, 0, null,
                [$"Unsupported program '{request.ProgramCode}'."], [], [$"Unsupported program '{request.ProgramCode}'."], true, null)
        };

        // Authority routing: never silently use GPSSA for Abu Dhabi/Sharjah.
        if (profile.AuthorityCode is UaeAuthorityCodes.AbuDhabiPf or UaeAuthorityCodes.SharjahSsf
            && request.ProgramCode is UaeProgramCodes.GpssaPension or UaeProgramCodes.LegacyPension)
        {
            result = result with
            {
                IsBlocked = true,
                MethodCode = "Blocked_Authority",
                ValidationErrors = result.ValidationErrors.Append(
                    $"Authority {profile.AuthorityCode} must not use GPSSA rate tables without separate legal configuration.").ToList()
            };
        }

        if (request.PersistPreviewSnapshot && !result.IsBlocked)
        {
            db.UaeStatutoryCalculationSnapshots.Add(new UaeStatutoryCalculationSnapshot
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                ProgramCode = result.ProgramCode,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                ProfilePublicId = profile.PublicId == Guid.Empty ? null : profile.PublicId,
                IsPreview = true,
                EmployeeAmount = result.EmployeeAmount,
                EmployerAmount = result.EmployerGrossAmount,
                GovernmentSupport = result.GovernmentSupportAmount,
                TraceJson = JsonSerializer.Serialize(result.Trace, JsonOptions),
                ResultJson = JsonSerializer.Serialize(result, JsonOptions),
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return result;
    }

    async Task<ProfileView> ResolveProfileAsync(UaePreviewRequest request, long companyId, CancellationToken ct)
    {
        UaeEmployeeStatutoryProfile? row = null;
        if (request.ProfilePublicId is Guid pid)
        {
            row = await db.UaeEmployeeStatutoryProfiles.AsNoTracking()
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == pid && x.CompanyId == companyId
                    && x.EmployeeId == request.EmployeeId, ct)
                ?? throw new InvalidOperationException("Profile not found for employee/company.");
        }
        else
        {
            row = await db.UaeEmployeeStatutoryProfiles.AsNoTracking()
                .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == request.EmployeeId
                    && x.Status == "Approved"
                    && x.EffectiveFrom <= request.PeriodEnd
                    && (x.EffectiveTo == null || x.EffectiveTo >= request.PeriodStart))
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(ct);
        }

        if (row is null)
        {
            // Sandbox fallback profile — Unknown cohort blocks pension programs.
            return new ProfileView(Guid.Empty, "AE-DXB", "AE-DXB", "XX", "Private", UaeAuthorityCodes.Awaiting,
                UaePensionCohorts.Unknown, null, null, null, null, null, "Awaiting", false, false, "FullTime", 1m, default);
        }

        return new ProfileView(row.PublicId, row.EmirateCode, row.JurisdictionCode, row.NationalityCode, row.EmployerSector,
            row.AuthorityCode, row.PensionCohort, row.FirstInsuredDate, row.PensionRegistrationRef, row.RegistrationLast4,
            row.GccHomeCountryCode, row.GccRegistrationRef, row.EndOfServiceRegime, row.IsEmployerEnrolledInSavings,
            row.IsEmployeeInSavingsScheme, row.EmploymentPattern, row.WorkingHoursFraction ?? 1m, row.EffectiveFrom);
    }

    sealed record ProfileView(
        Guid PublicId, string EmirateCode, string JurisdictionCode, string NationalityCode, string EmployerSector,
        string AuthorityCode, string PensionCohort, DateOnly? FirstInsuredDate, string? PensionRegistrationRef,
        string? RegistrationLast4, string? GccHomeCountryCode, string? GccRegistrationRef, string EndOfServiceRegime,
        bool IsEmployerEnrolledInSavings, bool IsEmployeeInSavingsScheme, string EmploymentPattern,
        decimal? WorkingHoursFraction, DateOnly EffectiveFrom);

    static UaeRuleConfigDto MapRule(UaeStatutoryRuleConfig row) => new()
    {
        PublicId = row.PublicId,
        ConfigCode = row.ConfigCode,
        AuthorityCode = row.AuthorityCode,
        ApprovalStatus = row.ApprovalStatus,
        RequiresLegalReview = row.RequiresLegalReview,
        SourceUrl = row.SourceUrl,
        Notes = row.Notes
    };

    static UaeEmployeeProfileDto MapProfile(UaeEmployeeStatutoryProfile row) => new()
    {
        PublicId = row.PublicId,
        EmployeeId = row.EmployeeId,
        EmirateCode = row.EmirateCode,
        JurisdictionCode = row.JurisdictionCode,
        NationalityCode = row.NationalityCode,
        EmployerSector = row.EmployerSector,
        AuthorityCode = row.AuthorityCode,
        PensionCohort = row.PensionCohort,
        FirstInsuredDate = row.FirstInsuredDate,
        RegistrationMasked = string.IsNullOrEmpty(row.RegistrationLast4) ? null : $"****{row.RegistrationLast4}",
        GccHomeCountryCode = row.GccHomeCountryCode,
        EndOfServiceRegime = row.EndOfServiceRegime,
        IsEmployerEnrolledInSavings = row.IsEmployerEnrolledInSavings,
        IsEmployeeInSavingsScheme = row.IsEmployeeInSavingsScheme,
        EmploymentPattern = row.EmploymentPattern,
        WorkingHoursFraction = row.WorkingHoursFraction,
        Status = row.Status
    };
}
