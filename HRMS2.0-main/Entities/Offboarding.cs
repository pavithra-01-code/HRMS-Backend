#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Offboarding", Schema = "ofb")]
[Index("CompanyId", "EmployeeId", Name = "IX_ofb_Offboarding_EmployeeId")]
[Index("CompanyId", "Status", Name = "IX_ofb_Offboarding_Status")]
[Index("PublicId", Name = "UX_ofb_Offboarding_PublicId", IsUnique = true)]
public partial class Offboarding
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(40)]
    public string CaseNumber { get; set; } = null!;

    public long EmployeeId { get; set; }

    [StringLength(40)]
    public string SeparationType { get; set; } = null!;

    /// <summary>Employee or Company (HR-initiated). Null on legacy rows.</summary>
    [StringLength(40)]
    public string? InitiationType { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(40)]
    public string? PreviousStatus { get; set; }

    public DateOnly? ResignationDate { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public DateOnly? NoticePeriodStartDate { get; set; }

    public int? NoticePeriodDays { get; set; }

    public DateOnly? ProposedLastWorkingDate { get; set; }

    public DateOnly? LastWorkingDate { get; set; }

    [StringLength(1000)]
    public string? Reason { get; set; }

    [StringLength(500)]
    public string? OtherReason { get; set; }

    [StringLength(2000)]
    public string? Details { get; set; }

    [StringLength(256)]
    public string? PersonalEmail { get; set; }

    [StringLength(40)]
    public string? PersonalMobile { get; set; }

    /// <summary>ServedFull | Waived | BuyoutRequired</summary>
    [StringLength(40)]
    public string? NoticePeriodStatus { get; set; }

    [Precision(3)]
    public DateTime? DeclarationAcceptedAt { get; set; }

    public bool PersonalEmailVerified { get; set; }

    [Precision(3)]
    public DateTime? PersonalEmailVerifiedAt { get; set; }

    public string? ExitFormJson { get; set; }

    public long? ManagerReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ManagerReviewedDate { get; set; }

    [StringLength(1000)]
    public string? ManagerRemarks { get; set; }

    [StringLength(1000)]
    public string? ClarificationRemarks { get; set; }

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(1000)]
    public string? ApprovalRemarks { get; set; }

    [StringLength(1000)]
    public string? HoldReason { get; set; }

    [StringLength(1000)]
    public string? CancelReason { get; set; }

    [Precision(3)]
    public DateTime? CancelledDate { get; set; }

    [Precision(3)]
    public DateTime? ChecklistTriggeredAt { get; set; }

    public bool? RehireEligible { get; set; }

    public bool RelievingLetterGenerated { get; set; }

    public bool ExperienceLetterGenerated { get; set; }

    public bool AccountDeactivated { get; set; }

    [Precision(3)]
    public DateTime? AccountDeactivatedDate { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("Offboardings")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("OffboardingApprovedByUsers")]
    public virtual User? ApprovedByUser { get; set; }

    [InverseProperty("Offboarding")]
    public virtual ICollection<ClearanceTask> ClearanceTasks { get; set; } = new List<ClearanceTask>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Offboardings")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Offboardings")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("Offboarding")]
    public virtual ICollection<ExitInterview> ExitInterviews { get; set; } = new List<ExitInterview>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<AssetHandover> AssetHandovers { get; set; } = new List<AssetHandover>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<FullAndFinalSettlement> FullAndFinalSettlements { get; set; } = new List<FullAndFinalSettlement>();

    [ForeignKey("ManagerReviewedByUserId")]
    [InverseProperty("OffboardingManagerReviewedByUsers")]
    public virtual User? ManagerReviewedByUser { get; set; }

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingAccessToken> OffboardingAccessTokens { get; set; } = new List<OffboardingAccessToken>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingDocumentEmailLog> OffboardingDocumentEmailLogs { get; set; } = new List<OffboardingDocumentEmailLog>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingDocument> OffboardingDocuments { get; set; } = new List<OffboardingDocument>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingException> OffboardingExceptions { get; set; } = new List<OffboardingException>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingHistory> OffboardingHistories { get; set; } = new List<OffboardingHistory>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<OffboardingParallelApproval> OffboardingParallelApprovals { get; set; } = new List<OffboardingParallelApproval>();

    [InverseProperty("Offboarding")]
    public virtual ICollection<WorkHandover> WorkHandovers { get; set; } = new List<WorkHandover>();
}
