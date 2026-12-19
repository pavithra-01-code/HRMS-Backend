#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

/// <summary>Generic Configuration/Setup workspace row in isolated <c>tax</c> schema. Not India TDS V1.</summary>
[Table("ConfigRecord", Schema = "tax")]
public class TaxConfigRecord
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(40)]
    public string Module { get; set; } = "Configuration";
    [StringLength(60)]
    public string ScreenKey { get; set; } = "";
    [StringLength(3)]
    public string? CountryCode { get; set; }
    [StringLength(50)]
    public string? TaxSystemCode { get; set; }
    [StringLength(80)]
    public string? TemplateCode { get; set; }
    [StringLength(200)]
    public string Name { get; set; } = "";
    [StringLength(80)]
    public string? Code { get; set; }
    [StringLength(30)]
    public string Status { get; set; } = "Draft";
    [StringLength(40)]
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public bool IsSystem { get; set; }
    /// <summary>Phase F — explicit link to <c>tax.RuleVersion.PublicId</c> for engine snapshots.</summary>
    public Guid? RuleVersionPublicId { get; set; }
    [StringLength(128)]
    public string? ContentHash { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

[Table("AuditEvent", Schema = "tax")]
public class TaxAuditEvent
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(40)]
    public string Module { get; set; } = "";
    [StringLength(60)]
    public string ScreenKey { get; set; } = "";
    public Guid? RecordPublicId { get; set; }
    [StringLength(40)]
    public string Action { get; set; } = "";
    [StringLength(3)]
    public string? CountryCode { get; set; }
    [StringLength(80)]
    public string? TemplateCode { get; set; }
    public string? PreviousJson { get; set; }
    public string? NewJson { get; set; }
    public long? ChangedBy { get; set; }
    public DateTime ChangedDate { get; set; }
    [StringLength(30)]
    public string? ApprovalStatus { get; set; }
    [StringLength(1000)]
    public string? Notes { get; set; }
}

[Table("RuleVersion", Schema = "tax")]
public class TaxRuleVersionRecord
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(3)]
    public string CountryCode { get; set; } = "";
    [StringLength(80)]
    public string TemplateCode { get; set; } = "";
    [StringLength(30)]
    public string? TaxYear { get; set; }
    [StringLength(40)]
    public string VersionNumber { get; set; } = "";
    [StringLength(30)]
    public string Status { get; set; } = "Draft";
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? SubmittedBy { get; set; }
    public DateTime? SubmittedDate { get; set; }
    public long? ReviewedBy { get; set; }
    public DateTime? ReviewedDate { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public long? PublishedBy { get; set; }
    public DateTime? PublishedDate { get; set; }
    public long? RejectedBy { get; set; }
    public DateTime? RejectedDate { get; set; }
    [StringLength(1000)]
    public string? RejectionReason { get; set; }
    public Guid? ParentVersionPublicId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? ChangeSummary { get; set; }
    /// <summary>Phase F — points at immutable published configuration snapshot.</summary>
    public Guid? SnapshotPublicId { get; set; }
    [StringLength(128)]
    public string? SnapshotHash { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

/// <summary>Immutable bundle of configuration rows frozen at RuleVersion Publish (Phase F).</summary>
[Table("PublishedConfigurationSnapshot", Schema = "tax")]
public class TaxPublishedConfigurationSnapshot
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    public Guid RuleVersionPublicId { get; set; }
    [StringLength(3)]
    public string CountryCode { get; set; } = "";
    [StringLength(80)]
    public string TemplateCode { get; set; } = "";
    [StringLength(30)]
    public string? TaxYear { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string BundleJson { get; set; } = "{}";
    [StringLength(128)]
    public string BundleHash { get; set; } = "";
    public long? PublishedBy { get; set; }
    public DateTime PublishedDate { get; set; }
    public bool IsImmutable { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedDate { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

/// <summary>Calculation shell row — write path Phase G; foundation Phase F.</summary>
[Table("TaxCalculation", Schema = "tax")]
public class TaxCalculationRecord
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long? EmployeeId { get; set; }
    public Guid? EmployeePublicId { get; set; }
    [StringLength(3)]
    public string CountryCode { get; set; } = "";
    [StringLength(40)]
    public string? JurisdictionCode { get; set; }
    [StringLength(30)]
    public string? TaxYear { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public Guid? RuleVersionPublicId { get; set; }
    public Guid? SnapshotPublicId { get; set; }
    public Guid? AssignmentPublicId { get; set; }
    [StringLength(80)]
    public string? StrategyCode { get; set; }
    [StringLength(30)]
    public string Status { get; set; } = "Pending";
    [StringLength(120)]
    public string IdempotencyKey { get; set; } = "";
    [StringLength(30)]
    public string Mode { get; set; } = "Preview";
    public decimal? TaxableBase { get; set; }
    public decimal? TaxLiability { get; set; }
    public decimal? TaxWithheld { get; set; }
    [StringLength(3)]
    public string? CurrencyCode { get; set; }
    [StringLength(60)]
    public string? ErrorCode { get; set; }
    [StringLength(1000)]
    public string? ErrorMessage { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

[Table("TaxCalculationSnapshot", Schema = "tax")]
public class TaxCalculationSnapshotRecord
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public Guid TaxCalculationPublicId { get; set; }
    public Guid? RuleVersionPublicId { get; set; }
    public Guid? ConfigSnapshotPublicId { get; set; }
    [StringLength(80)]
    public string? StrategyCode { get; set; }
    public string InputJson { get; set; } = "{}";
    public string ResultJson { get; set; } = "{}";
    public string? TraceJson { get; set; }
    [StringLength(128)]
    public string ContentHash { get; set; } = "";
    public DateTime CreatedDate { get; set; }
    public bool IsImmutable { get; set; } = true;
    public bool IsDeleted { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

[Table("TaxLedgerEntry", Schema = "tax")]
public class TaxLedgerEntryRecord
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long? EmployeeId { get; set; }
    [StringLength(3)]
    public string CountryCode { get; set; } = "";
    [StringLength(40)]
    public string? JurisdictionCode { get; set; }
    [StringLength(30)]
    public string? TaxYear { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    [StringLength(30)]
    public string EntryType { get; set; } = "Withheld";
    public decimal Amount { get; set; }
    [StringLength(3)]
    public string CurrencyCode { get; set; } = "INR";
    public Guid? TaxCalculationPublicId { get; set; }
    public Guid? ReversalOfPublicId { get; set; }
    [StringLength(120)]
    public string IdempotencyKey { get; set; } = "";
    [StringLength(30)]
    public string Status { get; set; } = "Committed";
    [StringLength(1000)]
    public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}
