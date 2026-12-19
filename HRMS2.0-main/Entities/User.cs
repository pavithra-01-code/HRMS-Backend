#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("User", Schema = "sec")]
[Index("PublicId", Name = "UX_sec_User_PublicId", IsUnique = true)]
public partial class User
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(256)]
    public string Email { get; set; } = null!;

    [StringLength(256)]
    public string NormalizedEmail { get; set; } = null!;

    [StringLength(500)]
    public string? PasswordHash { get; set; }

    [StringLength(100)]
    public string FirstName { get; set; } = null!;

    [StringLength(100)]
    public string LastName { get; set; } = null!;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    public long? EmployeeId { get; set; }

    public bool IsSystemAdmin { get; set; }

    public bool EmailConfirmed { get; set; }

    public bool MustChangePassword { get; set; }

    public int FailedAccessCount { get; set; }

    [Precision(3)]
    public DateTime? LockoutEndDate { get; set; }

    [Precision(3)]
    public DateTime? LastLoginDate { get; set; }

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

    [InverseProperty("User")]
    public virtual ICollection<ActivityLog> ActivityLogs { get; set; } = new List<ActivityLog>();

    [InverseProperty("PublishedByUser")]
    public virtual ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();

    [InverseProperty("RatedByUser")]
    public virtual ICollection<AppraisalRating> AppraisalRatings { get; set; } = new List<AppraisalRating>();

    [InverseProperty("ReviewerUser")]
    public virtual ICollection<Appraisal> Appraisals { get; set; } = new List<Appraisal>();

    [InverseProperty("ApproverUser")]
    public virtual ICollection<ApprovalAction> ApprovalActions { get; set; } = new List<ApprovalAction>();

    [InverseProperty("RequestedByUser")]
    public virtual ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();

    [InverseProperty("ApproverUser")]
    public virtual ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();

    [InverseProperty("AllocatedByUser")]
    public virtual ICollection<AssetAllocation> AssetAllocationAllocatedByUsers { get; set; } = new List<AssetAllocation>();

    [InverseProperty("ReturnApprovedByUser")]
    public virtual ICollection<AssetAllocation> AssetAllocationReturnApprovedByUsers { get; set; } = new List<AssetAllocation>();

    [InverseProperty("ProcessedByUser")]
    public virtual ICollection<AssetHistory> AssetHistories { get; set; } = new List<AssetHistory>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<AssetRequest> AssetRequestApprovedByUsers { get; set; } = new List<AssetRequest>();

    [InverseProperty("ProcessedByUser")]
    public virtual ICollection<AssetRequestHistory> AssetRequestHistories { get; set; } = new List<AssetRequestHistory>();

    [InverseProperty("RequestedByUser")]
    public virtual ICollection<AssetRequest> AssetRequestRequestedByUsers { get; set; } = new List<AssetRequest>();

    [InverseProperty("ReceivedByUser")]
    public virtual ICollection<AssetReturn> AssetReturns { get; set; } = new List<AssetReturn>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<AssetTransfer> AssetTransfers { get; set; } = new List<AssetTransfer>();

    [InverseProperty("ReviewedByUser")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizationReviewedByUsers { get; set; } = new List<AttendanceRegularization>();

    [InverseProperty("VerifiedByUser")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizationVerifiedByUsers { get; set; } = new List<AttendanceRegularization>();

    [InverseProperty("User")]
    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    [InverseProperty("ActorUser")]
    public virtual ICollection<CandidateOnboardingAudit> CandidateOnboardingAudits { get; set; } = new List<CandidateOnboardingAudit>();

    [InverseProperty("VerifiedByUser")]
    public virtual ICollection<CandidateOnboardingDocument> CandidateOnboardingDocuments { get; set; } = new List<CandidateOnboardingDocument>();

    [InverseProperty("AssignedToUser")]
    public virtual ICollection<ClearanceTask> ClearanceTaskAssignedToUsers { get; set; } = new List<ClearanceTask>();

    [InverseProperty("CompletedByUser")]
    public virtual ICollection<ClearanceTask> ClearanceTaskCompletedByUsers { get; set; } = new List<ClearanceTask>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Users")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Users")]
    public virtual Employee? Employee { get; set; }

    [InverseProperty("VerifiedByUser")]
    public virtual ICollection<EmployeeBackgroundVerification> EmployeeBackgroundVerifications { get; set; } = new List<EmployeeBackgroundVerification>();

    [InverseProperty("VerifiedByUser")]
    public virtual ICollection<EmployeeDocument> EmployeeDocuments { get; set; } = new List<EmployeeDocument>();

    [InverseProperty("PrintedByUser")]
    public virtual ICollection<EmployeeIdCard> EmployeeIdCards { get; set; } = new List<EmployeeIdCard>();

    [InverseProperty("AssessedByUser")]
    public virtual ICollection<EmployeeSkill> EmployeeSkills { get; set; } = new List<EmployeeSkill>();

    [InverseProperty("ReviewedByUser")]
    public virtual ICollection<EmployeeSuggestion> EmployeeSuggestions { get; set; } = new List<EmployeeSuggestion>();

    [InverseProperty("User")]
    public virtual ICollection<ExceptionLog> ExceptionLogs { get; set; } = new List<ExceptionLog>();

    [InverseProperty("CancelledByUser")]
    public virtual ICollection<ExitInterview> ExitInterviewCancelledByUsers { get; set; } = new List<ExitInterview>();

    [InverseProperty("FinalizedByUser")]
    public virtual ICollection<ExitInterviewFeedback> ExitInterviewFeedbackFinalizedByUsers { get; set; } = new List<ExitInterviewFeedback>();

    [InverseProperty("SubmittedByUser")]
    public virtual ICollection<ExitInterviewFeedback> ExitInterviewFeedbackSubmittedByUsers { get; set; } = new List<ExitInterviewFeedback>();

    [InverseProperty("ScheduledByUser")]
    public virtual ICollection<ExitInterview> ExitInterviewScheduledByUsers { get; set; } = new List<ExitInterview>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();

    [InverseProperty("ProcessedByUser")]
    public virtual ICollection<FullAndFinalSettlement> FullAndFinalSettlements { get; set; } = new List<FullAndFinalSettlement>();

    [InverseProperty("AuthorUser")]
    public virtual ICollection<HelpDeskTicketComment> HelpDeskTicketComments { get; set; } = new List<HelpDeskTicketComment>();

    [InverseProperty("AssignedToUser")]
    public virtual ICollection<HelpDeskTicket> HelpDeskTickets { get; set; } = new List<HelpDeskTicket>();

    [InverseProperty("CancelledByUser")]
    public virtual ICollection<InductionChecklist> InductionChecklistCancelledByUsers { get; set; } = new List<InductionChecklist>();

    [InverseProperty("CompletedByUser")]
    public virtual ICollection<InductionChecklist> InductionChecklistCompletedByUsers { get; set; } = new List<InductionChecklist>();

    [InverseProperty("ActionByUser")]
    public virtual ICollection<InductionChecklistHistory> InductionChecklistHistories { get; set; } = new List<InductionChecklistHistory>();

    [InverseProperty("AssignedToUser")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItemAssignedToUsers { get; set; } = new List<InductionChecklistItem>();

    [InverseProperty("CompletedByUser")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItemCompletedByUsers { get; set; } = new List<InductionChecklistItem>();

    [InverseProperty("OwnerUser")]
    public virtual ICollection<InductionChecklist> InductionChecklistOwnerUsers { get; set; } = new List<InductionChecklist>();

    [InverseProperty("AssignedToUser")]
    public virtual ICollection<InductionChecklistTemplateItem> InductionChecklistTemplateItems { get; set; } = new List<InductionChecklistTemplateItem>();

    [InverseProperty("InterviewerUser")]
    public virtual ICollection<Interview> Interviews { get; set; } = new List<Interview>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<LeaveEncashment> LeaveEncashments { get; set; } = new List<LeaveEncashment>();

    [InverseProperty("ReviewedByUser")]
    public virtual ICollection<LeaveHandover> LeaveHandoverReviewedByUsers { get; set; } = new List<LeaveHandover>();

    [InverseProperty("SubmittedByUser")]
    public virtual ICollection<LeaveHandover> LeaveHandoverSubmittedByUsers { get; set; } = new List<LeaveHandover>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<LeaveRequest> LeaveRequestApprovedByUsers { get; set; } = new List<LeaveRequest>();

    [InverseProperty("HrOverrideByUser")]
    public virtual ICollection<LeaveRequest> LeaveRequestHrOverrideByUsers { get; set; } = new List<LeaveRequest>();

    [InverseProperty("User")]
    public virtual ICollection<LoginHistory> LoginHistories { get; set; } = new List<LoginHistory>();

    [InverseProperty("User")]
    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<Offboarding> OffboardingApprovedByUsers { get; set; } = new List<Offboarding>();

    [InverseProperty("SentByUser")]
    public virtual ICollection<OffboardingDocumentEmailLog> OffboardingDocumentEmailLogs { get; set; } = new List<OffboardingDocumentEmailLog>();

    [InverseProperty("UploadedByUser")]
    public virtual ICollection<OffboardingDocument> OffboardingDocuments { get; set; } = new List<OffboardingDocument>();

    [InverseProperty("OwnerUser")]
    public virtual ICollection<OffboardingException> OffboardingExceptionOwnerUsers { get; set; } = new List<OffboardingException>();

    [InverseProperty("ResolvedByUser")]
    public virtual ICollection<OffboardingException> OffboardingExceptionResolvedByUsers { get; set; } = new List<OffboardingException>();

    [InverseProperty("ManagerReviewedByUser")]
    public virtual ICollection<Offboarding> OffboardingManagerReviewedByUsers { get; set; } = new List<Offboarding>();

    [InverseProperty("HrReviewedByUser")]
    public virtual ICollection<OnboardingPerformanceReview> OnboardingPerformanceReviewHrReviewedByUsers { get; set; } = new List<OnboardingPerformanceReview>();

    [InverseProperty("ManagerSubmittedByUser")]
    public virtual ICollection<OnboardingPerformanceReview> OnboardingPerformanceReviewManagerSubmittedByUsers { get; set; } = new List<OnboardingPerformanceReview>();

    [InverseProperty("ReviewedByUser")]
    public virtual ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();

    [InverseProperty("User")]
    public virtual ICollection<PasswordHistory> PasswordHistories { get; set; } = new List<PasswordHistory>();

    [InverseProperty("User")]
    public virtual ICollection<PayrollAuditLog> PayrollAuditLogs { get; set; } = new List<PayrollAuditLog>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<PayrollRun> PayrollRunApprovedByUsers { get; set; } = new List<PayrollRun>();

    [InverseProperty("ProcessedByUser")]
    public virtual ICollection<PayrollRun> PayrollRunProcessedByUsers { get; set; } = new List<PayrollRun>();

    [InverseProperty("ReleasedByUser")]
    public virtual ICollection<PayrollRun> PayrollRunReleasedByUsers { get; set; } = new List<PayrollRun>();

    [InverseProperty("User")]
    public virtual ICollection<PayrollSecureSession> PayrollSecureSessions { get; set; } = new List<PayrollSecureSession>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<Promotion> Promotions { get; set; } = new List<Promotion>();

    [InverseProperty("User")]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<TaxDeclaration> TaxDeclarations { get; set; } = new List<TaxDeclaration>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<Transfer> Transfers { get; set; } = new List<Transfer>();

    [InverseProperty("ApprovedByUser")]
    public virtual ICollection<TravelRequest> TravelRequests { get; set; } = new List<TravelRequest>();

    [InverseProperty("User")]
    public virtual ICollection<UserMfa> UserMfas { get; set; } = new List<UserMfa>();

    [InverseProperty("User")]
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    [InverseProperty("User")]
    public virtual ICollection<UserSession> UserSessions { get; set; } = new List<UserSession>();

    [InverseProperty("ConfirmedByUser")]
    public virtual ICollection<WorkHandover> WorkHandoverConfirmedByUsers { get; set; } = new List<WorkHandover>();

    [InverseProperty("ManagerReviewedByUser")]
    public virtual ICollection<WorkHandover> WorkHandoverManagerReviewedByUsers { get; set; } = new List<WorkHandover>();

    [InverseProperty("PlanSubmittedByUser")]
    public virtual ICollection<WorkHandover> WorkHandoverPlanSubmittedByUsers { get; set; } = new List<WorkHandover>();

    [InverseProperty("WorkTransferByUser")]
    public virtual ICollection<WorkHandover> WorkHandoverWorkTransferByUsers { get; set; } = new List<WorkHandover>();
}
