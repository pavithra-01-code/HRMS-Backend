using Hrms.Models.Common;

namespace Hrms.Models.Workplace;

public sealed class WorkplaceLookupsDto
{
    public IReadOnlyList<WorkplaceOptionDto> ExpenseCategories { get; set; } = [];
    public IReadOnlyList<WorkplaceOptionDto> LookupCategories { get; set; } = [];
    public IReadOnlyList<WorkplaceOptionDto> Employees { get; set; } = [];
    public IReadOnlyList<WorkplaceOptionDto> Shifts { get; set; } = [];
    public IReadOnlyList<WorkplaceOptionDto> Departments { get; set; } = [];
    public IReadOnlyList<WorkplaceOptionDto> Branches { get; set; } = [];
    public IReadOnlyList<string> ExpenseStatuses { get; set; } = [];
    public IReadOnlyList<string> TicketPriorities { get; set; } = [];
    public IReadOnlyList<string> TicketStatuses { get; set; } = [];
}

public sealed class WorkplaceOptionDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Code { get; set; }
}

public sealed class ExpenseClaimRowDto
{
    public string Id { get; set; } = "";
    public string ClaimNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? Description { get; set; }
    public string Status { get; set; } = "";
    public decimal? ApprovedAmount { get; set; }
    public string? RejectionReason { get; set; }
}

public sealed class ExpenseClaimWriteDto
{
    public string CategoryId { get; set; } = "";
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}

public sealed class ExpenseDecisionDto
{
    public decimal? ApprovedAmount { get; set; }
    public string? Reason { get; set; }
}

public sealed class GoalRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly TargetDate { get; set; }
    public decimal Weight { get; set; }
    public decimal ProgressPercent { get; set; }
    public string Status { get; set; } = "";
}

public sealed class GoalWriteDto
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly TargetDate { get; set; }
    public decimal Weight { get; set; } = 10;
    public decimal ProgressPercent { get; set; }
    public string Status { get; set; } = "InProgress";
}

public sealed class TrainingRowDto
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string TrainingType { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public string Status { get; set; } = "";
    public bool Enrolled { get; set; }
    public string? EnrollmentStatus { get; set; }
}

public sealed class TrainingWriteDto
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string TrainingType { get; set; } = "Classroom";
    public DateOnly StartDate { get; set; }
}

public sealed class TicketRowDto
{
    public string Id { get; set; } = "";
    public string TicketNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string Category { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public string Priority { get; set; } = "";
    public string Status { get; set; } = "";
    public IReadOnlyList<TicketCommentDto> Comments { get; set; } = [];
}

public sealed class TicketCommentDto
{
    public string Author { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime CreatedDate { get; set; }
}

public sealed class TicketWriteDto
{
    public string Category { get; set; } = "IT";
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public string Priority { get; set; } = "Medium";
}

public sealed class TicketCommentWriteDto
{
    public string Text { get; set; } = "";
}

public sealed class TicketStatusDto
{
    public string Status { get; set; } = "";
}

public sealed class SurveyRowDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = "";
    public bool Responded { get; set; }
    public IReadOnlyList<SurveyQuestionDto> Questions { get; set; } = [];
}

public sealed class SurveyQuestionDto
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public string Type { get; set; } = "";
}

public sealed class SurveyWriteDto
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
}

public sealed class SurveyRespondDto
{
    public string? Comment { get; set; }
}

public sealed class AnnouncementRowDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime? PublishFrom { get; set; }
    public DateTime? PublishTo { get; set; }
    public bool IsPinned { get; set; }
    public bool IsActive { get; set; }
    public string AudienceType { get; set; } = "All";
    public string? TargetDepartmentId { get; set; }
    public string? TargetBranchId { get; set; }
    public string AudienceLabel { get; set; } = "All Employees";
    /// <summary>Draft | Scheduled | Published</summary>
    public string Status { get; set; } = "Draft";
}

public sealed class AnnouncementWriteDto
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsPinned { get; set; }
    /// <summary>Draft keeps inactive; Published/Scheduled sets active with publish dates.</summary>
    public string Status { get; set; } = "Published";
    public DateTime? PublishFrom { get; set; }
    public DateTime? PublishTo { get; set; }
    public string AudienceType { get; set; } = "All";
    public Guid? TargetDepartmentId { get; set; }
    public Guid? TargetBranchId { get; set; }
}

public sealed class AnnouncementSummaryDto
{
    public int Total { get; set; }
    public int Published { get; set; }
    public int Scheduled { get; set; }
    public int Draft { get; set; }
}

public sealed class AnnouncementsListDto
{
    public IReadOnlyList<AnnouncementRowDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public AnnouncementSummaryDto Summary { get; set; } = new();
}

public sealed class AnnouncementListFilter : PagedRequest
{
    public string? Status { get; set; }
    public string? Audience { get; set; }
    public bool PublishedOnly { get; set; }
}

public sealed class JobRowDto
{
    public string Id { get; set; } = "";
    public string JobCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string EmploymentType { get; set; } = "";
    public int Openings { get; set; }
    public string Status { get; set; } = "";
}

public sealed class JobWriteDto
{
    public string Title { get; set; } = "";
    public string EmploymentType { get; set; } = "FullTime";
    public int Openings { get; set; } = 1;
    public string? Description { get; set; }
}

public sealed class CandidateRowDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? JobTitle { get; set; }
    public string Status { get; set; } = "";
}

public sealed class CandidateWriteDto
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? JobId { get; set; }
}

public sealed class RosterRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public DateOnly RosterDate { get; set; }
    public string? ShiftName { get; set; }
    public bool IsWeekOff { get; set; }
}

public sealed class RosterWriteDto
{
    public string EmployeeId { get; set; } = "";
    public DateOnly RosterDate { get; set; }
    public string? ShiftId { get; set; }
    public bool IsWeekOff { get; set; }
}

public sealed class LookupValueRowDto
{
    public string Id { get; set; } = "";
    public string CategoryId { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
}

public sealed class LookupValueWriteDto
{
    public string CategoryId { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class WorkplaceReportDto
{
    public int Employees { get; set; }
    public int PendingExpenses { get; set; }
    public int OpenTickets { get; set; }
    public int OpenJobs { get; set; }
    public int ActiveSurveys { get; set; }
    public int TrainingPrograms { get; set; }
}

public sealed class LoanRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string LoanType { get; set; } = "";
    public decimal PrincipalAmount { get; set; }
    public decimal MonthlyInstallment { get; set; }
    public decimal OutstandingBalance { get; set; }
    public int TenureMonths { get; set; }
    public string Status { get; set; } = "";
    public DateOnly StartDate { get; set; }
}

public sealed class LoanWriteDto
{
    public string LoanType { get; set; } = "Personal";
    public decimal PrincipalAmount { get; set; }
    public int TenureMonths { get; set; } = 12;
}

public sealed class TaxDeclarationRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string FinancialYear { get; set; } = "";
    public string RegimeType { get; set; } = "";
    public decimal DeclaredAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public string Status { get; set; } = "";
    public bool ProofSubmitted { get; set; }
}

public sealed class TaxDeclarationWriteDto
{
    public string RegimeType { get; set; } = "Old";
    public decimal DeclaredAmount { get; set; }
    public bool ProofSubmitted { get; set; }
}

public sealed class OvertimeRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public DateOnly AttendanceDate { get; set; }
    public decimal RequestedHours { get; set; }
    public decimal? ApprovedHours { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "";
}

public sealed class OvertimeWriteDto
{
    public DateOnly AttendanceDate { get; set; }
    public decimal RequestedHours { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class IncentiveRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string BonusType { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly? BonusDate { get; set; }
    public string Status { get; set; } = "";
}

public sealed class InterviewRowDto
{
    public string Id { get; set; } = "";
    public string CandidateName { get; set; } = "";
    public int InterviewRound { get; set; }
    public DateTime ScheduledDate { get; set; }
    public string? InterviewType { get; set; }
    public string Status { get; set; } = "";
}

public sealed class InterviewWriteDto
{
    public string CandidateId { get; set; } = "";
    public DateTime ScheduledDate { get; set; }
    public int InterviewRound { get; set; } = 1;
    public string InterviewType { get; set; } = "Technical";
}

public sealed class OfferRowDto
{
    public string Id { get; set; } = "";
    public string OfferNumber { get; set; } = "";
    public string CandidateName { get; set; } = "";
    public decimal OfferedSalary { get; set; }
    public DateOnly OfferDate { get; set; }
    public string Status { get; set; } = "";
}

public sealed class OfferWriteDto
{
    public string CandidateId { get; set; } = "";
    public decimal OfferedSalary { get; set; }
    public DateOnly? JoinDate { get; set; }
}

public sealed class CandidateDocumentRowDto
{
    public string Id { get; set; } = "";
    public string CandidateName { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public string? DocumentName { get; set; }
    public string Status { get; set; } = "";
}

public sealed class CandidateDocumentWriteDto
{
    public string CandidateId { get; set; } = "";
    public string DocumentType { get; set; } = "Resume";
    public string? DocumentName { get; set; }
}

public sealed class KnowledgeArticleRowDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Content { get; set; } = "";
    public string Status { get; set; } = "";
}

public sealed class KnowledgeArticleWriteDto
{
    public string Title { get; set; } = "";
    public string Category { get; set; } = "General";
    public string Content { get; set; } = "";
}

public sealed class AppraisalRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public DateOnly ReviewPeriodStart { get; set; }
    public DateOnly ReviewPeriodEnd { get; set; }
    public string? SelfAssessment { get; set; }
    public string Status { get; set; } = "";
}

public sealed class AppraisalWriteDto
{
    public string? SelfAssessment { get; set; }
}

public sealed class SmsTemplateRowDto
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Module { get; set; }
    public bool IsActive { get; set; }
}

public sealed class SmsTemplateWriteDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Module { get; set; }
}

public sealed class TrainingAssignDto
{
    public string EmployeeId { get; set; } = "";
}

public sealed class SurveyResultRowDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Status { get; set; } = "";
    public int Responses { get; set; }
}

public sealed class HelpdeskReportDto
{
    public int Open { get; set; }
    public int InProgress { get; set; }
    public int Resolved { get; set; }
    public int Closed { get; set; }
}

public sealed class PayrollPolicyRowDto
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string PayFrequency { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class PayrollPolicyWriteDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string PayFrequency { get; set; } = "Monthly";
}

public sealed class StatutoryRuleRowDto
{
    public string Id { get; set; } = "";
    public string RuleCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string RuleType { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
}

public sealed class StatutoryRuleWriteDto
{
    public string RuleCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string RuleType { get; set; } = "PF";
}

public sealed class BiometricDeviceRowDto
{
    public string Id { get; set; } = "";
    public string DeviceCode { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string Vendor { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Location { get; set; }
    public DateTime? LastSeenAt { get; set; }
    /// <summary>Plain API key returned only once on create.</summary>
    public string? ApiKey { get; set; }
}

public sealed class BiometricDeviceWriteDto
{
    public string DeviceCode { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string Vendor { get; set; } = "";
    public string? Location { get; set; }
    public string? DeviceIp { get; set; }
    public string? AllowedIpList { get; set; }
    public string? TimeZoneId { get; set; }
}

public sealed class ApprovalWorkflowRowDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? Description { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public int Steps { get; set; }
}

public sealed class ApprovalWorkflowWriteDto
{
    public string Name { get; set; } = "";
    public string EntityType { get; set; } = "Leave";
    public string? Description { get; set; }
}

public sealed class IntegrationRowDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string IntegrationType { get; set; } = "";
    public string? Provider { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastSyncDate { get; set; }
}

public sealed class IntegrationWriteDto
{
    public string Name { get; set; } = "";
    public string IntegrationType { get; set; } = "Generic";
    public string? Provider { get; set; }
}

public sealed class PayrollProfileRowDto
{
    public string Id { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string CurrencyCode { get; set; } = "";
    public string ReadinessStatus { get; set; } = "";
    public string? MissingRequirements { get; set; }
    public string? PolicyName { get; set; }
}

public sealed class PayrollSecurityStatusDto
{
    public bool Configured { get; set; }
    public DateTime? LastModified { get; set; }
}

public sealed class WorkCalendarRowDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly EffectiveTo { get; set; }
    public string TimeZoneId { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class WorkCalendarWriteDto
{
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class PayComponentRowDto
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ComponentType { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class PayComponentWriteDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ComponentType { get; set; } = "Allowance";
}
