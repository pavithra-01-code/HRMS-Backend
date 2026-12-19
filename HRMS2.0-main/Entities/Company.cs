#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Company", Schema = "org")]
[Index("PublicId", Name = "UX_org_Company_PublicId", IsUnique = true)]
public partial class Company
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(250)]
    public string? LegalName { get; set; }

    [StringLength(50)]
    public string? RegistrationNo { get; set; }

    [StringLength(50)]
    public string? TaxNo { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(256)]
    public string? Website { get; set; }

    [StringLength(200)]
    public string? AddressLine1 { get; set; }

    [StringLength(200)]
    public string? AddressLine2 { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(100)]
    public string? State { get; set; }

    [StringLength(20)]
    public string? PostalCode { get; set; }

    [StringLength(100)]
    public string? Country { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    /// <summary>Option A: holding group for this tenant. Not a CountryRegion (one company spans IN+AE).</summary>
    public long? OrganizationGroupId { get; set; }

    [StringLength(64)]
    public string TimeZoneId { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    public byte FiscalYearStartMonth { get; set; }

    public long? LogoFileId { get; set; }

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

    [InverseProperty("Company")]
    public virtual ICollection<ActivityLog> ActivityLogs { get; set; } = new List<ActivityLog>();

    [InverseProperty("Company")]
    public virtual ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();

    [InverseProperty("Company")]
    public virtual ICollection<AppraisalRating> AppraisalRatings { get; set; } = new List<AppraisalRating>();

    [InverseProperty("Company")]
    public virtual ICollection<Appraisal> Appraisals { get; set; } = new List<Appraisal>();

    [InverseProperty("Company")]
    public virtual ICollection<ApprovalAction> ApprovalActions { get; set; } = new List<ApprovalAction>();

    [InverseProperty("Company")]
    public virtual ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();

    [InverseProperty("Company")]
    public virtual ICollection<ApprovalWorkflow> ApprovalWorkflows { get; set; } = new List<ApprovalWorkflow>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetAllocation> AssetAllocations { get; set; } = new List<AssetAllocation>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetCategory> AssetCategories { get; set; } = new List<AssetCategory>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetDisposal> AssetDisposals { get; set; } = new List<AssetDisposal>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetHistory> AssetHistories { get; set; } = new List<AssetHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetLicense> AssetLicenses { get; set; } = new List<AssetLicense>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetMaintenanceRequest> AssetMaintenanceRequests { get; set; } = new List<AssetMaintenanceRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetRequestHistory> AssetRequestHistories { get; set; } = new List<AssetRequestHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetRequestItem> AssetRequestItems { get; set; } = new List<AssetRequestItem>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetRequest> AssetRequests { get; set; } = new List<AssetRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetReturn> AssetReturns { get; set; } = new List<AssetReturn>();

    [InverseProperty("Company")]
    public virtual ICollection<AssetTransfer> AssetTransfers { get; set; } = new List<AssetTransfer>();

    [InverseProperty("Company")]
    public virtual ICollection<Asset> Assets { get; set; } = new List<Asset>();

    [InverseProperty("Company")]
    public virtual ICollection<AttendanceLog> AttendanceLogs { get; set; } = new List<AttendanceLog>();

    [InverseProperty("Company")]
    public virtual ICollection<AttendanceRawPunch> AttendanceRawPunches { get; set; } = new List<AttendanceRawPunch>();

    [InverseProperty("Company")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizations { get; set; } = new List<AttendanceRegularization>();

    [InverseProperty("Company")]
    public virtual ICollection<AttendanceReason> AttendanceReasons { get; set; } = new List<AttendanceReason>();

    [InverseProperty("Company")]
    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    [InverseProperty("Company")]
    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    [InverseProperty("Company")]
    public virtual ICollection<BiometricDevice> BiometricDevices { get; set; } = new List<BiometricDevice>();

    [InverseProperty("Company")]
    public virtual ICollection<BiometricSyncLog> BiometricSyncLogs { get; set; } = new List<BiometricSyncLog>();

    [InverseProperty("Company")]
    public virtual ICollection<BiometricUserMap> BiometricUserMaps { get; set; } = new List<BiometricUserMap>();

    [InverseProperty("Company")]
    public virtual ICollection<Bonu> Bonus { get; set; } = new List<Bonu>();

    [InverseProperty("Company")]
    public virtual ICollection<Branch> Branches { get; set; } = new List<Branch>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateDocument> CandidateDocuments { get; set; } = new List<CandidateDocument>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingAudit> CandidateOnboardingAudits { get; set; } = new List<CandidateOnboardingAudit>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingDocument> CandidateOnboardingDocuments { get; set; } = new List<CandidateOnboardingDocument>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingInvitation> CandidateOnboardingInvitations { get; set; } = new List<CandidateOnboardingInvitation>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingPolicy> CandidateOnboardingPolicies { get; set; } = new List<CandidateOnboardingPolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingPolicyAck> CandidateOnboardingPolicyAcks { get; set; } = new List<CandidateOnboardingPolicyAck>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingQuizAttempt> CandidateOnboardingQuizAttempts { get; set; } = new List<CandidateOnboardingQuizAttempt>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingQuizOverride> CandidateOnboardingQuizOverrides { get; set; } = new List<CandidateOnboardingQuizOverride>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingQuiz> CandidateOnboardingQuizzes { get; set; } = new List<CandidateOnboardingQuiz>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingTemplateDocument> CandidateOnboardingTemplateDocuments { get; set; } = new List<CandidateOnboardingTemplateDocument>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingTemplatePolicy> CandidateOnboardingTemplatePolicies { get; set; } = new List<CandidateOnboardingTemplatePolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingTemplateVideo> CandidateOnboardingTemplateVideos { get; set; } = new List<CandidateOnboardingTemplateVideo>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingTemplate> CandidateOnboardingTemplates { get; set; } = new List<CandidateOnboardingTemplate>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingVideoProgress> CandidateOnboardingVideoProgresses { get; set; } = new List<CandidateOnboardingVideoProgress>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateOnboardingVideo> CandidateOnboardingVideos { get; set; } = new List<CandidateOnboardingVideo>();

    [InverseProperty("Company")]
    public virtual ICollection<CandidateResumeIndex> CandidateResumeIndices { get; set; } = new List<CandidateResumeIndex>();

    [InverseProperty("Company")]
    public virtual ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();

    [InverseProperty("Company")]
    public virtual ICollection<ClearanceTask> ClearanceTasks { get; set; } = new List<ClearanceTask>();

    [InverseProperty("Company")]
    public virtual ICollection<ContinuousFeedback> ContinuousFeedbacks { get; set; } = new List<ContinuousFeedback>();

    [InverseProperty("Company")]
    public virtual ICollection<Department> Departments { get; set; } = new List<Department>();

    [InverseProperty("Company")]
    public virtual ICollection<Designation> Designations { get; set; } = new List<Designation>();

    [InverseProperty("Company")]
    public virtual ICollection<EmailTemplate> EmailTemplates { get; set; } = new List<EmailTemplate>();

    [InverseProperty("Company")]
    public virtual ICollection<EmergencyContact> EmergencyContacts { get; set; } = new List<EmergencyContact>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeAddress> EmployeeAddresses { get; set; } = new List<EmployeeAddress>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeBackgroundVerification> EmployeeBackgroundVerifications { get; set; } = new List<EmployeeBackgroundVerification>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeBankAccount> EmployeeBankAccounts { get; set; } = new List<EmployeeBankAccount>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeCertification> EmployeeCertifications { get; set; } = new List<EmployeeCertification>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeDependent> EmployeeDependents { get; set; } = new List<EmployeeDependent>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeDocument> EmployeeDocuments { get; set; } = new List<EmployeeDocument>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeEducation> EmployeeEducations { get; set; } = new List<EmployeeEducation>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeExperience> EmployeeExperiences { get; set; } = new List<EmployeeExperience>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeHistory> EmployeeHistories { get; set; } = new List<EmployeeHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeIdCard> EmployeeIdCards { get; set; } = new List<EmployeeIdCard>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeIdentity> EmployeeIdentities { get; set; } = new List<EmployeeIdentity>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeLanguage> EmployeeLanguages { get; set; } = new List<EmployeeLanguage>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeePayrollProfile> EmployeePayrollProfiles { get; set; } = new List<EmployeePayrollProfile>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeProfileReference> EmployeeProfileReferences { get; set; } = new List<EmployeeProfileReference>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeReferral> EmployeeReferrals { get; set; } = new List<EmployeeReferral>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeSalary> EmployeeSalaries { get; set; } = new List<EmployeeSalary>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeSalaryComponent> EmployeeSalaryComponents { get; set; } = new List<EmployeeSalaryComponent>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeSkill> EmployeeSkills { get; set; } = new List<EmployeeSkill>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeSuggestion> EmployeeSuggestions { get; set; } = new List<EmployeeSuggestion>();

    [InverseProperty("Company")]
    public virtual ICollection<EmployeeWorkCalendar> EmployeeWorkCalendars { get; set; } = new List<EmployeeWorkCalendar>();

    [InverseProperty("Company")]
    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    [InverseProperty("Company")]
    public virtual ICollection<ExceptionLog> ExceptionLogs { get; set; } = new List<ExceptionLog>();

    [InverseProperty("Company")]
    public virtual ICollection<ExitInterviewFeedback> ExitInterviewFeedbacks { get; set; } = new List<ExitInterviewFeedback>();

    [InverseProperty("Company")]
    public virtual ICollection<ExitInterviewHistory> ExitInterviewHistories { get; set; } = new List<ExitInterviewHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<ExitInterview> ExitInterviews { get; set; } = new List<ExitInterview>();

    [InverseProperty("Company")]
    public virtual ICollection<ExpenseCategory> ExpenseCategories { get; set; } = new List<ExpenseCategory>();

    [InverseProperty("Company")]
    public virtual ICollection<ExpenseCategoryDesignation> ExpenseCategoryDesignations { get; set; } = new List<ExpenseCategoryDesignation>();

    [InverseProperty("Company")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();

    [InverseProperty("Company")]
    public virtual ICollection<FileStorage> FileStorages { get; set; } = new List<FileStorage>();

    [InverseProperty("Company")]
    public virtual ICollection<FullAndFinalSettlement> FullAndFinalSettlements { get; set; } = new List<FullAndFinalSettlement>();

    [InverseProperty("Company")]
    public virtual ICollection<Goal> Goals { get; set; } = new List<Goal>();

    [InverseProperty("Company")]
    public virtual ICollection<HelpDeskSlaPolicy> HelpDeskSlaPolicies { get; set; } = new List<HelpDeskSlaPolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<HelpDeskTicketComment> HelpDeskTicketComments { get; set; } = new List<HelpDeskTicketComment>();

    [InverseProperty("Company")]
    public virtual ICollection<HelpDeskTicket> HelpDeskTickets { get; set; } = new List<HelpDeskTicket>();

    [InverseProperty("Company")]
    public virtual ICollection<HolidayDepartment> HolidayDepartments { get; set; } = new List<HolidayDepartment>();

    [InverseProperty("Company")]
    public virtual ICollection<Holiday> Holidays { get; set; } = new List<Holiday>();

    [InverseProperty("Company")]
    public virtual ICollection<HrDocumentSetting> HrDocumentSettings { get; set; } = new List<HrDocumentSetting>();

    [InverseProperty("Company")]
    public virtual ICollection<HrDocumentTemplate> HrDocumentTemplates { get; set; } = new List<HrDocumentTemplate>();

    [InverseProperty("Company")]
    public virtual ICollection<InductionChecklistHistory> InductionChecklistHistories { get; set; } = new List<InductionChecklistHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItems { get; set; } = new List<InductionChecklistItem>();

    [InverseProperty("Company")]
    public virtual ICollection<InductionChecklistTemplateItem> InductionChecklistTemplateItems { get; set; } = new List<InductionChecklistTemplateItem>();

    [InverseProperty("Company")]
    public virtual ICollection<InductionChecklistTemplate> InductionChecklistTemplates { get; set; } = new List<InductionChecklistTemplate>();

    [InverseProperty("Company")]
    public virtual ICollection<InductionChecklist> InductionChecklists { get; set; } = new List<InductionChecklist>();

    [InverseProperty("Company")]
    public virtual ICollection<Integration> Integrations { get; set; } = new List<Integration>();

    [InverseProperty("Company")]
    public virtual ICollection<Interview> Interviews { get; set; } = new List<Interview>();

    [InverseProperty("Company")]
    public virtual ICollection<JobPosting> JobPostings { get; set; } = new List<JobPosting>();

    [InverseProperty("Company")]
    public virtual ICollection<KnowledgeBaseArticle> KnowledgeBaseArticles { get; set; } = new List<KnowledgeBaseArticle>();

    [InverseProperty("Company")]
    public virtual ICollection<Kpi> Kpis { get; set; } = new List<Kpi>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveEncashment> LeaveEncashments { get; set; } = new List<LeaveEncashment>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveHandover> LeaveHandovers { get; set; } = new List<LeaveHandover>();

    [InverseProperty("Company")]
    public virtual ICollection<LeavePolicy> LeavePolicies { get; set; } = new List<LeavePolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("Company")]
    public virtual ICollection<LeavePolicyItem> LeavePolicyItems { get; set; } = new List<LeavePolicyItem>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveRequestAttachment> LeaveRequestAttachments { get; set; } = new List<LeaveRequestAttachment>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveRequestDay> LeaveRequestDays { get; set; } = new List<LeaveRequestDay>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<LeaveType> LeaveTypes { get; set; } = new List<LeaveType>();

    [InverseProperty("Company")]
    public virtual ICollection<Loan> Loans { get; set; } = new List<Loan>();

    [InverseProperty("Company")]
    public virtual ICollection<LoginHistory> LoginHistories { get; set; } = new List<LoginHistory>();

    [ForeignKey("LogoFileId")]
    [InverseProperty("Companies")]
    public virtual FileStorage? LogoFile { get; set; }

    [InverseProperty("Company")]
    public virtual ICollection<LookupCategory> LookupCategories { get; set; } = new List<LookupCategory>();

    [InverseProperty("Company")]
    public virtual ICollection<LookupValue> LookupValues { get; set; } = new List<LookupValue>();

    [InverseProperty("Company")]
    public virtual ICollection<NotificationRuleRecipient> NotificationRuleRecipients { get; set; } = new List<NotificationRuleRecipient>();

    [InverseProperty("Company")]
    public virtual ICollection<NotificationRule> NotificationRules { get; set; } = new List<NotificationRule>();

    [InverseProperty("Company")]
    public virtual ICollection<NotificationSendLog> NotificationSendLogs { get; set; } = new List<NotificationSendLog>();

    [InverseProperty("Company")]
    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    [InverseProperty("Company")]
    public virtual ICollection<NumberSequence> NumberSequences { get; set; } = new List<NumberSequence>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingAccessToken> OffboardingAccessTokens { get; set; } = new List<OffboardingAccessToken>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingDocumentEmailLog> OffboardingDocumentEmailLogs { get; set; } = new List<OffboardingDocumentEmailLog>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingDocument> OffboardingDocuments { get; set; } = new List<OffboardingDocument>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingException> OffboardingExceptions { get; set; } = new List<OffboardingException>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingHistory> OffboardingHistories { get; set; } = new List<OffboardingHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<OffboardingNoticePolicy> OffboardingNoticePolicies { get; set; } = new List<OffboardingNoticePolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<Offboarding> Offboardings { get; set; } = new List<Offboarding>();

    [InverseProperty("Company")]
    public virtual ICollection<OfferLetter> OfferLetters { get; set; } = new List<OfferLetter>();

    [InverseProperty("Company")]
    public virtual ICollection<OnboardingPerformanceReview> OnboardingPerformanceReviews { get; set; } = new List<OnboardingPerformanceReview>();

    [InverseProperty("Company")]
    public virtual ICollection<Onboarding> Onboardings { get; set; } = new List<Onboarding>();

    [InverseProperty("Company")]
    public virtual ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<PasswordHistory> PasswordHistories { get; set; } = new List<PasswordHistory>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollAdjustment> PayrollAdjustments { get; set; } = new List<PayrollAdjustment>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollAuditLog> PayrollAuditLogs { get; set; } = new List<PayrollAuditLog>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollComponent> PayrollComponents { get; set; } = new List<PayrollComponent>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollLineComponent> PayrollLineComponents { get; set; } = new List<PayrollLineComponent>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollLine> PayrollLines { get; set; } = new List<PayrollLine>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollPolicy> PayrollPolicies { get; set; } = new List<PayrollPolicy>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollRun> PayrollRuns { get; set; } = new List<PayrollRun>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollSecureSession> PayrollSecureSessions { get; set; } = new List<PayrollSecureSession>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollSecuritySetting> PayrollSecuritySettings { get; set; } = new List<PayrollSecuritySetting>();

    [InverseProperty("Company")]
    public virtual ICollection<PayrollStatutoryRule> PayrollStatutoryRules { get; set; } = new List<PayrollStatutoryRule>();

    [InverseProperty("Company")]
    public virtual ICollection<Payslip> Payslips { get; set; } = new List<Payslip>();

    [InverseProperty("Company")]
    public virtual ICollection<Promotion> Promotions { get; set; } = new List<Promotion>();

    [InverseProperty("Company")]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    [InverseProperty("Company")]
    public virtual ICollection<Report> Reports { get; set; } = new List<Report>();

    [InverseProperty("Company")]
    public virtual ICollection<ReviewCycle> ReviewCycles { get; set; } = new List<ReviewCycle>();

    [InverseProperty("Company")]
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();

    [InverseProperty("Company")]
    public virtual ICollection<Role> Roles { get; set; } = new List<Role>();

    [InverseProperty("Company")]
    public virtual ICollection<Roster> Rosters { get; set; } = new List<Roster>();

    [InverseProperty("Company")]
    public virtual ICollection<SalaryStructureComponent> SalaryStructureComponents { get; set; } = new List<SalaryStructureComponent>();

    [InverseProperty("Company")]
    public virtual ICollection<SalaryStructure> SalaryStructures { get; set; } = new List<SalaryStructure>();

    [InverseProperty("Company")]
    public virtual ICollection<Setting> Settings { get; set; } = new List<Setting>();

    [InverseProperty("Company")]
    public virtual ICollection<Shift> Shifts { get; set; } = new List<Shift>();

    [InverseProperty("Company")]
    public virtual ICollection<SmsTemplate> SmsTemplates { get; set; } = new List<SmsTemplate>();

    [InverseProperty("Company")]
    public virtual ICollection<SurveyAnswer> SurveyAnswers { get; set; } = new List<SurveyAnswer>();

    [InverseProperty("Company")]
    public virtual ICollection<SurveyQuestion> SurveyQuestions { get; set; } = new List<SurveyQuestion>();

    [InverseProperty("Company")]
    public virtual ICollection<SurveyResponse> SurveyResponses { get; set; } = new List<SurveyResponse>();

    [InverseProperty("Company")]
    public virtual ICollection<Survey> Surveys { get; set; } = new List<Survey>();

    [InverseProperty("Company")]
    public virtual ICollection<TaxDeclaration> TaxDeclarations { get; set; } = new List<TaxDeclaration>();

    [InverseProperty("Company")]
    public virtual ICollection<TaxSlab> TaxSlabs { get; set; } = new List<TaxSlab>();

    [InverseProperty("Company")]
    public virtual ICollection<TrainingEnrollment> TrainingEnrollments { get; set; } = new List<TrainingEnrollment>();

    [InverseProperty("Company")]
    public virtual ICollection<TrainingProgram> TrainingPrograms { get; set; } = new List<TrainingProgram>();

    [InverseProperty("Company")]
    public virtual ICollection<Transfer> Transfers { get; set; } = new List<Transfer>();

    [InverseProperty("Company")]
    public virtual ICollection<TravelRequest> TravelRequests { get; set; } = new List<TravelRequest>();

    [InverseProperty("Company")]
    public virtual ICollection<UserMfa> UserMfas { get; set; } = new List<UserMfa>();

    [InverseProperty("Company")]
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    [InverseProperty("Company")]
    public virtual ICollection<UserSession> UserSessions { get; set; } = new List<UserSession>();

    [InverseProperty("Company")]
    public virtual ICollection<User> Users { get; set; } = new List<User>();

    [InverseProperty("Company")]
    public virtual ICollection<VendorBiometricPunch> VendorBiometricPunches { get; set; } = new List<VendorBiometricPunch>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkCalendarDay> WorkCalendarDays { get; set; } = new List<WorkCalendarDay>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkCalendarWeek> WorkCalendarWeeks { get; set; } = new List<WorkCalendarWeek>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkCalendar> WorkCalendars { get; set; } = new List<WorkCalendar>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkHandoverItem> WorkHandoverItems { get; set; } = new List<WorkHandoverItem>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkHandoverRequirementResponse> WorkHandoverRequirementResponses { get; set; } = new List<WorkHandoverRequirementResponse>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkHandoverRequirement> WorkHandoverRequirements { get; set; } = new List<WorkHandoverRequirement>();

    [InverseProperty("Company")]
    public virtual ICollection<WorkHandover> WorkHandovers { get; set; } = new List<WorkHandover>();
}
