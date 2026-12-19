#nullable enable
using System;
using System.Collections.Generic;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext : DbContext
{
    public HrmsDbContext(DbContextOptions<HrmsDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<ActivityLog> ActivityLogs { get; set; }

    public virtual DbSet<Announcement> Announcements { get; set; }

    public virtual DbSet<Appraisal> Appraisals { get; set; }

    public virtual DbSet<AppraisalRating> AppraisalRatings { get; set; }

    public virtual DbSet<ApprovalAction> ApprovalActions { get; set; }

    public virtual DbSet<ApprovalRequest> ApprovalRequests { get; set; }

    public virtual DbSet<ApprovalStep> ApprovalSteps { get; set; }

    public virtual DbSet<ApprovalWorkflow> ApprovalWorkflows { get; set; }

    public virtual DbSet<Asset> Assets { get; set; }

    public virtual DbSet<AssetAllocation> AssetAllocations { get; set; }

    public virtual DbSet<AssetCategory> AssetCategories { get; set; }

    public virtual DbSet<AssetDisposal> AssetDisposals { get; set; }

    public virtual DbSet<AssetHandover> AssetHandovers { get; set; }

    public virtual DbSet<AssetHandoverItem> AssetHandoverItems { get; set; }

    public virtual DbSet<ExitFeedbackForm> ExitFeedbackForms { get; set; }

    public virtual DbSet<ExitFeedbackFormVersion> ExitFeedbackFormVersions { get; set; }

    public virtual DbSet<ExitFeedbackFormQuestion> ExitFeedbackFormQuestions { get; set; }

    public virtual DbSet<ExitFeedbackFormHistory> ExitFeedbackFormHistories { get; set; }

    public virtual DbSet<AssetHistory> AssetHistories { get; set; }

    public virtual DbSet<AssetLicense> AssetLicenses { get; set; }

    public virtual DbSet<AssetMaintenanceRequest> AssetMaintenanceRequests { get; set; }

    public virtual DbSet<AssetRequest> AssetRequests { get; set; }

    public virtual DbSet<AssetRequestHistory> AssetRequestHistories { get; set; }

    public virtual DbSet<AssetRequestItem> AssetRequestItems { get; set; }

    public virtual DbSet<AssetReturn> AssetReturns { get; set; }

    public virtual DbSet<AssetTransfer> AssetTransfers { get; set; }

    public virtual DbSet<Attendance> Attendances { get; set; }

    public virtual DbSet<AttendanceLog> AttendanceLogs { get; set; }

    public virtual DbSet<AttendanceRawPunch> AttendanceRawPunches { get; set; }

    public virtual DbSet<AttendanceRegularization> AttendanceRegularizations { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<BiometricDevice> BiometricDevices { get; set; }

    public virtual DbSet<BiometricSyncLog> BiometricSyncLogs { get; set; }

    public virtual DbSet<BiometricUserMap> BiometricUserMaps { get; set; }

    public virtual DbSet<Bonu> Bonus { get; set; }

    public virtual DbSet<Branch> Branches { get; set; }

    public virtual DbSet<Candidate> Candidates { get; set; }

    public virtual DbSet<CandidateDocument> CandidateDocuments { get; set; }

    public virtual DbSet<CandidateOnboardingAudit> CandidateOnboardingAudits { get; set; }

    public virtual DbSet<CandidateOnboardingDocument> CandidateOnboardingDocuments { get; set; }

    public virtual DbSet<CandidateOnboardingInvitation> CandidateOnboardingInvitations { get; set; }

    public virtual DbSet<CandidateOnboardingPolicy> CandidateOnboardingPolicies { get; set; }

    public virtual DbSet<CandidateOnboardingPolicyAck> CandidateOnboardingPolicyAcks { get; set; }

    public virtual DbSet<CandidateOnboardingQuiz> CandidateOnboardingQuizzes { get; set; }

    public virtual DbSet<CandidateOnboardingQuizAttempt> CandidateOnboardingQuizAttempts { get; set; }

    public virtual DbSet<CandidateOnboardingQuizOverride> CandidateOnboardingQuizOverrides { get; set; }

    public virtual DbSet<CandidateOnboardingTemplate> CandidateOnboardingTemplates { get; set; }

    public virtual DbSet<CandidateOnboardingTemplateDocument> CandidateOnboardingTemplateDocuments { get; set; }

    public virtual DbSet<CandidateOnboardingTemplatePolicy> CandidateOnboardingTemplatePolicies { get; set; }

    public virtual DbSet<CandidateOnboardingTemplateVideo> CandidateOnboardingTemplateVideos { get; set; }

    public virtual DbSet<CandidateOnboardingVideo> CandidateOnboardingVideos { get; set; }

    public virtual DbSet<CandidateOnboardingVideoProgress> CandidateOnboardingVideoProgresses { get; set; }

    public virtual DbSet<CandidateResumeIndex> CandidateResumeIndices { get; set; }

    public virtual DbSet<ClearanceTask> ClearanceTasks { get; set; }

    public virtual DbSet<Company> Companies { get; set; }

    public virtual DbSet<ContinuousFeedback> ContinuousFeedbacks { get; set; }

    public virtual DbSet<Department> Departments { get; set; }

    public virtual DbSet<Designation> Designations { get; set; }

    public virtual DbSet<EmailTemplate> EmailTemplates { get; set; }

    public virtual DbSet<EmergencyContact> EmergencyContacts { get; set; }

    public virtual DbSet<Employee> Employees { get; set; }

    public virtual DbSet<EmployeeAddress> EmployeeAddresses { get; set; }

    public virtual DbSet<EmployeeBackgroundVerification> EmployeeBackgroundVerifications { get; set; }

    public virtual DbSet<EmployeeBankAccount> EmployeeBankAccounts { get; set; }

    public virtual DbSet<EmployeeCertification> EmployeeCertifications { get; set; }

    public virtual DbSet<EmployeeDependent> EmployeeDependents { get; set; }

    public virtual DbSet<EmployeeDocument> EmployeeDocuments { get; set; }

    public virtual DbSet<EmployeeEducation> EmployeeEducations { get; set; }

    public virtual DbSet<EmployeeExperience> EmployeeExperiences { get; set; }

    public virtual DbSet<EmployeeHistory> EmployeeHistories { get; set; }

    public virtual DbSet<EmployeeIdCard> EmployeeIdCards { get; set; }

    public virtual DbSet<EmployeeIdentity> EmployeeIdentities { get; set; }

    public virtual DbSet<EmployeeLanguage> EmployeeLanguages { get; set; }

    public virtual DbSet<EmployeePayrollProfile> EmployeePayrollProfiles { get; set; }

    public virtual DbSet<EmployeeProfileReference> EmployeeProfileReferences { get; set; }

    public virtual DbSet<EmployeeReferral> EmployeeReferrals { get; set; }

    public virtual DbSet<EmployeeSalary> EmployeeSalaries { get; set; }

    public virtual DbSet<EmployeeSalaryComponent> EmployeeSalaryComponents { get; set; }

    public virtual DbSet<EmployeeSkill> EmployeeSkills { get; set; }

    public virtual DbSet<EmployeeSuggestion> EmployeeSuggestions { get; set; }

    public virtual DbSet<EmployeeWorkCalendar> EmployeeWorkCalendars { get; set; }

    public virtual DbSet<ExceptionLog> ExceptionLogs { get; set; }

    public virtual DbSet<ExitInterview> ExitInterviews { get; set; }

    public virtual DbSet<ExitInterviewFeedback> ExitInterviewFeedbacks { get; set; }

    public virtual DbSet<ExitInterviewHistory> ExitInterviewHistories { get; set; }

    public virtual DbSet<ExpenseCategory> ExpenseCategories { get; set; }

    public virtual DbSet<ExpenseCategoryDesignation> ExpenseCategoryDesignations { get; set; }

    public virtual DbSet<ExpenseClaim> ExpenseClaims { get; set; }

    public virtual DbSet<FileStorage> FileStorages { get; set; }

    public virtual DbSet<FullAndFinalSettlement> FullAndFinalSettlements { get; set; }

    public virtual DbSet<Goal> Goals { get; set; }

    public virtual DbSet<HelpDeskSlaPolicy> HelpDeskSlaPolicies { get; set; }

    public virtual DbSet<HelpDeskTicket> HelpDeskTickets { get; set; }

    public virtual DbSet<HelpDeskTicketComment> HelpDeskTicketComments { get; set; }

    public virtual DbSet<Holiday> Holidays { get; set; }

    public virtual DbSet<HolidayDepartment> HolidayDepartments { get; set; }

    public virtual DbSet<HrDocumentSetting> HrDocumentSettings { get; set; }

    public virtual DbSet<HrDocumentTemplate> HrDocumentTemplates { get; set; }

    public virtual DbSet<InductionChecklist> InductionChecklists { get; set; }

    public virtual DbSet<InductionChecklistHistory> InductionChecklistHistories { get; set; }

    public virtual DbSet<InductionChecklistItem> InductionChecklistItems { get; set; }

    public virtual DbSet<InductionChecklistTemplate> InductionChecklistTemplates { get; set; }

    public virtual DbSet<InductionChecklistTemplateItem> InductionChecklistTemplateItems { get; set; }

    public virtual DbSet<Integration> Integrations { get; set; }

    public virtual DbSet<Interview> Interviews { get; set; }

    public virtual DbSet<InterviewPanelMember> InterviewPanelMembers { get; set; }

    public virtual DbSet<JobPosting> JobPostings { get; set; }

    public virtual DbSet<KnowledgeBaseArticle> KnowledgeBaseArticles { get; set; }

    public virtual DbSet<Kpi> Kpis { get; set; }

    public virtual DbSet<LeaveBalance> LeaveBalances { get; set; }

    public virtual DbSet<LeaveEncashment> LeaveEncashments { get; set; }

    public virtual DbSet<LeaveEncashmentSettlementPolicy> LeaveEncashmentSettlementPolicies { get; set; }

    public virtual DbSet<LeaveHandover> LeaveHandovers { get; set; }

    public virtual DbSet<LeavePolicy> LeavePolicies { get; set; }

    public virtual DbSet<LeavePolicyAssignment> LeavePolicyAssignments { get; set; }

    public virtual DbSet<LeavePolicyItem> LeavePolicyItems { get; set; }

    public virtual DbSet<LeaveRequest> LeaveRequests { get; set; }

    public virtual DbSet<LeaveRequestAttachment> LeaveRequestAttachments { get; set; }

    public virtual DbSet<LeaveRequestDay> LeaveRequestDays { get; set; }

    public virtual DbSet<LeaveType> LeaveTypes { get; set; }

    public virtual DbSet<Loan> Loans { get; set; }

    public virtual DbSet<LoginHistory> LoginHistories { get; set; }

    public virtual DbSet<LookupCategory> LookupCategories { get; set; }

    public virtual DbSet<LookupValue> LookupValues { get; set; }

    public virtual DbSet<Notification> Notifications { get; set; }

    public virtual DbSet<NotificationRule> NotificationRules { get; set; }

    public virtual DbSet<NotificationRuleRecipient> NotificationRuleRecipients { get; set; }

    public virtual DbSet<NotificationSendLog> NotificationSendLogs { get; set; }

    public virtual DbSet<NumberSequence> NumberSequences { get; set; }

    public virtual DbSet<Offboarding> Offboardings { get; set; }

    public virtual DbSet<OffboardingAccessToken> OffboardingAccessTokens { get; set; }

    public virtual DbSet<OffboardingDocument> OffboardingDocuments { get; set; }

    public virtual DbSet<OffboardingDocumentEmailLog> OffboardingDocumentEmailLogs { get; set; }

    public virtual DbSet<OffboardingException> OffboardingExceptions { get; set; }

    public virtual DbSet<OffboardingHistory> OffboardingHistories { get; set; }

    public virtual DbSet<OffboardingParallelApproval> OffboardingParallelApprovals { get; set; }

    public virtual DbSet<OffboardingApproverSettings> OffboardingApproverSettings { get; set; }

    public virtual DbSet<OffboardingDeptHeadMapping> OffboardingDeptHeadMappings { get; set; }

    public virtual DbSet<OffboardingHrApproverMapping> OffboardingHrApproverMappings { get; set; }

    public virtual DbSet<OffboardingNoticePolicy> OffboardingNoticePolicies { get; set; }

    public virtual DbSet<OfferLetter> OfferLetters { get; set; }

    public virtual DbSet<Onboarding> Onboardings { get; set; }

    public virtual DbSet<OnboardingPerformanceReview> OnboardingPerformanceReviews { get; set; }

    public virtual DbSet<OvertimeRequest> OvertimeRequests { get; set; }

    public virtual DbSet<PasswordHistory> PasswordHistories { get; set; }

    public virtual DbSet<PayrollAdjustment> PayrollAdjustments { get; set; }

    public virtual DbSet<PayrollAuditLog> PayrollAuditLogs { get; set; }

    public virtual DbSet<PayrollComponent> PayrollComponents { get; set; }

    public virtual DbSet<PayrollComponentTarget> PayrollComponentTargets { get; set; }

    public virtual DbSet<EmployeeGroup> EmployeeGroups { get; set; }

    public virtual DbSet<EmployeeGroupMember> EmployeeGroupMembers { get; set; }

    public virtual DbSet<PayrollLine> PayrollLines { get; set; }

    public virtual DbSet<PayrollAttendanceDay> PayrollAttendanceDays { get; set; }

    public virtual DbSet<PayrollLineComponent> PayrollLineComponents { get; set; }

    public virtual DbSet<PayrollPolicy> PayrollPolicies { get; set; }

    public virtual DbSet<PayrollRun> PayrollRuns { get; set; }

    public virtual DbSet<PayrollSecureSession> PayrollSecureSessions { get; set; }

    public virtual DbSet<PayrollSecuritySetting> PayrollSecuritySettings { get; set; }

    public virtual DbSet<PayrollStatutoryRule> PayrollStatutoryRules { get; set; }

    public virtual DbSet<PayrollStatutoryRuleTarget> PayrollStatutoryRuleTargets { get; set; }

    public virtual DbSet<Payslip> Payslips { get; set; }

    public virtual DbSet<PayslipTemplate> PayslipTemplates { get; set; }

    public virtual DbSet<Permission> Permissions { get; set; }

    public virtual DbSet<Promotion> Promotions { get; set; }

    public virtual DbSet<RefreshToken> RefreshTokens { get; set; }

    public virtual DbSet<Report> Reports { get; set; }

    public virtual DbSet<ReviewCycle> ReviewCycles { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<RolePermission> RolePermissions { get; set; }

    public virtual DbSet<Roster> Rosters { get; set; }

    public virtual DbSet<SalaryStructure> SalaryStructures { get; set; }

    public virtual DbSet<SalaryStructureComponent> SalaryStructureComponents { get; set; }

    public virtual DbSet<Setting> Settings { get; set; }

    public virtual DbSet<Shift> Shifts { get; set; }

    public virtual DbSet<SmsTemplate> SmsTemplates { get; set; }

    public virtual DbSet<Survey> Surveys { get; set; }

    public virtual DbSet<SurveyAnswer> SurveyAnswers { get; set; }

    public virtual DbSet<SurveyQuestion> SurveyQuestions { get; set; }

    public virtual DbSet<SurveyResponse> SurveyResponses { get; set; }

    public virtual DbSet<TaxDeclaration> TaxDeclarations { get; set; }

    public virtual DbSet<TaxSlab> TaxSlabs { get; set; }

    public virtual DbSet<EmployeeTdsAnnualAccount> EmployeeTdsAnnualAccounts { get; set; }

    public virtual DbSet<EmployeeTdsCalculationHistory> EmployeeTdsCalculationHistories { get; set; }

    public virtual DbSet<EmployeePtPeriodAccount> EmployeePtPeriodAccounts { get; set; }

    public virtual DbSet<EmployeePtCalculationHistory> EmployeePtCalculationHistories { get; set; }

    public virtual DbSet<TrainingEnrollment> TrainingEnrollments { get; set; }

    public virtual DbSet<TrainingProgram> TrainingPrograms { get; set; }

    public virtual DbSet<Transfer> Transfers { get; set; }

    public virtual DbSet<TravelRequest> TravelRequests { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<GlobalIdentity> GlobalIdentities { get; set; }

    public virtual DbSet<GlobalIdentityUser> GlobalIdentityUsers { get; set; }

    public virtual DbSet<GlobalIdentityEmployee> GlobalIdentityEmployees { get; set; }

    public virtual DbSet<UserEntityAccess> UserEntityAccesses { get; set; }

    public virtual DbSet<UserMfa> UserMfas { get; set; }

    public virtual DbSet<UserRole> UserRoles { get; set; }

    public virtual DbSet<UserSession> UserSessions { get; set; }

    public virtual DbSet<VAttendanceDaily> VAttendanceDailies { get; set; }

    public virtual DbSet<VEmployeeDirectory> VEmployeeDirectories { get; set; }

    public virtual DbSet<VLeaveBalanceSummary> VLeaveBalanceSummaries { get; set; }

    public virtual DbSet<VLeaveCalendar> VLeaveCalendars { get; set; }

    public virtual DbSet<VPayslipList> VPayslipLists { get; set; }

    public virtual DbSet<VendorBiometricPunch> VendorBiometricPunches { get; set; }

    public virtual DbSet<WorkCalendar> WorkCalendars { get; set; }

    public virtual DbSet<WorkCalendarAssignment> WorkCalendarAssignments { get; set; }

    public virtual DbSet<WorkCalendarDay> WorkCalendarDays { get; set; }

    public virtual DbSet<WorkCalendarWeek> WorkCalendarWeeks { get; set; }

    public virtual DbSet<WorkHandover> WorkHandovers { get; set; }

    public virtual DbSet<WorkHandoverItem> WorkHandoverItems { get; set; }

    public virtual DbSet<WorkHandoverRequirement> WorkHandoverRequirements { get; set; }

    public virtual DbSet<WorkHandoverRequirementResponse> WorkHandoverRequirementResponses { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ActivityLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_ActivityLog");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_ActivityLog_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.ActivityLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_ActivityLog_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.ActivityLogs).HasConstraintName("FK_plt_ActivityLog_UserId");
        });

        modelBuilder.Entity<Announcement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_svy_Announcement");

            entity.HasIndex(e => e.PublishedByUserId, "IX_svy_Announcement_PublishedByUserId").HasFilter("([PublishedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.TargetBranchId, "IX_svy_Announcement_TargetBranchId").HasFilter("([TargetBranchId] IS NOT NULL)");

            entity.HasIndex(e => e.TargetDepartmentId, "IX_svy_Announcement_TargetDepartmentId").HasFilter("([TargetDepartmentId] IS NOT NULL)");

            entity.Property(e => e.AudienceType).HasDefaultValue("All", "DF_svy_Announcement_AudienceType");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_svy_Announcement_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_svy_Announcement_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_svy_Announcement_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Announcements)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_Announcement_CompanyId");

            entity.HasOne(d => d.PublishedByUser).WithMany(p => p.Announcements).HasConstraintName("FK_svy_Announcement_PublishedByUserId");

            entity.HasOne(d => d.TargetBranch).WithMany(p => p.Announcements).HasConstraintName("FK_svy_Announcement_TargetBranchId");

            entity.HasOne(d => d.TargetDepartment).WithMany(p => p.Announcements).HasConstraintName("FK_svy_Announcement_TargetDepartmentId");
        });

        modelBuilder.Entity<Appraisal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_Appraisal");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_prf_Appraisal_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ReviewCycleId, "IX_prf_Appraisal_ReviewCycleId").HasFilter("([ReviewCycleId] IS NOT NULL)");

            entity.HasIndex(e => e.ReviewerUserId, "IX_prf_Appraisal_ReviewerUserId").HasFilter("([ReviewerUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.ReviewCycleId }, "UX_prf_Appraisal_EmployeeId_ReviewCycleId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [ReviewCycleId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_Appraisal_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_Appraisal_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_prf_Appraisal_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.Appraisals).HasConstraintName("FK_prf_Appraisal_ApprovalRequestId");

            entity.HasOne(d => d.Company).WithMany(p => p.Appraisals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_Appraisal_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Appraisals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_Appraisal_EmployeeId");

            entity.HasOne(d => d.ReviewCycle).WithMany(p => p.Appraisals).HasConstraintName("FK_prf_Appraisal_ReviewCycleId");

            entity.HasOne(d => d.ReviewerUser).WithMany(p => p.Appraisals).HasConstraintName("FK_prf_Appraisal_ReviewerUserId");
        });

        modelBuilder.Entity<AppraisalRating>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_AppraisalRating");

            entity.HasIndex(e => e.RatedByUserId, "IX_prf_AppraisalRating_RatedByUserId").HasFilter("([RatedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.AppraisalId, e.RaterRole }, "UX_prf_AppraisalRating_AppraisalId_RaterRole")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_AppraisalRating_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_AppraisalRating_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Appraisal).WithMany(p => p.AppraisalRatings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_AppraisalRating_AppraisalId");

            entity.HasOne(d => d.Company).WithMany(p => p.AppraisalRatings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_AppraisalRating_CompanyId");

            entity.HasOne(d => d.RatedByUser).WithMany(p => p.AppraisalRatings).HasConstraintName("FK_prf_AppraisalRating_RatedByUserId");
        });

        modelBuilder.Entity<ApprovalAction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_ApprovalAction");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalAction_CreatedDate");
            entity.Property(e => e.DecidedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalAction_DecidedDate");

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.ApprovalActions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalAction_ApprovalRequestId");

            entity.HasOne(d => d.ApproverUser).WithMany(p => p.ApprovalActions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalAction_ApproverUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.ApprovalActions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalAction_CompanyId");
        });

        modelBuilder.Entity<ApprovalRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_ApprovalRequest");

            entity.HasIndex(e => e.ApprovalWorkflowId, "IX_wf_ApprovalRequest_ApprovalWorkflowId").HasFilter("([ApprovalWorkflowId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalRequest_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_ApprovalRequest_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_wf_ApprovalRequest_Status");
            entity.Property(e => e.SubmittedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalRequest_SubmittedDate");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalWorkflow).WithMany(p => p.ApprovalRequests).HasConstraintName("FK_wf_ApprovalRequest_ApprovalWorkflowId");

            entity.HasOne(d => d.Company).WithMany(p => p.ApprovalRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalRequest_CompanyId");

            entity.HasOne(d => d.RequestedByUser).WithMany(p => p.ApprovalRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalRequest_RequestedByUserId");
        });

        modelBuilder.Entity<ApprovalStep>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_ApprovalStep");

            entity.HasIndex(e => e.ApproverRoleId, "IX_wf_ApprovalStep_ApproverRoleId").HasFilter("([ApproverRoleId] IS NOT NULL)");

            entity.HasIndex(e => e.ApproverUserId, "IX_wf_ApprovalStep_ApproverUserId").HasFilter("([ApproverUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.ApprovalWorkflowId, e.StepOrder }, "UX_wf_ApprovalStep_ApprovalWorkflowId_StepOrder")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalStep_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_wf_ApprovalStep_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_ApprovalStep_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalWorkflow).WithMany(p => p.ApprovalSteps)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalStep_ApprovalWorkflowId");

            entity.HasOne(d => d.ApproverRole).WithMany(p => p.ApprovalSteps).HasConstraintName("FK_wf_ApprovalStep_ApproverRoleId");

            entity.HasOne(d => d.ApproverUser).WithMany(p => p.ApprovalSteps).HasConstraintName("FK_wf_ApprovalStep_ApproverUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.ApprovalSteps)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalStep_CompanyId");
        });

        modelBuilder.Entity<ApprovalWorkflow>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_ApprovalWorkflow");

            entity.HasIndex(e => new { e.CompanyId, e.EntityType, e.Name }, "UX_wf_ApprovalWorkflow_EntityType_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_ApprovalWorkflow_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_wf_ApprovalWorkflow_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_ApprovalWorkflow_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ApprovalWorkflows)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_ApprovalWorkflow_CompanyId");
        });

        modelBuilder.Entity<Asset>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_Asset");

            entity.HasIndex(e => e.BranchId, "IX_ast_Asset_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.InvoiceFileId, "IX_ast_Asset_InvoiceFileId").HasFilter("([InvoiceFileId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.AssetCode }, "UX_ast_Asset_AssetCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AssetCondition).HasDefaultValue("New", "DF_ast_Asset_AssetCondition");
            entity.Property(e => e.AssetStatus).HasDefaultValue("Available", "DF_ast_Asset_AssetStatus");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_Asset_CreatedDate");
            entity.Property(e => e.CurrencyCode).IsFixedLength();
            entity.Property(e => e.ItemType).HasDefaultValue("Asset", "DF_ast_Asset_ItemType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_Asset_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssetCategory).WithMany(p => p.Assets)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_Asset_AssetCategoryId");

            entity.HasOne(d => d.Branch).WithMany(p => p.Assets).HasConstraintName("FK_ast_Asset_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.Assets)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_Asset_CompanyId");

            entity.HasOne(d => d.InvoiceFile).WithMany(p => p.Assets).HasConstraintName("FK_ast_Asset_InvoiceFileId");
        });

        modelBuilder.Entity<AssetAllocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetAllocation");

            entity.HasIndex(e => e.AllocatedByUserId, "IX_ast_AssetAllocation_AllocatedByUserId").HasFilter("([AllocatedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.AssetRequestItemId, "IX_ast_AssetAllocation_AssetRequestItemId").HasFilter("([AssetRequestItemId] IS NOT NULL)");

            entity.HasIndex(e => e.ReturnApprovedByUserId, "IX_ast_AssetAllocation_ReturnApprovedByUserId").HasFilter("([ReturnApprovedByUserId] IS NOT NULL)");

            entity.Property(e => e.AllocatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetAllocation_AllocatedDate");
            entity.Property(e => e.AllocationStatus).HasDefaultValue("PendingAcknowledgement", "DF_ast_AssetAllocation_AllocationStatus");
            entity.Property(e => e.ConditionAtAllocation).HasDefaultValue("Good", "DF_ast_AssetAllocation_ConditionAtAllocation");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetAllocation_CreatedDate");
            entity.Property(e => e.IsCurrent).HasDefaultValue(true, "DF_ast_AssetAllocation_IsCurrent");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetAllocation_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AllocatedByUser).WithMany(p => p.AssetAllocationAllocatedByUsers).HasConstraintName("FK_ast_AssetAllocation_AllocatedByUserId");

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetAllocations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetAllocation_AssetId");

            entity.HasOne(d => d.AssetRequestItem).WithMany(p => p.AssetAllocations).HasConstraintName("FK_ast_AssetAllocation_AssetRequestItemId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetAllocations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetAllocation_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.AssetAllocations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetAllocation_EmployeeId");

            entity.HasOne(d => d.ReturnApprovedByUser).WithMany(p => p.AssetAllocationReturnApprovedByUsers).HasConstraintName("FK_ast_AssetAllocation_ReturnApprovedByUserId");
        });

        modelBuilder.Entity<AssetCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetCategory");

            entity.HasIndex(e => e.ResponsibleDepartmentId, "IX_ast_AssetCategory_ResponsibleDepartmentId").HasFilter("([ResponsibleDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.CategoryCode }, "UX_ast_AssetCategory_CategoryCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AssignmentMethod).HasDefaultValue("DepartmentQueue", "DF_ast_AssetCategory_AssignmentMethod");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetCategory_CreatedDate");
            entity.Property(e => e.DisplayOrder).HasDefaultValue(100, "DF_ast_AssetCategory_DisplayOrder");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_ast_AssetCategory_IsActive");
            entity.Property(e => e.ItemType).HasDefaultValue("Asset", "DF_ast_AssetCategory_ItemType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetCategory_PublicId");
            entity.Property(e => e.RequiresAcknowledgement).HasDefaultValue(true, "DF_ast_AssetCategory_RequiresAcknowledgement");
            entity.Property(e => e.RequiresReturnOnExit).HasDefaultValue(true, "DF_ast_AssetCategory_RequiresReturnOnExit");
            entity.Property(e => e.RequiresSerialNumber).HasDefaultValue(true, "DF_ast_AssetCategory_RequiresSerialNumber");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.AssetCategories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetCategory_CompanyId");

            entity.HasOne(d => d.ResponsibleDepartment).WithMany(p => p.AssetCategories).HasConstraintName("FK_ast_AssetCategory_ResponsibleDepartmentId");
        });

        modelBuilder.Entity<AssetDisposal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetDisposal");

            entity.HasIndex(e => new { e.CompanyId, e.AssetId }, "UX_ast_AssetDisposal_AssetId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetDisposal_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetDisposal_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetDisposals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetDisposal_AssetId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetDisposals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetDisposal_CompanyId");
        });

        modelBuilder.Entity<AssetHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetHistory");

            entity.HasIndex(e => e.NewEmployeeId, "IX_ast_AssetHistory_NewEmployeeId").HasFilter("([NewEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.PreviousEmployeeId, "IX_ast_AssetHistory_PreviousEmployeeId").HasFilter("([PreviousEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.ProcessedByUserId, "IX_ast_AssetHistory_ProcessedByUserId").HasFilter("([ProcessedByUserId] IS NOT NULL)");

            entity.Property(e => e.ActionDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetHistory_ActionDate");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetHistory_CreatedDate");

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetHistory_AssetId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetHistory_CompanyId");

            entity.HasOne(d => d.NewEmployee).WithMany(p => p.AssetHistoryNewEmployees).HasConstraintName("FK_ast_AssetHistory_NewEmployeeId");

            entity.HasOne(d => d.PreviousEmployee).WithMany(p => p.AssetHistoryPreviousEmployees).HasConstraintName("FK_ast_AssetHistory_PreviousEmployeeId");

            entity.HasOne(d => d.ProcessedByUser).WithMany(p => p.AssetHistories).HasConstraintName("FK_ast_AssetHistory_ProcessedByUserId");
        });

        modelBuilder.Entity<AssetLicense>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetLicense");

            entity.HasIndex(e => new { e.CompanyId, e.AssetId }, "UX_ast_AssetLicense_AssetId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetLicense_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetLicense_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetLicenses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetLicense_AssetId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetLicenses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetLicense_CompanyId");
        });

        modelBuilder.Entity<AssetMaintenanceRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetMaintenanceRequest");

            entity.HasIndex(e => e.ReportedByEmployeeId, "IX_ast_AssetMaintenanceRequest_ReportedByEmployeeId").HasFilter("([ReportedByEmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetMaintenanceRequest_CreatedDate");
            entity.Property(e => e.MaintenanceStatus).HasDefaultValue("Open", "DF_ast_AssetMaintenanceRequest_MaintenanceStatus");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetMaintenanceRequest_PublicId");
            entity.Property(e => e.ReportedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetMaintenanceRequest_ReportedDate");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetMaintenanceRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetMaintenanceRequest_AssetId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetMaintenanceRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetMaintenanceRequest_CompanyId");

            entity.HasOne(d => d.ReportedByEmployee).WithMany(p => p.AssetMaintenanceRequests).HasConstraintName("FK_ast_AssetMaintenanceRequest_ReportedByEmployeeId");
        });

        modelBuilder.Entity<AssetRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetRequest");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_ast_AssetRequest_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_ast_AssetRequest_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ReportingManagerId, "IX_ast_AssetRequest_ReportingManagerId").HasFilter("([ReportingManagerId] IS NOT NULL)");

            entity.HasIndex(e => e.RequestedByUserId, "IX_ast_AssetRequest_RequestedByUserId").HasFilter("([RequestedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.RequestNumber }, "UX_ast_AssetRequest_RequestNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetRequest_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetRequest_PublicId");
            entity.Property(e => e.RequestSource).HasDefaultValue("Self", "DF_ast_AssetRequest_RequestSource");
            entity.Property(e => e.RequestStatus).HasDefaultValue("Draft", "DF_ast_AssetRequest_RequestStatus");
            entity.Property(e => e.RequestedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetRequest_RequestedDate");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.AssetRequests).HasConstraintName("FK_ast_AssetRequest_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.AssetRequestApprovedByUsers).HasConstraintName("FK_ast_AssetRequest_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequest_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.AssetRequestEmployees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequest_EmployeeId");

            entity.HasOne(d => d.ReportingManager).WithMany(p => p.AssetRequestReportingManagers).HasConstraintName("FK_ast_AssetRequest_ReportingManagerId");

            entity.HasOne(d => d.RequestedByUser).WithMany(p => p.AssetRequestRequestedByUsers).HasConstraintName("FK_ast_AssetRequest_RequestedByUserId");
        });

        modelBuilder.Entity<AssetRequestHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetRequestHistory");

            entity.HasIndex(e => e.ProcessedByUserId, "IX_ast_AssetRequestHistory_ProcessedByUserId").HasFilter("([ProcessedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetRequestHistory_CreatedDate");

            entity.HasOne(d => d.AssetRequest).WithMany(p => p.AssetRequestHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequestHistory_AssetRequestId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetRequestHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequestHistory_CompanyId");

            entity.HasOne(d => d.ProcessedByUser).WithMany(p => p.AssetRequestHistories).HasConstraintName("FK_ast_AssetRequestHistory_ProcessedByUserId");
        });

        modelBuilder.Entity<AssetRequestItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetRequestItem");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetRequestItem_CreatedDate");
            entity.Property(e => e.FulfilmentStatus).HasDefaultValue("Pending", "DF_ast_AssetRequestItem_FulfilmentStatus");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetRequestItem_PublicId");
            entity.Property(e => e.RequestedQuantity).HasDefaultValue(1, "DF_ast_AssetRequestItem_RequestedQuantity");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssetCategory).WithMany(p => p.AssetRequestItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequestItem_AssetCategoryId");

            entity.HasOne(d => d.AssetRequest).WithMany(p => p.AssetRequestItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequestItem_AssetRequestId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetRequestItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetRequestItem_CompanyId");
        });

        modelBuilder.Entity<AssetReturn>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetReturn");

            entity.HasIndex(e => e.ReceivedByUserId, "IX_ast_AssetReturn_ReceivedByUserId").HasFilter("([ReceivedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetReturn_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetReturn_PublicId");
            entity.Property(e => e.ReturnDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetReturn_ReturnDate");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssetAllocation).WithMany(p => p.AssetReturns)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetReturn_AssetAllocationId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetReturns)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetReturn_CompanyId");

            entity.HasOne(d => d.ReceivedByUser).WithMany(p => p.AssetReturns).HasConstraintName("FK_ast_AssetReturn_ReceivedByUserId");
        });

        modelBuilder.Entity<AssetTransfer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ast_AssetTransfer");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_ast_AssetTransfer_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.FromEmployeeId, "IX_ast_AssetTransfer_FromEmployeeId").HasFilter("([FromEmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ast_AssetTransfer_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ast_AssetTransfer_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Completed", "DF_ast_AssetTransfer_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.AssetTransfers).HasConstraintName("FK_ast_AssetTransfer_ApprovedByUserId");

            entity.HasOne(d => d.Asset).WithMany(p => p.AssetTransfers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetTransfer_AssetId");

            entity.HasOne(d => d.Company).WithMany(p => p.AssetTransfers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetTransfer_CompanyId");

            entity.HasOne(d => d.FromEmployee).WithMany(p => p.AssetTransferFromEmployees).HasConstraintName("FK_ast_AssetTransfer_FromEmployeeId");

            entity.HasOne(d => d.ToEmployee).WithMany(p => p.AssetTransferToEmployees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ast_AssetTransfer_ToEmployeeId");
        });

        modelBuilder.Entity<Attendance>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_Attendance");

            entity.HasIndex(e => e.ShiftId, "IX_att_Attendance_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.AttendanceDate }, "UX_att_Attendance_EmployeeId_AttendanceDate")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_Attendance_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_Attendance_PublicId");
            entity.Property(e => e.Source).HasDefaultValue("Manual", "DF_att_Attendance_Source");
            entity.Property(e => e.Status).HasDefaultValue("Present", "DF_att_Attendance_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Attendances)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Attendance_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Attendances)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Attendance_EmployeeId");

            entity.HasOne(d => d.Shift).WithMany(p => p.Attendances).HasConstraintName("FK_att_Attendance_ShiftId");
        });

        modelBuilder.Entity<AttendanceLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_AttendanceLog");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_AttendanceLog_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_AttendanceLog_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.WorkedMinutes).HasComputedColumnSql("(datediff(minute,[CheckInTime],isnull([CheckOutTime],[CheckInTime])))", true);

            entity.HasOne(d => d.Attendance).WithMany(p => p.AttendanceLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceLog_AttendanceId");

            entity.HasOne(d => d.Company).WithMany(p => p.AttendanceLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceLog_CompanyId");
        });

        modelBuilder.Entity<AttendanceRawPunch>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_AttendanceRawPunch");

            entity.HasIndex(e => e.AttendanceLogId, "IX_att_AttendanceRawPunch_AttendanceLogId").HasFilter("([AttendanceLogId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_AttendanceRawPunch_CreatedDate");
            entity.Property(e => e.ProcessStatus).HasDefaultValue("Pending", "DF_att_AttendanceRawPunch_ProcessStatus");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_AttendanceRawPunch_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AttendanceLog).WithMany(p => p.AttendanceRawPunches).HasConstraintName("FK_att_AttendanceRawPunch_AttendanceLogId");

            entity.HasOne(d => d.Company).WithMany(p => p.AttendanceRawPunches)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceRawPunch_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.AttendanceRawPunches)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceRawPunch_EmployeeId");
        });

        modelBuilder.Entity<AttendanceReason>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_AttendanceReason");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_AttendanceReason_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_att_AttendanceReason_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_AttendanceReason_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.AttendanceReasons)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceReason_CompanyId");
        });

        modelBuilder.Entity<AttendanceRegularization>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_AttendanceRegularization");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_att_AttendanceRegularization_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.AttachmentFileId, "IX_att_AttendanceRegularization_AttachmentFileId").HasFilter("([AttachmentFileId] IS NOT NULL)");

            entity.HasIndex(e => e.AttendanceReasonId, "IX_att_AttendanceRegularization_AttendanceReasonId").HasFilter("([AttendanceReasonId] IS NOT NULL)");

            entity.HasIndex(e => e.ReviewedByUserId, "IX_att_AttendanceRegularization_ReviewedByUserId").HasFilter("([ReviewedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.VerifiedByUserId, "IX_att_AttendanceRegularization_VerifiedByUserId").HasFilter("([VerifiedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_AttendanceRegularization_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_AttendanceRegularization_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_att_AttendanceRegularization_Status");
            entity.Property(e => e.Unit).HasDefaultValue("Hours", "DF_att_AttendanceRegularization_Unit");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.AttendanceRegularizations).HasConstraintName("FK_att_AttendanceRegularization_ApprovalRequestId");

            entity.HasOne(d => d.AttendanceReason).WithMany(p => p.AttendanceRegularizations).HasConstraintName("FK_att_AttendanceRegularization_AttendanceReasonId");

            entity.HasOne(d => d.AttachmentFile).WithMany(p => p.AttendanceRegularizations).HasConstraintName("FK_att_AttendanceRegularization_AttachmentFileId");

            entity.HasOne(d => d.Company).WithMany(p => p.AttendanceRegularizations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceRegularization_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.AttendanceRegularizations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_AttendanceRegularization_EmployeeId");

            entity.HasOne(d => d.ReviewedByUser).WithMany(p => p.AttendanceRegularizationReviewedByUsers).HasConstraintName("FK_att_AttendanceRegularization_ReviewedByUserId");

            entity.HasOne(d => d.VerifiedByUser).WithMany(p => p.AttendanceRegularizationVerifiedByUsers).HasConstraintName("FK_att_AttendanceRegularization_VerifiedByUserId");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_AuditLog");

            entity.HasIndex(e => e.UserId, "IX_plt_AuditLog_UserId").HasFilter("([UserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_AuditLog_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.AuditLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_AuditLog_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.AuditLogs).HasConstraintName("FK_plt_AuditLog_UserId");
        });

        modelBuilder.Entity<BiometricDevice>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_BiometricDevice");

            entity.HasIndex(e => e.BranchId, "IX_att_BiometricDevice_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.ShiftId, "IX_att_BiometricDevice_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.DeviceCode }, "UX_att_BiometricDevice_DeviceCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_BiometricDevice_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_att_BiometricDevice_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_BiometricDevice_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Active", "DF_att_BiometricDevice_Status");
            entity.Property(e => e.Vendor).HasDefaultValue("Generic", "DF_att_BiometricDevice_Vendor");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.BiometricDevices).HasConstraintName("FK_att_BiometricDevice_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.BiometricDevices)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_BiometricDevice_CompanyId");

            entity.HasOne(d => d.Shift).WithMany(p => p.BiometricDevices).HasConstraintName("FK_att_BiometricDevice_ShiftId");
        });

        modelBuilder.Entity<BiometricSyncLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_BiometricSyncLog");

            entity.HasIndex(e => e.BiometricDeviceId, "IX_att_BiometricSyncLog_BiometricDeviceId").HasFilter("([BiometricDeviceId] IS NOT NULL)");

            entity.HasIndex(e => e.RawPunchId, "IX_att_BiometricSyncLog_RawPunchId").HasFilter("([RawPunchId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_BiometricSyncLog_CreatedDate");

            entity.HasOne(d => d.BiometricDevice).WithMany(p => p.BiometricSyncLogs).HasConstraintName("FK_att_BiometricSyncLog_BiometricDeviceId");

            entity.HasOne(d => d.Company).WithMany(p => p.BiometricSyncLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_BiometricSyncLog_CompanyId");

            entity.HasOne(d => d.RawPunch).WithMany(p => p.BiometricSyncLogs).HasConstraintName("FK_att_BiometricSyncLog_RawPunchId");
        });

        modelBuilder.Entity<BiometricUserMap>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_BiometricUserMap");

            entity.HasIndex(e => new { e.CompanyId, e.BiometricUserId }, "UX_att_BiometricUserMap_BiometricUserId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_BiometricUserMap_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_BiometricUserMap_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.BiometricUserMaps)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_BiometricUserMap_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.BiometricUserMaps)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_BiometricUserMap_EmployeeId");
        });

        modelBuilder.Entity<Bonu>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_Bonus");

            entity.HasIndex(e => e.ApplyPayrollRunId, "IX_pay_Bonus_ApplyPayrollRunId").HasFilter("([ApplyPayrollRunId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_Bonus_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_Bonus_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_pay_Bonus_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApplyPayrollRun).WithMany(p => p.Bonus).HasConstraintName("FK_pay_Bonus_ApplyPayrollRunId");

            entity.HasOne(d => d.Company).WithMany(p => p.Bonus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Bonus_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Bonus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Bonus_EmployeeId");
        });

        modelBuilder.Entity<Branch>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_org_Branch");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_org_Branch_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_org_Branch_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_org_Branch_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_org_Branch_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Branches)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_org_Branch_CompanyId");
        });

        modelBuilder.Entity<Candidate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_Candidate");

            entity.HasIndex(e => e.ResumeFileId, "IX_rec_Candidate_ResumeFileId").HasFilter("([ResumeFileId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.JobPostingId, e.Email }, "UX_rec_Candidate_JobPostingId_Email")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [JobPostingId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_Candidate_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_Candidate_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Applied", "DF_rec_Candidate_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Candidates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_Candidate_CompanyId");

            entity.HasOne(d => d.JobPosting).WithMany(p => p.Candidates).HasConstraintName("FK_rec_Candidate_JobPostingId");

            entity.HasOne(d => d.ResumeFile).WithMany(p => p.Candidates).HasConstraintName("FK_rec_Candidate_ResumeFileId");
        });

        modelBuilder.Entity<CandidateDocument>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_CandidateDocument");

            entity.HasIndex(e => e.FileStorageId, "IX_rec_CandidateDocument_FileStorageId").HasFilter("([FileStorageId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_CandidateDocument_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_CandidateDocument_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Requested", "DF_rec_CandidateDocument_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.CandidateDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_CandidateDocument_CandidateId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_CandidateDocument_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.CandidateDocuments).HasConstraintName("FK_rec_CandidateDocument_FileStorageId");
        });

        modelBuilder.Entity<CandidateOnboardingAudit>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingAudit");

            entity.HasIndex(e => e.ActorUserId, "IX_onb_CandidateOnboardingAudit_ActorUserId").HasFilter("([ActorUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingAudit_CreatedDate");

            entity.HasOne(d => d.ActorUser).WithMany(p => p.CandidateOnboardingAudits).HasConstraintName("FK_onb_CandidateOnboardingAudit_ActorUserId");

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingAudits)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingAudits)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingAudit_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingDocument>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingDocument");

            entity.HasIndex(e => e.VerifiedByUserId, "IX_onb_CandidateOnboardingDocument_VerifiedByUserId").HasFilter("([VerifiedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingDocument_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingDocument_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_onb_CandidateOnboardingDocument_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingDocument_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.CandidateOnboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingDocument_FileStorageId");

            entity.HasOne(d => d.VerifiedByUser).WithMany(p => p.CandidateOnboardingDocuments).HasConstraintName("FK_onb_CandidateOnboardingDocument_VerifiedByUserId");
        });

        modelBuilder.Entity<CandidateOnboardingInvitation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingInvitation");

            entity.HasIndex(e => e.CandidateId, "IX_onb_CandidateOnboardingInvitation_CandidateId").HasFilter("([CandidateId] IS NOT NULL)");

            entity.HasIndex(e => e.ConvertedEmployeeId, "IX_onb_CandidateOnboardingInvitation_ConvertedEmployeeId").HasFilter("([ConvertedEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.TokenHash, "UX_onb_CandidateOnboardingInvitation_TokenHash")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [TokenHash] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingInvitation_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingInvitation_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_onb_CandidateOnboardingInvitation_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.CandidateOnboardingInvitations).HasConstraintName("FK_onb_CandidateOnboardingInvitation_CandidateId");

            entity.HasOne(d => d.CandidateOnboardingTemplate).WithMany(p => p.CandidateOnboardingInvitations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingInvitations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingInvitation_CompanyId");

            entity.HasOne(d => d.ConvertedEmployee).WithMany(p => p.CandidateOnboardingInvitations).HasConstraintName("FK_onb_CandidateOnboardingInvitation_ConvertedEmployeeId");
        });

        modelBuilder.Entity<CandidateOnboardingPolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingPolicy");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingPolicy_CreatedDate");
            entity.Property(e => e.DisplayOrder).HasDefaultValue(1, "DF_onb_CandidateOnboardingPolicy_DisplayOrder");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_CandidateOnboardingPolicy_IsActive");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_onb_CandidateOnboardingPolicy_IsMandatory");
            entity.Property(e => e.PolicyVersion).HasDefaultValue(1, "DF_onb_CandidateOnboardingPolicy_PolicyVersion");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingPolicy_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingPolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingPolicy_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingPolicyAck>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingPolicyAck");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingInvitationId, e.CandidateOnboardingPolicyId, e.PolicyVersion }, "UX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId_CandidateOnboardingPolicyId_PolicyVersion")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AcceptedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingPolicyAck_AcceptedAt");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingPolicyAck_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingPolicyAck_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingPolicyAcks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.CandidateOnboardingPolicy).WithMany(p => p.CandidateOnboardingPolicyAcks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingPolicyAcks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingPolicyAck_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingQuiz>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingQuiz");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingQuiz_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_CandidateOnboardingQuiz_IsActive");
            entity.Property(e => e.MaxAttempts).HasDefaultValue(3, "DF_onb_CandidateOnboardingQuiz_MaxAttempts");
            entity.Property(e => e.PassingPercent).HasDefaultValue(70m, "DF_onb_CandidateOnboardingQuiz_PassingPercent");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingQuiz_PublicId");
            entity.Property(e => e.ShowScore).HasDefaultValue(true, "DF_onb_CandidateOnboardingQuiz_ShowScore");
            entity.Property(e => e.ShuffleOptions).HasDefaultValue(true, "DF_onb_CandidateOnboardingQuiz_ShuffleOptions");
            entity.Property(e => e.ShuffleQuestions).HasDefaultValue(true, "DF_onb_CandidateOnboardingQuiz_ShuffleQuestions");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingQuizzes)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuiz_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingQuizAttempt>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingQuizAttempt");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingInvitationId, e.CandidateOnboardingQuizId, e.AttemptNumber }, "UX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId_CandidateOnboardingQuizId_AttemptNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingQuizAttempt_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingQuizAttempt_PublicId");
            entity.Property(e => e.StartedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingQuizAttempt_StartedAt");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingQuizAttempts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.CandidateOnboardingQuiz).WithMany(p => p.CandidateOnboardingQuizAttempts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingQuizAttempts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizAttempt_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingQuizOverride>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingQuizOverride");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingQuizOverride_CreatedDate");

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingQuizOverrides)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.CandidateOnboardingQuiz).WithMany(p => p.CandidateOnboardingQuizOverrides)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingQuizOverrides)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingQuizOverride_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingTemplate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingTemplate");

            entity.HasIndex(e => e.CandidateOnboardingQuizId, "IX_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId").HasFilter("([CandidateOnboardingQuizId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_onb_CandidateOnboardingTemplate_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingTemplate_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_CandidateOnboardingTemplate_IsActive");
            entity.Property(e => e.MaxQuizAttempts).HasDefaultValue(3, "DF_onb_CandidateOnboardingTemplate_MaxQuizAttempts");
            entity.Property(e => e.PassingPercent).HasDefaultValue(70m, "DF_onb_CandidateOnboardingTemplate_PassingPercent");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingTemplate_PublicId");
            entity.Property(e => e.RequiredVideoWatchPercent).HasDefaultValue(80, "DF_onb_CandidateOnboardingTemplate_RequiredVideoWatchPercent");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingQuiz).WithMany(p => p.CandidateOnboardingTemplates).HasConstraintName("FK_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingTemplates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplate_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingTemplateDocument>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingTemplateDocument");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingTemplateId, e.DocumentType }, "UX_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId_DocumentType")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingTemplateDocument_CreatedDate");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_onb_CandidateOnboardingTemplateDocument_IsMandatory");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingTemplateDocument_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingTemplate).WithMany(p => p.CandidateOnboardingTemplateDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingTemplateDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplateDocument_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingTemplatePolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingTemplatePolicy");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingTemplateId, e.CandidateOnboardingPolicyId }, "UX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId_CandidateOnboardingPolicyId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingTemplatePolicy_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingTemplatePolicy_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingPolicy).WithMany(p => p.CandidateOnboardingTemplatePolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId");

            entity.HasOne(d => d.CandidateOnboardingTemplate).WithMany(p => p.CandidateOnboardingTemplatePolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingTemplatePolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplatePolicy_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingTemplateVideo>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingTemplateVideo");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingTemplateId, e.CandidateOnboardingVideoId }, "UX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId_CandidateOnboardingVideoId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingTemplateVideo_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingTemplateVideo_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingTemplate).WithMany(p => p.CandidateOnboardingTemplateVideos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId");

            entity.HasOne(d => d.CandidateOnboardingVideo).WithMany(p => p.CandidateOnboardingTemplateVideos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingTemplateVideos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingTemplateVideo_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingVideo>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingVideo");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingVideo_CreatedDate");
            entity.Property(e => e.DisplayOrder).HasDefaultValue(1, "DF_onb_CandidateOnboardingVideo_DisplayOrder");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_CandidateOnboardingVideo_IsActive");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_onb_CandidateOnboardingVideo_IsMandatory");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingVideo_PublicId");
            entity.Property(e => e.RequiredWatchPercent).HasDefaultValue(80, "DF_onb_CandidateOnboardingVideo_RequiredWatchPercent");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingVideos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingVideo_CompanyId");
        });

        modelBuilder.Entity<CandidateOnboardingVideoProgress>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_CandidateOnboardingVideoProgress");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateOnboardingInvitationId, e.CandidateOnboardingVideoId }, "UX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId_CandidateOnboardingVideoId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_CandidateOnboardingVideoProgress_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_CandidateOnboardingVideoProgress_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CandidateOnboardingInvitation).WithMany(p => p.CandidateOnboardingVideoProgresses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId");

            entity.HasOne(d => d.CandidateOnboardingVideo).WithMany(p => p.CandidateOnboardingVideoProgresses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateOnboardingVideoProgresses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_CandidateOnboardingVideoProgress_CompanyId");
        });

        modelBuilder.Entity<CandidateResumeIndex>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_CandidateResumeIndex");

            entity.HasIndex(e => new { e.CompanyId, e.CandidateId }, "UX_rec_CandidateResumeIndex_CandidateId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_CandidateResumeIndex_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_CandidateResumeIndex_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.CandidateResumeIndices)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_CandidateResumeIndex_CandidateId");

            entity.HasOne(d => d.Company).WithMany(p => p.CandidateResumeIndices)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_CandidateResumeIndex_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.CandidateResumeIndices)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_CandidateResumeIndex_FileStorageId");
        });

        modelBuilder.Entity<ClearanceTask>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ClearanceTask");

            entity.HasIndex(e => e.AssignedToUserId, "IX_ofb_ClearanceTask_AssignedToUserId").HasFilter("([AssignedToUserId] IS NOT NULL)");

            entity.HasIndex(e => e.CompletedByUserId, "IX_ofb_ClearanceTask_CompletedByUserId").HasFilter("([CompletedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId, e.TaskCode }, "UX_ofb_ClearanceTask_OffboardingId_TaskCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ClearanceTask_CreatedDate");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_ofb_ClearanceTask_IsMandatory");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ClearanceTask_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("PENDING", "DF_ofb_ClearanceTask_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssignedToUser).WithMany(p => p.ClearanceTaskAssignedToUsers).HasConstraintName("FK_ofb_ClearanceTask_AssignedToUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.ClearanceTasks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ClearanceTask_CompanyId");

            entity.HasOne(d => d.CompletedByUser).WithMany(p => p.ClearanceTaskCompletedByUsers).HasConstraintName("FK_ofb_ClearanceTask_CompletedByUserId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.ClearanceTasks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ClearanceTask_OffboardingId");
        });

        modelBuilder.Entity<Company>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_org_Company");

            entity.HasIndex(e => e.LogoFileId, "IX_org_Company_LogoFileId").HasFilter("([LogoFileId] IS NOT NULL)");

            entity.HasIndex(e => e.Code, "UX_org_Company_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_org_Company_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_org_Company_CurrencyCode");
            entity.Property(e => e.FiscalYearStartMonth).HasDefaultValue((byte)4, "DF_org_Company_FiscalYearStartMonth");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_org_Company_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_org_Company_PublicId");
            entity.Property(e => e.TimeZoneId).HasDefaultValue("UTC", "DF_org_Company_TimeZoneId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.LogoFile).WithMany(p => p.Companies).HasConstraintName("FK_org_Company_LogoFileId");
        });

        modelBuilder.Entity<ContinuousFeedback>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_ContinuousFeedback");

            entity.HasIndex(e => e.SenderEmployeeId, "IX_prf_ContinuousFeedback_SenderEmployeeId").HasFilter("([SenderEmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_ContinuousFeedback_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_ContinuousFeedback_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ContinuousFeedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_ContinuousFeedback_CompanyId");

            entity.HasOne(d => d.ReceiverEmployee).WithMany(p => p.ContinuousFeedbackReceiverEmployees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_ContinuousFeedback_ReceiverEmployeeId");

            entity.HasOne(d => d.SenderEmployee).WithMany(p => p.ContinuousFeedbackSenderEmployees).HasConstraintName("FK_prf_ContinuousFeedback_SenderEmployeeId");
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_org_Department");

            entity.HasIndex(e => e.HeadEmployeeId, "IX_org_Department_HeadEmployeeId").HasFilter("([HeadEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.ParentDepartmentId, "IX_org_Department_ParentDepartmentId").HasFilter("([ParentDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_org_Department_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_org_Department_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_org_Department_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_org_Department_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Departments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_org_Department_CompanyId");

            entity.HasOne(d => d.HeadEmployee).WithMany(p => p.Departments).HasConstraintName("FK_org_Department_HeadEmployeeId");

            entity.HasOne(d => d.ParentDepartment).WithMany(p => p.InverseParentDepartment).HasConstraintName("FK_org_Department_ParentDepartmentId");
        });

        modelBuilder.Entity<Designation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_org_Designation");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_org_Designation_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_org_Designation_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_org_Designation_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_org_Designation_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Designations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_org_Designation_CompanyId");
        });

        modelBuilder.Entity<EmailTemplate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_EmailTemplate");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_wf_EmailTemplate_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_EmailTemplate_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_wf_EmailTemplate_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_EmailTemplate_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmailTemplates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_EmailTemplate_CompanyId");
        });

        modelBuilder.Entity<EmergencyContact>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmergencyContact");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmergencyContact_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmergencyContact_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmergencyContacts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmergencyContact_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmergencyContacts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmergencyContact_EmployeeId");
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_Employee");

            entity.HasIndex(e => e.BranchId, "IX_emp_Employee_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_emp_Employee_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => e.ReportingManagerId, "IX_emp_Employee_ReportingManagerId").HasFilter("([ReportingManagerId] IS NOT NULL)");

            entity.HasIndex(e => e.SecondaryManagerId, "IX_emp_Employee_SecondaryManagerId").HasFilter("([SecondaryManagerId] IS NOT NULL)");

            entity.HasIndex(e => e.ShiftId, "IX_emp_Employee_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeCode }, "UX_emp_Employee_EmployeeCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_Employee_CreatedDate");
            entity.Property(e => e.EmploymentStatus).HasDefaultValue("Active", "DF_emp_Employee_EmploymentStatus");
            entity.Property(e => e.EmploymentType).HasDefaultValue("FullTime", "DF_emp_Employee_EmploymentType");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_emp_Employee_IsActive");
            entity.Property(e => e.IsWebCheckIn).HasDefaultValue(false, "DF_emp_Employee_IsWebCheckIn");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_Employee_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.Employees).HasConstraintName("FK_emp_Employee_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.Employees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Employee_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.Employees).HasConstraintName("FK_emp_Employee_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.Employees).HasConstraintName("FK_emp_Employee_DesignationId");

            entity.HasOne(d => d.ReportingManager).WithMany(p => p.InverseReportingManager).HasConstraintName("FK_emp_Employee_ReportingManagerId");

            entity.HasOne(d => d.SecondaryManager).WithMany(p => p.InverseSecondaryManager).HasConstraintName("FK_emp_Employee_SecondaryManagerId");

            entity.HasOne(d => d.Shift).WithMany(p => p.Employees).HasConstraintName("FK_emp_Employee_ShiftId");
        });

        modelBuilder.Entity<EmployeeAddress>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeAddress");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.AddressType }, "UX_emp_EmployeeAddress_EmployeeId_AddressType")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeAddress_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeAddress_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeAddresses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeAddress_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeAddresses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeAddress_EmployeeId");
        });

        modelBuilder.Entity<EmployeeBackgroundVerification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeBackgroundVerification");

            entity.HasIndex(e => e.ReportFileId, "IX_emp_EmployeeBackgroundVerification_ReportFileId").HasFilter("([ReportFileId] IS NOT NULL)");

            entity.HasIndex(e => e.VerifiedByUserId, "IX_emp_EmployeeBackgroundVerification_VerifiedByUserId").HasFilter("([VerifiedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeBackgroundVerification_CreatedDate");
            entity.Property(e => e.InitiatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeBackgroundVerification_InitiatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeBackgroundVerification_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_emp_EmployeeBackgroundVerification_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeBackgroundVerifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeBackgroundVerification_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeBackgroundVerifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeBackgroundVerification_EmployeeId");

            entity.HasOne(d => d.ReportFile).WithMany(p => p.EmployeeBackgroundVerifications).HasConstraintName("FK_emp_EmployeeBackgroundVerification_ReportFileId");

            entity.HasOne(d => d.VerifiedByUser).WithMany(p => p.EmployeeBackgroundVerifications).HasConstraintName("FK_emp_EmployeeBackgroundVerification_VerifiedByUserId");
        });

        modelBuilder.Entity<EmployeeBankAccount>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeBankAccount");

            entity.Property(e => e.AccountLast4).IsFixedLength();
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeBankAccount_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeBankAccount_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeBankAccounts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeBankAccount_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeBankAccounts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeBankAccount_EmployeeId");
        });

        modelBuilder.Entity<EmployeeCertification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeCertification");

            entity.HasIndex(e => e.DocumentFileId, "IX_emp_EmployeeCertification_DocumentFileId").HasFilter("([DocumentFileId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeCertification_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeCertification_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Active", "DF_emp_EmployeeCertification_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeCertifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeCertification_CompanyId");

            entity.HasOne(d => d.DocumentFile).WithMany(p => p.EmployeeCertifications).HasConstraintName("FK_emp_EmployeeCertification_DocumentFileId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeCertifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeCertification_EmployeeId");
        });

        modelBuilder.Entity<EmployeeDependent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeDependent");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeDependent_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeDependent_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeDependents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeDependent_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeDependents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeDependent_EmployeeId");
        });

        modelBuilder.Entity<EmployeeDocument>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeDocument");

            entity.HasIndex(e => e.VerifiedByUserId, "IX_emp_EmployeeDocument_VerifiedByUserId").HasFilter("([VerifiedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeDocument_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeDocument_PublicId");
            entity.Property(e => e.VerificationStatus).HasDefaultValue("Pending", "DF_emp_EmployeeDocument_VerificationStatus");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeDocument_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeDocument_EmployeeId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.EmployeeDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeDocument_FileStorageId");

            entity.HasOne(d => d.VerifiedByUser).WithMany(p => p.EmployeeDocuments).HasConstraintName("FK_emp_EmployeeDocument_VerifiedByUserId");
        });

        modelBuilder.Entity<EmployeeEducation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeEducation");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeEducation_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeEducation_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeEducations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeEducation_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeEducations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeEducation_EmployeeId");
        });

        modelBuilder.Entity<EmployeeExperience>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeExperience");

            entity.HasIndex(e => e.DocumentFileId, "IX_emp_EmployeeExperience_DocumentFileId").HasFilter("([DocumentFileId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeExperience_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeExperience_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeExperiences)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeExperience_CompanyId");

            entity.HasOne(d => d.DocumentFile).WithMany(p => p.EmployeeExperiences).HasConstraintName("FK_emp_EmployeeExperience_DocumentFileId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeExperiences)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeExperience_EmployeeId");
        });

        modelBuilder.Entity<EmployeeHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeHistory");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeHistory_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeHistory_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeHistory_EmployeeId");
        });

        modelBuilder.Entity<EmployeeIdCard>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeIdCard");

            entity.HasIndex(e => e.PrintedByUserId, "IX_emp_EmployeeIdCard_PrintedByUserId").HasFilter("([PrintedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.CardNumber }, "UX_emp_EmployeeIdCard_CardNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeIdCard_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeIdCard_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Active", "DF_emp_EmployeeIdCard_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeIdCards)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeIdCard_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeIdCards)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeIdCard_EmployeeId");

            entity.HasOne(d => d.PrintedByUser).WithMany(p => p.EmployeeIdCards).HasConstraintName("FK_emp_EmployeeIdCard_PrintedByUserId");
        });

        modelBuilder.Entity<EmployeeIdentity>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeIdentity");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.IdentityType }, "UX_emp_EmployeeIdentity_EmployeeId_IdentityType")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeIdentity_CreatedDate");
            entity.Property(e => e.NumberHash).IsFixedLength();
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeIdentity_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeIdentities)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeIdentity_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeIdentities)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeIdentity_EmployeeId");
        });

        modelBuilder.Entity<EmployeeLanguage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeLanguage");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.Language }, "UX_emp_EmployeeLanguage_EmployeeId_Language")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeLanguage_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeLanguage_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeLanguages)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeLanguage_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeLanguages)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeLanguage_EmployeeId");
        });

        modelBuilder.Entity<EmployeePayrollProfile>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_EmployeePayrollProfile");

            entity.HasIndex(e => e.PayrollPolicyId, "IX_pay_EmployeePayrollProfile_PayrollPolicyId").HasFilter("([PayrollPolicyId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId }, "UX_pay_EmployeePayrollProfile_EmployeeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_EmployeePayrollProfile_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_EmployeePayrollProfile_CurrencyCode");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_EmployeePayrollProfile_PublicId");
            entity.Property(e => e.ReadinessStatus).HasDefaultValue("PendingSalaryAssignment", "DF_pay_EmployeePayrollProfile_ReadinessStatus");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeePayrollProfiles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeePayrollProfile_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeePayrollProfiles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeePayrollProfile_EmployeeId");

            entity.HasOne(d => d.PayrollPolicy).WithMany(p => p.EmployeePayrollProfiles).HasConstraintName("FK_pay_EmployeePayrollProfile_PayrollPolicyId");
        });

        modelBuilder.Entity<EmployeeProfileReference>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeProfileReference");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeProfileReference_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeProfileReference_PublicId");
            entity.Property(e => e.ReferenceType).HasDefaultValue("Professional", "DF_emp_EmployeeProfileReference_ReferenceType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeProfileReferences)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeProfileReference_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeProfileReferences)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeProfileReference_EmployeeId");
        });

        modelBuilder.Entity<EmployeeReferral>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeReferral");

            entity.HasIndex(e => e.CandidateId, "IX_emp_EmployeeReferral_CandidateId").HasFilter("([CandidateId] IS NOT NULL)");

            entity.HasIndex(e => e.JobPostingId, "IX_emp_EmployeeReferral_JobPostingId").HasFilter("([JobPostingId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeReferral_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeReferral_PublicId");
            entity.Property(e => e.RewardStatus).HasDefaultValue("Pending", "DF_emp_EmployeeReferral_RewardStatus");
            entity.Property(e => e.Status).HasDefaultValue("Submitted", "DF_emp_EmployeeReferral_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.EmployeeReferrals).HasConstraintName("FK_emp_EmployeeReferral_CandidateId");

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeReferrals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeReferral_CompanyId");

            entity.HasOne(d => d.JobPosting).WithMany(p => p.EmployeeReferrals).HasConstraintName("FK_emp_EmployeeReferral_JobPostingId");

            entity.HasOne(d => d.ReferrerEmployee).WithMany(p => p.EmployeeReferrals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeReferral_ReferrerEmployeeId");
        });

        modelBuilder.Entity<EmployeeSalary>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_EmployeeSalary");

            entity.HasIndex(e => e.SalaryStructureId, "IX_pay_EmployeeSalary_SalaryStructureId").HasFilter("([SalaryStructureId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_EmployeeSalary_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_EmployeeSalary_CurrencyCode");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_EmployeeSalary_PublicId");
            entity.Property(e => e.SalaryStatus).HasDefaultValue("Active", "DF_pay_EmployeeSalary_SalaryStatus");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeSalaries)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeeSalary_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeSalaries)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeeSalary_EmployeeId");

            entity.HasOne(d => d.SalaryStructure).WithMany(p => p.EmployeeSalaries).HasConstraintName("FK_pay_EmployeeSalary_SalaryStructureId");
        });

        modelBuilder.Entity<EmployeeSalaryComponent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_EmployeeSalaryComponent");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeSalaryId, e.PayrollComponentId }, "UX_pay_EmployeeSalaryComponent_EmployeeSalaryId_PayrollComponentId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_EmployeeSalaryComponent_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_EmployeeSalaryComponent_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeSalaryComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeeSalaryComponent_CompanyId");

            entity.HasOne(d => d.EmployeeSalary).WithMany(p => p.EmployeeSalaryComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeeSalaryComponent_EmployeeSalaryId");

            entity.HasOne(d => d.PayrollComponent).WithMany(p => p.EmployeeSalaryComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_EmployeeSalaryComponent_PayrollComponentId");
        });

        modelBuilder.Entity<EmployeeSkill>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeSkill");

            entity.HasIndex(e => e.AssessedByUserId, "IX_emp_EmployeeSkill_AssessedByUserId").HasFilter("([AssessedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.SkillName }, "UX_emp_EmployeeSkill_EmployeeId_SkillName")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeSkill_CreatedDate");
            entity.Property(e => e.ProficiencyLevel).HasDefaultValue("Beginner", "DF_emp_EmployeeSkill_ProficiencyLevel");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeSkill_PublicId");
            entity.Property(e => e.SkillCategory).HasDefaultValue("General", "DF_emp_EmployeeSkill_SkillCategory");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssessedByUser).WithMany(p => p.EmployeeSkills).HasConstraintName("FK_emp_EmployeeSkill_AssessedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeSkills)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeSkill_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeSkills)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeSkill_EmployeeId");
        });

        modelBuilder.Entity<EmployeeSuggestion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_EmployeeSuggestion");

            entity.HasIndex(e => e.ReviewedByUserId, "IX_emp_EmployeeSuggestion_ReviewedByUserId").HasFilter("([ReviewedByUserId] IS NOT NULL)");

            entity.Property(e => e.Category).HasDefaultValue("General", "DF_emp_EmployeeSuggestion_Category");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_EmployeeSuggestion_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_EmployeeSuggestion_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Submitted", "DF_emp_EmployeeSuggestion_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeSuggestions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeSuggestion_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeSuggestions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_EmployeeSuggestion_EmployeeId");

            entity.HasOne(d => d.ReviewedByUser).WithMany(p => p.EmployeeSuggestions).HasConstraintName("FK_emp_EmployeeSuggestion_ReviewedByUserId");
        });

        modelBuilder.Entity<EmployeeWorkCalendar>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_EmployeeWorkCalendar");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_EmployeeWorkCalendar_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_EmployeeWorkCalendar_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.EmployeeWorkCalendars)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_EmployeeWorkCalendar_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.EmployeeWorkCalendars)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_EmployeeWorkCalendar_EmployeeId");

            entity.HasOne(d => d.WorkCalendar).WithMany(p => p.EmployeeWorkCalendars)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_EmployeeWorkCalendar_WorkCalendarId");
        });

        modelBuilder.Entity<ExceptionLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_ExceptionLog");

            entity.HasIndex(e => e.UserId, "IX_plt_ExceptionLog_UserId").HasFilter("([UserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_ExceptionLog_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.ExceptionLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_ExceptionLog_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.ExceptionLogs).HasConstraintName("FK_plt_ExceptionLog_UserId");
        });

        modelBuilder.Entity<ExitInterview>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitInterview");

            entity.HasIndex(e => e.CancelledByUserId, "IX_ofb_ExitInterview_CancelledByUserId").HasFilter("([CancelledByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.InterviewerEmployeeId, "IX_ofb_ExitInterview_InterviewerEmployeeId").HasFilter("([InterviewerEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.PreviousInterviewerEmployeeId, "IX_ofb_ExitInterview_PreviousInterviewerEmployeeId").HasFilter("([PreviousInterviewerEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.ScheduledByUserId, "IX_ofb_ExitInterview_ScheduledByUserId").HasFilter("([ScheduledByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId }, "UX_ofb_ExitInterview_OffboardingId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitInterview_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ExitInterview_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("NOT_SCHEDULED", "DF_ofb_ExitInterview_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CancelledByUser).WithMany(p => p.ExitInterviewCancelledByUsers).HasConstraintName("FK_ofb_ExitInterview_CancelledByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.ExitInterviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterview_CompanyId");

            entity.HasOne(d => d.InterviewerEmployee).WithMany(p => p.ExitInterviewInterviewerEmployees).HasConstraintName("FK_ofb_ExitInterview_InterviewerEmployeeId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.ExitInterviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterview_OffboardingId");

            entity.HasOne(d => d.PreviousInterviewerEmployee).WithMany(p => p.ExitInterviewPreviousInterviewerEmployees).HasConstraintName("FK_ofb_ExitInterview_PreviousInterviewerEmployeeId");

            entity.HasOne(d => d.ScheduledByUser).WithMany(p => p.ExitInterviewScheduledByUsers).HasConstraintName("FK_ofb_ExitInterview_ScheduledByUserId");

            entity.HasIndex(e => e.FeedbackFormVersionId, "IX_ofb_ExitInterview_FeedbackFormVersionId")
                .HasFilter("([FeedbackFormVersionId] IS NOT NULL AND [IsDeleted]=(0))");
            entity.HasIndex(e => e.FeedbackAssignedByUserId, "IX_ofb_ExitInterview_FeedbackAssignedByUserId")
                .HasFilter("([FeedbackAssignedByUserId] IS NOT NULL)");
            entity.HasOne(d => d.FeedbackForm).WithMany()
                .HasForeignKey(d => d.FeedbackFormId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterview_FeedbackFormId");
            entity.HasOne(d => d.FeedbackFormVersion).WithMany()
                .HasForeignKey(d => d.FeedbackFormVersionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterview_FeedbackFormVersionId");
            entity.HasOne(d => d.FeedbackAssignedByUser).WithMany()
                .HasForeignKey(d => d.FeedbackAssignedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterview_FeedbackAssignedByUserId");
        });

        modelBuilder.Entity<ExitInterviewFeedback>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitInterviewFeedback");

            entity.HasIndex(e => e.FinalizedByUserId, "IX_ofb_ExitInterviewFeedback_FinalizedByUserId").HasFilter("([FinalizedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.SubmittedByUserId, "IX_ofb_ExitInterviewFeedback_SubmittedByUserId").HasFilter("([SubmittedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.ExitInterviewId }, "UX_ofb_ExitInterviewFeedback_ExitInterviewId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitInterviewFeedback_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ExitInterviewFeedback_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ExitInterviewFeedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterviewFeedback_CompanyId");

            entity.HasOne(d => d.ExitInterview).WithMany(p => p.ExitInterviewFeedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterviewFeedback_ExitInterviewId");

            entity.HasOne(d => d.FinalizedByUser).WithMany(p => p.ExitInterviewFeedbackFinalizedByUsers).HasConstraintName("FK_ofb_ExitInterviewFeedback_FinalizedByUserId");

            entity.HasOne(d => d.SubmittedByUser).WithMany(p => p.ExitInterviewFeedbackSubmittedByUsers).HasConstraintName("FK_ofb_ExitInterviewFeedback_SubmittedByUserId");
        });

        modelBuilder.Entity<ExitInterviewHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitInterviewHistory");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitInterviewHistory_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.ExitInterviewHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterviewHistory_CompanyId");

            entity.HasOne(d => d.ExitInterview).WithMany(p => p.ExitInterviewHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitInterviewHistory_ExitInterviewId");
        });

        modelBuilder.Entity<ExpenseCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_exp_ExpenseCategory");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_exp_ExpenseCategory_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_exp_ExpenseCategory_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_exp_ExpenseCategory_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_exp_ExpenseCategory_PublicId");
            entity.Property(e => e.ReceiptThreshold).HasDefaultValue(500m, "DF_exp_ExpenseCategory_ReceiptThreshold");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ExpenseCategories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseCategory_CompanyId");
        });

        modelBuilder.Entity<ExpenseCategoryDesignation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_exp_ExpenseCategoryDesignation");

            entity.HasIndex(e => new { e.CompanyId, e.ExpenseCategoryId, e.DesignationId }, "UX_exp_ExpenseCategoryDesignation_ExpenseCategoryId_DesignationId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_exp_ExpenseCategoryDesignation_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_exp_ExpenseCategoryDesignation_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ExpenseCategoryDesignations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseCategoryDesignation_CompanyId");

            entity.HasOne(d => d.Designation).WithMany(p => p.ExpenseCategoryDesignations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseCategoryDesignation_DesignationId");

            entity.HasOne(d => d.ExpenseCategory).WithMany(p => p.ExpenseCategoryDesignations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseCategoryDesignation_ExpenseCategoryId");
        });

        modelBuilder.Entity<ExpenseClaim>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_exp_ExpenseClaim");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_exp_ExpenseClaim_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_exp_ExpenseClaim_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ReceiptFileId, "IX_exp_ExpenseClaim_ReceiptFileId").HasFilter("([ReceiptFileId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.ClaimNumber }, "UX_exp_ExpenseClaim_ClaimNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_exp_ExpenseClaim_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_exp_ExpenseClaim_CurrencyCode");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_exp_ExpenseClaim_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_exp_ExpenseClaim_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.ExpenseClaims).HasConstraintName("FK_exp_ExpenseClaim_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.ExpenseClaims).HasConstraintName("FK_exp_ExpenseClaim_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.ExpenseClaims)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseClaim_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.ExpenseClaims)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseClaim_EmployeeId");

            entity.HasOne(d => d.ExpenseCategory).WithMany(p => p.ExpenseClaims)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_ExpenseClaim_ExpenseCategoryId");

            entity.HasOne(d => d.ReceiptFile).WithMany(p => p.ExpenseClaims).HasConstraintName("FK_exp_ExpenseClaim_ReceiptFileId");
        });

        modelBuilder.Entity<FileStorage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_FileStorage");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_FileStorage_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_FileStorage_PublicId");
            entity.Property(e => e.Sha256).IsFixedLength();
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.FileStorages)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_FileStorage_CompanyId");
        });

        modelBuilder.Entity<ExitFeedbackForm>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitFeedbackForm");
            entity.HasIndex(e => e.PublicId, "UX_ofb_ExitFeedbackForm_PublicId").IsUnique();
            entity.HasIndex(e => new { e.CompanyId, e.Status }, "IX_ofb_ExitFeedbackForm_Company")
                .HasFilter("([IsDeleted]=(0))");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitFeedbackForm_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ExitFeedbackForm_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_ofb_ExitFeedbackForm_Status");
            entity.Property(e => e.VersionNo).IsRowVersion().IsConcurrencyToken();
            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackForm_CompanyId");
            entity.HasOne(d => d.LatestPublishedVersion).WithMany()
                .HasForeignKey(d => d.LatestPublishedVersionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackForm_LatestPublishedVersionId");
            entity.HasOne(d => d.ActiveDraftVersion).WithMany()
                .HasForeignKey(d => d.ActiveDraftVersionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackForm_ActiveDraftVersionId");
        });

        modelBuilder.Entity<ExitFeedbackFormVersion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitFeedbackFormVersion");
            entity.HasIndex(e => e.PublicId, "UX_ofb_ExitFeedbackFormVersion_PublicId").IsUnique();
            entity.HasIndex(e => new { e.FormId, e.VersionNumber }, "UX_ofb_ExitFeedbackFormVersion_Form_Version")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");
            entity.HasIndex(e => e.FormId, "UX_ofb_ExitFeedbackFormVersion_OneDraft")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [Status]=N'Draft')");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitFeedbackFormVersion_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ExitFeedbackFormVersion_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_ofb_ExitFeedbackFormVersion_Status");
            entity.Property(e => e.VersionNo).IsRowVersion().IsConcurrencyToken();
            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormVersion_CompanyId");
            entity.HasOne(d => d.Form).WithMany(p => p.Versions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormVersion_FormId");
            entity.HasOne(d => d.PublishedByUser).WithMany()
                .HasConstraintName("FK_ofb_ExitFeedbackFormVersion_PublishedByUserId");
        });

        modelBuilder.Entity<ExitFeedbackFormQuestion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitFeedbackFormQuestion");
            entity.HasIndex(e => e.PublicId, "UX_ofb_ExitFeedbackFormQuestion_PublicId").IsUnique();
            entity.HasIndex(e => new { e.VersionId, e.QuestionKey }, "UX_ofb_ExitFeedbackFormQuestion_Version_Key")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");
            entity.HasIndex(e => new { e.VersionId, e.DisplayOrder }, "IX_ofb_ExitFeedbackFormQuestion_Version")
                .HasFilter("([IsDeleted]=(0))");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitFeedbackFormQuestion_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_ExitFeedbackFormQuestion_PublicId");
            entity.Property(e => e.IsRequired).HasDefaultValue(true, "DF_ofb_ExitFeedbackFormQuestion_IsRequired");
            entity.Property(e => e.VersionNo).IsRowVersion().IsConcurrencyToken();
            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormQuestion_CompanyId");
            entity.HasOne(d => d.Version).WithMany(p => p.Questions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormQuestion_VersionId");
        });

        modelBuilder.Entity<ExitFeedbackFormHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_ExitFeedbackFormHistory");
            entity.HasIndex(e => new { e.FormId, e.CreatedDate }, "IX_ofb_ExitFeedbackFormHistory_Form");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_ExitFeedbackFormHistory_CreatedDate");
            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormHistory_CompanyId");
            entity.HasOne(d => d.Form).WithMany(p => p.Histories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_ExitFeedbackFormHistory_FormId");
        });

        modelBuilder.Entity<AssetHandover>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_AssetHandover");

            entity.HasIndex(e => e.ReceivedByUserId, "IX_ofb_AssetHandover_ReceivedByUserId").HasFilter("([ReceivedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId }, "UX_ofb_AssetHandover_OffboardingId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_AssetHandover_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_AssetHandover_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_ofb_AssetHandover_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_AssetHandover_CompanyId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.AssetHandovers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_AssetHandover_OffboardingId");

            entity.HasOne(d => d.ReceivedByUser).WithMany().HasConstraintName("FK_ofb_AssetHandover_ReceivedByUserId");
            entity.HasOne(d => d.SubmittedByUser).WithMany().HasConstraintName("FK_ofb_AssetHandover_SubmittedByUserId");
            entity.HasOne(d => d.ApprovedByUser).WithMany().HasConstraintName("FK_ofb_AssetHandover_ApprovedByUserId");
        });

        modelBuilder.Entity<AssetHandoverItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_AssetHandoverItem");

            entity.HasIndex(e => e.AssetHandoverId, "IX_ofb_AssetHandoverItem_Handover")
                .HasFilter("([IsDeleted]=(0))");

            entity.HasIndex(e => new { e.AssetHandoverId, e.AssetAllocationId }, "UX_ofb_AssetHandoverItem_Allocation")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [AssetAllocationId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_AssetHandoverItem_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_AssetHandoverItem_PublicId");
            entity.Property(e => e.ReturnStatus).HasDefaultValue("Pending", "DF_ofb_AssetHandoverItem_ReturnStatus");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany()
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_AssetHandoverItem_CompanyId");

            entity.HasOne(d => d.AssetHandover).WithMany(p => p.Items)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_AssetHandoverItem_AssetHandoverId");

            entity.HasOne(d => d.AssetAllocation).WithMany()
                .HasConstraintName("FK_ofb_AssetHandoverItem_AssetAllocationId");

            entity.HasOne(d => d.VerifiedByUser).WithMany()
                .HasConstraintName("FK_ofb_AssetHandoverItem_VerifiedByUserId");
        });

        modelBuilder.Entity<FullAndFinalSettlement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_FullAndFinalSettlement");

            entity.HasIndex(e => e.ProcessedByUserId, "IX_ofb_FullAndFinalSettlement_ProcessedByUserId").HasFilter("([ProcessedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.PaidByUserId, "IX_ofb_FullAndFinalSettlement_PaidByUserId").HasFilter("([PaidByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId }, "UX_ofb_FullAndFinalSettlement_OffboardingId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.HasIndex(e => new { e.CompanyId, e.PaymentReference }, "UX_ofb_FullAndFinalSettlement_PaymentReference")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [PaymentReference] IS NOT NULL AND [Status] IN (N'Paid', N'Completed', N'PAID', N'COMPLETED', N'PROCESSED'))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_FullAndFinalSettlement_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_FullAndFinalSettlement_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_ofb_FullAndFinalSettlement_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.FullAndFinalSettlements)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_FullAndFinalSettlement_CompanyId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.FullAndFinalSettlements)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_FullAndFinalSettlement_OffboardingId");

            entity.HasOne(d => d.ProcessedByUser).WithMany(p => p.FullAndFinalSettlements).HasConstraintName("FK_ofb_FullAndFinalSettlement_ProcessedByUserId");

            entity.HasOne(d => d.PaidByUser).WithMany().HasConstraintName("FK_ofb_FullAndFinalSettlement_PaidByUserId");

            entity.HasOne(d => d.PaymentEvidenceFileStorage).WithMany()
                .HasForeignKey(d => d.PaymentEvidenceFileStorageId)
                .HasConstraintName("FK_ofb_FullAndFinalSettlement_PaymentEvidenceFileStorageId");
        });

        modelBuilder.Entity<Goal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_Goal");

            entity.HasIndex(e => e.AppraisalId, "IX_prf_Goal_AppraisalId").HasFilter("([AppraisalId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_Goal_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_Goal_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("NotStarted", "DF_prf_Goal_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Appraisal).WithMany(p => p.Goals).HasConstraintName("FK_prf_Goal_AppraisalId");

            entity.HasOne(d => d.Company).WithMany(p => p.Goals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_Goal_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Goals)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_Goal_EmployeeId");
        });

        modelBuilder.Entity<HelpDeskSlaPolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_hlp_HelpDeskSlaPolicy");

            entity.HasIndex(e => new { e.CompanyId, e.Category, e.Priority }, "UX_hlp_HelpDeskSlaPolicy_Category_Priority")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_hlp_HelpDeskSlaPolicy_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_hlp_HelpDeskSlaPolicy_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_hlp_HelpDeskSlaPolicy_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.HelpDeskSlaPolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_HelpDeskSlaPolicy_CompanyId");
        });

        modelBuilder.Entity<HelpDeskTicket>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_hlp_HelpDeskTicket");

            entity.HasIndex(e => new { e.CompanyId, e.TicketNumber }, "UX_hlp_HelpDeskTicket_TicketNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_hlp_HelpDeskTicket_CreatedDate");
            entity.Property(e => e.IsEscalated).HasComputedColumnSql("(CONVERT([bit],case when [EscalatedDate] IS NULL then (0) else (1) end))", true);
            entity.Property(e => e.Priority).HasDefaultValue("Medium", "DF_hlp_HelpDeskTicket_Priority");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_hlp_HelpDeskTicket_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Open", "DF_hlp_HelpDeskTicket_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssignedToUser).WithMany(p => p.HelpDeskTickets).HasConstraintName("FK_hlp_HelpDeskTicket_AssignedToUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.HelpDeskTickets)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_HelpDeskTicket_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.HelpDeskTickets)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_HelpDeskTicket_EmployeeId");
        });

        modelBuilder.Entity<HelpDeskTicketComment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_hlp_HelpDeskTicketComment");

            entity.HasIndex(e => e.AuthorEmployeeId, "IX_hlp_HelpDeskTicketComment_AuthorEmployeeId").HasFilter("([AuthorEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.AuthorUserId, "IX_hlp_HelpDeskTicketComment_AuthorUserId").HasFilter("([AuthorUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_hlp_HelpDeskTicketComment_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_hlp_HelpDeskTicketComment_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AuthorEmployee).WithMany(p => p.HelpDeskTicketComments).HasConstraintName("FK_hlp_HelpDeskTicketComment_AuthorEmployeeId");

            entity.HasOne(d => d.AuthorUser).WithMany(p => p.HelpDeskTicketComments).HasConstraintName("FK_hlp_HelpDeskTicketComment_AuthorUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.HelpDeskTicketComments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_HelpDeskTicketComment_CompanyId");

            entity.HasOne(d => d.HelpDeskTicket).WithMany(p => p.HelpDeskTicketComments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_HelpDeskTicketComment_HelpDeskTicketId");
        });

        modelBuilder.Entity<Holiday>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_Holiday");

            entity.HasIndex(e => e.BranchId, "IX_att_Holiday_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.ShiftId, "IX_att_Holiday_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.Property(e => e.AppliesToAllDepartments).HasDefaultValue(true, "DF_att_Holiday_AppliesToAllDepartments");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_Holiday_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_att_Holiday_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_Holiday_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.Holidays).HasConstraintName("FK_att_Holiday_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.Holidays)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Holiday_CompanyId");

            entity.HasOne(d => d.Shift).WithMany(p => p.Holidays).HasConstraintName("FK_att_Holiday_ShiftId");
        });

        modelBuilder.Entity<HolidayDepartment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_HolidayDepartment");

            entity.HasIndex(e => new { e.CompanyId, e.HolidayId, e.DepartmentId }, "UX_att_HolidayDepartment_HolidayId_DepartmentId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_HolidayDepartment_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_HolidayDepartment_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.HolidayDepartments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_HolidayDepartment_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.HolidayDepartments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_HolidayDepartment_DepartmentId");

            entity.HasOne(d => d.Holiday).WithMany(p => p.HolidayDepartments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_HolidayDepartment_HolidayId");
        });

        modelBuilder.Entity<HrDocumentSetting>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_HrDocumentSettings");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_HrDocumentSettings_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_ofb_HrDocumentSettings_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_HrDocumentSettings_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.HrDocumentSettings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_HrDocumentSettings_CompanyId");
        });

        modelBuilder.Entity<HrDocumentTemplate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_HrDocumentTemplate");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_HrDocumentTemplate_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_ofb_HrDocumentTemplate_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_HrDocumentTemplate_PublicId");
            entity.Property(e => e.TemplateVersion).HasDefaultValue(1, "DF_ofb_HrDocumentTemplate_TemplateVersion");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.HrDocumentTemplates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_HrDocumentTemplate_CompanyId");
        });

        modelBuilder.Entity<InductionChecklist>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_InductionChecklist");

            entity.HasIndex(e => e.CancelledByUserId, "IX_onb_InductionChecklist_CancelledByUserId").HasFilter("([CancelledByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.CompletedByUserId, "IX_onb_InductionChecklist_CompletedByUserId").HasFilter("([CompletedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.InductionChecklistTemplateId, "IX_onb_InductionChecklist_InductionChecklistTemplateId").HasFilter("([InductionChecklistTemplateId] IS NOT NULL)");

            entity.HasIndex(e => e.OfferLetterId, "IX_onb_InductionChecklist_OfferLetterId").HasFilter("([OfferLetterId] IS NOT NULL)");

            entity.HasIndex(e => e.OnboardingId, "IX_onb_InductionChecklist_OnboardingId").HasFilter("([OnboardingId] IS NOT NULL)");

            entity.HasIndex(e => e.OwnerUserId, "IX_onb_InductionChecklist_OwnerUserId").HasFilter("([OwnerUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.ChecklistNumber }, "UX_onb_InductionChecklist_ChecklistNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklist_CreatedDate");
            entity.Property(e => e.EventType).HasDefaultValue("NewJoiner", "DF_onb_InductionChecklist_EventType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_InductionChecklist_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("InProgress", "DF_onb_InductionChecklist_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.CancelledByUser).WithMany(p => p.InductionChecklistCancelledByUsers).HasConstraintName("FK_onb_InductionChecklist_CancelledByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.InductionChecklists)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklist_CompanyId");

            entity.HasOne(d => d.CompletedByUser).WithMany(p => p.InductionChecklistCompletedByUsers).HasConstraintName("FK_onb_InductionChecklist_CompletedByUserId");

            entity.HasOne(d => d.Employee).WithMany(p => p.InductionChecklists)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklist_EmployeeId");

            entity.HasOne(d => d.InductionChecklistTemplate).WithMany(p => p.InductionChecklists).HasConstraintName("FK_onb_InductionChecklist_InductionChecklistTemplateId");

            entity.HasOne(d => d.OfferLetter).WithMany(p => p.InductionChecklists).HasConstraintName("FK_onb_InductionChecklist_OfferLetterId");

            entity.HasOne(d => d.Onboarding).WithMany(p => p.InductionChecklists).HasConstraintName("FK_onb_InductionChecklist_OnboardingId");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.InductionChecklistOwnerUsers).HasConstraintName("FK_onb_InductionChecklist_OwnerUserId");
        });

        modelBuilder.Entity<InductionChecklistHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_InductionChecklistHistory");

            entity.HasIndex(e => e.ActionByUserId, "IX_onb_InductionChecklistHistory_ActionByUserId").HasFilter("([ActionByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.InductionChecklistItemId, "IX_onb_InductionChecklistHistory_InductionChecklistItemId").HasFilter("([InductionChecklistItemId] IS NOT NULL)");

            entity.Property(e => e.ActionDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklistHistory_ActionDate");
            entity.Property(e => e.ActorType).HasDefaultValue("User", "DF_onb_InductionChecklistHistory_ActorType");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklistHistory_CreatedDate");

            entity.HasOne(d => d.ActionByUser).WithMany(p => p.InductionChecklistHistories).HasConstraintName("FK_onb_InductionChecklistHistory_ActionByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.InductionChecklistHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistHistory_CompanyId");

            entity.HasOne(d => d.InductionChecklist).WithMany(p => p.InductionChecklistHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistHistory_InductionChecklistId");

            entity.HasOne(d => d.InductionChecklistItem).WithMany(p => p.InductionChecklistHistories).HasConstraintName("FK_onb_InductionChecklistHistory_InductionChecklistItemId");
        });

        modelBuilder.Entity<InductionChecklistItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_InductionChecklistItem");

            entity.HasIndex(e => e.AssignedDepartmentId, "IX_onb_InductionChecklistItem_AssignedDepartmentId").HasFilter("([AssignedDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.CompletedByUserId, "IX_onb_InductionChecklistItem_CompletedByUserId").HasFilter("([CompletedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.EvidenceFileId, "IX_onb_InductionChecklistItem_EvidenceFileId").HasFilter("([EvidenceFileId] IS NOT NULL)");

            entity.HasIndex(e => e.TemplateItemId, "IX_onb_InductionChecklistItem_TemplateItemId").HasFilter("([TemplateItemId] IS NOT NULL)");

            entity.Property(e => e.AssignedRole).HasDefaultValue("HR", "DF_onb_InductionChecklistItem_AssignedRole");
            entity.Property(e => e.Category).HasDefaultValue("HR", "DF_onb_InductionChecklistItem_Category");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklistItem_CreatedDate");
            entity.Property(e => e.DueDateBasis).HasDefaultValue("EmployeeJoiningDate", "DF_onb_InductionChecklistItem_DueDateBasis");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_onb_InductionChecklistItem_IsMandatory");
            entity.Property(e => e.Priority).HasDefaultValue("Medium", "DF_onb_InductionChecklistItem_Priority");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_InductionChecklistItem_PublicId");
            entity.Property(e => e.Stage).HasDefaultValue("FirstDay", "DF_onb_InductionChecklistItem_Stage");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_onb_InductionChecklistItem_Status");
            entity.Property(e => e.TaskType).HasDefaultValue("Activity", "DF_onb_InductionChecklistItem_TaskType");
            entity.Property(e => e.VerificationStatus).HasDefaultValue("NotRequired", "DF_onb_InductionChecklistItem_VerificationStatus");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssignedDepartment).WithMany(p => p.InductionChecklistItems).HasConstraintName("FK_onb_InductionChecklistItem_AssignedDepartmentId");

            entity.HasOne(d => d.AssignedToUser).WithMany(p => p.InductionChecklistItemAssignedToUsers).HasConstraintName("FK_onb_InductionChecklistItem_AssignedToUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.InductionChecklistItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistItem_CompanyId");

            entity.HasOne(d => d.CompletedByUser).WithMany(p => p.InductionChecklistItemCompletedByUsers).HasConstraintName("FK_onb_InductionChecklistItem_CompletedByUserId");

            entity.HasOne(d => d.EvidenceFile).WithMany(p => p.InductionChecklistItems).HasConstraintName("FK_onb_InductionChecklistItem_EvidenceFileId");

            entity.HasOne(d => d.InductionChecklist).WithMany(p => p.InductionChecklistItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistItem_InductionChecklistId");

            entity.HasOne(d => d.TemplateItem).WithMany(p => p.InductionChecklistItems).HasConstraintName("FK_onb_InductionChecklistItem_TemplateItemId");
        });

        modelBuilder.Entity<InductionChecklistTemplate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_InductionChecklistTemplate");

            entity.HasIndex(e => e.DepartmentId, "IX_onb_InductionChecklistTemplate_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_onb_InductionChecklistTemplate_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.TemplateCode }, "UX_onb_InductionChecklistTemplate_TemplateCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklistTemplate_CreatedDate");
            entity.Property(e => e.EventType).HasDefaultValue("NewJoiner", "DF_onb_InductionChecklistTemplate_EventType");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_InductionChecklistTemplate_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_InductionChecklistTemplate_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.InductionChecklistTemplates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistTemplate_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.InductionChecklistTemplates).HasConstraintName("FK_onb_InductionChecklistTemplate_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.InductionChecklistTemplates).HasConstraintName("FK_onb_InductionChecklistTemplate_DesignationId");
        });

        modelBuilder.Entity<InductionChecklistTemplateItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_InductionChecklistTemplateItem");

            entity.HasIndex(e => e.AssignedDepartmentId, "IX_onb_InductionChecklistTemplateItem_AssignedDepartmentId").HasFilter("([AssignedDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.AssignedToUserId, "IX_onb_InductionChecklistTemplateItem_AssignedToUserId").HasFilter("([AssignedToUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.InductionChecklistTemplateId, e.ItemCode }, "UX_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId_ItemCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AssignedRole).HasDefaultValue("HR", "DF_onb_InductionChecklistTemplateItem_AssignedRole");
            entity.Property(e => e.Category).HasDefaultValue("HR", "DF_onb_InductionChecklistTemplateItem_Category");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_InductionChecklistTemplateItem_CreatedDate");
            entity.Property(e => e.DueDateBasis).HasDefaultValue("EmployeeJoiningDate", "DF_onb_InductionChecklistTemplateItem_DueDateBasis");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_onb_InductionChecklistTemplateItem_IsActive");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_onb_InductionChecklistTemplateItem_IsMandatory");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_InductionChecklistTemplateItem_PublicId");
            entity.Property(e => e.Stage).HasDefaultValue("FirstDay", "DF_onb_InductionChecklistTemplateItem_Stage");
            entity.Property(e => e.TaskType).HasDefaultValue("Activity", "DF_onb_InductionChecklistTemplateItem_TaskType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.AssignedDepartment).WithMany(p => p.InductionChecklistTemplateItems).HasConstraintName("FK_onb_InductionChecklistTemplateItem_AssignedDepartmentId");

            entity.HasOne(d => d.AssignedToUser).WithMany(p => p.InductionChecklistTemplateItems).HasConstraintName("FK_onb_InductionChecklistTemplateItem_AssignedToUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.InductionChecklistTemplateItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistTemplateItem_CompanyId");

            entity.HasOne(d => d.InductionChecklistTemplate).WithMany(p => p.InductionChecklistTemplateItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId");
        });

        modelBuilder.Entity<Integration>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_Integration");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_plt_Integration_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_Integration_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_plt_Integration_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_Integration_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Integrations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_Integration_CompanyId");
        });

        modelBuilder.Entity<Interview>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_Interview");

            entity.HasIndex(e => e.InterviewerUserId, "IX_rec_Interview_InterviewerUserId").HasFilter("([InterviewerUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_Interview_CreatedDate");
            entity.Property(e => e.InterviewRound).HasDefaultValue(1, "DF_rec_Interview_InterviewRound");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_Interview_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Scheduled", "DF_rec_Interview_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.Interviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_Interview_CandidateId");

            entity.HasOne(d => d.Company).WithMany(p => p.Interviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_Interview_CompanyId");

            entity.HasOne(d => d.InterviewerUser).WithMany(p => p.Interviews).HasConstraintName("FK_rec_Interview_InterviewerUserId");
        });

        modelBuilder.Entity<InterviewPanelMember>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_InterviewPanelMember");

            entity.HasIndex(e => e.PublicId, "UX_rec_InterviewPanelMember_PublicId").IsUnique();
            entity.HasIndex(e => e.InterviewId, "IX_rec_InterviewPanelMember_InterviewId");
            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId }, "IX_rec_InterviewPanelMember_EmployeeId");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_InterviewPanelMember_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_InterviewPanelMember_PublicId");

            entity.HasOne(d => d.Interview).WithMany(p => p.PanelMembers)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_rec_InterviewPanelMember_InterviewId");

            entity.HasOne<Company>().WithMany()
                .HasForeignKey(d => d.CompanyId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_InterviewPanelMember_CompanyId");

            entity.HasOne<Employee>().WithMany()
                .HasForeignKey(d => d.EmployeeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_InterviewPanelMember_EmployeeId");

            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_InterviewPanelMember_UserId");
        });

        modelBuilder.Entity<JobPosting>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_JobPosting");

            entity.HasIndex(e => e.BranchId, "IX_rec_JobPosting_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.DepartmentId, "IX_rec_JobPosting_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_rec_JobPosting_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.JobCode }, "UX_rec_JobPosting_JobCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_JobPosting_CreatedDate");
            entity.Property(e => e.EmploymentType).HasDefaultValue("FullTime", "DF_rec_JobPosting_EmploymentType");
            entity.Property(e => e.Openings).HasDefaultValue(1, "DF_rec_JobPosting_Openings");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_JobPosting_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_rec_JobPosting_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.JobPostings).HasConstraintName("FK_rec_JobPosting_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.JobPostings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_JobPosting_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.JobPostings).HasConstraintName("FK_rec_JobPosting_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.JobPostings).HasConstraintName("FK_rec_JobPosting_DesignationId");
        });

        modelBuilder.Entity<KnowledgeBaseArticle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_hlp_KnowledgeBaseArticle");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_hlp_KnowledgeBaseArticle_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_hlp_KnowledgeBaseArticle_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_hlp_KnowledgeBaseArticle_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_hlp_KnowledgeBaseArticle_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.KnowledgeBaseArticles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_hlp_KnowledgeBaseArticle_CompanyId");
        });

        modelBuilder.Entity<Kpi>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_Kpi");

            entity.HasIndex(e => e.DepartmentId, "IX_prf_Kpi_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_prf_Kpi_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.Name }, "UX_prf_Kpi_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_Kpi_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_prf_Kpi_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_Kpi_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Kpis)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_Kpi_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.Kpis).HasConstraintName("FK_prf_Kpi_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.Kpis).HasConstraintName("FK_prf_Kpi_DesignationId");
        });

        modelBuilder.Entity<LeaveBalance>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveBalance");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.LeaveTypeId, e.BalanceYear }, "UX_lve_LeaveBalance_EmployeeId_LeaveTypeId_BalanceYear")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveBalance_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveBalance_PublicId");
            entity.Property(e => e.RemainingDays).HasComputedColumnSql("(([EntitledDays]+[CarriedForwardDays])-[UsedDays])", true);
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveBalances)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveBalance_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.LeaveBalances)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveBalance_EmployeeId");

            entity.HasOne(d => d.LeaveType).WithMany(p => p.LeaveBalances)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveBalance_LeaveTypeId");
        });

        modelBuilder.Entity<LeaveEncashment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveEncashment");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_lve_LeaveEncashment_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_lve_LeaveEncashment_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveEncashment_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveEncashment_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_lve_LeaveEncashment_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.LeaveEncashments).HasConstraintName("FK_lve_LeaveEncashment_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.LeaveEncashments).HasConstraintName("FK_lve_LeaveEncashment_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveEncashments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveEncashment_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.LeaveEncashments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveEncashment_EmployeeId");

            entity.HasOne(d => d.LeaveType).WithMany(p => p.LeaveEncashments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveEncashment_LeaveTypeId");
        });

        modelBuilder.Entity<LeaveEncashmentSettlementPolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_LeaveEncashmentSettlementPolicy");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_LeaveEncashmentSettlementPolicy_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_LeaveEncashmentSettlementPolicy_PublicId");
            entity.Property(e => e.SalaryBasis).HasDefaultValue("MASTER", "DF_ofb_LeaveEncashmentSettlementPolicy_SalaryBasis");
            entity.Property(e => e.RoundDecimals).HasDefaultValue(2, "DF_ofb_LeaveEncashmentSettlementPolicy_RoundDecimals");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_ofb_LeaveEncashmentSettlementPolicy_IsActive");
            entity.Property(e => e.IsDeleted).HasDefaultValue(false, "DF_ofb_LeaveEncashmentSettlementPolicy_IsDeleted");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company)
                .WithMany()
                .HasForeignKey(d => d.CompanyId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_LeaveEncashmentSettlementPolicy_CompanyId");

            entity.HasOne(d => d.LeaveType)
                .WithMany()
                .HasForeignKey(d => d.LeaveTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_LeaveEncashmentSettlementPolicy_LeaveTypeId");
        });

        modelBuilder.Entity<LeaveHandover>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveHandover");

            entity.HasIndex(e => e.HandoverToEmployeeId, "IX_lve_LeaveHandover_HandoverToEmployeeId").HasFilter("([HandoverToEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.ReviewedByUserId, "IX_lve_LeaveHandover_ReviewedByUserId").HasFilter("([ReviewedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.SubmittedByUserId, "IX_lve_LeaveHandover_SubmittedByUserId").HasFilter("([SubmittedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.LeaveRequestId }, "UX_lve_LeaveHandover_LeaveRequestId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveHandover_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveHandover_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Submitted", "DF_lve_LeaveHandover_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveHandovers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveHandover_CompanyId");

            entity.HasOne(d => d.HandoverToEmployee).WithMany(p => p.LeaveHandovers).HasConstraintName("FK_lve_LeaveHandover_HandoverToEmployeeId");

            entity.HasOne(d => d.LeaveRequest).WithMany(p => p.LeaveHandovers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveHandover_LeaveRequestId");

            entity.HasOne(d => d.ReviewedByUser).WithMany(p => p.LeaveHandoverReviewedByUsers).HasConstraintName("FK_lve_LeaveHandover_ReviewedByUserId");

            entity.HasOne(d => d.SubmittedByUser).WithMany(p => p.LeaveHandoverSubmittedByUsers).HasConstraintName("FK_lve_LeaveHandover_SubmittedByUserId");
        });

        modelBuilder.Entity<LeavePolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeavePolicy");

            entity.HasIndex(e => new { e.CompanyId, e.PolicyYear, e.Code }, "UX_lve_LeavePolicy_PolicyYear_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.ApprovalJson)
                .HasDefaultValue("{\"required\":true,\"managerApproval\":true,\"hrApproval\":false}", "DF_lve_LeavePolicy_ApprovalJson");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeavePolicy_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_lve_LeavePolicy_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeavePolicy_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeavePolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicy_CompanyId");
        });

        modelBuilder.Entity<LeavePolicyAssignment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeavePolicyAssignment");

            entity.HasIndex(e => e.BranchId, "IX_lve_LeavePolicyAssignment_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.DepartmentId, "IX_lve_LeavePolicyAssignment_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_lve_LeavePolicyAssignment_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => e.EmployeeId, "IX_lve_LeavePolicyAssignment_EmployeeId").HasFilter("([EmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeavePolicyAssignment_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_lve_LeavePolicyAssignment_IsActive");
            entity.Property(e => e.Priority).HasDefaultValue(40, "DF_lve_LeavePolicyAssignment_Priority");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeavePolicyAssignment_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.LeavePolicyAssignments).HasConstraintName("FK_lve_LeavePolicyAssignment_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.LeavePolicyAssignments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicyAssignment_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.LeavePolicyAssignments).HasConstraintName("FK_lve_LeavePolicyAssignment_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.LeavePolicyAssignments).HasConstraintName("FK_lve_LeavePolicyAssignment_DesignationId");

            entity.HasOne(d => d.Employee).WithMany(p => p.LeavePolicyAssignments).HasConstraintName("FK_lve_LeavePolicyAssignment_EmployeeId");

            entity.HasOne(d => d.LeavePolicy).WithMany(p => p.LeavePolicyAssignments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicyAssignment_LeavePolicyId");
        });

        modelBuilder.Entity<LeavePolicyItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeavePolicyItem");

            entity.HasIndex(e => new { e.CompanyId, e.LeavePolicyId, e.LeaveTypeId }, "UX_lve_LeavePolicyItem_LeavePolicyId_LeaveTypeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AccrualFrequency).HasDefaultValue("Yearly", "DF_lve_LeavePolicyItem_AccrualFrequency");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeavePolicyItem_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_lve_LeavePolicyItem_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeavePolicyItem_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeavePolicyItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicyItem_CompanyId");

            entity.HasOne(d => d.LeavePolicy).WithMany(p => p.LeavePolicyItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicyItem_LeavePolicyId");

            entity.HasOne(d => d.LeaveType).WithMany(p => p.LeavePolicyItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeavePolicyItem_LeaveTypeId");
        });

        modelBuilder.Entity<LeaveRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveRequest");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_lve_LeaveRequest_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_lve_LeaveRequest_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.HrOverrideByUserId, "IX_lve_LeaveRequest_HrOverrideByUserId").HasFilter("([HrOverrideByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveRequest_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveRequest_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_lve_LeaveRequest_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.LeaveRequests).HasConstraintName("FK_lve_LeaveRequest_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.LeaveRequestApprovedByUsers).HasConstraintName("FK_lve_LeaveRequest_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequest_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.LeaveRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequest_EmployeeId");

            entity.HasOne(d => d.HrOverrideByUser).WithMany(p => p.LeaveRequestHrOverrideByUsers).HasConstraintName("FK_lve_LeaveRequest_HrOverrideByUserId");

            entity.HasOne(d => d.LeaveType).WithMany(p => p.LeaveRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequest_LeaveTypeId");
        });

        modelBuilder.Entity<LeaveRequestAttachment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveRequestAttachment");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveRequestAttachment_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveRequestAttachment_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_lve_LeaveRequestAttachment_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveRequestAttachments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequestAttachment_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.LeaveRequestAttachments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequestAttachment_FileStorageId");

            entity.HasOne(d => d.LeaveRequest).WithMany(p => p.LeaveRequestAttachments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequestAttachment_LeaveRequestId");
        });

        modelBuilder.Entity<LeaveRequestDay>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveRequestDay");

            entity.HasIndex(e => new { e.CompanyId, e.LeaveRequestId, e.LeaveDate }, "UX_lve_LeaveRequestDay_LeaveRequestId_LeaveDate")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveRequestDay_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveRequestDay_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveRequestDays)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequestDay_CompanyId");

            entity.HasOne(d => d.LeaveRequest).WithMany(p => p.LeaveRequestDays)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveRequestDay_LeaveRequestId");
        });

        modelBuilder.Entity<LeaveType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_lve_LeaveType");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_lve_LeaveType_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AccrualFrequency).HasDefaultValue("Monthly", "DF_lve_LeaveType_AccrualFrequency");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_lve_LeaveType_CreatedDate");
            entity.Property(e => e.HoursPerDay).HasDefaultValue(8m, "DF_lve_LeaveType_HoursPerDay");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_lve_LeaveType_IsActive");
            entity.Property(e => e.IsPaid).HasDefaultValue(true, "DF_lve_LeaveType_IsPaid");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_lve_LeaveType_PublicId");
            entity.Property(e => e.RequiresApproval).HasDefaultValue(true, "DF_lve_LeaveType_RequiresApproval");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LeaveTypes)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_lve_LeaveType_CompanyId");
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_Loan");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_Loan_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_Loan_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Active", "DF_pay_Loan_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Loans)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Loan_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Loans)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Loan_EmployeeId");
        });

        modelBuilder.Entity<LoginHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_LoginHistory");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_LoginHistory_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.LoginHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_LoginHistory_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.LoginHistories).HasConstraintName("FK_sec_LoginHistory_UserId");
        });

        modelBuilder.Entity<LookupCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_LookupCategory");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_plt_LookupCategory_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_LookupCategory_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_plt_LookupCategory_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_LookupCategory_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LookupCategories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_LookupCategory_CompanyId");
        });

        modelBuilder.Entity<LookupValue>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_LookupValue");

            entity.HasIndex(e => new { e.CompanyId, e.LookupCategoryId, e.Code }, "UX_plt_LookupValue_LookupCategoryId_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_LookupValue_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_plt_LookupValue_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_LookupValue_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.LookupValues)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_LookupValue_CompanyId");

            entity.HasOne(d => d.LookupCategory).WithMany(p => p.LookupValues)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_LookupValue_LookupCategoryId");
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_Notification");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_Notification_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_Notification_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Notifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_Notification_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.Notifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_Notification_UserId");
        });

        modelBuilder.Entity<NotificationRule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_NotificationRule");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_NotificationRule_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_wf_NotificationRule_IsActive");
            entity.Property(e => e.MinLateMinutes).HasDefaultValue(1, "DF_wf_NotificationRule_MinLateMinutes");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_NotificationRule_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.NotificationRules)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_NotificationRule_CompanyId");

            entity.HasOne(d => d.EmailTemplate).WithMany(p => p.NotificationRules)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_NotificationRule_EmailTemplateId");
        });

        modelBuilder.Entity<NotificationRuleRecipient>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_NotificationRuleRecipient");

            entity.HasIndex(e => e.RoleId, "IX_wf_NotificationRuleRecipient_RoleId").HasFilter("([RoleId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_NotificationRuleRecipient_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_NotificationRuleRecipient_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.NotificationRuleRecipients)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_NotificationRuleRecipient_CompanyId");

            entity.HasOne(d => d.NotificationRule).WithMany(p => p.NotificationRuleRecipients)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_NotificationRuleRecipient_NotificationRuleId");

            entity.HasOne(d => d.Role).WithMany(p => p.NotificationRuleRecipients).HasConstraintName("FK_wf_NotificationRuleRecipient_RoleId");
        });

        modelBuilder.Entity<NotificationSendLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_NotificationSendLog");

            entity.HasIndex(e => e.NotificationRuleId, "IX_wf_NotificationSendLog_NotificationRuleId").HasFilter("([NotificationRuleId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_NotificationSendLog_CreatedDate");
            entity.Property(e => e.SentAt).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_NotificationSendLog_SentAt");

            entity.HasOne(d => d.Company).WithMany(p => p.NotificationSendLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_NotificationSendLog_CompanyId");

            entity.HasOne(d => d.NotificationRule).WithMany(p => p.NotificationSendLogs).HasConstraintName("FK_wf_NotificationSendLog_NotificationRuleId");
        });

        modelBuilder.Entity<NumberSequence>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_NumberSequence");

            entity.HasIndex(e => new { e.CompanyId, e.SequenceKey, e.PeriodYear }, "UX_plt_NumberSequence_SequenceKey_PeriodYear")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_NumberSequence_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_NumberSequence_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.NumberSequences)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_NumberSequence_CompanyId");
        });

        modelBuilder.Entity<Offboarding>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_Offboarding");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_ofb_Offboarding_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_ofb_Offboarding_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ManagerReviewedByUserId, "IX_ofb_Offboarding_ManagerReviewedByUserId").HasFilter("([ManagerReviewedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.CaseNumber }, "UX_ofb_Offboarding_CaseNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_Offboarding_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_Offboarding_PublicId");
            entity.Property(e => e.SeparationType).HasDefaultValue("Resignation", "DF_ofb_Offboarding_SeparationType");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_ofb_Offboarding_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.Offboardings).HasConstraintName("FK_ofb_Offboarding_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.OffboardingApprovedByUsers).HasConstraintName("FK_ofb_Offboarding_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.Offboardings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_Offboarding_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Offboardings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_Offboarding_EmployeeId");

            entity.HasOne(d => d.ManagerReviewedByUser).WithMany(p => p.OffboardingManagerReviewedByUsers).HasConstraintName("FK_ofb_Offboarding_ManagerReviewedByUserId");
        });

        modelBuilder.Entity<OffboardingAccessToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingAccessToken");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingAccessToken_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingAccessTokens)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingAccessToken_CompanyId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.OffboardingAccessTokens)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingAccessToken_OffboardingId");
        });

        modelBuilder.Entity<OffboardingDocument>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingDocument");

            entity.HasIndex(e => e.UploadedByUserId, "IX_ofb_OffboardingDocument_UploadedByUserId").HasFilter("([UploadedByUserId] IS NOT NULL)");
            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId, e.DocumentType, e.DocumentVersion }, "UX_ofb_OffboardingDocument_TypeVersion")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER'))");
            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId, e.DocumentType }, "UX_ofb_OffboardingDocument_ActiveType")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [DocumentStatus]<>N'Revoked' AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER'))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingDocument_CreatedDate");
            entity.Property(e => e.DocumentStatus).HasDefaultValue("Uploaded", "DF_ofb_OffboardingDocument_DocumentStatus");
            entity.Property(e => e.DocumentVersion).HasDefaultValue(1, "DF_ofb_OffboardingDocument_DocumentVersion");
            entity.Property(e => e.EmailStatus).HasDefaultValue("PENDING", "DF_ofb_OffboardingDocument_EmailStatus");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_OffboardingDocument_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingDocument_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.OffboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingDocument_FileStorageId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.OffboardingDocuments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingDocument_OffboardingId");

            entity.HasOne(d => d.UploadedByUser).WithMany(p => p.OffboardingDocuments).HasConstraintName("FK_ofb_OffboardingDocument_UploadedByUserId");
        });

        modelBuilder.Entity<OffboardingDocumentEmailLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingDocumentEmailLog");

            entity.HasIndex(e => e.OffboardingDocumentId, "IX_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId").HasFilter("([OffboardingDocumentId] IS NOT NULL)");

            entity.HasIndex(e => e.SentByUserId, "IX_ofb_OffboardingDocumentEmailLog_SentByUserId").HasFilter("([SentByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingDocumentEmailLog_CreatedDate");
            entity.Property(e => e.Status).HasDefaultValue("PENDING", "DF_ofb_OffboardingDocumentEmailLog_Status");

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingDocumentEmailLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingDocumentEmailLog_CompanyId");

            entity.HasOne(d => d.OffboardingDocument).WithMany(p => p.OffboardingDocumentEmailLogs).HasConstraintName("FK_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.OffboardingDocumentEmailLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingDocumentEmailLog_OffboardingId");

            entity.HasOne(d => d.SentByUser).WithMany(p => p.OffboardingDocumentEmailLogs).HasConstraintName("FK_ofb_OffboardingDocumentEmailLog_SentByUserId");
        });

        modelBuilder.Entity<OffboardingException>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingException");

            entity.HasIndex(e => e.ClearanceTaskId, "IX_ofb_OffboardingException_ClearanceTaskId").HasFilter("([ClearanceTaskId] IS NOT NULL)");

            entity.HasIndex(e => e.OwnerUserId, "IX_ofb_OffboardingException_OwnerUserId").HasFilter("([OwnerUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ResolvedByUserId, "IX_ofb_OffboardingException_ResolvedByUserId").HasFilter("([ResolvedByUserId] IS NOT NULL)");

            entity.Property(e => e.Category).HasDefaultValue("HR", "DF_ofb_OffboardingException_Category");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingException_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_OffboardingException_PublicId");
            entity.Property(e => e.Severity).HasDefaultValue("High", "DF_ofb_OffboardingException_Severity");
            entity.Property(e => e.Status).HasDefaultValue("OPEN", "DF_ofb_OffboardingException_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ClearanceTask).WithMany(p => p.OffboardingExceptions).HasConstraintName("FK_ofb_OffboardingException_ClearanceTaskId");

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingExceptions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingException_CompanyId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.OffboardingExceptions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingException_OffboardingId");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.OffboardingExceptionOwnerUsers).HasConstraintName("FK_ofb_OffboardingException_OwnerUserId");

            entity.HasOne(d => d.ResolvedByUser).WithMany(p => p.OffboardingExceptionResolvedByUsers).HasConstraintName("FK_ofb_OffboardingException_ResolvedByUserId");
        });

        modelBuilder.Entity<OffboardingHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingHistory");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingHistory_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingHistory_CompanyId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.OffboardingHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingHistory_OffboardingId");
        });

        modelBuilder.Entity<OffboardingNoticePolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_OffboardingNoticePolicy");

            entity.HasIndex(e => new { e.CompanyId, e.SeparationType }, "UX_ofb_OffboardingNoticePolicy_SeparationType")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_OffboardingNoticePolicy_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_ofb_OffboardingNoticePolicy_IsActive");
            entity.Property(e => e.NoticeDays).HasDefaultValue(30, "DF_ofb_OffboardingNoticePolicy_NoticeDays");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_OffboardingNoticePolicy_PublicId");
            entity.Property(e => e.RequiresManagerReview).HasDefaultValue(true, "DF_ofb_OffboardingNoticePolicy_RequiresManagerReview");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.OffboardingNoticePolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_OffboardingNoticePolicy_CompanyId");
        });

        modelBuilder.Entity<OfferLetter>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_rec_OfferLetter");

            entity.HasIndex(e => e.CandidateId, "IX_rec_OfferLetter_CandidateId").HasFilter("([CandidateId] IS NOT NULL)");

            entity.HasIndex(e => e.DepartmentId, "IX_rec_OfferLetter_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_rec_OfferLetter_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => e.DocumentFileId, "IX_rec_OfferLetter_DocumentFileId").HasFilter("([DocumentFileId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OfferNumber }, "UX_rec_OfferLetter_OfferNumber")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_rec_OfferLetter_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_rec_OfferLetter_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_rec_OfferLetter_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Candidate).WithMany(p => p.OfferLetters).HasConstraintName("FK_rec_OfferLetter_CandidateId");

            entity.HasOne(d => d.Company).WithMany(p => p.OfferLetters)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_rec_OfferLetter_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.OfferLetters).HasConstraintName("FK_rec_OfferLetter_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.OfferLetters).HasConstraintName("FK_rec_OfferLetter_DesignationId");

            entity.HasOne(d => d.DocumentFile).WithMany(p => p.OfferLetters).HasConstraintName("FK_rec_OfferLetter_DocumentFileId");
        });

        modelBuilder.Entity<Onboarding>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_Onboarding");

            entity.HasIndex(e => e.OfferLetterId, "IX_onb_Onboarding_OfferLetterId").HasFilter("([OfferLetterId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId }, "UX_onb_Onboarding_EmployeeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_Onboarding_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_Onboarding_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("InProgress", "DF_onb_Onboarding_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Onboardings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_Onboarding_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Onboardings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_Onboarding_EmployeeId");

            entity.HasOne(d => d.OfferLetter).WithMany(p => p.Onboardings).HasConstraintName("FK_onb_Onboarding_OfferLetterId");
        });

        modelBuilder.Entity<OnboardingPerformanceReview>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_onb_OnboardingPerformanceReview");

            entity.HasIndex(e => e.HrReviewedByUserId, "IX_onb_OnboardingPerformanceReview_HrReviewedByUserId").HasFilter("([HrReviewedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ManagerEmployeeId, "IX_onb_OnboardingPerformanceReview_ManagerEmployeeId").HasFilter("([ManagerEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.ManagerSubmittedByUserId, "IX_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId").HasFilter("([ManagerSubmittedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OnboardingId }, "UX_onb_OnboardingPerformanceReview_OnboardingId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_onb_OnboardingPerformanceReview_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_onb_OnboardingPerformanceReview_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending Manager Review", "DF_onb_OnboardingPerformanceReview_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.OnboardingPerformanceReviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_OnboardingPerformanceReview_CompanyId");

            entity.HasOne(d => d.HrReviewedByUser).WithMany(p => p.OnboardingPerformanceReviewHrReviewedByUsers).HasConstraintName("FK_onb_OnboardingPerformanceReview_HrReviewedByUserId");

            entity.HasOne(d => d.ManagerEmployee).WithMany(p => p.OnboardingPerformanceReviews).HasConstraintName("FK_onb_OnboardingPerformanceReview_ManagerEmployeeId");

            entity.HasOne(d => d.ManagerSubmittedByUser).WithMany(p => p.OnboardingPerformanceReviewManagerSubmittedByUsers).HasConstraintName("FK_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId");

            entity.HasOne(d => d.Onboarding).WithMany(p => p.OnboardingPerformanceReviews)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_onb_OnboardingPerformanceReview_OnboardingId");
        });

        modelBuilder.Entity<OvertimeRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_OvertimeRequest");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_att_OvertimeRequest_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ReviewedByUserId, "IX_att_OvertimeRequest_ReviewedByUserId").HasFilter("([ReviewedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_OvertimeRequest_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_OvertimeRequest_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_att_OvertimeRequest_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.OvertimeRequests).HasConstraintName("FK_att_OvertimeRequest_ApprovalRequestId");

            entity.HasOne(d => d.Company).WithMany(p => p.OvertimeRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_OvertimeRequest_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.OvertimeRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_OvertimeRequest_EmployeeId");

            entity.HasOne(d => d.ReviewedByUser).WithMany(p => p.OvertimeRequests).HasConstraintName("FK_att_OvertimeRequest_ReviewedByUserId");
        });

        modelBuilder.Entity<PasswordHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_PasswordHistory");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_PasswordHistory_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.PasswordHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_PasswordHistory_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.PasswordHistories)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_PasswordHistory_UserId");
        });

        modelBuilder.Entity<PayrollAdjustment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollAdjustment");

            entity.HasIndex(e => e.ApplyPayrollRunId, "IX_pay_PayrollAdjustment_ApplyPayrollRunId").HasFilter("([ApplyPayrollRunId] IS NOT NULL)");

            entity.HasIndex(e => e.SourcePayrollRunId, "IX_pay_PayrollAdjustment_SourcePayrollRunId").HasFilter("([SourcePayrollRunId] IS NOT NULL)");

            entity.Property(e => e.AdjustmentType).HasDefaultValue("Arrears", "DF_pay_PayrollAdjustment_AdjustmentType");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollAdjustment_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_PayrollAdjustment_CurrencyCode");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollAdjustment_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_pay_PayrollAdjustment_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApplyPayrollRun).WithMany(p => p.PayrollAdjustmentApplyPayrollRuns).HasConstraintName("FK_pay_PayrollAdjustment_ApplyPayrollRunId");

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollAdjustments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollAdjustment_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.PayrollAdjustments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollAdjustment_EmployeeId");

            entity.HasOne(d => d.SourcePayrollRun).WithMany(p => p.PayrollAdjustmentSourcePayrollRuns).HasConstraintName("FK_pay_PayrollAdjustment_SourcePayrollRunId");
        });

        modelBuilder.Entity<PayrollAuditLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollAuditLog");

            entity.HasIndex(e => e.UserId, "IX_pay_PayrollAuditLog_UserId").HasFilter("([UserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollAuditLog_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollAuditLogs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollAuditLog_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.PayrollAuditLogs).HasConstraintName("FK_pay_PayrollAuditLog_EmployeeId");

            entity.HasOne(d => d.User).WithMany(p => p.PayrollAuditLogs).HasConstraintName("FK_pay_PayrollAuditLog_UserId");
        });

        modelBuilder.Entity<PayrollComponent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollComponent");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_pay_PayrollComponent_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.ComponentType).HasDefaultValue("Earning", "DF_pay_PayrollComponent_ComponentType");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollComponent_CreatedDate");
            entity.Property(e => e.FormulaType).HasDefaultValue("FixedAmount", "DF_pay_PayrollComponent_FormulaType");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_PayrollComponent_IsActive");
            entity.Property(e => e.IsProratable).HasDefaultValue(true, "DF_pay_PayrollComponent_IsProratable");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollComponent_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollComponent_CompanyId");
        });

        modelBuilder.Entity<PayrollLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollLine");

            entity.HasIndex(e => new { e.CompanyId, e.PayrollRunId, e.EmployeeId }, "UX_pay_PayrollLine_PayrollRunId_EmployeeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollLine_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollLine_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_pay_PayrollLine_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollLines)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLine_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.PayrollLines)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLine_EmployeeId");

            entity.HasOne(d => d.PayrollRun).WithMany(p => p.PayrollLines)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLine_PayrollRunId");
        });

        modelBuilder.Entity<PayrollLineComponent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollLineComponent");

            entity.HasIndex(e => new { e.CompanyId, e.PayrollLineId, e.PayrollComponentId }, "UX_pay_PayrollLineComponent_PayrollLineId_PayrollComponentId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollLineComponent_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollLineComponent_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollLineComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLineComponent_CompanyId");

            entity.HasOne(d => d.PayrollComponent).WithMany(p => p.PayrollLineComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLineComponent_PayrollComponentId");

            entity.HasOne(d => d.PayrollLine).WithMany(p => p.PayrollLineComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollLineComponent_PayrollLineId");
        });

        modelBuilder.Entity<PayrollPolicy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollPolicy");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_pay_PayrollPolicy_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollPolicy_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_PayrollPolicy_CurrencyCode");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_PayrollPolicy_IsActive");
            entity.Property(e => e.PayFrequency).HasDefaultValue("Monthly", "DF_pay_PayrollPolicy_PayFrequency");
            entity.Property(e => e.PayrollDayMethod).HasDefaultValue("WorkingDays", "DF_pay_PayrollPolicy_PayrollDayMethod");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollPolicy_PublicId");
            entity.Property(e => e.RoundingMode).HasDefaultValue("Nearest", "DF_pay_PayrollPolicy_RoundingMode");
            entity.Property(e => e.RoundingPrecision).HasDefaultValue((byte)2, "DF_pay_PayrollPolicy_RoundingPrecision");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollPolicies)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollPolicy_CompanyId");
        });

        modelBuilder.Entity<PayrollRun>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollRun");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_pay_PayrollRun_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.PayrollPolicyId, "IX_pay_PayrollRun_PayrollPolicyId").HasFilter("([PayrollPolicyId] IS NOT NULL)");

            entity.HasIndex(e => e.ProcessedByUserId, "IX_pay_PayrollRun_ProcessedByUserId").HasFilter("([ProcessedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ReleasedByUserId, "IX_pay_PayrollRun_ReleasedByUserId").HasFilter("([ReleasedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.RunCode }, "UX_pay_PayrollRun_RunCode")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollRun_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_PayrollRun_CurrencyCode");
            entity.Property(e => e.PayrollMonth).HasComputedColumnSql("(datepart(month,[PeriodEnd]))", true);
            entity.Property(e => e.PayrollYear).HasComputedColumnSql("(datepart(year,[PeriodEnd]))", true);
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollRun_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_pay_PayrollRun_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.PayrollRunApprovedByUsers).HasConstraintName("FK_pay_PayrollRun_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollRuns)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollRun_CompanyId");

            entity.HasOne(d => d.PayrollPolicy).WithMany(p => p.PayrollRuns).HasConstraintName("FK_pay_PayrollRun_PayrollPolicyId");

            entity.HasOne(d => d.ProcessedByUser).WithMany(p => p.PayrollRunProcessedByUsers).HasConstraintName("FK_pay_PayrollRun_ProcessedByUserId");

            entity.HasOne(d => d.ReleasedByUser).WithMany(p => p.PayrollRunReleasedByUsers).HasConstraintName("FK_pay_PayrollRun_ReleasedByUserId");
        });

        modelBuilder.Entity<PayrollSecureSession>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollSecureSession");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollSecureSession_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollSecureSessions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollSecureSession_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.PayrollSecureSessions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollSecureSession_UserId");
        });

        modelBuilder.Entity<PayrollSecuritySetting>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollSecuritySetting");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollSecuritySetting_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_PayrollSecuritySetting_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollSecuritySetting_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollSecuritySettings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollSecuritySetting_CompanyId");
        });

        modelBuilder.Entity<PayrollStatutoryRule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_PayrollStatutoryRule");

            entity.HasIndex(e => new { e.CompanyId, e.RuleCode, e.EffectiveFrom }, "UX_pay_PayrollStatutoryRule_RuleCode_EffectiveFrom")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_PayrollStatutoryRule_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_PayrollStatutoryRule_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_PayrollStatutoryRule_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.PayrollStatutoryRules)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_PayrollStatutoryRule_CompanyId");
        });

        modelBuilder.Entity<Payslip>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_Payslip");

            entity.HasIndex(e => e.FileStorageId, "IX_pay_Payslip_FileStorageId").HasFilter("([FileStorageId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.PayrollLineId }, "UX_pay_Payslip_PayrollLineId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_Payslip_CreatedDate");
            entity.Property(e => e.PasswordType).HasDefaultValue("Pan", "DF_pay_Payslip_PasswordType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_Payslip_PublicId");
            entity.Property(e => e.RevisionNumber).HasDefaultValue(1, "DF_pay_Payslip_RevisionNumber");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_pay_Payslip_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Payslips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Payslip_CompanyId");

            entity.HasOne(d => d.FileStorage).WithMany(p => p.Payslips).HasConstraintName("FK_pay_Payslip_FileStorageId");

            entity.HasOne(d => d.PayrollLine).WithMany(p => p.Payslips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_Payslip_PayrollLineId");
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_Permission");

            entity.HasIndex(e => e.Code, "UX_sec_Permission_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_Permission_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_sec_Permission_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_Permission_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();
        });

        modelBuilder.Entity<Promotion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_Promotion");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_emp_Promotion_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_emp_Promotion_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.FromDesignationId, "IX_emp_Promotion_FromDesignationId").HasFilter("([FromDesignationId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_Promotion_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_Promotion_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_emp_Promotion_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.Promotions).HasConstraintName("FK_emp_Promotion_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.Promotions).HasConstraintName("FK_emp_Promotion_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.Promotions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Promotion_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Promotions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Promotion_EmployeeId");

            entity.HasOne(d => d.FromDesignation).WithMany(p => p.PromotionFromDesignations).HasConstraintName("FK_emp_Promotion_FromDesignationId");

            entity.HasOne(d => d.ToDesignation).WithMany(p => p.PromotionToDesignations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Promotion_ToDesignationId");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_RefreshToken");

            entity.HasIndex(e => e.ReplacedByTokenId, "IX_sec_RefreshToken_ReplacedByTokenId").HasFilter("([ReplacedByTokenId] IS NOT NULL)");

            entity.HasIndex(e => e.SessionId, "IX_sec_RefreshToken_SessionId").HasFilter("([SessionId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_RefreshToken_CreatedDate");

            entity.HasOne(d => d.Company).WithMany(p => p.RefreshTokens)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_RefreshToken_CompanyId");

            entity.HasOne(d => d.ReplacedByToken).WithMany(p => p.InverseReplacedByToken).HasConstraintName("FK_sec_RefreshToken_ReplacedByTokenId");

            entity.HasOne(d => d.Session).WithMany(p => p.RefreshTokens).HasConstraintName("FK_sec_RefreshToken_SessionId");

            entity.HasOne(d => d.User).WithMany(p => p.RefreshTokens)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_RefreshToken_UserId");
        });

        modelBuilder.Entity<Report>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_Report");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_plt_Report_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_Report_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_plt_Report_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_Report_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Reports)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_Report_CompanyId");
        });

        modelBuilder.Entity<ReviewCycle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_prf_ReviewCycle");

            entity.Property(e => e.AssessmentWindowDays).HasDefaultValue(14, "DF_prf_ReviewCycle_AssessmentWindowDays");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_prf_ReviewCycle_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_prf_ReviewCycle_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_prf_ReviewCycle_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Open", "DF_prf_ReviewCycle_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.ReviewCycles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_prf_ReviewCycle_CompanyId");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_Role");

            entity.HasIndex(e => new { e.CompanyId, e.NormalizedName }, "UX_sec_Role_NormalizedName")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_Role_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_sec_Role_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_Role_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Roles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_Role_CompanyId");
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_RolePermission");

            entity.HasIndex(e => new { e.CompanyId, e.RoleId, e.PermissionId }, "UX_sec_RolePermission_RoleId_PermissionId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_RolePermission_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_RolePermission_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.RolePermissions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_RolePermission_CompanyId");

            entity.HasOne(d => d.Permission).WithMany(p => p.RolePermissions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_RolePermission_PermissionId");

            entity.HasOne(d => d.Role).WithMany(p => p.RolePermissions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_RolePermission_RoleId");
        });

        modelBuilder.Entity<Roster>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_Roster");

            entity.HasIndex(e => e.ShiftId, "IX_att_Roster_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.RosterDate }, "UX_att_Roster_EmployeeId_RosterDate")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_Roster_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_Roster_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Rosters)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Roster_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Rosters)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Roster_EmployeeId");

            entity.HasOne(d => d.Shift).WithMany(p => p.Rosters).HasConstraintName("FK_att_Roster_ShiftId");
        });

        modelBuilder.Entity<SalaryStructure>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_SalaryStructure");

            entity.HasIndex(e => e.BranchId, "IX_pay_SalaryStructure_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.DepartmentId, "IX_pay_SalaryStructure_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_pay_SalaryStructure_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_pay_SalaryStructure_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_SalaryStructure_CreatedDate");
            entity.Property(e => e.CurrencyCode)
                .IsFixedLength()
                .HasDefaultValue("INR", "DF_pay_SalaryStructure_CurrencyCode");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_SalaryStructure_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_SalaryStructure_PublicId");
            entity.Property(e => e.ScopeType).HasDefaultValue("Company", "DF_pay_SalaryStructure_ScopeType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.SalaryStructures).HasConstraintName("FK_pay_SalaryStructure_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.SalaryStructures)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_SalaryStructure_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.SalaryStructures).HasConstraintName("FK_pay_SalaryStructure_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.SalaryStructures).HasConstraintName("FK_pay_SalaryStructure_DesignationId");
        });

        modelBuilder.Entity<SalaryStructureComponent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_SalaryStructureComponent");

            entity.HasIndex(e => new { e.CompanyId, e.SalaryStructureId, e.PayrollComponentId }, "UX_pay_SalaryStructureComponent_SalaryStructureId_PayrollComponentId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_SalaryStructureComponent_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_SalaryStructureComponent_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_SalaryStructureComponent_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.SalaryStructureComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_SalaryStructureComponent_CompanyId");

            entity.HasOne(d => d.PayrollComponent).WithMany(p => p.SalaryStructureComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_SalaryStructureComponent_PayrollComponentId");

            entity.HasOne(d => d.SalaryStructure).WithMany(p => p.SalaryStructureComponents)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_SalaryStructureComponent_SalaryStructureId");
        });

        modelBuilder.Entity<Setting>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_plt_Setting");

            entity.HasIndex(e => new { e.CompanyId, e.SettingKey }, "UX_plt_Setting_SettingKey")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_plt_Setting_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_plt_Setting_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_plt_Setting_PublicId");
            entity.Property(e => e.ValueType).HasDefaultValue("String", "DF_plt_Setting_ValueType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Settings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_plt_Setting_CompanyId");
        });

        modelBuilder.Entity<Shift>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_Shift");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_att_Shift_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_Shift_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_att_Shift_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_Shift_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Shifts)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_Shift_CompanyId");
        });

        modelBuilder.Entity<SmsTemplate>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_wf_SmsTemplate");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_wf_SmsTemplate_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_wf_SmsTemplate_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_wf_SmsTemplate_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_wf_SmsTemplate_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.SmsTemplates)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_wf_SmsTemplate_CompanyId");
        });

        modelBuilder.Entity<Survey>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_svy_Survey");

            entity.HasIndex(e => e.TargetDepartmentId, "IX_svy_Survey_TargetDepartmentId").HasFilter("([TargetDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.TargetDesignationId, "IX_svy_Survey_TargetDesignationId").HasFilter("([TargetDesignationId] IS NOT NULL)");

            entity.Property(e => e.AudienceType).HasDefaultValue("All", "DF_svy_Survey_AudienceType");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_svy_Survey_CreatedDate");
            entity.Property(e => e.IsAnonymous).HasDefaultValue(true, "DF_svy_Survey_IsAnonymous");
            entity.Property(e => e.MinimumResponseThreshold).HasDefaultValue(30, "DF_svy_Survey_MinimumResponseThreshold");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_svy_Survey_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_svy_Survey_Status");
            entity.Property(e => e.SurveyType).HasDefaultValue("Employee Satisfaction Survey", "DF_svy_Survey_SurveyType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Surveys)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_Survey_CompanyId");

            entity.HasOne(d => d.TargetDepartment).WithMany(p => p.Surveys).HasConstraintName("FK_svy_Survey_TargetDepartmentId");

            entity.HasOne(d => d.TargetDesignation).WithMany(p => p.Surveys).HasConstraintName("FK_svy_Survey_TargetDesignationId");
        });

        modelBuilder.Entity<SurveyAnswer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_svy_SurveyAnswer");

            entity.HasIndex(e => new { e.CompanyId, e.SurveyResponseId, e.SurveyQuestionId }, "UX_svy_SurveyAnswer_SurveyResponseId_SurveyQuestionId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_svy_SurveyAnswer_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_svy_SurveyAnswer_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.SurveyAnswers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyAnswer_CompanyId");

            entity.HasOne(d => d.SurveyQuestion).WithMany(p => p.SurveyAnswers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyAnswer_SurveyQuestionId");

            entity.HasOne(d => d.SurveyResponse).WithMany(p => p.SurveyAnswers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyAnswer_SurveyResponseId");
        });

        modelBuilder.Entity<SurveyQuestion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_svy_SurveyQuestion");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_svy_SurveyQuestion_CreatedDate");
            entity.Property(e => e.IsRequired).HasDefaultValue(true, "DF_svy_SurveyQuestion_IsRequired");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_svy_SurveyQuestion_PublicId");
            entity.Property(e => e.QuestionType).HasDefaultValue("RatingScale", "DF_svy_SurveyQuestion_QuestionType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.SurveyQuestions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyQuestion_CompanyId");

            entity.HasOne(d => d.Survey).WithMany(p => p.SurveyQuestions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyQuestion_SurveyId");
        });

        modelBuilder.Entity<SurveyResponse>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_svy_SurveyResponse");

            entity.HasIndex(e => e.EmployeeId, "IX_svy_SurveyResponse_EmployeeId").HasFilter("([EmployeeId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.SurveyId, e.EmployeeId }, "UX_svy_SurveyResponse_SurveyId_EmployeeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [EmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_svy_SurveyResponse_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_svy_SurveyResponse_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_svy_SurveyResponse_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.SurveyResponses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyResponse_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.SurveyResponses).HasConstraintName("FK_svy_SurveyResponse_EmployeeId");

            entity.HasOne(d => d.Survey).WithMany(p => p.SurveyResponses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_svy_SurveyResponse_SurveyId");
        });

        modelBuilder.Entity<TaxDeclaration>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_TaxDeclaration");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_pay_TaxDeclaration_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.FinancialYear }, "UX_pay_TaxDeclaration_EmployeeId_FinancialYear")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_TaxDeclaration_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_TaxDeclaration_PublicId");
            entity.Property(e => e.RegimeType).HasDefaultValue("Old", "DF_pay_TaxDeclaration_RegimeType");
            entity.Property(e => e.Status).HasDefaultValue("Draft", "DF_pay_TaxDeclaration_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.TaxDeclarations).HasConstraintName("FK_pay_TaxDeclaration_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.TaxDeclarations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_TaxDeclaration_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.TaxDeclarations)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_TaxDeclaration_EmployeeId");
        });

        modelBuilder.Entity<TaxSlab>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_pay_TaxSlab");

            entity.HasIndex(e => new { e.CompanyId, e.FinancialYear, e.RegimeType, e.SlabFrom }, "UX_pay_TaxSlab_FinancialYear_RegimeType_SlabFrom")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_pay_TaxSlab_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_pay_TaxSlab_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_pay_TaxSlab_PublicId");
            entity.Property(e => e.RegimeType).HasDefaultValue("Old", "DF_pay_TaxSlab_RegimeType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.TaxSlabs)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_pay_TaxSlab_CompanyId");
        });

        modelBuilder.Entity<TrainingEnrollment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_trn_TrainingEnrollment");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_trn_TrainingEnrollment_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.TrainingProgramId }, "UX_trn_TrainingEnrollment_EmployeeId_TrainingProgramId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_trn_TrainingEnrollment_CreatedDate");
            entity.Property(e => e.EnrollmentType).HasDefaultValue("Assigned", "DF_trn_TrainingEnrollment_EnrollmentType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_trn_TrainingEnrollment_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Assigned", "DF_trn_TrainingEnrollment_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.TrainingEnrollments).HasConstraintName("FK_trn_TrainingEnrollment_ApprovalRequestId");

            entity.HasOne(d => d.Company).WithMany(p => p.TrainingEnrollments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_trn_TrainingEnrollment_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.TrainingEnrollments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_trn_TrainingEnrollment_EmployeeId");

            entity.HasOne(d => d.TrainingProgram).WithMany(p => p.TrainingEnrollments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_trn_TrainingEnrollment_TrainingProgramId");
        });

        modelBuilder.Entity<TrainingProgram>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_trn_TrainingProgram");

            entity.HasIndex(e => e.TrainerEmployeeId, "IX_trn_TrainingProgram_TrainerEmployeeId").HasFilter("([TrainerEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.Code }, "UX_trn_TrainingProgram_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AttendanceThresholdPercent).HasDefaultValue(80m, "DF_trn_TrainingProgram_AttendanceThresholdPercent");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_trn_TrainingProgram_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_trn_TrainingProgram_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_trn_TrainingProgram_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Planned", "DF_trn_TrainingProgram_Status");
            entity.Property(e => e.TrainingMode).HasDefaultValue("Classroom", "DF_trn_TrainingProgram_TrainingMode");
            entity.Property(e => e.TrainingType).HasDefaultValue("Internal", "DF_trn_TrainingProgram_TrainingType");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.TrainingPrograms)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_trn_TrainingProgram_CompanyId");

            entity.HasOne(d => d.TrainerEmployee).WithMany(p => p.TrainingPrograms).HasConstraintName("FK_trn_TrainingProgram_TrainerEmployeeId");
        });

        modelBuilder.Entity<Transfer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_emp_Transfer");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_emp_Transfer_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_emp_Transfer_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.FromBranchId, "IX_emp_Transfer_FromBranchId").HasFilter("([FromBranchId] IS NOT NULL)");

            entity.HasIndex(e => e.FromDepartmentId, "IX_emp_Transfer_FromDepartmentId").HasFilter("([FromDepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.ToBranchId, "IX_emp_Transfer_ToBranchId").HasFilter("([ToBranchId] IS NOT NULL)");

            entity.HasIndex(e => e.ToDepartmentId, "IX_emp_Transfer_ToDepartmentId").HasFilter("([ToDepartmentId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_emp_Transfer_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_emp_Transfer_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_emp_Transfer_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.Transfers).HasConstraintName("FK_emp_Transfer_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.Transfers).HasConstraintName("FK_emp_Transfer_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.Transfers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Transfer_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Transfers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_emp_Transfer_EmployeeId");

            entity.HasOne(d => d.FromBranch).WithMany(p => p.TransferFromBranches).HasConstraintName("FK_emp_Transfer_FromBranchId");

            entity.HasOne(d => d.FromDepartment).WithMany(p => p.TransferFromDepartments).HasConstraintName("FK_emp_Transfer_FromDepartmentId");

            entity.HasOne(d => d.ToBranch).WithMany(p => p.TransferToBranches).HasConstraintName("FK_emp_Transfer_ToBranchId");

            entity.HasOne(d => d.ToDepartment).WithMany(p => p.TransferToDepartments).HasConstraintName("FK_emp_Transfer_ToDepartmentId");
        });

        modelBuilder.Entity<TravelRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_exp_TravelRequest");

            entity.HasIndex(e => e.ApprovalRequestId, "IX_exp_TravelRequest_ApprovalRequestId").HasFilter("([ApprovalRequestId] IS NOT NULL)");

            entity.HasIndex(e => e.ApprovedByUserId, "IX_exp_TravelRequest_ApprovedByUserId").HasFilter("([ApprovedByUserId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_exp_TravelRequest_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_exp_TravelRequest_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("Pending", "DF_exp_TravelRequest_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.ApprovalRequest).WithMany(p => p.TravelRequests).HasConstraintName("FK_exp_TravelRequest_ApprovalRequestId");

            entity.HasOne(d => d.ApprovedByUser).WithMany(p => p.TravelRequests).HasConstraintName("FK_exp_TravelRequest_ApprovedByUserId");

            entity.HasOne(d => d.Company).WithMany(p => p.TravelRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_TravelRequest_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.TravelRequests)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_exp_TravelRequest_EmployeeId");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_User");

            entity.HasIndex(e => new { e.CompanyId, e.EmployeeId }, "UX_sec_User_EmployeeId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [EmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.NormalizedEmail, "UX_sec_User_NormalizedEmail")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_User_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_sec_User_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_User_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.Users)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_User_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.Users).HasConstraintName("FK_sec_User_EmployeeId");
        });

        modelBuilder.Entity<UserMfa>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_UserMfa");

            entity.HasIndex(e => new { e.CompanyId, e.UserId }, "UX_sec_UserMfa_UserId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_UserMfa_CreatedDate");
            entity.Property(e => e.Method).HasDefaultValue("Totp", "DF_sec_UserMfa_Method");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_UserMfa_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.UserMfas)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserMfa_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.UserMfas)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserMfa_UserId");
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_UserRole");

            entity.HasIndex(e => new { e.CompanyId, e.UserId, e.RoleId }, "UX_sec_UserRole_UserId_RoleId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_UserRole_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_sec_UserRole_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.UserRoles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserRole_CompanyId");

            entity.HasOne(d => d.Role).WithMany(p => p.UserRoles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserRole_RoleId");

            entity.HasOne(d => d.User).WithMany(p => p.UserRoles)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserRole_UserId");
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_sec_UserSession");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_UserSession_CreatedDate");
            entity.Property(e => e.StartedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_sec_UserSession_StartedAt");

            entity.HasOne(d => d.Company).WithMany(p => p.UserSessions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserSession_CompanyId");

            entity.HasOne(d => d.User).WithMany(p => p.UserSessions)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_sec_UserSession_UserId");
        });

        modelBuilder.Entity<VAttendanceDaily>(entity =>
        {
            entity.ToView("vAttendanceDaily", "rpt");
        });

        modelBuilder.Entity<VEmployeeDirectory>(entity =>
        {
            entity.ToView("vEmployeeDirectory", "rpt");
        });

        modelBuilder.Entity<VLeaveBalanceSummary>(entity =>
        {
            entity.ToView("vLeaveBalanceSummary", "rpt");
        });

        modelBuilder.Entity<VLeaveCalendar>(entity =>
        {
            entity.ToView("vLeaveCalendar", "rpt");
        });

        modelBuilder.Entity<VPayslipList>(entity =>
        {
            entity.ToView("vPayslipList", "rpt");

            entity.Property(e => e.CurrencyCode).IsFixedLength();
        });

        modelBuilder.Entity<VendorBiometricPunch>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_VendorBiometricPunch");

            entity.HasIndex(e => e.AttendanceId, "IX_att_VendorBiometricPunch_AttendanceId").HasFilter("([AttendanceId] IS NOT NULL)");

            entity.HasIndex(e => e.EmployeeId, "IX_att_VendorBiometricPunch_EmployeeId").HasFilter("([EmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.RawPunchId, "IX_att_VendorBiometricPunch_RawPunchId").HasFilter("([RawPunchId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_VendorBiometricPunch_CreatedDate");
            entity.Property(e => e.ProcessStatus).HasDefaultValue("Received", "DF_att_VendorBiometricPunch_ProcessStatus");

            entity.HasOne(d => d.Attendance).WithMany(p => p.VendorBiometricPunches).HasConstraintName("FK_att_VendorBiometricPunch_AttendanceId");

            entity.HasOne(d => d.Company).WithMany(p => p.VendorBiometricPunches)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_VendorBiometricPunch_CompanyId");

            entity.HasOne(d => d.Employee).WithMany(p => p.VendorBiometricPunches).HasConstraintName("FK_att_VendorBiometricPunch_EmployeeId");

            entity.HasOne(d => d.RawPunch).WithMany(p => p.VendorBiometricPunches).HasConstraintName("FK_att_VendorBiometricPunch_RawPunchId");
        });

        modelBuilder.Entity<WorkCalendar>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_WorkCalendar");

            entity.HasIndex(e => e.BranchId, "IX_att_WorkCalendar_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.ShiftId, "IX_att_WorkCalendar_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_WorkCalendar_CreatedDate");
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_att_WorkCalendar_IsActive");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_WorkCalendar_PublicId");
            entity.Property(e => e.TimeZoneId).HasDefaultValue("UTC", "DF_att_WorkCalendar_TimeZoneId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.WorkCalendars).HasConstraintName("FK_att_WorkCalendar_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.WorkCalendars)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendar_CompanyId");

            entity.HasOne(d => d.Shift).WithMany(p => p.WorkCalendars).HasConstraintName("FK_att_WorkCalendar_ShiftId");
        });

        modelBuilder.Entity<WorkCalendarAssignment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_WorkCalendarAssignment");

            entity.HasIndex(e => e.BranchId, "IX_att_WorkCalendarAssignment_BranchId").HasFilter("([BranchId] IS NOT NULL)");

            entity.HasIndex(e => e.DepartmentId, "IX_att_WorkCalendarAssignment_DepartmentId").HasFilter("([DepartmentId] IS NOT NULL)");

            entity.HasIndex(e => e.DesignationId, "IX_att_WorkCalendarAssignment_DesignationId").HasFilter("([DesignationId] IS NOT NULL)");

            entity.HasIndex(e => e.EmployeeId, "IX_att_WorkCalendarAssignment_EmployeeId").HasFilter("([EmployeeId] IS NOT NULL)");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_WorkCalendarAssignment_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_WorkCalendarAssignment_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Branch).WithMany(p => p.WorkCalendarAssignments).HasConstraintName("FK_att_WorkCalendarAssignment_BranchId");

            entity.HasOne(d => d.Company).WithMany(p => p.WorkCalendarAssignments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarAssignment_CompanyId");

            entity.HasOne(d => d.Department).WithMany(p => p.WorkCalendarAssignments).HasConstraintName("FK_att_WorkCalendarAssignment_DepartmentId");

            entity.HasOne(d => d.Designation).WithMany(p => p.WorkCalendarAssignments).HasConstraintName("FK_att_WorkCalendarAssignment_DesignationId");

            entity.HasOne(d => d.Employee).WithMany(p => p.WorkCalendarAssignments).HasConstraintName("FK_att_WorkCalendarAssignment_EmployeeId");

            entity.HasOne(d => d.WorkCalendar).WithMany(p => p.WorkCalendarAssignments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarAssignment_WorkCalendarId");
        });

        modelBuilder.Entity<WorkCalendarDay>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_WorkCalendarDay");

            entity.HasIndex(e => e.ShiftId, "IX_att_WorkCalendarDay_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.WorkCalendarId, e.Weekday }, "UX_att_WorkCalendarDay_WorkCalendarId_Weekday")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_WorkCalendarDay_CreatedDate");
            entity.Property(e => e.DayType).HasDefaultValue("Working", "DF_att_WorkCalendarDay_DayType");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_WorkCalendarDay_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.WorkCalendarDays)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarDay_CompanyId");

            entity.HasOne(d => d.Shift).WithMany(p => p.WorkCalendarDays).HasConstraintName("FK_att_WorkCalendarDay_ShiftId");

            entity.HasOne(d => d.WorkCalendar).WithMany(p => p.WorkCalendarDays)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarDay_WorkCalendarId");
        });

        modelBuilder.Entity<WorkCalendarWeek>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_att_WorkCalendarWeek");

            entity.HasIndex(e => e.ShiftId, "IX_att_WorkCalendarWeek_ShiftId").HasFilter("([ShiftId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.WorkCalendarId, e.WeekNumber, e.Weekday }, "UX_att_WorkCalendarWeek_WorkCalendarId_WeekNumber_Weekday")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_att_WorkCalendarWeek_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_att_WorkCalendarWeek_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.WorkCalendarWeeks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarWeek_CompanyId");

            entity.HasOne(d => d.Shift).WithMany(p => p.WorkCalendarWeeks).HasConstraintName("FK_att_WorkCalendarWeek_ShiftId");

            entity.HasOne(d => d.WorkCalendar).WithMany(p => p.WorkCalendarWeeks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_att_WorkCalendarWeek_WorkCalendarId");
        });

        modelBuilder.Entity<WorkHandover>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_WorkHandover");

            entity.HasIndex(e => e.ConfirmedByUserId, "IX_ofb_WorkHandover_ConfirmedByUserId").HasFilter("([ConfirmedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.ManagerReviewedByUserId, "IX_ofb_WorkHandover_ManagerReviewedByUserId").HasFilter("([ManagerReviewedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.PlanFileStorageId, "IX_ofb_WorkHandover_PlanFileStorageId").HasFilter("([PlanFileStorageId] IS NOT NULL)");

            entity.HasIndex(e => e.PlanSubmittedByUserId, "IX_ofb_WorkHandover_PlanSubmittedByUserId").HasFilter("([PlanSubmittedByUserId] IS NOT NULL)");

            entity.HasIndex(e => e.RecipientEmployeeId, "IX_ofb_WorkHandover_RecipientEmployeeId").HasFilter("([RecipientEmployeeId] IS NOT NULL)");

            entity.HasIndex(e => e.WorkTransferByUserId, "IX_ofb_WorkHandover_WorkTransferByUserId").HasFilter("([WorkTransferByUserId] IS NOT NULL)");

            entity.HasIndex(e => new { e.CompanyId, e.OffboardingId }, "UX_ofb_WorkHandover_OffboardingId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.ClientTransferStatus).HasDefaultValue("Pending", "DF_ofb_WorkHandover_ClientTransferStatus");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_WorkHandover_CreatedDate");
            entity.Property(e => e.HandoverStatus).HasDefaultValue("NotStarted", "DF_ofb_WorkHandover_HandoverStatus");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_WorkHandover_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("NOT_STARTED", "DF_ofb_WorkHandover_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.WorkHandovers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandover_CompanyId");

            entity.HasOne(d => d.ConfirmedByUser).WithMany(p => p.WorkHandoverConfirmedByUsers).HasConstraintName("FK_ofb_WorkHandover_ConfirmedByUserId");

            entity.HasOne(d => d.ManagerReviewedByUser).WithMany(p => p.WorkHandoverManagerReviewedByUsers).HasConstraintName("FK_ofb_WorkHandover_ManagerReviewedByUserId");

            entity.HasOne(d => d.Offboarding).WithMany(p => p.WorkHandovers)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandover_OffboardingId");

            entity.HasOne(d => d.PlanFileStorage).WithMany(p => p.WorkHandovers).HasConstraintName("FK_ofb_WorkHandover_PlanFileStorageId");

            entity.HasOne(d => d.PlanSubmittedByUser).WithMany(p => p.WorkHandoverPlanSubmittedByUsers).HasConstraintName("FK_ofb_WorkHandover_PlanSubmittedByUserId");

            entity.HasOne(d => d.RecipientEmployee).WithMany(p => p.WorkHandovers).HasConstraintName("FK_ofb_WorkHandover_RecipientEmployeeId");

            entity.HasOne(d => d.WorkTransferByUser).WithMany(p => p.WorkHandoverWorkTransferByUsers).HasConstraintName("FK_ofb_WorkHandover_WorkTransferByUserId");
        });

        modelBuilder.Entity<WorkHandoverItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_WorkHandoverItem");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_WorkHandoverItem_CreatedDate");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_ofb_WorkHandoverItem_IsMandatory");
            entity.Property(e => e.Priority).HasDefaultValue("Medium", "DF_ofb_WorkHandoverItem_Priority");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_WorkHandoverItem_PublicId");
            entity.Property(e => e.Status).HasDefaultValue("DRAFT", "DF_ofb_WorkHandoverItem_Status");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.WorkType).HasDefaultValue("Responsibility", "DF_ofb_WorkHandoverItem_WorkType");

            entity.HasOne(d => d.Company).WithMany(p => p.WorkHandoverItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverItem_CompanyId");

            entity.HasOne(d => d.CurrentOwnerEmployee).WithMany(p => p.WorkHandoverItemCurrentOwnerEmployees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverItem_CurrentOwnerEmployeeId");

            entity.HasOne(d => d.ReceivingEmployee).WithMany(p => p.WorkHandoverItemReceivingEmployees)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverItem_ReceivingEmployeeId");

            entity.HasOne(d => d.WorkHandover).WithMany(p => p.WorkHandoverItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverItem_WorkHandoverId");
        });

        modelBuilder.Entity<WorkHandoverRequirement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_WorkHandoverRequirement");

            entity.HasIndex(e => new { e.CompanyId, e.WorkHandoverItemId, e.Code }, "UX_ofb_WorkHandoverRequirement_WorkHandoverItemId_Code")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_WorkHandoverRequirement_CreatedDate");
            entity.Property(e => e.IsMandatory).HasDefaultValue(true, "DF_ofb_WorkHandoverRequirement_IsMandatory");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_WorkHandoverRequirement_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.WorkHandoverRequirements)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverRequirement_CompanyId");

            entity.HasOne(d => d.WorkHandoverItem).WithMany(p => p.WorkHandoverRequirements)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverRequirement_WorkHandoverItemId");
        });

        modelBuilder.Entity<WorkHandoverRequirementResponse>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ofb_WorkHandoverRequirementResponse");

            entity.HasIndex(e => new { e.CompanyId, e.WorkHandoverRequirementId }, "UX_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(sysutcdatetime())", "DF_ofb_WorkHandoverRequirementResponse_CreatedDate");
            entity.Property(e => e.PublicId).HasDefaultValueSql("(newsequentialid())", "DF_ofb_WorkHandoverRequirementResponse_PublicId");
            entity.Property(e => e.VersionNo)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Company).WithMany(p => p.WorkHandoverRequirementResponses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverRequirementResponse_CompanyId");

            entity.HasOne(d => d.WorkHandoverRequirement).WithMany(p => p.WorkHandoverRequirementResponses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
