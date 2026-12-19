#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Interview", Schema = "rec")]
[Index("CompanyId", "CandidateId", "InterviewRound", Name = "IX_rec_Interview_CandidateId_InterviewRound")]
[Index("CompanyId", "ScheduledDate", Name = "IX_rec_Interview_ScheduledDate")]
[Index("PublicId", Name = "UX_rec_Interview_PublicId", IsUnique = true)]
public partial class Interview
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateId { get; set; }

    public int InterviewRound { get; set; }

    [Precision(3)]
    public DateTime ScheduledDate { get; set; }

    public long? InterviewerUserId { get; set; }

    [StringLength(30)]
    public string? InterviewType { get; set; }

    [StringLength(200)]
    public string? Location { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public byte? Rating { get; set; }

    [StringLength(2000)]
    public string? Feedback { get; set; }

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
    [InverseProperty("Interviews")]
    public virtual Candidate Candidate { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("Interviews")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("InterviewerUserId")]
    [InverseProperty("Interviews")]
    public virtual User? InterviewerUser { get; set; }
}
