#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("FileStorage", Schema = "plt")]
[Index("PublicId", Name = "UX_plt_FileStorage_PublicId", IsUnique = true)]
public partial class FileStorage
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(16)]
    public string StorageMode { get; set; } = null!;

    [StringLength(255)]
    public string? BucketName { get; set; }

    [StringLength(1024)]
    public string ObjectKey { get; set; } = null!;

    [StringLength(1024)]
    public string? LocalRelativePath { get; set; }

    [StringLength(260)]
    public string FileName { get; set; } = null!;

    [StringLength(255)]
    public string? ContentType { get; set; }

    public long FileSizeBytes { get; set; }

    [StringLength(64)]
    [Unicode(false)]
    public string? Sha256 { get; set; }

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

    [InverseProperty("InvoiceFile")]
    public virtual ICollection<Asset> Assets { get; set; } = new List<Asset>();

    [InverseProperty("AttachmentFile")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizations { get; set; } = new List<AttendanceRegularization>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<CandidateDocument> CandidateDocuments { get; set; } = new List<CandidateDocument>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<CandidateOnboardingDocument> CandidateOnboardingDocuments { get; set; } = new List<CandidateOnboardingDocument>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<CandidateResumeIndex> CandidateResumeIndices { get; set; } = new List<CandidateResumeIndex>();

    [InverseProperty("ResumeFile")]
    public virtual ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();

    [InverseProperty("LogoFile")]
    public virtual ICollection<Company> Companies { get; set; } = new List<Company>();

    [ForeignKey("CompanyId")]
    [InverseProperty("FileStorages")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ReportFile")]
    public virtual ICollection<EmployeeBackgroundVerification> EmployeeBackgroundVerifications { get; set; } = new List<EmployeeBackgroundVerification>();

    [InverseProperty("DocumentFile")]
    public virtual ICollection<EmployeeCertification> EmployeeCertifications { get; set; } = new List<EmployeeCertification>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<EmployeeDocument> EmployeeDocuments { get; set; } = new List<EmployeeDocument>();

    [InverseProperty("DocumentFile")]
    public virtual ICollection<EmployeeExperience> EmployeeExperiences { get; set; } = new List<EmployeeExperience>();

    [InverseProperty("ReceiptFile")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();

    [InverseProperty("EvidenceFile")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItems { get; set; } = new List<InductionChecklistItem>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<LeaveRequestAttachment> LeaveRequestAttachments { get; set; } = new List<LeaveRequestAttachment>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<OffboardingDocument> OffboardingDocuments { get; set; } = new List<OffboardingDocument>();

    [InverseProperty("DocumentFile")]
    public virtual ICollection<OfferLetter> OfferLetters { get; set; } = new List<OfferLetter>();

    [InverseProperty("FileStorage")]
    public virtual ICollection<Payslip> Payslips { get; set; } = new List<Payslip>();

    [InverseProperty("PlanFileStorage")]
    public virtual ICollection<WorkHandover> WorkHandovers { get; set; } = new List<WorkHandover>();
}
