using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class OffboardingParallelApprovalService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IOffboardingApproverConfigService approverConfig,
    IEmailSender emailSender,
    ILogger<OffboardingParallelApprovalService> logger) : IOffboardingParallelApprovalService
{
    public async Task<ParallelApprovalSummaryDto> InitializeForCaseAsync(
        OffboardingRow row,
        CancellationToken cancellationToken,
        bool updateCaseStatus = true)
    {
        var existing = await db.OffboardingParallelApprovals
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
            return await MapSummaryAsync(row, existing, cancellationToken);

        var employee = await db.Employees.AsNoTracking()
            .Where(item => item.Id == row.EmployeeId)
            .Select(item => new
            {
                item.Id,
                item.ReportingManagerId,
                item.SecondaryManagerId,
                item.DepartmentId,
                item.FirstName,
                item.LastName,
                item.EmployeeCode
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found for offboarding case.");

        var deptHeadId = await approverConfig.ResolveDepartmentHeadEmployeeIdAsync(
            row.CompanyId,
            employee.Id,
            employee.DepartmentId,
            employee.ReportingManagerId,
            employee.SecondaryManagerId,
            cancellationToken);

        var hrId = await approverConfig.ResolveHrApproverEmployeeIdAsync(row.CompanyId, employee.DepartmentId, cancellationToken);

        var used = new HashSet<long>();
        var slots = new List<OffboardingParallelApproval>();

        void AddSlot(string role, long? approverId)
        {
            long? assigned = approverId;
            var status = OffboardingParallelApprovalRules.StatusPending;
            if (assigned is null || assigned == employee.Id)
            {
                assigned = null;
                status = OffboardingParallelApprovalRules.StatusConfigRequired;
            }
            else if (!used.Add(assigned.Value))
            {
                // Same person already holds another role — keep responsibility open for reassignment.
                assigned = null;
                status = OffboardingParallelApprovalRules.StatusConfigRequired;
            }

            slots.Add(new OffboardingParallelApproval
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                ApproverRole = role,
                ApproverEmployeeId = assigned,
                ApprovalStatus = status,
                AssignedAt = DateTime.UtcNow,
                AssignedByUserId = currentUser.UserId
            });
        }

        AddSlot(OffboardingParallelApprovalRules.RoleReportingManager, employee.ReportingManagerId);
        AddSlot(OffboardingParallelApprovalRules.RoleDepartmentHead, deptHeadId);
        AddSlot(OffboardingParallelApprovalRules.RoleHrApprover, hrId);

        db.OffboardingParallelApprovals.AddRange(slots);

        if (updateCaseStatus)
        {
            var overall = OffboardingParallelApprovalRules.AggregateOverallStatus(
                slots.Select(item => (item.ApproverRole, item.ApprovalStatus)));
            var from = row.Status;
            row.Status = overall;
            row.PreviousStatus = from;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                Action = "ParallelApprovalsInitialized",
                FromStatus = from,
                ToStatus = overall,
                Remarks = "Reporting Manager, Department Head, and HR approvals created in parallel.",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        else
        {
            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                Action = "ParallelApprovalsBackfilled",
                FromStatus = row.Status,
                ToStatus = row.Status,
                Remarks = "Parallel approval slots backfilled for legacy / in-progress case without changing overall status.",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        if (updateCaseStatus)
            await NotifyApproversAssignedAsync(row, slots, $"{employee.FirstName} {employee.LastName}".Trim(), employee.EmployeeCode, cancellationToken);
        return await MapSummaryAsync(row, slots, cancellationToken);
    }

    public async Task SeedLegacyIfMissingAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var any = await db.OffboardingParallelApprovals.AsNoTracking()
            .AnyAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
        if (any) return;

        var preserveStatus = row.Status is not (
            "Draft" or "Submitted" or "PendingManagerReview" or "PendingHrApproval"
            or "AwaitingApprovals" or "ApproverConfigurationRequired" or "ClarificationRequested");
        await InitializeForCaseAsync(row, cancellationToken, updateCaseStatus: !preserveStatus);
        var slots = await db.OffboardingParallelApprovals
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);

        void Mark(string role, string status, string? remarks, DateTime? at, long? userId)
        {
            var slot = slots.FirstOrDefault(item => item.ApproverRole == role);
            if (slot is null) return;
            if (slot.ApproverEmployeeId is null) return;
            slot.ApprovalStatus = status;
            slot.Decision = status;
            slot.Remarks = remarks;
            slot.DecisionAt = at;
            slot.DecisionByUserId = userId;
            slot.ModifiedDate = DateTime.UtcNow;
        }

        if (row.ManagerReviewedDate is not null)
        {
            Mark(
                OffboardingParallelApprovalRules.RoleReportingManager,
                row.Status == "Rejected" && row.ApprovedDate is null
                    ? OffboardingParallelApprovalRules.StatusRejected
                    : OffboardingParallelApprovalRules.StatusApproved,
                row.ManagerRemarks,
                row.ManagerReviewedDate,
                row.ManagerReviewedByUserId);
        }

        if (row.ApprovedDate is not null && row.Status != "Rejected")
        {
            Mark(
                OffboardingParallelApprovalRules.RoleHrApprover,
                OffboardingParallelApprovalRules.StatusApproved,
                row.ApprovalRemarks,
                row.ApprovedDate,
                row.ApprovedByUserId);
            // Legacy HR approval already completed overall — do not invent DH; leave DH config/pending as-is for display.
            var dh = slots.FirstOrDefault(item => item.ApproverRole == OffboardingParallelApprovalRules.RoleDepartmentHead);
            if (dh is not null && row.Status is "Approved" or "NoticePeriod" or "ExitInProgress" or "SettlementInProgress" or "DocumentsReady" or "Completed")
            {
                // Preserve terminal/progress cases: treat DH as approved for compatibility without fabricating actor.
                if (dh.ApprovalStatus is OffboardingParallelApprovalRules.StatusPending or OffboardingParallelApprovalRules.StatusConfigRequired)
                {
                    dh.ApprovalStatus = OffboardingParallelApprovalRules.StatusApproved;
                    dh.Decision = "Approved";
                    dh.Remarks = "Legacy case — Department Head marked complete for compatibility (no historical actor).";
                    dh.DecisionAt = row.ApprovedDate;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ParallelApprovalSummaryDto?> GetSummaryAsync(long offboardingId, CancellationToken cancellationToken)
    {
        var row = await db.Offboardings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == offboardingId, cancellationToken);
        if (row is null) return null;
        var slots = await db.OffboardingParallelApprovals.AsNoTracking()
            .Where(item => item.OffboardingId == offboardingId && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        if (slots.Count == 0) return null;
        return await MapSummaryAsync(row, slots, cancellationToken);
    }

    public async Task<ParallelApprovalSummaryDto> DecideAsync(
        Guid offboardingPublicId,
        string role,
        string decision,
        string? remarks,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId)
            throw new UnauthorizedAccessException("Sign in required.");

        var normalizedRole = NormalizeRole(role);
        var normalizedDecision = NormalizeDecision(decision);
        if (normalizedDecision is OffboardingParallelApprovalRules.StatusRejected
            or OffboardingParallelApprovalRules.StatusReturned)
        {
            if (string.IsNullOrWhiteSpace(remarks))
                throw new ProfileRuleException("Remarks are required for reject / return.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.Offboardings.FirstOrDefaultAsync(item => item.PublicId == offboardingPublicId, cancellationToken)
            ?? throw new KeyNotFoundException("Offboarding case was not found.");
        if (row.CompanyId != currentUser.CompanyId && !currentUser.IsSystemAdmin)
            throw new ProfileRuleException("This case belongs to another company.");

        var actorEmployeeId = await db.Users.AsNoTracking()
            .Where(item => item.Id == userId)
            .Select(item => item.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);

        var slot = await db.OffboardingParallelApprovals
            .FirstOrDefaultAsync(
                item => item.OffboardingId == row.Id
                        && item.ApproverRole == normalizedRole
                        && !item.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Approval assignment was not found.");

        if (slot.ApprovalStatus is OffboardingParallelApprovalRules.StatusApproved
            or OffboardingParallelApprovalRules.StatusRejected)
            throw new ProfileRuleException("This approval decision was already recorded.");

        if (slot.ApprovalStatus == OffboardingParallelApprovalRules.StatusConfigRequired
            || slot.ApproverEmployeeId is null)
            throw new ProfileRuleException("Approver is not configured for this role. Ask Super Admin to assign an approver.");

        var isHrRole = currentUser.IsSystemAdmin
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
            || currentUser.Roles.Any(r => r.Contains("HR", StringComparison.OrdinalIgnoreCase)
                                         || r.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase));

        var isAssignee = actorEmployeeId is long aid && aid == slot.ApproverEmployeeId;
        if (!isAssignee && !(normalizedRole == OffboardingParallelApprovalRules.RoleHrApprover && isHrRole))
            throw new ProfileRuleException("You are not the assigned approver for this role.");

        if (actorEmployeeId is long self && self == row.EmployeeId)
            throw new ProfileRuleException("You cannot approve your own resignation.");

        slot.ApprovalStatus = normalizedDecision;
        slot.Decision = normalizedDecision;
        slot.Remarks = Trim(remarks, 1000);
        slot.DecisionAt = DateTime.UtcNow;
        slot.DecisionByUserId = userId;
        slot.ModifiedDate = DateTime.UtcNow;
        slot.ModifiedBy = userId;
        if (slot.ViewedAt is null) slot.ViewedAt = DateTime.UtcNow;

        // Mirror legacy columns for RM / HR for older screens.
        if (normalizedRole == OffboardingParallelApprovalRules.RoleReportingManager)
        {
            row.ManagerReviewedByUserId = userId;
            row.ManagerReviewedDate = DateTime.UtcNow;
            row.ManagerRemarks = slot.Remarks;
        }
        if (normalizedRole == OffboardingParallelApprovalRules.RoleHrApprover
            && normalizedDecision == OffboardingParallelApprovalRules.StatusApproved)
        {
            // Initial parallel HR approval only — LWD confirmation stays a later desk step.
            row.ApprovedByUserId ??= userId;
            row.ApprovalRemarks = slot.Remarks;
        }

        var allSlots = await db.OffboardingParallelApprovals
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        // Ensure in-memory slot is reflected
        var merged = allSlots.Select(item =>
            item.Id == slot.Id ? slot : item).ToList();

        var from = row.Status;
        var overall = OffboardingParallelApprovalRules.AggregateOverallStatus(
            merged.Select(item => (item.ApproverRole, item.ApprovalStatus)));
        row.Status = overall;
        row.PreviousStatus = from;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = userId;
        if (overall == OffboardingParallelApprovalRules.OverallApproved)
        {
            row.ApprovedDate ??= DateTime.UtcNow;
            row.ApprovedByUserId ??= userId;
            // Do not auto-confirm LWD here; ProposedLastWorkingDate remains until HR desk confirms.
        }
        if (overall == OffboardingParallelApprovalRules.OverallReturned)
            row.ClarificationRemarks = slot.Remarks;

        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = $"{normalizedRole}{normalizedDecision}",
            FromStatus = from,
            ToStatus = overall,
            Remarks = slot.Remarks,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        });

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await NotifyEmployeeParallelDecisionAsync(row, normalizedRole, normalizedDecision, slot.Remarks, cancellationToken);
        return await MapSummaryAsync(row, merged, cancellationToken);
    }

    public async Task<ParallelApprovalSummaryDto> ReassignAsync(
        Guid offboardingPublicId,
        string role,
        Guid approverEmployeePublicId,
        string remarks,
        CancellationToken cancellationToken)
    {
        if (!(currentUser.IsSystemAdmin
              || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
              || currentUser.Roles.Any(r => r.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)
                                           || r.Contains("HR", StringComparison.OrdinalIgnoreCase))))
            throw new ProfileRuleException("Only HR / Super Admin can reassign approvers.");
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ProfileRuleException("Remarks are required for reassignment.");

        var normalizedRole = NormalizeRole(role);
        var row = await db.Offboardings.FirstOrDefaultAsync(item => item.PublicId == offboardingPublicId, cancellationToken)
            ?? throw new KeyNotFoundException("Offboarding case was not found.");

        var newApprover = await db.Employees.AsNoTracking()
            .Where(item => item.PublicId == approverEmployeePublicId && item.CompanyId == row.CompanyId && !item.IsDeleted)
            .Select(item => new { item.Id, item.FirstName, item.LastName })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Approver employee was not found.");

        if (newApprover.Id == row.EmployeeId)
            throw new ProfileRuleException("The resigning employee cannot be assigned as an approver.");

        var slots = await db.OffboardingParallelApprovals
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        if (slots.Count == 0)
            throw new ProfileRuleException("Parallel approvals are not initialized for this case.");

        if (slots.Any(item =>
                item.ApproverRole != normalizedRole
                && item.ApproverEmployeeId == newApprover.Id
                && item.ApprovalStatus is OffboardingParallelApprovalRules.StatusPending
                    or OffboardingParallelApprovalRules.StatusConfigRequired))
            throw new ProfileRuleException("This employee is already assigned another pending approval role on this case.");

        var slot = slots.FirstOrDefault(item => item.ApproverRole == normalizedRole)
            ?? throw new KeyNotFoundException("Approval role was not found.");
        if (slot.ApprovalStatus is OffboardingParallelApprovalRules.StatusApproved
            or OffboardingParallelApprovalRules.StatusRejected)
            throw new ProfileRuleException("Cannot reassign a completed approval decision.");

        var fromEmp = slot.ApproverEmployeeId;
        slot.ReassignedFromEmployeeId = fromEmp;
        slot.ApproverEmployeeId = newApprover.Id;
        slot.ApprovalStatus = OffboardingParallelApprovalRules.StatusPending;
        slot.Decision = null;
        slot.DecisionAt = null;
        slot.DecisionByUserId = null;
        slot.Remarks = Trim(remarks, 1000);
        slot.AssignedAt = DateTime.UtcNow;
        slot.AssignedByUserId = currentUser.UserId;
        slot.ModifiedDate = DateTime.UtcNow;
        slot.ModifiedBy = currentUser.UserId;

        var overall = OffboardingParallelApprovalRules.AggregateOverallStatus(
            slots.Select(item => (item.ApproverRole, item.ApprovalStatus)));
        var fromStatus = row.Status;
        row.Status = overall;
        row.PreviousStatus = fromStatus;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = "ApproverReassigned",
            FromStatus = fromStatus,
            ToStatus = overall,
            Remarks = $"{OffboardingParallelApprovalRules.DisplayRole(normalizedRole)} reassigned to {newApprover.FirstName} {newApprover.LastName}. {remarks}".Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return await MapSummaryAsync(row, slots, cancellationToken);
    }

    async Task<ParallelApprovalSummaryDto> MapSummaryAsync(
        OffboardingRow row,
        IReadOnlyList<OffboardingParallelApproval> slots,
        CancellationToken cancellationToken)
    {
        var employeeIds = slots.Where(item => item.ApproverEmployeeId is not null)
            .Select(item => item.ApproverEmployeeId!.Value)
            .Distinct()
            .ToList();
        var names = employeeIds.Count == 0
            ? new Dictionary<long, (Guid PublicId, string Name)>()
            : await db.Employees.AsNoTracking()
                .Where(item => employeeIds.Contains(item.Id))
                .Select(item => new { item.Id, item.PublicId, Name = (item.FirstName + " " + item.LastName).Trim() })
                .ToDictionaryAsync(item => item.Id, item => (item.PublicId, item.Name), cancellationToken);

        var ordered = OffboardingParallelApprovalRules.RequiredRoles
            .Select(role => slots.FirstOrDefault(item => item.ApproverRole == role))
            .Where(item => item is not null)
            .Select(item => item!)
            .ToList();

        var mapped = ordered.Select(item =>
        {
            Guid? publicId = null;
            string? name = null;
            if (item.ApproverEmployeeId is long eid && names.TryGetValue(eid, out var person))
            {
                publicId = person.PublicId;
                name = person.Name;
            }
            return new ParallelApprovalSlotDto(
                item.PublicId,
                item.ApproverRole,
                OffboardingParallelApprovalRules.DisplayRole(item.ApproverRole),
                publicId,
                name,
                item.ApprovalStatus,
                item.Remarks,
                item.DecisionAt,
                item.AssignedAt);
        }).ToList();

        var approved = OffboardingParallelApprovalRules.CompletedCount(mapped.Select(item => item.Status));
        var required = OffboardingParallelApprovalRules.RequiredRoles.Length;
        var overall = OffboardingParallelApprovalRules.AggregateOverallStatus(
            mapped.Select(item => (item.Role, item.Status)));
        return new ParallelApprovalSummaryDto(
            overall,
            approved,
            required,
            $"{approved} of {required} approvals completed",
            mapped);
    }

    async Task NotifyApproversAssignedAsync(
        OffboardingRow row,
        IReadOnlyList<OffboardingParallelApproval> slots,
        string employeeName,
        string? employeeCode,
        CancellationToken cancellationToken)
    {
        foreach (var slot in slots.Where(item => item.ApproverEmployeeId is not null))
        {
            try
            {
                var to = await db.Employees.AsNoTracking()
                    .Where(item => item.Id == slot.ApproverEmployeeId)
                    .Select(item => item.WorkEmail ?? item.PersonalEmail)
                    .FirstOrDefaultAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(to) || !emailSender.IsConfigured) continue;
                var roleLabel = OffboardingParallelApprovalRules.DisplayRole(slot.ApproverRole);
                var subject = slot.ApproverRole switch
                {
                    OffboardingParallelApprovalRules.RoleReportingManager =>
                        $"Resignation Approval Required – {employeeName}",
                    OffboardingParallelApprovalRules.RoleDepartmentHead =>
                        $"Department Head Approval Required – {employeeName}",
                    _ => $"HR Resignation Approval Required – {employeeName}"
                };
                var body = $"""
                    <p>Hello,</p>
                    <p>A resignation request requires your <strong>{roleLabel}</strong> approval.</p>
                    <p>Employee: <strong>{System.Net.WebUtility.HtmlEncode(employeeName)}</strong> ({System.Net.WebUtility.HtmlEncode(employeeCode ?? "")})</p>
                    <p>Case: <strong>{row.CaseNumber}</strong></p>
                    <p>Proposed LWD: <strong>{(row.ProposedLastWorkingDate ?? row.LastWorkingDate)?.ToString("dd MMM yyyy") ?? "—"}</strong></p>
                    <p>Reason: <strong>{System.Net.WebUtility.HtmlEncode(row.Reason ?? "—")}</strong></p>
                    <p>Please sign in to AETRAM HRMS → Team → Resignation Approvals.</p>
                    """;
                await emailSender.SendAsync(to, subject, body, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to notify parallel approver for case {Case}", row.CaseNumber);
            }
        }
    }

    async Task NotifyEmployeeParallelDecisionAsync(
        OffboardingRow row,
        string role,
        string decision,
        string? remarks,
        CancellationToken cancellationToken)
    {
        try
        {
            var employee = await db.Employees.AsNoTracking()
                .Where(item => item.Id == row.EmployeeId)
                .Select(item => new { item.FirstName, item.WorkEmail, item.PersonalEmail })
                .FirstOrDefaultAsync(cancellationToken);
            var to = FirstEmail(row.PersonalEmail, employee?.PersonalEmail, employee?.WorkEmail);
            if (string.IsNullOrWhiteSpace(to) || !emailSender.IsConfigured) return;
            var roleLabel = OffboardingParallelApprovalRules.DisplayRole(role);
            var subject = decision switch
            {
                OffboardingParallelApprovalRules.StatusApproved when row.Status == OffboardingParallelApprovalRules.OverallApproved =>
                    $"All approvals completed – {row.CaseNumber}",
                OffboardingParallelApprovalRules.StatusApproved =>
                    $"{roleLabel} approved your resignation – {row.CaseNumber}",
                OffboardingParallelApprovalRules.StatusRejected =>
                    $"Resignation rejected by {roleLabel} – {row.CaseNumber}",
                _ => $"Resignation returned for correction – {row.CaseNumber}"
            };
            var body = $"""
                <p>Hello {(employee?.FirstName ?? "there")},</p>
                <p>Update on case <strong>{row.CaseNumber}</strong> from <strong>{roleLabel}</strong>: <strong>{decision}</strong>.</p>
                <p>Overall status: <strong>{row.Status}</strong></p>
                {(string.IsNullOrWhiteSpace(remarks) ? "" : $"<p>Remarks: {System.Net.WebUtility.HtmlEncode(remarks)}</p>")}
                <p>Sign in to My Exit Status for details.</p>
                """;
            await emailSender.SendAsync(to, subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed employee parallel-approval email for {Case}", row.CaseNumber);
        }
    }

    static string NormalizeRole(string role)
    {
        var value = role.Trim();
        if (value.Equals("ReportingManager", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Manager", StringComparison.OrdinalIgnoreCase)
            || value.Equals("RM", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.RoleReportingManager;
        if (value.Equals("DepartmentHead", StringComparison.OrdinalIgnoreCase)
            || value.Equals("DeptHead", StringComparison.OrdinalIgnoreCase)
            || value.Equals("DH", StringComparison.OrdinalIgnoreCase)
            || value.Equals("SecondLevel", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.RoleDepartmentHead;
        if (value.Equals("HrApprover", StringComparison.OrdinalIgnoreCase)
            || value.Equals("HR", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Hr", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.RoleHrApprover;
        throw new ProfileRuleException("Unknown approver role.");
    }

    static string NormalizeDecision(string decision)
    {
        var value = decision.Trim();
        if (value.Equals("Approve", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Approved", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.StatusApproved;
        if (value.Equals("Reject", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.StatusRejected;
        if (value.Equals("Return", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Returned", StringComparison.OrdinalIgnoreCase)
            || value.Equals("ReturnedForCorrection", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Clarification", StringComparison.OrdinalIgnoreCase))
            return OffboardingParallelApprovalRules.StatusReturned;
        throw new ProfileRuleException("Decision must be Approve, Reject, or Return.");
    }

    static string? FirstEmail(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
