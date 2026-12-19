using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("AtsConfigItem", Schema = "rec")]
public class AtsConfigItem
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(40)] public string Category { get; set; } = "";
    [StringLength(60)] public string Code { get; set; } = "";
    [StringLength(200)] public string Name { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("JobRequisition", Schema = "rec")]
public class JobRequisition
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(30)] public string JobCode { get; set; } = "";
    [StringLength(200)] public string Title { get; set; } = "";
    [StringLength(30)] public string HiringType { get; set; } = "New";
    public int Openings { get; set; } = 1;
    public int Filled { get; set; }
    public long? DepartmentId { get; set; }
    public long? DesignationId { get; set; }
    public long? BranchId { get; set; }
    public long? HiringManagerEmployeeId { get; set; }
    public long? ReportingManagerEmployeeId { get; set; }
    public long? RecruiterEmployeeId { get; set; }
    public long? ReplacingEmployeeId { get; set; }
    [StringLength(500)] public string? ReplacementReason { get; set; }
    public DateOnly? LastWorkingDate { get; set; }
    [StringLength(40)] public string? EmploymentType { get; set; }
    [StringLength(40)] public string? WorkMode { get; set; }
    [StringLength(40)] public string? Priority { get; set; }
    [Column(TypeName = "decimal(4, 1)")] public decimal? MinExperienceYears { get; set; }
    [Column(TypeName = "decimal(4, 1)")] public decimal? MaxExperienceYears { get; set; }
    public DateOnly? TargetClosureDate { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public DateTime? ClosedDate { get; set; }
    [StringLength(500)] public string? ClosedReason { get; set; }
    [StringLength(2000)] public string? ApprovalRemarks { get; set; }
    [StringLength(500)] public string? Skills { get; set; }
    public string? Description { get; set; }
    public bool PostJob { get; set; }
    public string? PostingLinksJson { get; set; }
    public long? JobPostingId { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Draft";
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("JobApplication", Schema = "rec")]
public class JobApplication
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long CandidateId { get; set; }
    public long JobRequisitionId { get; set; }
    [StringLength(40)] public string Stage { get; set; } = "Applied";
    [StringLength(60)] public string? Source { get; set; }
    [StringLength(40)] public string? ReferringEmployeeCode { get; set; }
    [StringLength(20)] public string? Gender { get; set; }
    [StringLength(8)] public string? CountryCode { get; set; }
    [StringLength(120)] public string? Location { get; set; }
    public decimal? ExperienceYears { get; set; }
    public int? ExperienceMonths { get; set; }
    public decimal? RelevantExperienceYears { get; set; }
    [StringLength(120)] public string? CurrentDesignation { get; set; }
    [StringLength(200)] public string? CurrentCompany { get; set; }
    [Column(TypeName = "decimal(18, 2)")] public decimal? CurrentCtc { get; set; }
    [Column(TypeName = "decimal(18, 2)")] public decimal? ExpectedCtc { get; set; }
    public int? NoticePeriodDays { get; set; }
    [StringLength(120)] public string? HighestQualification { get; set; }
    [StringLength(120)] public string? Specialization { get; set; }
    [StringLength(200)] public string? University { get; set; }
    public int? GraduationYear { get; set; }
    [StringLength(500)] public string? Skills { get; set; }
    [StringLength(500)] public string? SecondarySkills { get; set; }
    [StringLength(500)] public string? TechnicalSkills { get; set; }
    [StringLength(500)] public string? Certifications { get; set; }
    [StringLength(2000)] public string? PreviousEmployment { get; set; }
    [StringLength(2000)] public string? Remarks { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("ApplicationStageHistory", Schema = "rec")]
public class ApplicationStageHistory
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long JobApplicationId { get; set; }
    [StringLength(40)] public string? FromStage { get; set; }
    [StringLength(40)] public string ToStage { get; set; } = "";
    [StringLength(500)] public string? Reason { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("OfferLetterTemplate", Schema = "rec")]
public class OfferLetterTemplate
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(50)] public string Code { get; set; } = "";
    [StringLength(150)] public string Name { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    [StringLength(40)] public string LetterType { get; set; } = "Internship";
    [StringLength(40)] public string LayoutStyle { get; set; } = "Classic";
    public string TemplateJson { get; set; } = "{}";
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("AtsAudit", Schema = "rec")]
public class AtsAudit
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(40)] public string Category { get; set; } = "";
    public Guid? EntityPublicId { get; set; }
    [StringLength(60)] public string Action { get; set; } = "";
    public string? PreviousJson { get; set; }
    public string? UpdatedJson { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}
