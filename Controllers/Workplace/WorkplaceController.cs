using Hrms.Controllers.Base;
using Hrms.Models.Workplace;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Workplace;

[Authorize]
[Route("api/v{version:apiVersion}/workplace")]
public sealed class WorkplaceController(IWorkplaceService workplace) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await workplace.LookupsAsync(cancellationToken));

    [HttpGet("expenses")]
    public async Task<IActionResult> Expenses([FromQuery] string? status, [FromQuery] bool approvals, CancellationToken cancellationToken) =>
        OkData(await workplace.ExpensesAsync(status, approvals, cancellationToken));

    [HttpPost("expenses")]
    public async Task<IActionResult> CreateExpense([FromBody] ExpenseClaimWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateExpenseAsync(dto, cancellationToken), "Claim submitted.");

    [HttpPost("expenses/{id:guid}/approve")]
    public async Task<IActionResult> ApproveExpense(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.ApproveExpenseAsync(id, dto, cancellationToken), "Claim approved.");

    [HttpPost("expenses/{id:guid}/reject")]
    public async Task<IActionResult> RejectExpense(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.RejectExpenseAsync(id, dto, cancellationToken), "Claim rejected.");

    [HttpGet("goals")]
    public async Task<IActionResult> Goals([FromQuery] bool team, CancellationToken cancellationToken) =>
        OkData(await workplace.GoalsAsync(team, cancellationToken));

    [HttpPost("goals")]
    public async Task<IActionResult> CreateGoal([FromBody] GoalWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveGoalAsync(null, dto, cancellationToken), "Goal saved.");

    [HttpPut("goals/{id:guid}")]
    public async Task<IActionResult> UpdateGoal(Guid id, [FromBody] GoalWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveGoalAsync(id, dto, cancellationToken), "Goal saved.");

    [HttpGet("training")]
    public async Task<IActionResult> Training(CancellationToken cancellationToken) =>
        OkData(await workplace.TrainingAsync(cancellationToken));

    [HttpPost("training")]
    public async Task<IActionResult> CreateTraining([FromBody] TrainingWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateTrainingAsync(dto, cancellationToken), "Program created.");

    [HttpPost("training/{id:guid}/enroll")]
    public async Task<IActionResult> Enroll(Guid id, CancellationToken cancellationToken) =>
        OkData(await workplace.EnrollAsync(id, cancellationToken), "Enrolled.");

    [HttpGet("tickets")]
    public async Task<IActionResult> Tickets([FromQuery] bool all, CancellationToken cancellationToken) =>
        OkData(await workplace.TicketsAsync(all, cancellationToken));

    [HttpPost("tickets")]
    public async Task<IActionResult> CreateTicket([FromBody] TicketWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateTicketAsync(dto, cancellationToken), "Ticket created.");

    [HttpPost("tickets/{id:guid}/comment")]
    public async Task<IActionResult> CommentTicket(Guid id, [FromBody] TicketCommentWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CommentTicketAsync(id, dto, cancellationToken), "Comment added.");

    [HttpPost("tickets/{id:guid}/status")]
    public async Task<IActionResult> TicketStatus(Guid id, [FromBody] TicketStatusDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SetTicketStatusAsync(id, dto, cancellationToken), "Ticket updated.");

    [HttpGet("surveys")]
    public async Task<IActionResult> Surveys(CancellationToken cancellationToken) =>
        OkData(await workplace.SurveysAsync(cancellationToken));

    [HttpPost("surveys")]
    public async Task<IActionResult> CreateSurvey([FromBody] SurveyWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateSurveyAsync(dto, cancellationToken), "Survey created.");

    [HttpPost("surveys/{id:guid}/respond")]
    public async Task<IActionResult> RespondSurvey(Guid id, [FromBody] SurveyRespondDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.RespondSurveyAsync(id, dto, cancellationToken), "Response saved.");

    [HttpGet("announcements")]
    public async Task<IActionResult> Announcements([FromQuery] AnnouncementListFilter filter, CancellationToken cancellationToken) =>
        OkData(await workplace.AnnouncementsAsync(filter, cancellationToken));

    [HttpGet("announcements/{id:guid}")]
    public async Task<IActionResult> Announcement(Guid id, CancellationToken cancellationToken) =>
        OkData(await workplace.GetAnnouncementAsync(id, cancellationToken));

    [HttpPost("announcements")]
    public async Task<IActionResult> CreateAnnouncement([FromBody] AnnouncementWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveAnnouncementAsync(null, dto, cancellationToken), "Announcement saved.");

    [HttpPut("announcements/{id:guid}")]
    public async Task<IActionResult> UpdateAnnouncement(Guid id, [FromBody] AnnouncementWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveAnnouncementAsync(id, dto, cancellationToken), "Announcement saved.");

    [HttpDelete("announcements/{id:guid}")]
    public async Task<IActionResult> DeleteAnnouncement(Guid id, CancellationToken cancellationToken)
    {
        await workplace.DeleteAnnouncementAsync(id, cancellationToken);
        return OkData(true, "Announcement deleted.");
    }

    [HttpGet("jobs")]
    public async Task<IActionResult> Jobs(CancellationToken cancellationToken) =>
        OkData(await workplace.JobsAsync(cancellationToken));

    [HttpPost("jobs")]
    public async Task<IActionResult> CreateJob([FromBody] JobWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateJobAsync(dto, cancellationToken), "Job posted.");

    [HttpGet("candidates")]
    public async Task<IActionResult> Candidates(CancellationToken cancellationToken) =>
        OkData(await workplace.CandidatesAsync(cancellationToken));

    [HttpPost("candidates")]
    public async Task<IActionResult> CreateCandidate([FromBody] CandidateWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateCandidateAsync(dto, cancellationToken), "Candidate added.");

    [HttpGet("rosters")]
    public async Task<IActionResult> Rosters(CancellationToken cancellationToken) =>
        OkData(await workplace.RostersAsync(cancellationToken));

    [HttpPost("rosters")]
    public async Task<IActionResult> SaveRoster([FromBody] RosterWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveRosterAsync(dto, cancellationToken), "Roster saved.");

    [HttpGet("lookup-values")]
    public async Task<IActionResult> LookupValues([FromQuery] string? categoryId, CancellationToken cancellationToken) =>
        OkData(await workplace.LookupValuesAsync(categoryId, cancellationToken));

    [HttpPost("lookup-values")]
    public async Task<IActionResult> CreateLookupValue([FromBody] LookupValueWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveLookupValueAsync(null, dto, cancellationToken), "Value saved.");

    [HttpPut("lookup-values/{id:guid}")]
    public async Task<IActionResult> UpdateLookupValue(Guid id, [FromBody] LookupValueWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveLookupValueAsync(id, dto, cancellationToken), "Value saved.");

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(CancellationToken cancellationToken) =>
        OkData(await workplace.ReportsAsync(cancellationToken));

    [HttpGet("loans")]
    public async Task<IActionResult> Loans([FromQuery] bool approvals, CancellationToken cancellationToken) =>
        OkData(await workplace.LoansAsync(approvals, cancellationToken));

    [HttpPost("loans")]
    public async Task<IActionResult> CreateLoan([FromBody] LoanWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateLoanAsync(dto, cancellationToken), "Loan submitted.");

    [HttpPost("loans/{id:guid}/approve")]
    public async Task<IActionResult> ApproveLoan(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideLoanAsync(id, true, dto, cancellationToken), "Loan approved.");

    [HttpPost("loans/{id:guid}/reject")]
    public async Task<IActionResult> RejectLoan(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideLoanAsync(id, false, dto, cancellationToken), "Loan rejected.");

    [HttpGet("tax-declarations")]
    public async Task<IActionResult> TaxDeclarations(CancellationToken cancellationToken) =>
        OkData(await workplace.TaxDeclarationsAsync(cancellationToken));

    [HttpPost("tax-declarations")]
    public async Task<IActionResult> SaveTaxDeclaration([FromBody] TaxDeclarationWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveTaxDeclarationAsync(dto, cancellationToken), "Declaration submitted.");

    public sealed record ApproveTaxDeclarationDto(decimal? ApprovedAmount);

    [HttpPost("tax-declarations/{id:guid}/approve")]
    public async Task<IActionResult> ApproveTaxDeclaration(Guid id, [FromBody] ApproveTaxDeclarationDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.ApproveTaxDeclarationAsync(id, dto.ApprovedAmount, cancellationToken), "Declaration approved.");

    [HttpGet("overtime")]
    public async Task<IActionResult> Overtime([FromQuery] bool approvals, CancellationToken cancellationToken) =>
        OkData(await workplace.OvertimeAsync(approvals, cancellationToken));

    [HttpPost("overtime")]
    public async Task<IActionResult> CreateOvertime([FromBody] OvertimeWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateOvertimeAsync(dto, cancellationToken), "Overtime submitted.");

    [HttpPost("overtime/{id:guid}/approve")]
    public async Task<IActionResult> ApproveOvertime(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideOvertimeAsync(id, true, dto, cancellationToken), "Overtime approved.");

    [HttpPost("overtime/{id:guid}/reject")]
    public async Task<IActionResult> RejectOvertime(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideOvertimeAsync(id, false, dto, cancellationToken), "Overtime rejected.");

    [HttpGet("incentives")]
    public async Task<IActionResult> Incentives([FromQuery] bool approvals, CancellationToken cancellationToken) =>
        OkData(await workplace.IncentivesAsync(approvals, cancellationToken));

    [HttpPost("incentives/{id:guid}/approve")]
    public async Task<IActionResult> ApproveIncentive(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideIncentiveAsync(id, true, dto, cancellationToken), "Incentive approved.");

    [HttpPost("incentives/{id:guid}/reject")]
    public async Task<IActionResult> RejectIncentive(Guid id, [FromBody] ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.DecideIncentiveAsync(id, false, dto, cancellationToken), "Incentive rejected.");

    [HttpGet("interviews")]
    public async Task<IActionResult> Interviews(CancellationToken cancellationToken) =>
        OkData(await workplace.InterviewsAsync(cancellationToken));

    [HttpPost("interviews")]
    public async Task<IActionResult> CreateInterview([FromBody] InterviewWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateInterviewAsync(dto, cancellationToken), "Interview scheduled.");

    [HttpGet("offers")]
    public async Task<IActionResult> Offers(CancellationToken cancellationToken) =>
        OkData(await workplace.OffersAsync(cancellationToken));

    [HttpPost("offers")]
    public async Task<IActionResult> CreateOffer([FromBody] OfferWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateOfferAsync(dto, cancellationToken), "Offer issued.");

    [HttpGet("candidate-documents")]
    public async Task<IActionResult> CandidateDocuments(CancellationToken cancellationToken) =>
        OkData(await workplace.CandidateDocumentsAsync(cancellationToken));

    [HttpPost("candidate-documents")]
    public async Task<IActionResult> CreateCandidateDocument([FromBody] CandidateDocumentWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.CreateCandidateDocumentAsync(dto, cancellationToken), "Document recorded.");

    [HttpGet("knowledge-base")]
    public async Task<IActionResult> KnowledgeBase(CancellationToken cancellationToken) =>
        OkData(await workplace.KnowledgeBaseAsync(cancellationToken));

    [HttpPost("knowledge-base")]
    public async Task<IActionResult> SaveKnowledge([FromBody] KnowledgeArticleWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveKnowledgeArticleAsync(dto, cancellationToken), "Article published.");

    [HttpGet("appraisals")]
    public async Task<IActionResult> Appraisals([FromQuery] bool team, CancellationToken cancellationToken) =>
        OkData(await workplace.AppraisalsAsync(team, cancellationToken));

    [HttpPost("appraisals")]
    public async Task<IActionResult> SaveAppraisal([FromBody] AppraisalWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveAppraisalAsync(dto, cancellationToken), "Appraisal saved.");

    [HttpGet("sms-templates")]
    public async Task<IActionResult> SmsTemplates(CancellationToken cancellationToken) =>
        OkData(await workplace.SmsTemplatesAsync(cancellationToken));

    [HttpPost("sms-templates")]
    public async Task<IActionResult> SaveSms([FromBody] SmsTemplateWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveSmsTemplateAsync(dto, cancellationToken), "SMS template saved.");

    [HttpPost("training/{id:guid}/assign")]
    public async Task<IActionResult> AssignTraining(Guid id, [FromBody] TrainingAssignDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.AssignTrainingAsync(id, dto, cancellationToken), "Training assigned.");

    [HttpGet("survey-results")]
    public async Task<IActionResult> SurveyResults(CancellationToken cancellationToken) =>
        OkData(await workplace.SurveyResultsAsync(cancellationToken));

    [HttpGet("helpdesk-reports")]
    public async Task<IActionResult> HelpdeskReports(CancellationToken cancellationToken) =>
        OkData(await workplace.HelpdeskReportsAsync(cancellationToken));

    [HttpGet("payroll-policies")]
    public async Task<IActionResult> PayrollPolicies(CancellationToken cancellationToken) =>
        OkData(await workplace.PayrollPoliciesAsync(cancellationToken));

    [HttpPost("payroll-policies")]
    public async Task<IActionResult> SavePayrollPolicy([FromBody] PayrollPolicyWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SavePayrollPolicyAsync(dto, cancellationToken), "Policy saved.");

    [HttpGet("statutory-rules")]
    public async Task<IActionResult> StatutoryRules(CancellationToken cancellationToken) =>
        OkData(await workplace.StatutoryRulesAsync(cancellationToken));

    [HttpPost("statutory-rules")]
    public async Task<IActionResult> SaveStatutoryRule([FromBody] StatutoryRuleWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveStatutoryRuleAsync(dto, cancellationToken), "Rule saved.");

    [HttpGet("biometric-devices")]
    public async Task<IActionResult> BiometricDevices(CancellationToken cancellationToken) =>
        OkData(await workplace.BiometricDevicesAsync(cancellationToken));

    [HttpPost("biometric-devices")]
    public async Task<IActionResult> SaveBiometricDevice([FromBody] BiometricDeviceWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveBiometricDeviceAsync(dto, cancellationToken), "Device saved.");

    [HttpGet("approval-workflows")]
    public async Task<IActionResult> ApprovalWorkflows(CancellationToken cancellationToken) =>
        OkData(await workplace.ApprovalWorkflowsAsync(cancellationToken));

    [HttpPost("approval-workflows")]
    public async Task<IActionResult> SaveApprovalWorkflow([FromBody] ApprovalWorkflowWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveApprovalWorkflowAsync(dto, cancellationToken), "Workflow saved.");

    [HttpGet("integrations")]
    public async Task<IActionResult> Integrations(CancellationToken cancellationToken) =>
        OkData(await workplace.IntegrationsAsync(cancellationToken));

    [HttpPost("integrations")]
    public async Task<IActionResult> SaveIntegration([FromBody] IntegrationWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveIntegrationAsync(dto, cancellationToken), "Integration saved.");

    [HttpGet("payroll-profiles")]
    public async Task<IActionResult> PayrollProfiles(CancellationToken cancellationToken) =>
        OkData(await workplace.PayrollProfilesAsync(cancellationToken));

    [HttpGet("payroll-security")]
    public async Task<IActionResult> PayrollSecurity(CancellationToken cancellationToken) =>
        OkData(await workplace.PayrollSecurityAsync(cancellationToken));

    [HttpGet("work-calendars")]
    public async Task<IActionResult> WorkCalendars(CancellationToken cancellationToken) =>
        OkData(await workplace.WorkCalendarsAsync(cancellationToken));

    [HttpPost("work-calendars")]
    public async Task<IActionResult> SaveWorkCalendar([FromBody] WorkCalendarWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SaveWorkCalendarAsync(dto, cancellationToken), "Calendar saved.");

    [HttpGet("pay-components")]
    public async Task<IActionResult> PayComponents([FromQuery] string? type, CancellationToken cancellationToken) =>
        OkData(await workplace.PayComponentsAsync(type, cancellationToken));

    [HttpPost("pay-components")]
    public async Task<IActionResult> SavePayComponent([FromBody] PayComponentWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workplace.SavePayComponentAsync(dto, cancellationToken), "Component saved.");
}
