#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("SurveyAnswer", Schema = "svy")]
[Index("SurveyQuestionId", Name = "IX_svy_SurveyAnswer_SurveyQuestionId")]
[Index("PublicId", Name = "UX_svy_SurveyAnswer_PublicId", IsUnique = true)]
public partial class SurveyAnswer
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long SurveyResponseId { get; set; }

    public long SurveyQuestionId { get; set; }

    [StringLength(4000)]
    public string? AnswerText { get; set; }

    [Column(TypeName = "decimal(9, 2)")]
    public decimal? NumericValue { get; set; }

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
    [InverseProperty("SurveyAnswers")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("SurveyQuestionId")]
    [InverseProperty("SurveyAnswers")]
    public virtual SurveyQuestion SurveyQuestion { get; set; } = null!;

    [ForeignKey("SurveyResponseId")]
    [InverseProperty("SurveyAnswers")]
    public virtual SurveyResponse SurveyResponse { get; set; } = null!;
}
