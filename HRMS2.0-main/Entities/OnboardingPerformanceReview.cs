#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OnboardingPerformanceReview", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_OnboardingPerformanceReview_PublicId", IsUnique = true)]
public partial class OnboardingPerformanceReview
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OnboardingId { get; set; }

    public long? ManagerEmployeeId { get; set; }

    [StringLength(60)]
    public string Status { get; set; } = null!;

    public string? ManagerComments { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? ManagerRating { get; set; }

    public long? ManagerSubmittedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ManagerSubmittedAt { get; set; }

    public string? HrComments { get; set; }

    public long? HrReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? HrReviewedAt { get; set; }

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

    [ForeignKey("CompanyId")]
    [InverseProperty("OnboardingPerformanceReviews")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("HrReviewedByUserId")]
    [InverseProperty("OnboardingPerformanceReviewHrReviewedByUsers")]
    public virtual User? HrReviewedByUser { get; set; }

    [ForeignKey("ManagerEmployeeId")]
    [InverseProperty("OnboardingPerformanceReviews")]
    public virtual Employee? ManagerEmployee { get; set; }

    [ForeignKey("ManagerSubmittedByUserId")]
    [InverseProperty("OnboardingPerformanceReviewManagerSubmittedByUsers")]
    public virtual User? ManagerSubmittedByUser { get; set; }

    [ForeignKey("OnboardingId")]
    [InverseProperty("OnboardingPerformanceReviews")]
    public virtual Onboarding Onboarding { get; set; } = null!;
}
