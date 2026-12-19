#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OfferLetter", Schema = "rec")]
[Index("PublicId", Name = "UX_rec_OfferLetter_PublicId", IsUnique = true)]
public partial class OfferLetter
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? CandidateId { get; set; }

    [StringLength(50)]
    public string OfferNumber { get; set; } = null!;

    public DateOnly OfferDate { get; set; }

    public DateOnly? JoinDate { get; set; }

    public long? DesignationId { get; set; }

    public long? DepartmentId { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal OfferedSalary { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public DateOnly? ExpiryDate { get; set; }

    public long? DocumentFileId { get; set; }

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

    [ForeignKey("CandidateId")]
    [InverseProperty("OfferLetters")]
    public virtual Candidate? Candidate { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OfferLetters")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("OfferLetters")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("OfferLetters")]
    public virtual Designation? Designation { get; set; }

    [ForeignKey("DocumentFileId")]
    [InverseProperty("OfferLetters")]
    public virtual FileStorage? DocumentFile { get; set; }

    [InverseProperty("OfferLetter")]
    public virtual ICollection<InductionChecklist> InductionChecklists { get; set; } = new List<InductionChecklist>();

    [InverseProperty("OfferLetter")]
    public virtual ICollection<Onboarding> Onboardings { get; set; } = new List<Onboarding>();
}
