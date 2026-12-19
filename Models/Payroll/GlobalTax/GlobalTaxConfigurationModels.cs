#nullable enable
namespace Hrms.Models.Payroll.GlobalTax;

public sealed class GlobalTaxCountryDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class GlobalTaxJurisdictionDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string JurisdictionCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string LevelCode { get; set; } = "";
    public bool IsSupported { get; set; }
    public string? SupportNotes { get; set; }
}

public sealed class UpsertJurisdictionRequest
{
    public string CountryCode { get; set; } = "";
    public string JurisdictionCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string LevelCode { get; set; } = "National";
    public bool IsSupported { get; set; }
    public string? SupportNotes { get; set; }
}

public sealed class GlobalTaxPeriodDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string PeriodCode { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsActive { get; set; }
}

public sealed class UpsertPeriodRequest
{
    public string CountryCode { get; set; } = "";
    public string PeriodCode { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsActive { get; set; }
}

public sealed class GlobalTaxFrameworkDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string FrameworkCode { get; set; } = "";
    public string VersionCode { get; set; } = "";
    public string? LegalReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ApprovalStatus { get; set; } = "";
}

public sealed class UpsertFrameworkRequest
{
    public string CountryCode { get; set; } = "";
    public string FrameworkCode { get; set; } = "";
    public string VersionCode { get; set; } = "";
    public string? LegalReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class TaxBracketDto
{
    public Guid? PublicId { get; set; }
    public int SortOrder { get; set; }
    public decimal FromInclusive { get; set; }
    public decimal? ToInclusive { get; set; }
    public decimal RatePercent { get; set; }
}

public sealed class EarningTreatmentDto
{
    public Guid? PublicId { get; set; }
    public string ComponentCode { get; set; } = "";
    public string TreatmentCode { get; set; } = "Taxable";
    public decimal? TaxablePercent { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class RuleSetSummaryDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string RuleSetCode { get; set; } = "";
    public string Name { get; set; } = "";
    public int VersionCount { get; set; }
    public string? LatestStatus { get; set; }
}

public sealed class RuleSetVersionDto
{
    public Guid PublicId { get; set; }
    public Guid RuleSetPublicId { get; set; }
    public string RevisionCode { get; set; } = "";
    public string ApprovalStatus { get; set; } = "";
    public bool IsImmutable { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? SourceUrl { get; set; }
    public string? LegalReference { get; set; }
    public string? Notes { get; set; }
    public Guid? PeriodPublicId { get; set; }
    public string? PeriodCode { get; set; }
    public Guid? FrameworkPublicId { get; set; }
    public string? FrameworkLabel { get; set; }
    public Guid? JurisdictionPublicId { get; set; }
    public string? JurisdictionCode { get; set; }
    public long? SubmittedBy { get; set; }
    public long? ApprovedBy { get; set; }
    public long? ActivatedBy { get; set; }
    public List<TaxBracketDto> Brackets { get; set; } = [];
}

public sealed class CreateRuleSetRequest
{
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string RuleSetCode { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? PeriodPublicId { get; set; }
    public Guid? FrameworkPublicId { get; set; }
    public Guid? JurisdictionPublicId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? SourceUrl { get; set; }
    public string? LegalReference { get; set; }
    public string? Notes { get; set; }
}

public sealed class ReplaceBracketsRequest
{
    public List<TaxBracketDto> Brackets { get; set; } = [];
}

public sealed class ReplaceEarningTreatmentsRequest
{
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public List<EarningTreatmentDto> Treatments { get; set; } = [];
}

public sealed class WorkflowActionRequest
{
    public string? Notes { get; set; }
}

public sealed class CompanyRegistrationDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string RegistrationNumber { get; set; } = "";
    public string? AuthorityName { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class UpsertCompanyRegistrationRequest
{
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string RegistrationNumber { get; set; } = "";
    public string? AuthorityName { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class CompanyTaxConfigDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public bool FeatureEnabled { get; set; }
    public string? ConfigJson { get; set; }
}

public sealed class AdoptCompanyConfigRequest
{
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public Guid? AdoptedRuleSetVersionPublicId { get; set; }
    public string? Notes { get; set; }
}

public sealed class SandboxRequest
{
    public Guid? RuleSetVersionPublicId { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public List<TaxBracketDto>? DraftBrackets { get; set; }
    public List<SandboxComponentDto> Components { get; set; } = [];
}

public sealed class SandboxComponentDto
{
    public string ComponentCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string TreatmentCode { get; set; } = "Taxable";
    public decimal? TaxablePercent { get; set; }
}

public sealed class ApprovalHistoryDto
{
    public Guid PublicId { get; set; }
    public string SubjectType { get; set; } = "";
    public Guid SubjectPublicId { get; set; }
    public string Action { get; set; } = "";
    public long? ActorUserId { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
}

public sealed class VersionCompareDto
{
    public RuleSetVersionDto Left { get; set; } = new();
    public RuleSetVersionDto Right { get; set; } = new();
    public List<string> Differences { get; set; } = [];
}

public sealed class SourceReferenceDto
{
    public Guid PublicId { get; set; }
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string? AuthorityName { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public string? LegalReference { get; set; }
}

public sealed class UpsertSourceReferenceRequest
{
    public string CountryCode { get; set; } = "";
    public string ProgramCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string? AuthorityName { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public string? LegalReference { get; set; }
}
