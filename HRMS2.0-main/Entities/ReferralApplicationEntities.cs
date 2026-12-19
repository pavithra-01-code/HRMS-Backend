#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("CandidatePortalAccount", Schema = "rec")]
public class CandidatePortalAccount
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(256)] public string NormalizedEmail { get; set; } = "";
    [StringLength(200)] public string PasswordHash { get; set; } = "";
    public long? CandidateId { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("ReferralInvitation", Schema = "rec")]
public class ReferralInvitation
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeReferralId { get; set; }
    [StringLength(128)] public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    [StringLength(20)] public string EmailStatus { get; set; } = "Failed";
    [StringLength(200)] public string? EmailDetail { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("ReferralApplicationDraft", Schema = "rec")]
public class ReferralApplicationDraft
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeReferralId { get; set; }
    public long? CandidatePortalAccountId { get; set; }
    public string FormJson { get; set; } = "{}";
    public long? ResumeFileId { get; set; }
    [StringLength(260)] public string? ResumeFileName { get; set; }
    public int LastStep { get; set; } = 3;
    [StringLength(20)] public string Status { get; set; } = "Draft";
    public long? JobApplicationId { get; set; }
    [StringLength(128)] public string? SessionTokenHash { get; set; }
    public DateTime? SessionExpiresAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("CandidateWorkExperience", Schema = "rec")]
public class CandidateWorkExperience
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long CandidateId { get; set; }
    [StringLength(150)] public string JobTitle { get; set; } = "";
    [StringLength(200)] public string Employer { get; set; } = "";
    [StringLength(150)] public string? Location { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsCurrent { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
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

[Table("CandidateEducation", Schema = "rec")]
public class CandidateEducation
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long CandidateId { get; set; }
    [StringLength(200)] public string Institution { get; set; } = "";
    [StringLength(150)] public string Degree { get; set; } = "";
    [StringLength(150)] public string? FieldOfStudy { get; set; }
    [StringLength(40)] public string? Grade { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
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

[Table("CandidateLanguage", Schema = "rec")]
public class CandidateLanguage
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long CandidateId { get; set; }
    [StringLength(80)] public string LanguageName { get; set; } = "";
    [StringLength(40)] public string? ReadingLevel { get; set; }
    [StringLength(40)] public string? SpeakingLevel { get; set; }
    [StringLength(40)] public string? WritingLevel { get; set; }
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

[Table("JobApplicationAnswer", Schema = "rec")]
public class JobApplicationAnswer
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long JobApplicationId { get; set; }
    [StringLength(60)] public string QuestionCode { get; set; } = "";
    [StringLength(500)] public string Prompt { get; set; } = "";
    [StringLength(2000)] public string? Answer { get; set; }
    public bool IsVoluntary { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}

[Table("JobApplicationConsent", Schema = "rec")]
public class JobApplicationConsent
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long JobApplicationId { get; set; }
    [StringLength(40)] public string PolicyVersion { get; set; } = "";
    public bool Accepted { get; set; }
    public DateTime AcceptedAt { get; set; }
    [StringLength(64)] public string? IpAddress { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];
}
