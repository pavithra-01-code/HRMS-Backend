#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeSkill", Schema = "emp")]
[Index("PublicId", Name = "UX_emp_EmployeeSkill_PublicId", IsUnique = true)]
public partial class EmployeeSkill
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(100)]
    public string SkillName { get; set; } = null!;

    [StringLength(60)]
    public string SkillCategory { get; set; } = null!;

    [StringLength(30)]
    public string ProficiencyLevel { get; set; } = null!;

    [Column(TypeName = "decimal(5, 1)")]
    public decimal? YearsOfExperience { get; set; }

    public DateOnly? LastAssessedDate { get; set; }

    public long? AssessedByUserId { get; set; }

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

    [ForeignKey("AssessedByUserId")]
    [InverseProperty("EmployeeSkills")]
    public virtual User? AssessedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("EmployeeSkills")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeSkills")]
    public virtual Employee Employee { get; set; } = null!;
}
