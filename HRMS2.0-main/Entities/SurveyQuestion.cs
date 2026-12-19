#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("SurveyQuestion", Schema = "svy")]
[Index("CompanyId", "SurveyId", "SortOrder", Name = "IX_svy_SurveyQuestion_SurveyId_SortOrder")]
[Index("PublicId", Name = "UX_svy_SurveyQuestion_PublicId", IsUnique = true)]
public partial class SurveyQuestion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long SurveyId { get; set; }

    [StringLength(1000)]
    public string QuestionText { get; set; } = null!;

    [StringLength(30)]
    public string QuestionType { get; set; } = null!;

    public string? OptionsJson { get; set; }

    public int SortOrder { get; set; }

    public bool IsRequired { get; set; }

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
    [InverseProperty("SurveyQuestions")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("SurveyId")]
    [InverseProperty("SurveyQuestions")]
    public virtual Survey Survey { get; set; } = null!;

    [InverseProperty("SurveyQuestion")]
    public virtual ICollection<SurveyAnswer> SurveyAnswers { get; set; } = new List<SurveyAnswer>();
}
