#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Survey", Schema = "svy")]
[Index("PublicId", Name = "UX_svy_Survey_PublicId", IsUnique = true)]
public partial class Survey
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(60)]
    public string SurveyType { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public bool IsAnonymous { get; set; }

    [Precision(3)]
    public DateTime? OpenDate { get; set; }

    [Precision(3)]
    public DateTime? CloseDate { get; set; }

    [StringLength(30)]
    public string AudienceType { get; set; } = null!;

    public long? TargetDepartmentId { get; set; }

    public long? TargetDesignationId { get; set; }

    public int MinimumResponseThreshold { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    [Precision(3)]
    public DateTime? ClosedDate { get; set; }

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
    [InverseProperty("Surveys")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Survey")]
    public virtual ICollection<SurveyQuestion> SurveyQuestions { get; set; } = new List<SurveyQuestion>();

    [InverseProperty("Survey")]
    public virtual ICollection<SurveyResponse> SurveyResponses { get; set; } = new List<SurveyResponse>();

    [ForeignKey("TargetDepartmentId")]
    [InverseProperty("Surveys")]
    public virtual Department? TargetDepartment { get; set; }

    [ForeignKey("TargetDesignationId")]
    [InverseProperty("Surveys")]
    public virtual Designation? TargetDesignation { get; set; }
}
