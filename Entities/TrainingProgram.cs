#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("TrainingProgram", Schema = "trn")]
[Index("PublicId", Name = "UX_trn_TrainingProgram_PublicId", IsUnique = true)]
public partial class TrainingProgram
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string TrainingType { get; set; } = null!;

    [StringLength(30)]
    public string TrainingMode { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? DurationHours { get; set; }

    [StringLength(500)]
    public string? VenueOrUrl { get; set; }

    public int? MaxParticipants { get; set; }

    public long? TrainerEmployeeId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public bool IsMandatory { get; set; }

    public DateOnly? EnrollmentDeadline { get; set; }

    public bool RequiresTeamLeadApproval { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal AttendanceThresholdPercent { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? PassScoreThreshold { get; set; }

    public bool HasAssessment { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? TrainingCost { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("TrainingPrograms")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("TrainerEmployeeId")]
    [InverseProperty("TrainingPrograms")]
    public virtual Employee? TrainerEmployee { get; set; }

    [InverseProperty("TrainingProgram")]
    public virtual ICollection<TrainingEnrollment> TrainingEnrollments { get; set; } = new List<TrainingEnrollment>();
}
