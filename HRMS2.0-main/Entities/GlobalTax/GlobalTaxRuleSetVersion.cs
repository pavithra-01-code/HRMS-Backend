#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxRuleSetVersion", Schema = "pay")]
public class GlobalTaxRuleSetVersion
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long GlobalTaxRuleSetId { get; set; }
    public long? GlobalTaxFrameworkVersionId { get; set; }
    public long? GlobalTaxPeriodId { get; set; }
    public long? GlobalTaxJurisdictionId { get; set; }
    [StringLength(40)] public string RevisionCode { get; set; } = "";
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public bool IsImmutable { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(3)] public string CurrencyCode { get; set; } = "INR";
    [StringLength(500)] public string? SourceUrl { get; set; }
    [StringLength(500)] public string? LegalReference { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public long? CreatedBy { get; set; }
    public long? SubmittedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public long? RejectedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public long? ActivatedBy { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
