#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingQuiz", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingQuiz_PublicId", IsUnique = true)]
public partial class CandidateOnboardingQuiz
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(300)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Instructions { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal PassingPercent { get; set; }

    public int MaxAttempts { get; set; }

    public bool ShuffleQuestions { get; set; }

    public bool ShuffleOptions { get; set; }

    public bool ShowScore { get; set; }

    public bool ShowAnswers { get; set; }

    public string QuestionsJson { get; set; } = null!;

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

    [InverseProperty("CandidateOnboardingQuiz")]
    public virtual ICollection<CandidateOnboardingQuizAttempt> CandidateOnboardingQuizAttempts { get; set; } = new List<CandidateOnboardingQuizAttempt>();

    [InverseProperty("CandidateOnboardingQuiz")]
    public virtual ICollection<CandidateOnboardingQuizOverride> CandidateOnboardingQuizOverrides { get; set; } = new List<CandidateOnboardingQuizOverride>();

    [InverseProperty("CandidateOnboardingQuiz")]
    public virtual ICollection<CandidateOnboardingTemplate> CandidateOnboardingTemplates { get; set; } = new List<CandidateOnboardingTemplate>();

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingQuizzes")]
    public virtual Company Company { get; set; } = null!;
}
