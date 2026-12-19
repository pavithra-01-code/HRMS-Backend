using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Common;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed partial class PeopleOffboardingService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IWebHostEnvironment env,
    IEmailSender emailSender) : IPeopleOffboardingService
{
    public Task<PeopleOffboardingAccessDto> GetAccessContextAsync(CancellationToken cancellationToken)
    {
        var admin = currentUser.IsSystemAdmin;
        var permissions = currentUser.Permissions;
        var canView = admin
            || permissions.Contains(Permissions.Offboarding.View)
            || permissions.Contains(Permissions.Offboarding.Edit)
            || permissions.Contains(Permissions.Offboarding.Approve);
        var canCreate = admin || permissions.Contains(Permissions.Offboarding.Create);
        var canEdit = admin
            || permissions.Contains(Permissions.Offboarding.Edit)
            || permissions.Contains(Permissions.Offboarding.Approve);
        var canApprove = admin
            || permissions.Contains(Permissions.Offboarding.Approve)
            || permissions.Contains(Permissions.Payroll.Approve)
            || currentUser.Roles.Any(IsSettlementFinanceRole)
            || currentUser.Roles.Any(IsSettlementHrRole);
        var canComplete = admin
            || permissions.Contains(Permissions.Offboarding.Complete)
            || permissions.Contains(Permissions.Offboarding.Edit)
            || permissions.Contains(Permissions.Offboarding.Approve);
        var canRecordPayment = CanRecordSettlementPayment();
        var canViewReadiness = CanViewDeactivationReadiness();
        var canDeactivateAccount = CanDeactivateEmployeeAccount();
        var canCompleteOffboarding = CanCompleteOffboardingCase();
        var canApproveException = CanApproveOffboardingException();
        _ = canView;
        return Task.FromResult(new PeopleOffboardingAccessDto(
            canCreate,
            canEdit,
            canApprove,
            canComplete,
            canRecordPayment,
            canViewReadiness,
            canDeactivateAccount,
            canCompleteOffboarding,
            canApproveException));
    }

    public async Task<PeopleOffboardingLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        RequireDeskViewer();
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new PeopleOffboardingLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        return new PeopleOffboardingLookupsDto(
            employees,
            PeopleOffboardingRules.SeparationTypes,
            PeopleOffboardingRules.Statuses,
            PeopleOffboardingRules.ExitReasons);
    }

    public async Task<PeopleOffboardingKpiDto> GetDashboardKpisAsync(CancellationToken cancellationToken)
    {
        RequireDeskViewer();
        var rows = await db.Offboardings.AsNoTracking().ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return new PeopleOffboardingKpiDto(
            rows.Count(row => PeopleOffboardingRules.IsOpen(row.Status)),
            rows.Count(row => PeopleOffboardingRules.PendingApproval.Contains(row.Status)),
            rows.Count(row => PeopleOffboardingRules.Notice.Contains(row.Status)),
            rows.Count(row => PeopleOffboardingRules.Exit.Contains(row.Status)),
            rows.Count(row => PeopleOffboardingRules.IsOpen(row.Status)
                && (row.LastWorkingDate ?? row.ProposedLastWorkingDate) is DateOnly lwd && lwd < today),
            rows.Count(row => row.Status == "Completed" && row.CompletedDate >= monthStart));
    }

    public async Task<PagedResult<PeopleOffboardingListDto>> SearchAsync(PeopleOffboardingFilterRequest request, CancellationToken cancellationToken)
    {
        RequireDeskViewer();
        var query = db.Offboardings.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
        if (!string.IsNullOrWhiteSpace(request.SeparationType))
            query = query.Where(row => row.SeparationType == request.SeparationType);
        if (request.EmployeeId is Guid employeePublicId)
        {
            var employeePk = await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == employeePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (employeePk is long id)
                query = query.Where(row => row.EmployeeId == id);
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            var matching = await db.Employees.AsNoTracking()
                .Where(row => row.FirstName.Contains(term) || row.LastName.Contains(term) || row.EmployeeCode.Contains(term))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            query = query.Where(row => matching.Contains(row.EmployeeId) || row.CaseNumber.Contains(term));
        }

        if (request.OpenOnly == true)
            query = query.Where(row => PeopleOffboardingRules.OpenStatuses.Contains(row.Status));
        if (request.OverdueOnly == true)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            query = query.Where(row =>
                PeopleOffboardingRules.IsOpen(row.Status)
                && (row.LastWorkingDate ?? row.ProposedLastWorkingDate) != null
                && (row.LastWorkingDate ?? row.ProposedLastWorkingDate) < today);
        }

        var stage = request.Stage?.Trim().ToLowerInvariant();
        query = stage switch
        {
            "approval" => query.Where(row => PeopleOffboardingRules.PendingApproval.Contains(row.Status)),
            "notice" => query.Where(row => PeopleOffboardingRules.Notice.Contains(row.Status)),
            "interview" => query.Where(row => PeopleOffboardingRules.InterviewStage.Contains(row.Status)),
            "clearance" or "checklists" => query.Where(row => PeopleOffboardingRules.ClearanceStage.Contains(row.Status)),
            "exit" or "inprogress" or "active" => query.Where(row => PeopleOffboardingRules.ActiveStage.Contains(row.Status)),
            "settlement" => query.Where(row => PeopleOffboardingRules.SettlementStage.Contains(row.Status)),
            // HR-approved+ cases for the Exit Documents desk (pending generate / publish / send).
            "letters" => query.Where(row => ExitLetterGenerationRules.EligibleCaseStatuses.Contains(row.Status)),
            "completed" => query.Where(row => row.Status == "Completed"),
            _ => query
        };

        var rows = await query.OrderByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
        var mapped = await MapListAsync(rows, cancellationToken);
        if (stage == "interview")
            mapped = mapped.Where(row => !row.ExitInterviewCompleted).ToList();
        // Exit Documents: feedback finalized (when assigned) and letter workflow still open.
        if (stage == "letters")
            mapped = await FilterLettersDeskAsync(mapped, cancellationToken);
        // Include unpaid settlement work, plus Paid cases still waiting for deactivate/complete.
        if (stage == "settlement")
        {
            mapped = mapped.Where(row =>
                !PeopleOffboardingRules.SettlementComplete(row.FinalSettlementDocumentStatus)
                || (!row.AccountDeactivated && !string.Equals(row.Status, "Completed", StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize, 1, 1000);
        var slice = mapped.Skip((page - 1) * size).Take(size).ToList();
        return PagedResult<PeopleOffboardingListDto>.Create(slice, mapped.Count, page, size);
    }

    public async Task<PeopleOffboardingDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireCaseAsync(id, cancellationToken);
        await EnsureCanViewCaseAsync(row, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> CreateAsync(CreatePeopleOffboardingDto dto, CancellationToken cancellationToken)
    {
        RequireDeskCreator();
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        EnsureEmployeeCompanyAccess(employee.CompanyId);
        var open = await db.Offboardings.AnyAsync(
            row => row.EmployeeId == employee.Id && PeopleOffboardingRules.OpenStatuses.Contains(row.Status),
            cancellationToken);
        if (open)
            throw new ProfileRuleException("An open offboarding case already exists for this employee.");
        var type = PeopleOffboardingRules.NormalizeType(dto.SeparationType);
        var email = (dto.PersonalEmail ?? employee.PersonalEmail ?? "").Trim();
        if (type is "Resignation" or "MutualSeparation" && string.IsNullOrWhiteSpace(email))
            throw new ProfileRuleException("Personal email is mandatory.");
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(employee.WorkEmail)
            && string.Equals(email.Trim(), employee.WorkEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Use a personal email. Company email cannot receive exit letters.");
        if (string.Equals(type, "Other", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(dto.OtherReason) && string.IsNullOrWhiteSpace(dto.Details))
            throw new ProfileRuleException("Provide an explanation when separation type is Other.");
        if (PeopleOffboardingRules.IsCompanyInitiated(type)
            && (string.Equals(type, "Termination", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "Redundancy", StringComparison.OrdinalIgnoreCase))
            && string.IsNullOrWhiteSpace(dto.Reason) && string.IsNullOrWhiteSpace(dto.Details))
            throw new ProfileRuleException("Reason is required for termination or redundancy.");
        var mobile = string.IsNullOrWhiteSpace(dto.PersonalMobile) ? null : dto.PersonalMobile.Trim();
        if (mobile is { Length: > 40 }) mobile = mobile[..40];
        // Desk create is always HR/company initiated (employee uses My Exit).
        var initiation = MyExitRules.InitiationCompany;
        var notice = dto.NoticePeriodDays ?? await NoticeDaysAsync(type, cancellationToken);
        var year = DateTime.UtcNow.Year;
        var prefix = $"RES-{year}-";
        var caseNumbers = await db.Offboardings.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.CaseNumber.StartsWith(prefix))
            .Select(row => row.CaseNumber)
            .ToListAsync(cancellationToken);
        var maxSeq = 0;
        foreach (var caseNumber in caseNumbers)
        {
            var suffix = caseNumber.Length > prefix.Length ? caseNumber[prefix.Length..] : string.Empty;
            if (int.TryParse(suffix, out var value) && value > maxSeq)
                maxSeq = value;
        }
        var row = new OffboardingRow
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            CaseNumber = $"{prefix}{(maxSeq + 1):0000}",
            EmployeeId = employee.Id,
            SeparationType = type,
            InitiationType = initiation,
            Status = "Submitted",
            ResignationDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EffectiveDate = dto.EffectiveDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.EffectiveDate,
            NoticePeriodDays = notice,
            ProposedLastWorkingDate = dto.LastWorkingDate,
            LastWorkingDate = dto.LastWorkingDate,
            Reason = Trim(dto.Reason, 1000),
            OtherReason = Trim(dto.OtherReason, 500),
            Details = Trim(dto.Details, 2000),
            PersonalEmail = string.IsNullOrWhiteSpace(email) ? null : email,
            PersonalMobile = mobile,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Offboardings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await HistoryAsync(row, "Submitted", null, row.Status, dto.CreateResignationRecord ? "Company-initiated offboarding with resignation record." : "Company-initiated offboarding.", cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<SyncPeopleOffboardingResultDto> SyncFromResignationsAsync(CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var open = await db.Offboardings.CountAsync(row => PeopleOffboardingRules.OpenStatuses.Contains(row.Status), cancellationToken);
        return new SyncPeopleOffboardingResultDto(0, open, "No pending resignation records to import. Existing open cases were left unchanged.");
    }

    public async Task<IReadOnlyList<PeopleOffboardingNoticePolicyDto>> ListPoliciesAsync(CancellationToken cancellationToken)
    {
        RequireDeskViewer();
        var rows = await db.OffboardingNoticePolicies.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.SeparationType)
            .ToListAsync(cancellationToken);
        return rows.Select(row => new PeopleOffboardingNoticePolicyDto(row.PublicId, row.SeparationType, row.NoticeDays, row.IsActive)).ToList();
    }

    public Task<PeopleOffboardingDetailDto> SubmitAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["Draft", "ClarificationRequested"], "PendingManagerReview", "Submitted", dto.Remarks, cancellationToken, requireEditor: true);

    public Task<PeopleOffboardingDetailDto> ManagerAcknowledgeAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["Submitted", "PendingManagerReview"], "PendingHrApproval", "ManagerApproved", dto.Remarks, cancellationToken, (row, now) =>
        {
            row.ManagerReviewedByUserId = currentUser.UserId;
            row.ManagerReviewedDate = now;
            row.ManagerRemarks = Trim(dto.Remarks, 1000);
        }, requireManagerActor: true);

    public Task<PeopleOffboardingDetailDto> ManagerRejectAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["Submitted", "PendingManagerReview"], "Rejected", "ManagerRejected", RequireDecisionRemarks(dto.Remarks), cancellationToken, requireManagerActor: true);

    public Task<PeopleOffboardingDetailDto> RequestClarificationAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["Submitted", "PendingManagerReview", "PendingHrApproval"], "ClarificationRequested", "ClarificationRequested", RequireDecisionRemarks(dto.Remarks), cancellationToken, (row, _) =>
            row.ClarificationRemarks = Trim(dto.Remarks, 1000), requireApprover: true);

    public Task<PeopleOffboardingDetailDto> ApproveAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["PendingHrApproval"], "Approved", "HrApproved", dto.Remarks, cancellationToken, (row, now) =>
        {
            row.ApprovedByUserId = currentUser.UserId;
            row.ApprovedDate = now;
            row.ApprovalRemarks = Trim(dto.Remarks, 1000);
            row.LastWorkingDate ??= row.ProposedLastWorkingDate;
            row.NoticePeriodStartDate ??= DateOnly.FromDateTime(now);
        }, requireApprover: true);

    public Task<PeopleOffboardingDetailDto> RejectAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["PendingHrApproval"], "Rejected", "HrRejected", RequireDecisionRemarks(dto.Remarks), cancellationToken, requireApprover: true);

    public Task<PeopleOffboardingDetailDto> HoldAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, PeopleOffboardingRules.OpenStatuses.Where(status => status != "OnHold").ToArray(), "OnHold", "Hold", dto.Remarks, cancellationToken, (row, _) =>
        {
            row.PreviousStatus = row.Status;
            row.HoldReason = Trim(dto.Remarks, 1000);
        }, requireEditor: true);

    public async Task<PeopleOffboardingDetailDto> ResumeAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        if (row.Status != "OnHold")
            throw new ProfileRuleException("Only cases on hold can be resumed.");
        var next = string.IsNullOrWhiteSpace(row.PreviousStatus) ? "NoticePeriod" : row.PreviousStatus;
        return await TransitionAsync(id, ["OnHold"], next, "Resumed", dto.Remarks, cancellationToken, requireEditor: true);
    }

    public Task<PeopleOffboardingDetailDto> CancelAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, PeopleOffboardingRules.OpenStatuses, "Cancelled", "Cancelled", dto.Remarks, cancellationToken, (row, now) =>
        {
            row.CancelReason = Trim(dto.Remarks, 1000);
            row.CancelledDate = now;
        }, requireEditor: true);

    public async Task<PeopleOffboardingDetailDto> ConfirmDatesAsync(Guid id, ConfirmPeopleOffboardingDatesDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var settlementStatus = await db.FullAndFinalSettlements.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .Select(item => item.Status)
            .FirstOrDefaultAsync(cancellationToken);
        var lwdChanging = dto.LastWorkingDate is DateOnly nextLwd
                          && row.LastWorkingDate is DateOnly currentLwd
                          && nextLwd != currentLwd;
        if (lwdChanging || (dto.LastWorkingDate is not null && row.LastWorkingDate is null
                            && OffboardingAuthorizationRules.BlocksLwdChange(settlementStatus)))
            OffboardingAuthorizationRules.EnsureLwdChangeAllowed(settlementStatus);

        if (dto.NoticePeriodStartDate is DateOnly start) row.NoticePeriodStartDate = start;
        if (dto.NoticePeriodDays is int days) row.NoticePeriodDays = days;
        string historyRemark = "Last working day and notice dates saved.";
        if (dto.LastWorkingDate is DateOnly lwd)
        {
            row.LastWorkingDate = lwd;
            row.ProposedLastWorkingDate = lwd;
            if (lwdChanging
                && !string.IsNullOrWhiteSpace(settlementStatus)
                && ExitSettlementRules.IsEditable(settlementStatus))
            {
                historyRemark =
                    "Last working day changed while settlement is still editable. Recalculate settlement before submit.";
            }
        }
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "DatesConfirmed", row.Status, row.Status, historyRemark, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> StartExitProcessAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        if (row.Status is not ("Approved" or "NoticePeriod"))
            throw new ProfileRuleException("Approve the offboarding case before starting the exit process.");
        await EnsureHandoverAsync(row, cancellationToken);
        await EnsureClearanceAsync(row, cancellationToken);
        row.ChecklistTriggeredAt = DateTime.UtcNow;
        return await TransitionAsync(id, ["Approved", "NoticePeriod"], "ExitInProgress", "ExitStarted", "Exit process started.", cancellationToken, requireEditor: true);
    }

    public async Task<PeopleOffboardingDetailDto> SubmitHandoverPlanAsync(Guid id, SubmitPeopleHandoverPlanDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var handover = await EnsureHandoverAsync(row, cancellationToken);
        if (string.IsNullOrWhiteSpace(dto.Notes) && string.IsNullOrWhiteSpace(dto.Recipient) && string.IsNullOrWhiteSpace(dto.CriticalSystems)
            && string.IsNullOrWhiteSpace(dto.OpenItemsJson) && string.IsNullOrWhiteSpace(dto.PendingApprovals)
            && string.IsNullOrWhiteSpace(dto.KeyContacts) && string.IsNullOrWhiteSpace(dto.DocsLocation))
            throw new ProfileRuleException("Enter handover notes or fill at least one handover detail field.");
        handover.PlanNotes = Trim(dto.Notes, 2000);
        handover.Remarks = Trim(dto.Recipient, 2000);
        handover.CriticalSystems = Trim(dto.CriticalSystems, 2000);
        handover.PendingApprovals = Trim(dto.PendingApprovals, 2000);
        handover.KeyContacts = Trim(dto.KeyContacts, 2000);
        handover.DocsLocation = Trim(dto.DocsLocation, 500);
        handover.HandoverStatus = "PlanSubmitted";
        handover.Status = "PlanSubmitted";
        handover.PlanSubmittedDate = DateTime.UtcNow;
        handover.PlanSubmittedByUserId = currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(dto.OpenItemsJson))
        {
            var existingItem = await db.WorkHandoverItems.FirstOrDefaultAsync(item => item.WorkHandoverId == handover.Id, cancellationToken);
            if (existingItem is null)
            {
                db.WorkHandoverItems.Add(new WorkHandoverItem
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = row.CompanyId,
                    WorkHandoverId = handover.Id,
                    Title = "Open items",
                    Description = Trim(dto.OpenItemsJson, 2000),
                    WorkType = "Task",
                    CurrentOwnerEmployeeId = row.EmployeeId,
                    ReceivingEmployeeId = row.EmployeeId,
                    Priority = "Normal",
                    Status = "Open",
                    CreatedDate = DateTime.UtcNow
                });
            }
            else existingItem.Description = Trim(dto.OpenItemsJson, 2000);
        }
        await HistoryAsync(row, "HandoverPlanSubmitted", row.Status, row.Status, "Work handover plan submitted.", cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> ReviewHandoverAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        var row = await RequireCaseAsync(id, cancellationToken);
        await EnsureManagerOrDeskApproverAsync(row, cancellationToken);
        var handover = await RequireHandoverAsync(row, cancellationToken);
        if (handover.HandoverStatus != "PlanSubmitted")
            throw new ProfileRuleException("Submit the handover plan before manager review.");
        handover.HandoverStatus = "ManagerReviewed";
        handover.Status = "ManagerReviewed";
        handover.ManagerReviewedDate = DateTime.UtcNow;
        handover.ManagerReviewedByUserId = currentUser.UserId;
        handover.ManagerRemarks = Trim(dto.Remarks, 2000);
        await HistoryAsync(row, "HandoverReviewed", row.Status, row.Status, dto.Remarks, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> WorkTransferHandoverAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var handover = await RequireHandoverAsync(row, cancellationToken);
        if (handover.HandoverStatus != "ManagerReviewed")
            throw new ProfileRuleException("Manager review is required before work transfer.");
        handover.HandoverStatus = "WorkTransferred";
        handover.Status = "WorkTransferred";
        handover.WorkTransferDate = DateTime.UtcNow;
        handover.WorkTransferByUserId = currentUser.UserId;
        handover.WorkTransferRemarks = Trim(dto.Remarks, 2000);
        await HistoryAsync(row, "HandoverWorkTransferred", row.Status, row.Status, dto.Remarks, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> ClientTransferHandoverAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var handover = await RequireHandoverAsync(row, cancellationToken);
        var na = string.Equals(dto.Remarks, "N/A", StringComparison.OrdinalIgnoreCase);
        handover.ClientTransferStatus = na ? "NotApplicable" : "Completed";
        handover.ClientTransferRemarks = Trim(dto.Remarks, 2000);
        await HistoryAsync(row, "HandoverClientTransfer", row.Status, row.Status, handover.ClientTransferStatus, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> ConfirmHandoverAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireDeskEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var handover = await RequireHandoverAsync(row, cancellationToken);
        if (handover.HandoverStatus != "WorkTransferred")
            throw new ProfileRuleException("Attest work transfer before confirming handover.");
        handover.HandoverStatus = "Confirmed";
        handover.Status = "Confirmed";
        handover.ConfirmedDate = DateTime.UtcNow;
        handover.ConfirmedByUserId = currentUser.UserId;
        handover.ConfirmedRemarks = Trim(dto.Remarks, 2000);
        await HistoryAsync(row, "HandoverConfirmed", row.Status, row.Status, dto.Remarks, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> CompleteExitInterviewAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireFeedbackManager();
        var row = await RequireCaseAsync(id, cancellationToken);
        var interview = await db.ExitInterviews.FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);

        // Phase 4D: assigned form lifecycle cannot be bypassed by remarks-only completion.
        if (interview is not null
            && interview.FeedbackFormVersionId is not null
            && !string.Equals(interview.FeedbackAssignmentStatus, ExitFeedbackResponseRules.StatusFinalized, StringComparison.OrdinalIgnoreCase))
        {
            throw new ProfileRuleException(
                "This case has an assigned exit feedback form. Complete employee submission and HR finalization from Feedback Forms instead of remarks-only exit interview completion.");
        }

        if (interview is null)
        {
            interview = new ExitInterview
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                Status = "Completed",
                InterviewDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Mode = "InPerson",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.ExitInterviews.Add(interview);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            interview.Status = "Completed";
            interview.InterviewDate ??= DateOnly.FromDateTime(DateTime.UtcNow);
        }

        var feedback = await db.ExitInterviewFeedbacks
            .FirstOrDefaultAsync(item => item.ExitInterviewId == interview.Id && !item.IsDeleted, cancellationToken);
        if (feedback is null)
        {
            db.ExitInterviewFeedbacks.Add(new ExitInterviewFeedback
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                ExitInterviewId = interview.Id,
                OverallFeedback = Trim(dto.Remarks, 2000),
                SubmittedAt = DateTime.UtcNow,
                SubmittedByUserId = currentUser.UserId,
                FinalizedAt = DateTime.UtcNow,
                FinalizedByUserId = currentUser.UserId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        else if (interview.FeedbackFormVersionId is null)
        {
            feedback.OverallFeedback = Trim(dto.Remarks, 2000) ?? feedback.OverallFeedback;
            feedback.SubmittedAt ??= DateTime.UtcNow;
            feedback.SubmittedByUserId ??= currentUser.UserId;
            feedback.FinalizedAt ??= DateTime.UtcNow;
            feedback.FinalizedByUserId ??= currentUser.UserId;
            feedback.ModifiedDate = DateTime.UtcNow;
            feedback.ModifiedBy = currentUser.UserId;
        }

        await HistoryAsync(row, "ExitInterviewCompleted", row.Status, row.Status, dto.Remarks, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public Task<PeopleOffboardingDetailDto> StartSettlementAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        return TransitionAsync(id, ["ExitInProgress", "DocumentsReady"], "SettlementInProgress", "SettlementStarted", dto.Remarks, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> UploadSettlementAsync(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        ExitSettlementRules.EnsureConfirmationFile(file?.FileName, file?.Length ?? 0);

        FileStorage stored;
        try
        {
            stored = await StoreSettlementConfirmationAsync(row, file!, cancellationToken);
        }
        catch (Exception ex) when (ex is not ProfileRuleException and not KeyNotFoundException)
        {
            throw new ProfileRuleException("Settlement confirmation could not be stored. Settlement was not marked complete.");
        }

        db.OffboardingDocuments.Add(new OffboardingDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            DocumentType = ExitSettlementRules.ConfirmationDocumentType,
            FileStorageId = stored.Id,
            DocumentStatus = "Uploaded",
            EmailStatus = "PENDING",
            UploadedByUserId = currentUser.UserId,
            UploadedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

        // Ensure a draft exists for workflow; never create/flip to UPLOADED as "complete".
        var settlement = await db.FullAndFinalSettlements
            .FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        if (settlement is null)
        {
            await EnsureSettlementDraftAsync(row, cancellationToken);
        }

        if (row.Status == "ExitInProgress")
            row.Status = "SettlementInProgress";
        await HistoryAsync(
            row,
            "SettlementDocumentUploaded",
            settlement?.Status,
            settlement?.Status,
            $"Settlement confirmation uploaded: {stored.FileName}",
            cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    async Task<FileStorage> StoreSettlementConfirmationAsync(OffboardingRow row, IFormFile file, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var safeName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(safeName)) safeName = $"settlement-confirmation{extension}";
        var relative = Path.Combine("uploads", "offboarding", row.PublicId.ToString("N"), $"{Guid.NewGuid():N}{extension}")
            .Replace('\\', '/');
        var path = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = File.Create(path))
            await file.CopyToAsync(stream, cancellationToken);

        var stored = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = safeName.Length <= 260 ? safeName : safeName[..260],
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.Length,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    public async Task<PeopleOffboardingDetailDto> GenerateDocumentAsync(Guid id, GeneratePeopleExitDocumentDto dto, CancellationToken cancellationToken)
    {
        RequireLetterPublisher();
        var row = await RequireCaseAsync(id, cancellationToken);
        var type = ExitLetterGenerationRules.NormalizeDocumentType(dto.DocumentType);
        ExitLetterGenerationRules.EnsureSupportedDocumentType(type);
        await EnsureLetterGenerationEligibleAsync(row, cancellationToken);
        await UpsertLetterAsync(row, type, dto.CreateNewVersion, cancellationToken);
        if (type == ExitLetterGenerationRules.RelievingLetter) row.RelievingLetterGenerated = true;
        if (type == ExitLetterGenerationRules.ExperienceLetter) row.ExperienceLetterGenerated = true;
        await HistoryAsync(row, "DocumentGenerated", row.Status, row.Status, type, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> GenerateAllDocumentsAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireLetterPublisher();
        await GenerateDocumentAsync(id, new GeneratePeopleExitDocumentDto { DocumentType = ExitLetterGenerationRules.ExperienceLetter }, cancellationToken);
        return await GenerateDocumentAsync(id, new GeneratePeopleExitDocumentDto { DocumentType = ExitLetterGenerationRules.RelievingLetter }, cancellationToken);
    }

    public async Task<PeopleExitDocumentPreviewDto> PreviewDocumentAsync(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        RequireLetterPublisher();
        var row = await RequireCaseAsync(id, cancellationToken);
        var doc = await db.OffboardingDocuments.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.PublicId == documentId
                        && item.OffboardingId == row.Id
                        && item.CompanyId == row.CompanyId,
                cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");
        ExitLetterGenerationRules.EnsureDocumentBelongsToCase(doc.CompanyId, row.CompanyId, doc.OffboardingId, row.Id);
        var html = await ReadStoredHtmlAsync(doc.FileStorageId, cancellationToken);
        if (string.IsNullOrWhiteSpace(html))
            throw new ProfileRuleException(
                "Stored letter artifact is missing or unreadable. Regenerate the document before previewing.");
        return new PeopleExitDocumentPreviewDto(ExitLetterGenerationRules.DocumentTitle(doc.DocumentType), html);
    }

    public async Task<PeopleOffboardingDetailDto> SubmitDocumentForApprovalAsync(
        Guid id,
        Guid documentId,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireLetterPublisher();
        var row = await RequireCaseAsync(id, cancellationToken);
        var doc = await RequireLetterDocumentAsync(row, documentId, cancellationToken);
        ExitLetterPublicationRules.EnsureCanSubmitForApproval(doc.DocumentStatus);
        await EnsureLetterGenerationEligibleAsync(row, cancellationToken);
        await EnsureStoredLetterArtifactAsync(doc, cancellationToken);

        var from = doc.DocumentStatus;
        doc.DocumentStatus = ExitLetterPublicationRules.StatusPendingApproval;
        doc.ModifiedDate = DateTime.UtcNow;
        doc.ModifiedBy = currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
            doc.Remarks = Trim(dto.Remarks, 1000);

        await HistoryAsync(
            row,
            ExitLetterPublicationRules.HistorySubmitted,
            from,
            doc.DocumentStatus,
            ExitLetterPublicationRules.FormatAuditRemark(doc.DocumentType, doc.DocumentVersion, dto.Remarks),
            cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> ApproveDocumentAsync(
        Guid id,
        Guid documentId,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireLetterApprover();
        var row = await RequireCaseAsync(id, cancellationToken);
        var doc = await RequireLetterDocumentAsync(row, documentId, cancellationToken);
        ExitLetterPublicationRules.EnsureCanApprove(doc.DocumentStatus);
        await EnsureLetterGenerationEligibleAsync(row, cancellationToken);
        await EnsureStoredLetterArtifactAsync(doc, cancellationToken);

        var from = doc.DocumentStatus;
        doc.DocumentStatus = ExitLetterPublicationRules.StatusApproved;
        doc.ModifiedDate = DateTime.UtcNow;
        doc.ModifiedBy = currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
            doc.Remarks = Trim(dto.Remarks, 1000);

        await HistoryAsync(
            row,
            ExitLetterPublicationRules.HistoryApproved,
            from,
            doc.DocumentStatus,
            ExitLetterPublicationRules.FormatAuditRemark(doc.DocumentType, doc.DocumentVersion, dto.Remarks),
            cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> PublishDocumentAsync(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        RequireLetterApprover();
        var row = await RequireCaseAsync(id, cancellationToken);
        var doc = await RequireLetterDocumentAsync(row, documentId, cancellationToken);
        ExitLetterPublicationRules.EnsureCanPublish(doc.DocumentStatus);
        await EnsureLetterGenerationEligibleAsync(row, cancellationToken);
        await EnsureStoredLetterArtifactAsync(doc, cancellationToken);

        var from = doc.DocumentStatus;
        doc.DocumentStatus = ExitLetterPublicationRules.StatusPublished;
        doc.PublishedDate = DateTime.UtcNow;
        doc.ModifiedDate = DateTime.UtcNow;
        doc.ModifiedBy = currentUser.UserId;
        if (row.RelievingLetterGenerated && row.ExperienceLetterGenerated && row.Status == "SettlementInProgress")
            row.Status = "DocumentsReady";

        try
        {
            await HistoryAsync(
                row,
                ExitLetterPublicationRules.HistoryPublished,
                from,
                doc.DocumentStatus,
                ExitLetterPublicationRules.FormatAuditRemark(doc.DocumentType, doc.DocumentVersion),
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ProfileRuleException(
                "The letter was modified by another user. Refresh and try publishing again.");
        }
        catch (DbUpdateException)
        {
            // Do not leave callers thinking publish succeeded if persistence failed.
            throw new ProfileRuleException(
                "Publishing failed to save. The letter was not marked Published.");
        }

        // Best-effort: published letters stay downloadable on My Exit Documents; also email personal inbox when verified.
        await TryAutoSendExitLettersAsync(
            id,
            sendRelieving: string.Equals(doc.DocumentType, ExitLetterGenerationRules.RelievingLetter, StringComparison.OrdinalIgnoreCase),
            sendExperience: string.Equals(doc.DocumentType, ExitLetterGenerationRules.ExperienceLetter, StringComparison.OrdinalIgnoreCase),
            cancellationToken);

        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> VerifyPersonalEmailAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireLetterPublisher();
        var row = await RequireCaseAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(row.PersonalEmail))
            throw new ProfileRuleException("Personal email is required before verification.");
        row.PersonalEmailVerified = true;
        row.PersonalEmailVerifiedAt = DateTime.UtcNow;
        await HistoryAsync(row, "PersonalEmailVerified", row.Status, row.Status, "[personal email verified]", cancellationToken);

        // If letters were already published, deliver copies to the verified personal email.
        await TryAutoSendExitLettersAsync(id, sendRelieving: true, sendExperience: true, cancellationToken);

        return await MapDetailAsync(row, cancellationToken);
    }

    /// <summary>
    /// Emails published relieving/experience letters to the verified personal address without failing the caller
    /// (publish/verify must still succeed so employee portal downloads remain available).
    /// </summary>
    async Task TryAutoSendExitLettersAsync(
        Guid id,
        bool sendRelieving,
        bool sendExperience,
        CancellationToken cancellationToken)
    {
        if (!sendRelieving && !sendExperience) return;

        try
        {
            var companyId = currentUser.CompanyId
                ?? throw new InvalidOperationException("Company context is missing.");
            var row = await db.Offboardings.AsNoTracking()
                .FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == companyId, cancellationToken);
            if (row is null) return;
            if (!row.PersonalEmailVerified || string.IsNullOrWhiteSpace(row.PersonalEmail)) return;
            if (!emailSender.IsConfigured) return;

            await SendExitDocumentsAsync(
                id,
                new SendPeopleExitDocumentsDto
                {
                    SendRelievingLetter = sendRelieving,
                    SendExperienceLetter = sendExperience,
                    ForceResend = false
                },
                cancellationToken);
        }
        catch (ProfileRuleException)
        {
            // Leave letters Published for employee download; HR can retry Send exit documents.
        }
        catch (Exception)
        {
            // Same: do not undo publish/verify when mail delivery fails.
        }
    }

    public async Task<SendPeopleExitDocumentsResultDto> SendExitDocumentsAsync(
        Guid id,
        SendPeopleExitDocumentsDto dto,
        CancellationToken cancellationToken)
    {
        RequireLetterApprover();
        var row = await RequireCaseAsync(id, cancellationToken);
        ExitLetterEmailRules.EnsureRecipientVerified(row.PersonalEmailVerified, row.PersonalEmail);
        ExitLetterEmailRules.EnsureSmtpReady(emailSender.IsConfigured);

        var recipient = row.PersonalEmail!.Trim();
        var selectedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (dto.SendRelievingLetter) selectedTypes.Add(ExitLetterGenerationRules.RelievingLetter);
        if (dto.SendExperienceLetter) selectedTypes.Add(ExitLetterGenerationRules.ExperienceLetter);
        if (selectedTypes.Count == 0)
            throw new ProfileRuleException("Select at least one exit letter to send.");

        // Active (non-revoked) letter rows for the requested types — prefer highest version.
        var candidates = await db.OffboardingDocuments
            .Where(item => item.OffboardingId == row.Id
                           && item.CompanyId == row.CompanyId
                           && item.DocumentStatus != ExitLetterPublicationRules.StatusRevoked
                           && selectedTypes.Contains(item.DocumentType))
            .OrderByDescending(item => item.DocumentVersion)
            .ThenByDescending(item => item.CreatedDate)
            .ToListAsync(cancellationToken);

        var toSend = selectedTypes
            .Select(type => candidates.FirstOrDefault(item =>
                string.Equals(item.DocumentType, type, StringComparison.OrdinalIgnoreCase)))
            .Where(item => item is not null)
            .Cast<OffboardingDocument>()
            .ToList();

        if (toSend.Count == 0)
            throw new ProfileRuleException("No published exit letters are available to send.");

        foreach (var doc in toSend)
            ExitLetterPublicationRules.EnsureLetterDocumentType(doc.DocumentType);

        var employee = await db.Employees.AsNoTracking().FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.CompanyId, cancellationToken);
        var employeeName = $"{employee.FirstName} {employee.LastName}".Trim();
        var companyName = company?.Name ?? "the organisation";
        var lwd = row.LastWorkingDate?.ToString("dd MMM yyyy")
                  ?? row.ProposedLastWorkingDate?.ToString("dd MMM yyyy")
                  ?? "—";

        var results = new List<ExitDocumentSendItemResultDto>();
        var utcNow = DateTime.UtcNow;

        foreach (var doc in toSend)
        {
            var version = doc.DocumentVersion < 1 ? 1 : doc.DocumentVersion;
            var title = ExitLetterGenerationRules.DocumentTitle(doc.DocumentType);

            try
            {
                ExitLetterEmailRules.EnsureSendableDocumentStatus(doc.DocumentStatus);
            }
            catch (ProfileRuleException ex)
            {
                results.Add(new ExitDocumentSendItemResultDto(doc.PublicId, doc.DocumentType, version, ExitLetterEmailRules.OutcomeSkipped, ex.Message));
                continue;
            }

            if (!dto.ForceResend && ExitLetterEmailRules.IsAlreadySent(doc.DocumentStatus, doc.EmailStatus))
            {
                results.Add(new ExitDocumentSendItemResultDto(
                    doc.PublicId,
                    doc.DocumentType,
                    version,
                    ExitLetterEmailRules.OutcomeAlreadySent,
                    "This letter version was already accepted by the mail provider. Use ForceResend to retry."));
                continue;
            }

            if (!dto.ForceResend && ExitLetterEmailRules.IsSendInProgress(doc.EmailStatus, doc.ModifiedDate, utcNow))
            {
                results.Add(new ExitDocumentSendItemResultDto(
                    doc.PublicId,
                    doc.DocumentType,
                    version,
                    ExitLetterEmailRules.OutcomeSkipped,
                    "A send is already in progress for this letter. Wait a moment and retry."));
                continue;
            }

            var stored = await ReadStoredFileAsync(doc.FileStorageId, cancellationToken);
            if (stored is null || stored.Value.Content.Length == 0)
            {
                var msg = "Stored letter artifact is missing or unreadable. Regenerate and republish before sending.";
                await AddEmailLogAsync(row, doc, recipient, title, ExitLetterEmailRules.LogFailed, msg, isResend: dto.ForceResend, cancellationToken);
                doc.EmailStatus = ExitLetterEmailRules.EmailFailed;
                doc.ModifiedDate = DateTime.UtcNow;
                doc.ModifiedBy = currentUser.UserId;
                await db.SaveChangesAsync(cancellationToken);
                results.Add(new ExitDocumentSendItemResultDto(doc.PublicId, doc.DocumentType, version, ExitLetterEmailRules.OutcomeFailed, msg));
                continue;
            }

            // Claim send without holding a DB transaction across SMTP.
            doc.EmailStatus = ExitLetterEmailRules.EmailSending;
            doc.ModifiedDate = DateTime.UtcNow;
            doc.ModifiedBy = currentUser.UserId;
            await db.SaveChangesAsync(cancellationToken);

            var subject = ExitLetterEmailRules.BuildSubject(companyName, row.CaseNumber, title, version);
            var body = ExitLetterEmailRules.BuildBodyHtml(employeeName, companyName, row.CaseNumber, title, version, lwd);
            var attachmentName = string.IsNullOrWhiteSpace(stored.Value.FileName)
                ? $"{doc.DocumentType.ToLowerInvariant()}_v{version}.html"
                : stored.Value.FileName;
            var contentType = string.IsNullOrWhiteSpace(stored.Value.ContentType)
                ? "text/html"
                : stored.Value.ContentType;

            try
            {
                await emailSender.SendAsync(
                    recipient,
                    subject,
                    body,
                    [new EmailAttachment(attachmentName, contentType, stored.Value.Content)],
                    cancellationToken);

                doc.DocumentStatus = ExitLetterPublicationRules.StatusSent;
                doc.EmailStatus = ExitLetterEmailRules.EmailSent;
                doc.SentTo = recipient;
                doc.SentDate = DateTime.UtcNow;
                doc.ModifiedDate = DateTime.UtcNow;
                doc.ModifiedBy = currentUser.UserId;
                await AddEmailLogAsync(
                    row,
                    doc,
                    recipient,
                    subject,
                    ExitLetterEmailRules.LogSent,
                    error: null,
                    isResend: dto.ForceResend,
                    cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                results.Add(new ExitDocumentSendItemResultDto(
                    doc.PublicId,
                    doc.DocumentType,
                    version,
                    ExitLetterEmailRules.OutcomeSent,
                    "Mail provider accepted the message (not confirmation of inbox delivery)."));
            }
            catch (Exception ex)
            {
                var safe = ExitLetterEmailRules.SafeError(ex.Message);
                doc.EmailStatus = ExitLetterEmailRules.EmailFailed;
                // Keep Published if first send failed; keep Sent if resend failed.
                if (!string.Equals(doc.DocumentStatus, ExitLetterPublicationRules.StatusSent, StringComparison.OrdinalIgnoreCase))
                    doc.DocumentStatus = ExitLetterPublicationRules.StatusPublished;
                doc.ModifiedDate = DateTime.UtcNow;
                doc.ModifiedBy = currentUser.UserId;
                await AddEmailLogAsync(row, doc, recipient, subject, ExitLetterEmailRules.LogFailed, safe, dto.ForceResend, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                results.Add(new ExitDocumentSendItemResultDto(
                    doc.PublicId,
                    doc.DocumentType,
                    version,
                    ExitLetterEmailRules.OutcomeFailed,
                    safe));
            }
        }

        var sentCount = results.Count(item => item.Outcome == ExitLetterEmailRules.OutcomeSent);
        var failedCount = results.Count(item => item.Outcome == ExitLetterEmailRules.OutcomeFailed);
        var alreadyCount = results.Count(item => item.Outcome == ExitLetterEmailRules.OutcomeAlreadySent);
        var summary = sentCount > 0
            ? failedCount > 0
                ? $"Accepted {sentCount} letter(s) for delivery to {recipient}; {failedCount} failed."
                : $"Accepted {sentCount} letter(s) for delivery to {recipient}."
            : failedCount > 0
                ? $"Exit document email failed for {recipient}."
                : alreadyCount > 0
                    ? $"No new emails sent. {alreadyCount} letter(s) were already accepted previously."
                    : "No exit letters were emailed.";

        if (sentCount > 0)
        {
            await HistoryAsync(
                row,
                ExitLetterEmailRules.HistorySent,
                row.Status,
                row.Status,
                Trim($"{summary} Types: {string.Join(", ", results.Where(item => item.Outcome == ExitLetterEmailRules.OutcomeSent).Select(item => $"{item.DocumentType} v{item.DocumentVersion}"))}", 1000),
                cancellationToken);
        }
        else if (failedCount > 0 && alreadyCount == 0)
        {
            await HistoryAsync(
                row,
                ExitLetterEmailRules.HistorySendFailed,
                row.Status,
                row.Status,
                Trim(summary, 1000),
                cancellationToken);
            throw new ProfileRuleException(summary);
        }
        else if (sentCount == 0 && failedCount == 0 && alreadyCount == 0)
        {
            throw new ProfileRuleException(
                "No published exit letters were emailed. Publish relieving/experience letters first.");
        }

        var detail = await MapDetailAsync(row, cancellationToken);
        return new SendPeopleExitDocumentsResultDto(detail, recipient, results, summary);
    }

    async Task AddEmailLogAsync(
        OffboardingRow row,
        OffboardingDocument doc,
        string recipient,
        string subject,
        string status,
        string? error,
        bool isResend,
        CancellationToken cancellationToken)
    {
        db.OffboardingDocumentEmailLogs.Add(new OffboardingDocumentEmailLog
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            OffboardingDocumentId = doc.Id,
            DocumentType = doc.DocumentType,
            RecipientEmail = recipient,
            Subject = Trim(subject, 300) ?? doc.DocumentType,
            Status = status,
            ErrorMessage = Trim(error, 2000),
            SentByUserId = currentUser.UserId,
            SentDate = string.Equals(status, ExitLetterEmailRules.LogSent, StringComparison.OrdinalIgnoreCase)
                ? DateTime.UtcNow
                : null,
            IsResend = isResend,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await Task.CompletedTask;
    }

    public async Task<PeopleOffboardingDeactivationReadinessDto> GetDeactivationReadinessAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        RequireDeactivationReadinessViewer();
        var row = await RequireCaseAsync(id, cancellationToken);
        return await BuildDeactivationReadinessAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> DeactivateAccountAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireDeactivateAccountActor();
        var row = await RequireCaseAsync(id, cancellationToken);

        await HistoryAsync(
            row,
            "AccountDeactivationRequested",
            row.Status,
            row.Status,
            dto.Remarks ?? "Account deactivation requested.",
            cancellationToken);

        var readiness = await EvaluateClosureReadinessAsync(row, cancellationToken);
        try
        {
            OffboardingClosureRules.EnsureCanDeactivate(readiness);
        }
        catch (ProfileRuleException)
        {
            await HistoryAsync(
                row,
                "AccountDeactivationFailed",
                row.Status,
                row.Status,
                string.Join(" ", readiness.DeactivationBlockers.Select(item => item.Message)),
                cancellationToken);
            throw;
        }

        // Idempotent: already deactivated (should have been blocked, but guard races).
        if (row.AccountDeactivated)
            return await MapDetailAsync(row, cancellationToken);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var employee = await db.Employees.FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
            // Preserve historical employee row — only disable access.
            employee.IsActive = false;
            employee.ModifiedDate = DateTime.UtcNow;
            employee.ModifiedBy = currentUser.UserId;

            var users = await db.Users
                .Where(item => item.EmployeeId == employee.Id && !item.IsDeleted)
                .ToListAsync(cancellationToken);
            var userIds = users.Select(item => item.Id).ToList();
            foreach (var user in users)
            {
                user.IsActive = false;
                user.ModifiedDate = DateTime.UtcNow;
                user.ModifiedBy = currentUser.UserId;
            }

            await RevokeSessionsAndTokensAsync(userIds, row.Id, cancellationToken);

            row.AccountDeactivated = true;
            row.AccountDeactivatedDate = DateTime.UtcNow;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;

            await HistoryAsync(
                row,
                "EmployeeAccountDeactivated",
                row.Status,
                row.Status,
                $"users={users.Count}; refresh/sessions revoked; " + (Trim(dto.Remarks, 1000) ?? "Account deactivated."),
                cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not ProfileRuleException and not KeyNotFoundException)
        {
            await tx.RollbackAsync(cancellationToken);
            await HistoryAsync(
                row,
                "AccountDeactivationFailed",
                row.Status,
                row.Status,
                "Account deactivation failed; case left unchanged. Retry after investigating access services.",
                cancellationToken);
            throw new ProfileRuleException(
                "Account deactivation failed. The offboarding case was not marked completed. Retry when ready.");
        }

        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleOffboardingDetailDto> CompleteAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireCompleteOffboardingActor();
        var row = await RequireCaseAsync(id, cancellationToken);

        if (string.Equals(row.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            return await MapDetailAsync(row, cancellationToken);

        var readiness = await EvaluateClosureReadinessAsync(row, cancellationToken);
        OffboardingClosureRules.EnsureCanComplete(readiness);

        var employee = await db.Employees.FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
        employee.EmploymentStatus = PeopleOffboardingRules.EmploymentStatusOnExit(row.SeparationType);
        employee.TerminationDate = row.LastWorkingDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        employee.IsActive = false;
        // Do not reactivate if deactivation already succeeded; keep historical data intact.
        row.CompletedDate = DateTime.UtcNow;
        row.RehireEligible = true;

        var settlement = await db.FullAndFinalSettlements.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .Select(item => item.Status)
            .FirstOrDefaultAsync(cancellationToken);

        var detail = await TransitionAsync(
            id,
            PeopleOffboardingRules.OpenStatuses,
            "Completed",
            "OffboardingCompleted",
            dto.Remarks
            ?? $"Closed. settlement={settlement ?? "n/a"}; accountDeactivated={row.AccountDeactivated}; deactivatedAt={row.AccountDeactivatedDate:o}",
            cancellationToken,
            requireEditor: true);

        return detail;
    }

    public Task<PeopleOffboardingDetailDto> ReopenAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
        => TransitionAsync(id, ["Completed", "Cancelled", "Rejected", "Withdrawn"], "ExitInProgress", "Reopened", dto.Remarks, cancellationToken, requireEditor: true);

    public async Task<PeopleOffboardingExceptionDto> CreateExceptionAsync(Guid id, CreatePeopleOffboardingExceptionDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        var row = await RequireCaseAsync(id, cancellationToken);
        var category = string.IsNullOrWhiteSpace(dto.Category) ? "Clearance" : dto.Category.Trim();
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new ProfileRuleException("Exception reason is required.");
        var entity = new OffboardingException
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Category = category,
            Severity = string.IsNullOrWhiteSpace(dto.Severity) ? "High" : dto.Severity.Trim(),
            Reason = Trim(dto.Reason, 2000) ?? "Open clearance exception.",
            Status = "OPEN",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.OffboardingExceptions.Add(entity);
        var historyAction = category.StartsWith("Asset", StringComparison.OrdinalIgnoreCase)
            ? "AssetExceptionRaised"
            : "OffboardingExceptionRequested";
        await HistoryAsync(row, historyAction, row.Status, row.Status, $"{category}: {entity.Reason}", cancellationToken);
        return new PeopleOffboardingExceptionDto(entity.PublicId, entity.Category, entity.Severity, entity.Reason, entity.Status, entity.Resolution);
    }

    public async Task<PeopleOffboardingExceptionDto> ResolveExceptionAsync(Guid exceptionId, ResolvePeopleOffboardingExceptionDto dto, CancellationToken cancellationToken)
    {
        var entity = await db.OffboardingExceptions.FirstOrDefaultAsync(row => row.PublicId == exceptionId, cancellationToken)
            ?? throw new KeyNotFoundException("Exception was not found.");
        EnsureEmployeeCompanyAccess(entity.CompanyId);
        RequireExceptionApprover(entity.Category);
        if (entity.CreatedBy is long requestedBy
            && requestedBy == currentUser.UserId
            && !currentUser.IsSystemAdmin
            && OffboardingClosureRules.IsPrivilegedExceptionCategory(entity.Category))
        {
            throw new ProfileRuleException(
                "Separation of duties: the user who requested a privileged exception cannot approve it.");
        }

        if (string.Equals(entity.Status, "RESOLVED", StringComparison.OrdinalIgnoreCase))
            return new PeopleOffboardingExceptionDto(entity.PublicId, entity.Category, entity.Severity, entity.Reason, entity.Status, entity.Resolution);

        if (string.IsNullOrWhiteSpace(dto.Resolution))
            throw new ProfileRuleException("Resolution remarks are required to approve an exception.");

        entity.Status = "RESOLVED";
        entity.Resolution = Trim(dto.Resolution, 2000);
        entity.ResolvedByUserId = currentUser.UserId;
        entity.ResolvedDate = DateTime.UtcNow;

        var ofb = await db.Offboardings.FirstOrDefaultAsync(row => row.Id == entity.OffboardingId, cancellationToken);
        if (ofb is not null)
        {
            EnsureSettlementCompanyAccess(ofb);
            var historyAction = entity.Category.StartsWith("Asset", StringComparison.OrdinalIgnoreCase)
                ? "AssetExceptionResolved"
                : "OffboardingExceptionApproved";
            await HistoryAsync(ofb, historyAction, ofb.Status, ofb.Status, entity.Resolution ?? "Exception approved.", cancellationToken);
        }
        else
            await db.SaveChangesAsync(cancellationToken);

        return new PeopleOffboardingExceptionDto(entity.PublicId, entity.Category, entity.Severity, entity.Reason, entity.Status, entity.Resolution);
    }

    async Task<PeopleOffboardingDetailDto> TransitionAsync(
        Guid id,
        IReadOnlyCollection<string> from,
        string to,
        string action,
        string? remarks,
        CancellationToken cancellationToken,
        Action<OffboardingRow, DateTime>? mutate = null,
        bool requireApprover = false,
        bool requireEditor = false,
        bool requireManagerActor = false)
    {
        if (requireApprover) RequireOffboardingApprover();
        else if (requireEditor) RequireDeskEditor();
        else if (!requireManagerActor) RequireDeskEditor();

        var row = await RequireCaseAsync(id, cancellationToken);
        if (requireManagerActor)
            await EnsureManagerOrDeskApproverAsync(row, cancellationToken);

        if (!from.Contains(row.Status))
            throw new ProfileRuleException($"This action is not available while the case is {row.Status}.");
        var previous = row.Status;
        mutate?.Invoke(row, DateTime.UtcNow);
        if (action != "Hold")
            row.Status = to;
        else
        {
            row.PreviousStatus = previous;
            row.Status = to;
        }
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, action, previous, row.Status, remarks, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    void RequireDeskViewer()
    {
        if (currentUser.IsSystemAdmin) return;
        if (OffboardingAuthorizationRules.HasDeskViewPermission(currentUser.Permissions)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsFinanceRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to view the offboarding desk.");
    }

    void RequireDeskCreator()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.Create)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit))
            return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to create offboarding cases.");
    }

    void RequireDeskEditor()
    {
        if (currentUser.IsSystemAdmin) return;
        if (OffboardingAuthorizationRules.HasDeskEditPermission(currentUser.Permissions)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to modify offboarding cases.");
    }

    void RequireFeedbackManager()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.ManageFeedback)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve))
            return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to manage exit feedback.");
    }

    void RequireOffboardingApprover()
    {
        if (currentUser.IsSystemAdmin) return;
        if (OffboardingAuthorizationRules.HasDeskApprovePermission(currentUser.Permissions)) return;
        // Legacy: HR / Super Admin role strings only — Manager uses requireManagerActor + reporting line.
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to approve or reject offboarding cases.");
    }

    async Task EnsureCanViewCaseAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin) return;
        if (OffboardingAuthorizationRules.HasDeskViewPermission(currentUser.Permissions)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsFinanceRoleFallback)) return;
        if (await IsReportingManagerOfCaseAsync(row, cancellationToken)) return;
        throw new ProfileRuleException("You are not authorized to view this offboarding case.");
    }

    async Task EnsureManagerOrDeskApproverAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin) return;
        if (OffboardingAuthorizationRules.HasDeskApprovePermission(currentUser.Permissions)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        if (await IsReportingManagerOfCaseAsync(row, cancellationToken)) return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsManagerRoleFallback)
            && await IsReportingManagerOfCaseAsync(row, cancellationToken))
            return;
        throw new ProfileRuleException("You are not authorized to act as manager on this offboarding case.");
    }

    async Task<bool> IsReportingManagerOfCaseAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var viewerEmployeeId = await db.Users.AsNoTracking()
            .Where(user => user.Id == currentUser.UserId && !user.IsDeleted)
            .Select(user => user.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
        var managers = await db.Employees.AsNoTracking()
            .Where(employee => employee.Id == row.EmployeeId)
            .Select(employee => new { employee.ReportingManagerId, employee.SecondaryManagerId })
            .FirstOrDefaultAsync(cancellationToken);
        return managers is not null
               && OffboardingAuthorizationRules.IsReportingManagerOf(
                   viewerEmployeeId,
                   managers.ReportingManagerId,
                   managers.SecondaryManagerId);
    }

    void RequireSettlementViewer()
    {
        if (CanViewSettlement()) return;
        throw new ProfileRuleException("You are not authorized to view settlements.");
    }

    void RequireSettlementEditor()
    {
        if (CanEditSettlement()) return;
        throw new ProfileRuleException("You are not authorized to edit settlements.");
    }

    void RequireSettlementApprover()
    {
        if (CanApproveSettlement()) return;
        throw new ProfileRuleException("You are not authorized to approve or reject settlements.");
    }

    void RequireSettlementPaymentRecorder()
    {
        if (CanRecordSettlementPayment()) return;
        throw new ProfileRuleException("You are not authorized to record settlement payment.");
    }

    bool CanViewSettlement() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.View)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
        || currentUser.Permissions.Contains(Permissions.Offboarding.ManageSettlement)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
        || currentUser.Permissions.Contains(Permissions.Offboarding.RecordPayment)
        || currentUser.Permissions.Contains(Permissions.Payroll.View)
        || currentUser.Permissions.Contains(Permissions.Payroll.Approve)
        || currentUser.Roles.Any(IsSettlementHrRole)
        || currentUser.Roles.Any(IsSettlementFinanceRole);

    /// <summary>
    /// Settlement edit/submit: ManageSettlement / Edit / Create or HR role.
    /// Offboarding.Approve alone does not grant settlement edit (Finance approve is separate).
    /// </summary>
    bool CanEditSettlement() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.ManageSettlement)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Create)
        || currentUser.Roles.Any(IsSettlementHrRole);

    /// <summary>
    /// Finance approval, or HR / Super Admin when Finance login is not available (desk operators).
    /// </summary>
    bool CanApproveSettlement() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
        || currentUser.Permissions.Contains(Permissions.Payroll.Approve)
        || currentUser.Roles.Any(IsSettlementFinanceRole)
        || currentUser.Roles.Any(IsSettlementHrRole);

    /// <summary>
    /// Payment recording: RecordPayment / Payroll.Approve / Finance / Super Admin / system admin.
    /// HR Admin may also record when no dedicated Finance login is provisioned (status remains visible to all viewers).
    /// </summary>
    bool CanRecordSettlementPayment() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.RecordPayment)
        || currentUser.Permissions.Contains(Permissions.Payroll.Approve)
        || currentUser.Roles.Any(IsSettlementFinanceRole)
        || currentUser.Roles.Any(IsSettlementHrRole);

    bool CanViewDeactivationReadiness() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.ViewDeactivationReadiness)
        || currentUser.Permissions.Contains(Permissions.Offboarding.View)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
        || currentUser.Permissions.Contains(Permissions.Offboarding.DeactivateAccount)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Complete)
        || currentUser.Roles.Any(IsSettlementHrRole)
        || currentUser.Roles.Any(IsSettlementFinanceRole);

    /// <summary>Deactivation requires dedicated permission or HR/SuperAdmin — not Offboarding.Approve alone.</summary>
    bool CanDeactivateEmployeeAccount() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.DeactivateAccount)
        || currentUser.Roles.Any(IsSettlementHrRole);

    bool CanCompleteOffboardingCase() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.Complete)
        || currentUser.Roles.Any(IsSettlementHrRole);

    bool CanApproveOffboardingException() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.ApproveException)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
        || currentUser.Roles.Any(IsSettlementFinanceRole)
        || currentUser.Roles.Any(IsSettlementHrRole);

    /// <summary>
    /// Settlement / account-deactivation waivers: ApproveException, Finance/Payroll, or SuperAdmin —
    /// not Offboarding.Approve alone.
    /// </summary>
    bool CanApprovePrivilegedOffboardingException() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.ApproveException)
        || currentUser.Roles.Any(IsSettlementFinanceRole)
        || currentUser.Roles.Any(role => role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase));

    void RequireDeactivationReadinessViewer()
    {
        if (CanViewDeactivationReadiness()) return;
        throw new ProfileRuleException("You are not authorized to view deactivation readiness.");
    }

    void RequireDeactivateAccountActor()
    {
        if (CanDeactivateEmployeeAccount()) return;
        throw new ProfileRuleException("You are not authorized to deactivate employee accounts.");
    }

    void RequireCompleteOffboardingActor()
    {
        if (CanCompleteOffboardingCase()) return;
        throw new ProfileRuleException("You are not authorized to complete offboarding cases.");
    }

    void RequireExceptionApprover(string? category)
    {
        if (!OffboardingClosureRules.IsPrivilegedExceptionCategory(category))
        {
            if (CanApproveOffboardingException() || CanEditSettlement()) return;
            throw new ProfileRuleException("You are not authorized to resolve this exception.");
        }

        if (CanApprovePrivilegedOffboardingException()) return;
        throw new ProfileRuleException(
            "Privileged offboarding exceptions require Offboarding.ApproveException or a Finance role. Offboarding.Approve alone cannot waive settlement or deactivation blockers.");
    }

    static bool IsSettlementHrRole(string role) =>
        role.Contains("HR", StringComparison.OrdinalIgnoreCase)
        || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase);

    static bool IsSettlementFinanceRole(string role) =>
        role.Contains("FINANCE", StringComparison.OrdinalIgnoreCase)
        || role.Contains("PAYROLL", StringComparison.OrdinalIgnoreCase)
        || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase);

    async Task RevokeSessionsAndTokensAsync(IReadOnlyList<long> userIds, long offboardingId, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            var portalOnly = await db.OffboardingAccessTokens
                .Where(item => item.OffboardingId == offboardingId && item.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var token in portalOnly)
                token.RevokedAt = DateTime.UtcNow;
            return;
        }

        var refreshTokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(item => userIds.Contains(item.UserId) && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var refresh in refreshTokens)
            refresh.RevokedAt = DateTime.UtcNow;

        var sessions = await db.UserSessions
            .Where(item => userIds.Contains(item.UserId) && item.EndedAt == null)
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var session in sessions)
        {
            session.EndedAt = now;
            session.EndReason = "OffboardingDeactivation";
        }

        var portalTokens = await db.OffboardingAccessTokens
            .Where(item => item.OffboardingId == offboardingId && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in portalTokens)
            token.RevokedAt = now;
    }

    async Task<(OffboardingClosureRules.ClosureSnapshot Snapshot, OffboardingClosureRules.ClosureReadiness Readiness)>
        LoadClosureEvaluationAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var settlementStatus = await db.FullAndFinalSettlements.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .Select(item => item.Status)
            .FirstOrDefaultAsync(cancellationToken);

        var openAssets = await db.AssetAllocations.AsNoTracking()
            .CountAsync(item => item.EmployeeId == row.EmployeeId && item.IsCurrent, cancellationToken);

        var openExceptions = await db.OffboardingExceptions.AsNoTracking()
            .CountAsync(item => item.OffboardingId == row.Id
                                && !item.IsDeleted
                                && (item.Status == "OPEN" || item.Status == "IN_PROGRESS"),
                cancellationToken);

        var resolvedExceptions = await db.OffboardingExceptions.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id
                           && !item.IsDeleted
                           && item.Status == "RESOLVED")
            .Select(item => item.Category)
            .ToListAsync(cancellationToken);

        var handover = await db.WorkHandovers.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id)
            .Select(item => item.HandoverStatus)
            .FirstOrDefaultAsync(cancellationToken);

        var interview = await db.ExitInterviews.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id)
            .Select(item => new { item.Status, item.FeedbackFormVersionId, item.FeedbackAssignmentStatus })
            .FirstOrDefaultAsync(cancellationToken);

        var docs = await db.OffboardingDocuments.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .Select(item => new LetterFlag(item.OffboardingId, item.DocumentType, item.DocumentStatus, item.EmailStatus))
            .ToListAsync(cancellationToken);

        var interviewDone = interview is not null
                            && string.Equals(interview.Status, "Completed", StringComparison.OrdinalIgnoreCase);
        var formAssigned = interview?.FeedbackFormVersionId is not null;
        var formFinalized = string.Equals(
            interview?.FeedbackAssignmentStatus,
            ExitFeedbackResponseRules.StatusFinalized,
            StringComparison.OrdinalIgnoreCase);

        var snapshot = new OffboardingClosureRules.ClosureSnapshot(
            row.Status,
            row.LastWorkingDate,
            handover ?? "NotStarted",
            openAssets,
            openExceptions,
            interviewDone,
            formAssigned,
            formFinalized,
            settlementStatus,
            row.RelievingLetterGenerated,
            row.ExperienceLetterGenerated,
            LetterReady(docs, "RELIEVING_LETTER") && LetterReady(docs, "EXPERIENCE_LETTER"),
            row.PersonalEmailVerified,
            LetterSent(docs, "RELIEVING_LETTER") && LetterSent(docs, "EXPERIENCE_LETTER"),
            row.AccountDeactivated,
            resolvedExceptions.Any(item =>
                string.Equals(item, OffboardingClosureRules.ExceptionSettlement, StringComparison.OrdinalIgnoreCase)),
            resolvedExceptions.Any(item =>
                string.Equals(item, OffboardingClosureRules.ExceptionAsset, StringComparison.OrdinalIgnoreCase)
                || item.StartsWith("Asset", StringComparison.OrdinalIgnoreCase)),
            resolvedExceptions.Any(item =>
                string.Equals(item, OffboardingClosureRules.ExceptionAccountDeactivation, StringComparison.OrdinalIgnoreCase)));

        return (snapshot, OffboardingClosureRules.Evaluate(snapshot));
    }

    async Task<OffboardingClosureRules.ClosureReadiness> EvaluateClosureReadinessAsync(
        OffboardingRow row,
        CancellationToken cancellationToken)
    {
        var (_, readiness) = await LoadClosureEvaluationAsync(row, cancellationToken);
        return readiness;
    }

    async Task<PeopleOffboardingDeactivationReadinessDto> BuildDeactivationReadinessAsync(
        OffboardingRow row,
        CancellationToken cancellationToken)
    {
        var (snapshot, readiness) = await LoadClosureEvaluationAsync(row, cancellationToken);
        var employee = await db.Employees.AsNoTracking()
            .Where(item => item.Id == row.EmployeeId)
            .Select(item => new { item.PublicId, item.FirstName, item.LastName, item.EmployeeCode, item.IsActive })
            .FirstAsync(cancellationToken);
        var users = await db.Users.AsNoTracking()
            .Where(item => item.EmployeeId == row.EmployeeId && !item.IsDeleted)
            .Select(item => item.IsActive)
            .ToListAsync(cancellationToken);
        var approved = await db.OffboardingExceptions.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted && item.Status == "RESOLVED")
            .OrderByDescending(item => item.ResolvedDate)
            .Select(item => new PeopleOffboardingClosureExceptionDto(
                item.PublicId,
                item.Category,
                item.Status,
                item.Reason,
                item.Resolution,
                item.ResolvedDate))
            .ToListAsync(cancellationToken);

        return new PeopleOffboardingDeactivationReadinessDto(
            row.PublicId,
            employee.PublicId,
            $"{employee.FirstName} {employee.LastName}".Trim(),
            employee.EmployeeCode,
            row.Status,
            employee.IsActive,
            users.Any(active => active),
            users.Count,
            snapshot.ConfirmedLwd,
            snapshot.SettlementStatus,
            readiness.SettlementSatisfied,
            snapshot.HandoverStatus,
            snapshot.OpenAssetCount,
            readiness.AssetsSatisfied,
            snapshot.InterviewCompleted,
            snapshot.FeedbackFormAssigned,
            snapshot.FeedbackFinalized,
            readiness.FeedbackSatisfied,
            snapshot.RelievingGenerated,
            snapshot.ExperienceGenerated,
            snapshot.LettersPublished,
            snapshot.PersonalEmailVerified,
            snapshot.LettersSent,
            snapshot.AccountDeactivated,
            row.AccountDeactivatedDate,
            readiness.AccountDeactivationSatisfied,
            readiness.CanDeactivate,
            readiness.CanComplete,
            readiness.DeactivationBlockers.Select(item => new PeopleOffboardingClosureBlockerDto(item.Code, item.Message)).ToList(),
            readiness.CompletionBlockers.Select(item => new PeopleOffboardingClosureBlockerDto(item.Code, item.Message)).ToList(),
            approved,
            "Refresh tokens and user sessions are revoked on deactivation. Short-lived access JWTs remain valid until expiry (no Redis JWT denylist in this architecture).");
    }

    async Task<OffboardingRow> RequireSettlementCaseAsync(Guid id, CancellationToken cancellationToken)
        => await RequireCaseAsync(id, cancellationToken);

    async Task<OffboardingRow> RequireCaseAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireAsync(id, cancellationToken);
        EnsureSettlementCompanyAccess(row);
        return row;
    }

    void EnsureSettlementCompanyAccess(OffboardingRow row) => EnsureEmployeeCompanyAccess(row.CompanyId);

    void EnsureEmployeeCompanyAccess(long companyId)
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.CompanyId is long authenticatedCompanyId && authenticatedCompanyId != companyId)
            throw new KeyNotFoundException("Offboarding case was not found.");
    }

    static string RequireDecisionRemarks(string? remarks)
    {
        var text = Trim(remarks, 1000);
        if (string.IsNullOrWhiteSpace(text))
            throw new ProfileRuleException("Remarks are required.");
        return text;
    }

    async Task<OffboardingRow> RequireAsync(Guid id, CancellationToken cancellationToken)
        => await db.Offboardings.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
           ?? throw new KeyNotFoundException("Offboarding case was not found.");

    async Task HistoryAsync(OffboardingRow row, string action, string? from, string? to, string? remarks, CancellationToken cancellationToken)
    {
        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Remarks = Trim(OffboardingAuthorizationRules.SanitizeHistoryRemarks(remarks), 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<int> NoticeDaysAsync(string type, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId;
        var policy = await db.OffboardingNoticePolicies.AsNoTracking()
            .Where(row => row.SeparationType == type && row.IsActive && !row.IsDeleted
                          && (companyId == null || row.CompanyId == companyId))
            .Select(row => (int?)row.NoticeDays)
            .FirstOrDefaultAsync(cancellationToken);
        return policy ?? PeopleOffboardingRules.DefaultNoticeDays(type);
    }

    async Task<WorkHandover> EnsureHandoverAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var handover = await db.WorkHandovers.FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        if (handover is not null) return handover;
        handover = new WorkHandover
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Status = "NotStarted",
            HandoverStatus = "NotStarted",
            ClientTransferStatus = "Pending",
            InitiatedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.WorkHandovers.Add(handover);
        await db.SaveChangesAsync(cancellationToken);
        return handover;
    }

    async Task<WorkHandover> RequireHandoverAsync(OffboardingRow row, CancellationToken cancellationToken)
        => await db.WorkHandovers.FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken)
           ?? throw new ProfileRuleException("Start the exit process before recording handover.");

    async Task EnsureClearanceAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        if (await db.ClearanceTasks.AnyAsync(item => item.OffboardingId == row.Id, cancellationToken))
            return;
        string[] tasks = ["IT access revoked", "Finance dues cleared", "HR file closed", "Assets returned"];
        foreach (var name in tasks)
        {
            db.ClearanceTasks.Add(new ClearanceTask
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                TaskType = "Clearance",
                TaskCode = name.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant()[..Math.Min(20, name.Replace(" ", "", StringComparison.Ordinal).Length)],
                Name = name,
                Status = "PENDING",
                IsMandatory = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task UpsertLetterAsync(OffboardingRow row, string type, bool newVersion, CancellationToken cancellationToken)
    {
        var existing = await db.OffboardingDocuments
            .Where(item => item.OffboardingId == row.Id
                           && item.CompanyId == row.CompanyId
                           && item.DocumentType == type
                           && item.DocumentStatus != ExitLetterPublicationRules.StatusRevoked)
            .OrderByDescending(item => item.DocumentVersion)
            .ThenByDescending(item => item.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);

        // Immutable published/sent content: require an explicit new version.
        if (existing is not null
            && !newVersion
            && ExitLetterPublicationRules.ImmutableStatuses.Contains(existing.DocumentStatus, StringComparer.OrdinalIgnoreCase))
            return;

        string html;
        FileStorage file;
        try
        {
            html = await BuildLetterHtmlAsync(row, type, cancellationToken);
            if (string.IsNullOrWhiteSpace(html))
                throw new ProfileRuleException("Letter generation produced empty content.");
            file = await StoreHtmlAsync(row, $"{type.ToLowerInvariant()}.html", html, cancellationToken);
            if (file.FileSizeBytes <= 0)
                throw new ProfileRuleException("Letter storage failed: empty file artifact.");
        }
        catch (ProfileRuleException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ProfileRuleException($"Letter storage failed: {ex.Message}");
        }

        // Regenerate draft / pending / approved in place — does not touch revoked published file refs.
        if (existing is not null && !newVersion)
        {
            existing.FileStorageId = file.Id;
            existing.DocumentStatus = ExitLetterPublicationRules.StatusUploaded;
            existing.EmailStatus = "PENDING";
            existing.PublishedDate = null;
            existing.UploadedByUserId = currentUser.UserId;
            existing.UploadedDate = DateTime.UtcNow;
            existing.ModifiedDate = DateTime.UtcNow;
            existing.ModifiedBy = currentUser.UserId;
            if (existing.DocumentVersion < 1)
                existing.DocumentVersion = 1;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var maxVersion = await db.OffboardingDocuments
            .Where(item => item.OffboardingId == row.Id
                           && item.CompanyId == row.CompanyId
                           && item.DocumentType == type)
            .Select(item => (int?)item.DocumentVersion)
            .MaxAsync(cancellationToken);
        var nextVersion = ExitLetterPublicationRules.NextVersion(maxVersion);
        ExitLetterPublicationRules.EnsurePositiveVersion(nextVersion);

        // Revoke every active version so only the new draft is active (unique filtered index).
        var actives = await db.OffboardingDocuments
            .Where(item => item.OffboardingId == row.Id
                           && item.CompanyId == row.CompanyId
                           && item.DocumentType == type
                           && item.DocumentStatus != ExitLetterPublicationRules.StatusRevoked)
            .ToListAsync(cancellationToken);
        foreach (var prior in actives)
        {
            var priorStatus = prior.DocumentStatus;
            prior.DocumentStatus = ExitLetterPublicationRules.StatusRevoked;
            prior.ModifiedDate = DateTime.UtcNow;
            prior.ModifiedBy = currentUser.UserId;
            prior.Remarks = Trim(
                $"Replaced by v{nextVersion}. Prior status={priorStatus}.",
                1000);
            // Do not clear FileStorageId — published/sent HTML remains for audit.
        }

        db.OffboardingDocuments.Add(new OffboardingDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            DocumentType = type,
            FileStorageId = file.Id,
            DocumentVersion = nextVersion,
            DocumentStatus = ExitLetterPublicationRules.StatusUploaded,
            EmailStatus = "PENDING",
            UploadedByUserId = currentUser.UserId,
            UploadedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ProfileRuleException(
                "Could not create a new letter version (possible concurrent request). Refresh and try again.");
        }

        if (actives.Count > 0)
        {
            await HistoryAsync(
                row,
                ExitLetterPublicationRules.HistoryVersionReplaced,
                row.Status,
                row.Status,
                ExitLetterPublicationRules.FormatAuditRemark(type, nextVersion, $"Replaced {actives.Count} prior active version(s)."),
                cancellationToken);
        }
    }

    async Task<OffboardingDocument> RequireLetterDocumentAsync(
        OffboardingRow row,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var doc = await db.OffboardingDocuments.FirstOrDefaultAsync(
                item => item.PublicId == documentId
                        && item.OffboardingId == row.Id
                        && item.CompanyId == row.CompanyId,
                cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");
        ExitLetterGenerationRules.EnsureDocumentBelongsToCase(doc.CompanyId, row.CompanyId, doc.OffboardingId, row.Id);
        ExitLetterPublicationRules.EnsureNotRevoked(doc.DocumentStatus);
        ExitLetterPublicationRules.EnsureLetterDocumentType(doc.DocumentType);
        ExitLetterPublicationRules.EnsurePositiveVersion(doc.DocumentVersion < 1 ? 1 : doc.DocumentVersion);
        if (doc.DocumentVersion < 1)
            doc.DocumentVersion = 1;
        return doc;
    }

    async Task EnsureStoredLetterArtifactAsync(OffboardingDocument doc, CancellationToken cancellationToken)
    {
        var html = await ReadStoredHtmlAsync(doc.FileStorageId, cancellationToken);
        ExitLetterPublicationRules.EnsureArtifactReadable(html);
    }

    void RequireLetterPublisher()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.GenerateLetter)
            || currentUser.Permissions.Contains(Permissions.Offboarding.ApproveLetter)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve))
            return;
        // Legacy: HR / Super Admin role strings until GenerateLetter is seeded for all HR roles.
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to generate or preview exit letters.");
    }

    void RequireLetterApprover()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.ApproveLetter)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit))
            return;
        if (currentUser.Roles.Any(OffboardingAuthorizationRules.IsHrRoleFallback)) return;
        throw new ProfileRuleException("You are not authorized to approve or publish exit letters.");
    }

    async Task EnsureLetterGenerationEligibleAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        // Desk policy: after HR approval + confirmed LWD + feedback finalized (when assigned),
        // HR may generate relieving/experience letters without waiting on handover/assets/settlement.
        ExitLetterGenerationRules.EnsureCaseEligible(row.Status, row.LastWorkingDate);

        var openExceptions = await db.OffboardingExceptions.AsNoTracking()
            .CountAsync(
                item => item.OffboardingId == row.Id
                        && (item.Status == "OPEN" || item.Status == "IN_PROGRESS"),
                cancellationToken);
        ExitLetterGenerationRules.EnsureNoOpenExceptions(openExceptions);

        var feedback = await db.ExitInterviews.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id)
            .Select(item => new { item.FeedbackFormVersionId, item.FeedbackAssignmentStatus })
            .FirstOrDefaultAsync(cancellationToken);
        ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(
            feedback?.FeedbackFormVersionId,
            feedback?.FeedbackAssignmentStatus);
    }

    async Task<List<PeopleOffboardingListDto>> FilterLettersDeskAsync(
        IReadOnlyList<PeopleOffboardingListDto> mapped,
        CancellationToken cancellationToken)
    {
        if (mapped.Count == 0) return mapped.ToList();

        var publicIds = mapped.Select(item => item.Id).ToList();
        var cases = await db.Offboardings.AsNoTracking()
            .Where(item => publicIds.Contains(item.PublicId))
            .Select(item => new { item.Id, item.PublicId })
            .ToListAsync(cancellationToken);
        var byPublic = cases.ToDictionary(item => item.PublicId, item => item.Id);
        var ofbIds = cases.Select(item => item.Id).ToList();
        var feedbackRows = await db.ExitInterviews.AsNoTracking()
            .Where(item => ofbIds.Contains(item.OffboardingId))
            .Select(item => new
            {
                item.OffboardingId,
                item.FeedbackFormVersionId,
                item.FeedbackAssignmentStatus
            })
            .ToListAsync(cancellationToken);
        var letterDocs = await db.OffboardingDocuments.AsNoTracking()
            .Where(item => ofbIds.Contains(item.OffboardingId)
                           && (item.DocumentType == ExitLetterGenerationRules.RelievingLetter
                               || item.DocumentType == ExitLetterGenerationRules.ExperienceLetter)
                           && !item.IsDeleted)
            .Select(item => new LetterFlag(item.OffboardingId, item.DocumentType, item.DocumentStatus, item.EmailStatus))
            .ToListAsync(cancellationToken);

        return mapped.Where(item =>
        {
            if (!byPublic.TryGetValue(item.Id, out var offboardingId))
                return false;

            var feedback = feedbackRows.FirstOrDefault(row => row.OffboardingId == offboardingId);
            var feedbackReady = feedback?.FeedbackFormVersionId is not null
                ? string.Equals(
                    feedback.FeedbackAssignmentStatus,
                    ExitFeedbackResponseRules.StatusFinalized,
                    StringComparison.OrdinalIgnoreCase)
                : item.ExitInterviewCompleted;
            if (!feedbackReady)
                return false;

            // Visible until both letters exist, are published, and emailed — independent of handover/asset next-step.
            if (!item.RelievingLetterGenerated || !item.ExperienceLetterGenerated)
                return true;
            var docs = letterDocs.Where(doc => doc.OffboardingId == offboardingId).ToList();
            var published = LetterReady(docs, ExitLetterGenerationRules.RelievingLetter)
                            && LetterReady(docs, ExitLetterGenerationRules.ExperienceLetter);
            var sent = LetterSent(docs, ExitLetterGenerationRules.RelievingLetter)
                       && LetterSent(docs, ExitLetterGenerationRules.ExperienceLetter);
            return !published || !sent;
        }).ToList();
    }

    async Task<FileStorage> DummyFileAsync(OffboardingRow row, string fileName, CancellationToken cancellationToken)
    {
        var file = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            StorageMode = "Local",
            ObjectKey = $"virtual/offboarding/{row.PublicId:N}/{fileName}",
            FileName = fileName,
            ContentType = "text/html",
            FileSizeBytes = 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.FileStorages.Add(file);
        await db.SaveChangesAsync(cancellationToken);
        return file;
    }

    async Task<IReadOnlyList<PeopleOffboardingListDto>> MapListAsync(List<OffboardingRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var ids = rows.Select(row => row.Id).ToList();
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var people = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.FirstName, row.LastName, row.EmployeeCode, row.DepartmentId, row.DesignationId })
            .ToListAsync(cancellationToken);
        var deptIds = people.Where(row => row.DepartmentId.HasValue).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var desigIds = people.Where(row => row.DesignationId.HasValue).Select(row => row.DesignationId!.Value).Distinct().ToList();
        var depts = await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken);
        var desigs = await db.Designations.AsNoTracking().Where(row => desigIds.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken);
        var assets = await db.AssetAllocations.AsNoTracking()
            .Where(row => employeeIds.Contains(row.EmployeeId) && row.IsCurrent)
            .GroupBy(row => row.EmployeeId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var exceptions = await db.OffboardingExceptions.AsNoTracking()
            .Where(row => ids.Contains(row.OffboardingId) && (row.Status == "OPEN" || row.Status == "IN_PROGRESS"))
            .GroupBy(row => row.OffboardingId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var interviews = await db.ExitInterviews.AsNoTracking()
            .Where(row => ids.Contains(row.OffboardingId) && row.Status == "Completed")
            .Select(row => row.OffboardingId)
            .ToListAsync(cancellationToken);
        var handovers = await db.WorkHandovers.AsNoTracking()
            .Where(row => ids.Contains(row.OffboardingId))
            .Select(row => new { row.OffboardingId, row.HandoverStatus, row.ClientTransferStatus })
            .ToListAsync(cancellationToken);
        var settlements = await db.FullAndFinalSettlements.AsNoTracking()
            .Where(row => ids.Contains(row.OffboardingId))
            .Select(row => new { row.OffboardingId, row.Status })
            .ToListAsync(cancellationToken);
        var docs = await db.OffboardingDocuments.AsNoTracking()
            .Where(row => ids.Contains(row.OffboardingId))
            .Select(row => new LetterFlag(row.OffboardingId, row.DocumentType, row.DocumentStatus, row.EmailStatus))
            .ToListAsync(cancellationToken);

        var peopleMap = people.ToDictionary(row => row.Id);
        var deptMap = depts.ToDictionary(row => row.Id, row => row.Name);
        var desigMap = desigs.ToDictionary(row => row.Id, row => row.Name);
        var assetMap = assets.ToDictionary(row => row.Key, row => row.Count);
        var exMap = exceptions.ToDictionary(row => row.Key, row => row.Count);
        var interviewSet = interviews.ToHashSet();
        var handoverMap = handovers.ToDictionary(row => row.OffboardingId);
        var settlementMap = settlements.ToDictionary(row => row.OffboardingId, row => row.Status);

        return rows.Select(row =>
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            handoverMap.TryGetValue(row.Id, out var handover);
            var caseDocs = docs.Where(item => item.OffboardingId == row.Id).ToList();
            var ff = settlementMap.GetValueOrDefault(row.Id)
                     ?? (caseDocs.Any(item => item.Type == "FINAL_SETTLEMENT_CONFIRMATION") ? "UPLOADED" : "PENDING");
            var openAssets = assetMap.GetValueOrDefault(row.EmployeeId);
            var openEx = exMap.GetValueOrDefault(row.Id);
            var interview = interviewSet.Contains(row.Id);
            var published = LetterReady(caseDocs, "RELIEVING_LETTER") && LetterReady(caseDocs, "EXPERIENCE_LETTER");
            var sent = LetterSent(caseDocs, "RELIEVING_LETTER") && LetterSent(caseDocs, "EXPERIENCE_LETTER");
            var step = PeopleOffboardingRules.ResolveStep(
                row.Status,
                handover?.HandoverStatus ?? "NotStarted",
                openEx,
                openAssets,
                interview,
                PeopleOffboardingRules.SettlementComplete(ff),
                row.RelievingLetterGenerated,
                row.ExperienceLetterGenerated,
                published,
                row.PersonalEmailVerified,
                sent,
                row.AccountDeactivated);
            return new PeopleOffboardingListDto(
                row.PublicId,
                row.CaseNumber,
                person?.PublicId ?? Guid.Empty,
                person is null ? "" : $"{person.FirstName} {person.LastName}".Trim(),
                person?.EmployeeCode ?? "",
                person?.DepartmentId is long deptId ? deptMap.GetValueOrDefault(deptId) : null,
                person?.DesignationId is long desigId ? desigMap.GetValueOrDefault(desigId) : null,
                row.SeparationType,
                row.Status,
                row.LastWorkingDate ?? row.ProposedLastWorkingDate,
                row.LastWorkingDate,
                step.Title,
                step.Key,
                openAssets,
                openEx,
                interview,
                row.AccountDeactivated,
                row.RelievingLetterGenerated,
                row.ExperienceLetterGenerated,
                row.PersonalEmailVerified,
                row.PersonalEmail,
                ff.ToUpperInvariant(),
                handover?.HandoverStatus ?? "NotStarted",
                handover?.ClientTransferStatus ?? "Pending");
        }).ToList();
    }

    async Task<PeopleOffboardingDetailDto> MapDetailAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var list = (await MapListAsync([row], cancellationToken))[0];
        var historyRaw = await db.OffboardingHistories.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id)
            .OrderByDescending(item => item.CreatedDate)
            .Select(item => new { item.Id, item.Action, item.FromStatus, item.ToStatus, item.Remarks, item.CreatedDate })
            .ToListAsync(cancellationToken);
        var history = historyRaw
            .Select(item => new PeopleOffboardingHistoryDto(
                item.Id,
                item.Action,
                item.FromStatus,
                item.ToStatus,
                OffboardingAuthorizationRules.SanitizeHistoryRemarks(item.Remarks),
                item.CreatedDate))
            .ToList();
        var documents = await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.OffboardingId == row.Id
            select new PeopleOffboardingDocumentDto(
                doc.PublicId,
                doc.DocumentType,
                doc.DocumentStatus,
                doc.EmailStatus,
                file.FileName,
                doc.SentTo,
                doc.SentDate,
                doc.DocumentVersion < 1 ? 1 : doc.DocumentVersion,
                doc.PublishedDate)
        ).ToListAsync(cancellationToken);
        var exceptions = await db.OffboardingExceptions.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id)
            .Select(item => new PeopleOffboardingExceptionDto(item.PublicId, item.Category, item.Severity, item.Reason, item.Status, item.Resolution))
            .ToListAsync(cancellationToken);
        var handover = await db.WorkHandovers.AsNoTracking().FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        var openItem = handover is null ? null : await db.WorkHandoverItems.AsNoTracking()
            .Where(item => item.WorkHandoverId == handover.Id)
            .Select(item => item.Description)
            .FirstOrDefaultAsync(cancellationToken);
        return new PeopleOffboardingDetailDto(
            list.Id, list.CaseNumber, list.EmployeeId, list.EmployeeName, list.EmployeeCode,
            list.DepartmentName, list.DesignationName, list.SeparationType, list.Status,
            row.EffectiveDate, row.NoticePeriodStartDate, row.NoticePeriodDays,
            list.LastWorkingDate, list.ConfirmedLastWorkingDate, row.Reason, row.OtherReason, row.Details,
            list.PersonalEmail, list.PersonalEmailVerified, list.ExitInterviewCompleted, list.AccountDeactivated,
            list.RelievingLetterGenerated, list.ExperienceLetterGenerated, list.FinalSettlementDocumentStatus,
            list.OpenAssetCount, list.OpenExceptionCount, list.HandoverStatus, list.HandoverClientTransferStatus,
            handover?.PlanNotes, handover?.Remarks, handover?.CriticalSystems, openItem,
            handover?.PendingApprovals, handover?.KeyContacts, handover?.DocsLocation,
            list.NextAction, list.NextActionKey, history, documents, exceptions,
            row.InitiationType, row.PersonalMobile);
    }

    static bool LetterReady(IEnumerable<LetterFlag> docs, string type) =>
        docs.Any(doc => string.Equals(doc.Type, type, StringComparison.OrdinalIgnoreCase)
            && doc.Status is "Published" or "Sent");

    static bool LetterSent(IEnumerable<LetterFlag> docs, string type) =>
        docs.Any(doc => string.Equals(doc.Type, type, StringComparison.OrdinalIgnoreCase)
            && (string.Equals(doc.EmailStatus, "SENT", StringComparison.OrdinalIgnoreCase) || doc.Status == "Sent"));

    sealed record LetterFlag(long OffboardingId, string Type, string Status, string EmailStatus);

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
