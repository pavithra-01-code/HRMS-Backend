#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Onboarding", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_Onboarding_PublicId", IsUnique = true)]
public partial class Onboarding
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? OfferLetterId { get; set; }

    public DateOnly StartDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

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

    [ForeignKey("CompanyId")]
    [InverseProperty("Onboardings")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Onboardings")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("Onboarding")]
    public virtual ICollection<InductionChecklist> InductionChecklists { get; set; } = new List<InductionChecklist>();

    [ForeignKey("OfferLetterId")]
    [InverseProperty("Onboardings")]
    public virtual OfferLetter? OfferLetter { get; set; }

    [InverseProperty("Onboarding")]
    public virtual ICollection<OnboardingPerformanceReview> OnboardingPerformanceReviews { get; set; } = new List<OnboardingPerformanceReview>();
}
