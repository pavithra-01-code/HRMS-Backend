using System.Text.Json;
using System.Text.Json.Serialization;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class FinalSettlementService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    PayrollCalculationCoordinator calculator) : IFinalSettlementService
{
    static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    public async Task<PeopleSettlementDto> CalculateFromPayrollAsync(Guid offboardingId, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        var row = await RequireCaseAsync(offboardingId, cancellationToken);
        FinalSettlementPeriodRules.EnsureConfirmedLwd(row.LastWorkingDate);
        var confirmedLwd = row.LastWorkingDate!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var settlement = await db.FullAndFinalSettlements
                .FirstOrDefaultAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
            if (settlement is null)
                settlement = await CreateDraftAsync(row, cancellationToken);

            ExitSettlementRules.EnsureCanCalculate(settlement.Status);

            var employee = await db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == row.EmployeeId && item.CompanyId == row.CompanyId, cancellationToken)
                ?? throw new ProfileRuleException("Employee mapping for this offboarding case was not found.");

            var paidThrough = await ResolvePaidThroughDateAsync(row.CompanyId, employee.Id, confirmedLwd, cancellationToken);
            var period = FinalSettlementPeriodRules.Resolve(confirmedLwd, employee.JoinDate, paidThrough);

            decimal pendingSalary;
            PayLineResult? payResult = null;
            AttendanceInput attendance = new(0, 0, 0, 0, 0, 0);
            var attendanceRows = 0;
            string? structureName = null;
            decimal masterSalary = 0;

            if (!FinalSettlementPeriodRules.HasPayableDays(period))
            {
                pendingSalary = 0m;
            }
            else
            {
                (attendance, attendanceRows) = await calculator.GetAttendanceForPeriodAsync(
                    row.CompanyId, employee.Id, period.PeriodStart, period.PeriodEnd, cancellationToken);
                // When no attendance rows exist, GetAttendanceForPeriodAsync already returns payroll's
                // default AttendanceInput (same as regular payslip path). Do not block F&F calculate —
                // surface a warning so HR can verify pending salary before Finance approval.

                try
                {
                    // Pass attendance override so LoadAsync cannot invent a second empty-window default.
                    payResult = await calculator.CalculateEmployeeAsync(
                        row.CompanyId,
                        employee.Id,
                        period.PeriodStart,
                        period.PeriodEnd,
                        attendance,
                        cancellationToken);
                }
                catch (InvalidOperationException ex)
                {
                    throw new ProfileRuleException(ex.Message);
                }

                pendingSalary = payResult.GrossEarnings;
                masterSalary = payResult.MasterSalary;
                attendance = payResult.Attendance;
                structureName = await ResolveStructureNameAsync(row.CompanyId, employee.Id, cancellationToken);
            }

            var previousSnapshot = SettlementCalculationSnapshotMapper.Parse(settlement.CalculationSnapshotJson);
            var lines = ParseLines(settlement.LinesJson);
            if (lines.Count == 0) lines = DefaultLines();
            EnsureDefaultLineKeys(lines);

            var manualKeys = new HashSet<string>(previousSnapshot?.ManualLineKeys ?? [], StringComparer.OrdinalIgnoreCase);
            var exclusions = previousSnapshot?.Recoveries?
                .Where(item => !string.IsNullOrWhiteSpace(item.ExclusionReason))
                .GroupBy(item => item.SourceId)
                .ToDictionary(group => group.Key, group => group.First().ExclusionReason!)
                ?? new Dictionary<Guid, string>();

            var recoveries = await CollectRecoveriesAsync(row, employee.Id, confirmedLwd, exclusions, cancellationToken);
            var basicSalary = payResult?.Lines
                .FirstOrDefault(item => item.Code.Equals("BASIC", StringComparison.OrdinalIgnoreCase))?.Amount ?? 0m;
            var leaveEncashments = await AssessLeaveEncashmentsAsync(
                row.CompanyId, employee.Id, confirmedLwd, masterSalary, basicSalary, cancellationToken);
            var statutoryItems = AssessStatutory(payResult);
            var warnings = BuildWarnings(recoveries)
                .Concat(leaveEncashments
                    .Where(item => item.Eligibility is FinalSettlementRecoveryRules.RequiresHrReview
                        or FinalSettlementRecoveryRules.SuggestedRequiresReview)
                    .Select(item => $"LeaveEncashment ({item.LeaveTypeCode}): {item.Explanation}"))
                .Concat(statutoryItems
                    .Where(item => item.Eligibility == FinalSettlementRecoveryRules.RequiresHrReview)
                    .Select(item => $"Statutory ({item.Code}): {item.Explanation}"))
                .Distinct()
                .ToList();
            if (attendanceRows <= 0 && FinalSettlementPeriodRules.HasPayableDays(period))
            {
                warnings.Add(
                    "No attendance rows for the settlement period; pending salary used payroll default attendance. Verify amounts before Finance approval.");
            }

            var leaveAmount = FinalSettlementEncashmentRules.SumEligibleEncashment(leaveEncashments);
            var statutoryAmount = FinalSettlementEncashmentRules.SumEligibleStatutory(statutoryItems);

            var engineAmounts = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                [FinalSettlementPeriodRules.PendingSalaryLineKey] = pendingSalary,
                [FinalSettlementRecoveryRules.BonusLineKey] =
                    FinalSettlementRecoveryRules.SumApplied(recoveries, FinalSettlementRecoveryRules.BonusLineKey, FinalSettlementRecoveryRules.KindEarning),
                [FinalSettlementRecoveryRules.LeaveEncashmentLineKey] = leaveAmount,
                [FinalSettlementEncashmentRules.StatutoryDeductionLineKey] = statutoryAmount,
                [FinalSettlementRecoveryRules.NoticeRecoveryLineKey] =
                    FinalSettlementRecoveryRules.SumApplied(recoveries, FinalSettlementRecoveryRules.NoticeRecoveryLineKey, FinalSettlementRecoveryRules.KindDeduction),
                [FinalSettlementRecoveryRules.AssetRecoveryLineKey] =
                    FinalSettlementRecoveryRules.SumApplied(recoveries, FinalSettlementRecoveryRules.AssetRecoveryLineKey, FinalSettlementRecoveryRules.KindDeduction),
                [FinalSettlementRecoveryRules.LoanRecoveryLineKey] =
                    FinalSettlementRecoveryRules.SumApplied(recoveries, FinalSettlementRecoveryRules.LoanRecoveryLineKey, FinalSettlementRecoveryRules.KindDeduction),
                [FinalSettlementRecoveryRules.OtherDeductionLineKey] =
                    FinalSettlementRecoveryRules.SumApplied(recoveries, FinalSettlementRecoveryRules.OtherDeductionLineKey, FinalSettlementRecoveryRules.KindDeduction)
            };

            ApplyEngineLine(lines, FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending / notice-period salary", "EARNING",
                engineAmounts[FinalSettlementPeriodRules.PendingSalaryLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.BonusLineKey, "Bonus / incentives payable", "EARNING",
                engineAmounts[FinalSettlementRecoveryRules.BonusLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.LeaveEncashmentLineKey, "Leave encashment", "EARNING",
                engineAmounts[FinalSettlementRecoveryRules.LeaveEncashmentLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementEncashmentRules.StatutoryDeductionLineKey, "Employee statutory deductions", "DEDUCTION",
                engineAmounts[FinalSettlementEncashmentRules.StatutoryDeductionLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.NoticeRecoveryLineKey, "Notice period recovery", "DEDUCTION",
                engineAmounts[FinalSettlementRecoveryRules.NoticeRecoveryLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.AssetRecoveryLineKey, "Asset recovery", "DEDUCTION",
                engineAmounts[FinalSettlementRecoveryRules.AssetRecoveryLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.LoanRecoveryLineKey, "Loan recovery", "DEDUCTION",
                engineAmounts[FinalSettlementRecoveryRules.LoanRecoveryLineKey], manualKeys);
            ApplyEngineLine(lines, FinalSettlementRecoveryRules.OtherDeductionLineKey, "Other deductions", "DEDUCTION",
                engineAmounts[FinalSettlementRecoveryRules.OtherDeductionLineKey], manualKeys);

            ApplyTotals(settlement, lines);
            settlement.LinesJson = JsonSerializer.Serialize(lines, JsonOpts);
            var fromStatus = settlement.Status;
            settlement.Status = ExitSettlementRules.Calculated;
            settlement.CalculatedAt = DateTime.UtcNow;
            settlement.CalculatedByUserId = currentUser.UserId;
            settlement.ModifiedDate = DateTime.UtcNow;
            settlement.ModifiedBy = currentUser.UserId;

            var snapshotRecoveries = recoveries.Select(item =>
            {
                exclusions.TryGetValue(item.SourceId, out var exclusionReason);
                var eligibility = exclusionReason is not null
                    ? FinalSettlementRecoveryRules.Excluded
                    : item.Eligibility;
                var applied = exclusionReason is not null ? 0m : item.AppliedAmount;
                return new SettlementCalculationSnapshotMapper.SnapshotRecoveryItem(
                    item.Category,
                    item.LineKey,
                    item.Kind,
                    item.SourceId,
                    item.SourceType,
                    item.Reference,
                    item.SuggestedAmount,
                    applied,
                    eligibility,
                    item.Explanation,
                    exclusionReason);
            }).ToList();

            var snapshotLeave = leaveEncashments.Select(item =>
                new SettlementCalculationSnapshotMapper.SnapshotLeaveEncashment(
                    item.LeaveTypePublicId,
                    item.LeaveTypeId,
                    item.LeaveTypeCode,
                    item.LeaveTypeName,
                    item.BalanceDays,
                    item.AlreadyEncachedDays,
                    item.EligibleDays,
                    item.EncashableDays,
                    item.SalaryBasis,
                    item.DayDivisor,
                    item.DailyRate,
                    item.AppliedAmount,
                    item.Eligibility,
                    item.Explanation,
                    item.Formula)).ToList();
            var snapshotStatutory = statutoryItems.Select(item =>
                new SettlementCalculationSnapshotMapper.SnapshotStatutoryItem(
                    item.Code, item.Name, item.Amount, item.IsEmployeeDeduction, item.Eligibility, item.Explanation)).ToList();

            var snapshot = BuildSnapshot(
                row,
                employee,
                period,
                payResult,
                attendance,
                attendanceRows,
                masterSalary,
                structureName,
                pendingSalary,
                previousEngineAmount: previousSnapshot?.PendingSalaryAmount,
                snapshotRecoveries,
                manualKeys.ToList(),
                engineAmounts,
                warnings,
                snapshotLeave,
                snapshotStatutory);
            settlement.CalculationSnapshotJson = JsonSerializer.Serialize(snapshot, SettlementCalculationSnapshotMapper.JsonOpts);

            if (row.Status == "ExitInProgress")
                row.Status = "SettlementInProgress";

            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                Action = "SettlementCalculated",
                FromStatus = fromStatus,
                ToStatus = settlement.Status,
                Remarks =
                    $"pending_salary={pendingSalary:0.00}; leave_encashment={leaveAmount:0.00}; " +
                    $"statutory={statutoryAmount:0.00}; bonus={engineAmounts[FinalSettlementRecoveryRules.BonusLineKey]:0.00}; " +
                    $"loan={engineAmounts[FinalSettlementRecoveryRules.LoanRecoveryLineKey]:0.00}; " +
                    $"asset={engineAmounts[FinalSettlementRecoveryRules.AssetRecoveryLineKey]:0.00}; " +
                    $"notice={engineAmounts[FinalSettlementRecoveryRules.NoticeRecoveryLineKey]:0.00}; " +
                    $"period {period.PeriodStart:yyyy-MM-dd}..{period.PeriodEnd:yyyy-MM-dd}",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new ProfileRuleException(
                "Settlement was updated by another request. Refresh and try calculating again.");
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }

        // Reload through existing settlement GET path for consistent DTO + permissions.
        // Avoid circular DI: map locally after calculate using a lightweight reload.
        return await MapResultAsync(offboardingId, cancellationToken);
    }

    async Task<FullAndFinalSettlement> CreateDraftAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var lines = DefaultLines();
        var settlement = new FullAndFinalSettlement
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            SettlementDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = ExitSettlementRules.Draft,
            LinesJson = JsonSerializer.Serialize(lines, JsonOpts),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        ApplyTotals(settlement, lines);
        db.FullAndFinalSettlements.Add(settlement);
        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = "SettlementCreated",
            FromStatus = null,
            ToStatus = ExitSettlementRules.Draft,
            Remarks = "Settlement draft created.",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return settlement;
    }

    async Task<PeopleSettlementDto> MapResultAsync(Guid offboardingId, CancellationToken cancellationToken)
    {
        // Delegate mapping to PeopleOffboardingService via a scoped resolve would cycle.
        // Return a focused DTO; controller/frontend also refresh via GET settlement.
        var row = await RequireCaseAsync(offboardingId, cancellationToken);
        var settlement = await db.FullAndFinalSettlements.AsNoTracking()
            .FirstAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
        var lines = ParseLines(settlement.LinesJson);
        if (lines.Count == 0) lines = DefaultLines();
        var calculation = SettlementCalculationSnapshotMapper.ToDto(settlement, lines, calculatedByDisplayName: null);
        var editor = CanEditSettlement();
        var canEdit = editor && ExitSettlementRules.IsEditable(settlement.Status);
        var canSubmit = editor && ExitSettlementRules.CanSubmit(settlement.Status)
                        && lines.Any(line => line.Amount != 0);
        return new PeopleSettlementDto(
            settlement.PublicId,
            settlement.Status,
            settlement.SettlementDate,
            settlement.GrossAmount,
            settlement.DeductionAmount,
            settlement.NetAmount,
            settlement.PaymentReference,
            settlement.Remarks,
            null,
            null,
            lines,
            canEdit,
            canSubmit,
            false,
            false,
            null,
            null,
            editor && ExitSettlementRules.CanCalculate(settlement.Status),
            calculation,
            row.LastWorkingDate);
    }

    async Task<DateOnly?> ResolvePaidThroughDateAsync(
        long companyId,
        long employeeId,
        DateOnly confirmedLwd,
        CancellationToken cancellationToken)
    {
        _ = confirmedLwd;
        // Only trust Released payroll runs — do not guess from Draft/Processing.
        var ends = await (
            from line in db.PayrollLines.AsNoTracking()
            join run in db.PayrollRuns.AsNoTracking() on line.PayrollRunId equals run.Id
            where line.CompanyId == companyId
                  && line.EmployeeId == employeeId
                  && !line.IsDeleted
                  && !run.IsDeleted
                  && run.Status == PeoplePayrollRules.Released
            select run.PeriodEnd
        ).ToListAsync(cancellationToken);
        return ends.Count == 0 ? null : ends.Max();
    }

    bool CanEditSettlement() =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Create)
        || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
        || currentUser.Roles.Any(role =>
            role.Contains("HR", StringComparison.OrdinalIgnoreCase)
            || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase));

    async Task<string?> ResolveStructureNameAsync(long companyId, long employeeId, CancellationToken cancellationToken)
    {
        var salary = await db.EmployeeSalaries.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted && row.SalaryStatus == "Active")
            .OrderByDescending(row => row.EffectiveFrom)
            .Select(row => row.SalaryStructureId)
            .FirstOrDefaultAsync(cancellationToken);
        if (salary is null) return null;
        return await db.SalaryStructures.AsNoTracking()
            .Where(row => row.Id == salary.Value && row.CompanyId == companyId)
            .Select(row => row.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }

    async Task<List<FinalSettlementRecoveryRules.RecoveryCandidate>> CollectRecoveriesAsync(
        OffboardingRow row,
        long employeeId,
        DateOnly confirmedLwd,
        IReadOnlyDictionary<Guid, string> exclusions,
        CancellationToken cancellationToken)
    {
        var items = new List<FinalSettlementRecoveryRules.RecoveryCandidate>();

        var loans = await db.Loans.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId && item.EmployeeId == employeeId && !item.IsDeleted)
            .Select(item => new { item.PublicId, item.LoanType, item.Status, item.OutstandingBalance })
            .ToListAsync(cancellationToken);
        foreach (var loan in loans)
        {
            var candidate = FinalSettlementRecoveryRules.EvaluateLoan(
                loan.PublicId, loan.LoanType, loan.Status, loan.OutstandingBalance,
                companyLoanSettlementPolicyAllowsFullBalance: false);
            if (candidate is not null) items.Add(MaybeExclude(candidate, exclusions));
        }

        var bonuses = await (
            from bonus in db.Bonus.AsNoTracking()
            where bonus.CompanyId == row.CompanyId && bonus.EmployeeId == employeeId && !bonus.IsDeleted
            join run in db.PayrollRuns.AsNoTracking() on bonus.ApplyPayrollRunId equals run.Id into runs
            from run in runs.DefaultIfEmpty()
            select new { bonus.PublicId, bonus.BonusType, bonus.Status, bonus.Amount, bonus.ApplyPayrollRunId, RunStatus = run != null ? run.Status : null }
        ).ToListAsync(cancellationToken);
        foreach (var bonus in bonuses)
        {
            var candidate = FinalSettlementRecoveryRules.EvaluateBonus(
                bonus.PublicId, bonus.BonusType, bonus.Status, bonus.Amount, bonus.ApplyPayrollRunId, bonus.RunStatus);
            if (candidate is not null
                && candidate.Eligibility is not FinalSettlementRecoveryRules.AlreadyPaid)
                items.Add(MaybeExclude(candidate, exclusions));
            else if (candidate is not null)
                items.Add(candidate); // retain AlreadyPaid for audit visibility, AppliedAmount 0
        }

        var adjustments = await (
            from adj in db.PayrollAdjustments.AsNoTracking()
            where adj.CompanyId == row.CompanyId && adj.EmployeeId == employeeId && !adj.IsDeleted
            join run in db.PayrollRuns.AsNoTracking() on adj.ApplyPayrollRunId equals run.Id into runs
            from run in runs.DefaultIfEmpty()
            select new
            {
                adj.PublicId,
                adj.AdjustmentType,
                adj.Status,
                adj.Amount,
                adj.Reason,
                adj.ApplyPayrollRunId,
                RunStatus = run != null ? run.Status : null
            }
        ).ToListAsync(cancellationToken);
        foreach (var adj in adjustments)
        {
            var candidate = FinalSettlementRecoveryRules.EvaluateAdjustment(
                adj.PublicId, adj.AdjustmentType, adj.Status, adj.Amount, adj.Reason, adj.ApplyPayrollRunId, adj.RunStatus);
            if (candidate is null) continue;
            if (candidate.Eligibility == FinalSettlementRecoveryRules.AlreadyPaid)
                items.Add(candidate);
            else
                items.Add(MaybeExclude(candidate, exclusions));
        }

        var assets = await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id into assetJoin
            from asset in assetJoin.DefaultIfEmpty()
            where allocation.CompanyId == row.CompanyId
                  && allocation.EmployeeId == employeeId
                  && !allocation.IsDeleted
            select new
            {
                allocation.PublicId,
                AssetCode = asset != null ? asset.AssetCode : null,
                allocation.AllocationStatus,
                allocation.IsCurrent,
                allocation.RecoveryCost
            }
        ).ToListAsync(cancellationToken);
        foreach (var asset in assets)
        {
            var candidate = FinalSettlementRecoveryRules.EvaluateAssetRecovery(
                asset.PublicId, asset.AssetCode, asset.AllocationStatus, asset.IsCurrent, asset.RecoveryCost);
            if (candidate is not null) items.Add(MaybeExclude(candidate, exclusions));
        }

        var noticeWaived = await db.OffboardingExceptions.AsNoTracking()
            .AnyAsync(item => item.OffboardingId == row.Id
                              && !item.IsDeleted
                              && item.Category.Contains("Notice")
                              && (item.Status == "RESOLVED" || item.Status == "Resolved"),
                cancellationToken);
        var policyDays = await db.OffboardingNoticePolicies.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId
                           && item.IsActive
                           && !item.IsDeleted
                           && item.SeparationType == row.SeparationType)
            .Select(item => (int?)item.NoticeDays)
            .FirstOrDefaultAsync(cancellationToken);
        var notice = FinalSettlementRecoveryRules.EvaluateNotice(
            row.NoticePeriodDays,
            policyDays,
            row.NoticePeriodStartDate,
            confirmedLwd,
            noticeWaived,
            dailyRate: null);
        items.Add(new FinalSettlementRecoveryRules.RecoveryCandidate(
            "Notice",
            FinalSettlementRecoveryRules.NoticeRecoveryLineKey,
            FinalSettlementRecoveryRules.KindDeduction,
            row.PublicId,
            "OffboardingNotice",
            $"shortfall {notice.ShortfallDays} day(s)",
            notice.SuggestedAmount,
            notice.AppliedAmount,
            notice.Eligibility,
            notice.Explanation));

        return items;
    }

    static FinalSettlementRecoveryRules.RecoveryCandidate MaybeExclude(
        FinalSettlementRecoveryRules.RecoveryCandidate candidate,
        IReadOnlyDictionary<Guid, string> exclusions)
    {
        if (!exclusions.TryGetValue(candidate.SourceId, out var reason))
            return candidate;
        return candidate with
        {
            AppliedAmount = 0,
            Eligibility = FinalSettlementRecoveryRules.Excluded,
            Explanation = $"{candidate.Explanation} Excluded: {reason}"
        };
    }

    static List<string> BuildWarnings(IEnumerable<FinalSettlementRecoveryRules.RecoveryCandidate> recoveries) =>
        recoveries
            .Where(item => item.Eligibility is FinalSettlementRecoveryRules.RequiresHrReview
                or FinalSettlementRecoveryRules.SuggestedRequiresReview)
            .Select(item => $"{item.Category}: {item.Explanation}")
            .Distinct()
            .ToList();

    async Task<List<FinalSettlementEncashmentRules.EncashmentAssessment>> AssessLeaveEncashmentsAsync(
        long companyId,
        long employeeId,
        DateOnly confirmedLwd,
        decimal masterSalary,
        decimal basicSalary,
        CancellationToken cancellationToken)
    {
        var year = (short)confirmedLwd.Year;
        var balances = await (
            from balance in db.LeaveBalances.AsNoTracking()
            join leaveType in db.LeaveTypes.AsNoTracking() on balance.LeaveTypeId equals leaveType.Id
            where balance.CompanyId == companyId
                  && balance.EmployeeId == employeeId
                  && balance.BalanceYear == year
                  && !balance.IsDeleted
                  && !leaveType.IsDeleted
                  && leaveType.IsActive
            select new
            {
                leaveType.PublicId,
                leaveType.Id,
                leaveType.Code,
                leaveType.Name,
                leaveType.IsEncashable,
                leaveType.IsPaid,
                balance.EntitledDays,
                balance.CarriedForwardDays,
                balance.UsedDays,
                Remaining = balance.RemainingDays ?? (balance.EntitledDays + balance.CarriedForwardDays - balance.UsedDays)
            }
        ).ToListAsync(cancellationToken);

        var priorEncash = await db.LeaveEncashments.AsNoTracking()
            .Where(item => item.CompanyId == companyId
                           && item.EmployeeId == employeeId
                           && !item.IsDeleted
                           && FinalSettlementEncashmentRules.ConsumedEncashmentStatuses.Contains(item.Status))
            .GroupBy(item => item.LeaveTypeId)
            .Select(group => new { LeaveTypeId = group.Key, Days = group.Sum(item => item.Days) })
            .ToListAsync(cancellationToken);
        var priorMap = priorEncash.ToDictionary(item => item.LeaveTypeId, item => item.Days);

        var policies = await db.LeaveEncashmentSettlementPolicies.AsNoTracking()
            .Where(item => item.CompanyId == companyId
                           && item.IsActive
                           && !item.IsDeleted
                           && item.EffectiveFrom <= confirmedLwd
                           && (item.EffectiveTo == null || item.EffectiveTo >= confirmedLwd))
            .Select(item => new FinalSettlementEncashmentRules.EncashmentPolicyInput(
                item.PublicId,
                item.LeaveTypeId,
                item.MaxEncashableDays,
                item.SalaryBasis,
                item.DayDivisor,
                item.RoundDecimals))
            .ToListAsync(cancellationToken);

        var results = new List<FinalSettlementEncashmentRules.EncashmentAssessment>();
        foreach (var balance in balances.Where(item => item.IsEncashable))
        {
            priorMap.TryGetValue(balance.Id, out var already);
            var input = new FinalSettlementEncashmentRules.LeaveBalanceInput(
                balance.PublicId,
                balance.Id,
                balance.Code,
                balance.Name,
                balance.IsEncashable,
                balance.IsPaid,
                balance.EntitledDays,
                balance.CarriedForwardDays,
                balance.UsedDays,
                balance.Remaining,
                already);
            var policy = FinalSettlementEncashmentRules.SelectPolicy(policies, balance.Id);
            results.Add(FinalSettlementEncashmentRules.AssessLeaveType(input, policy, masterSalary, basicSalary));
        }

        if (results.Count == 0 && !balances.Any(item => item.IsEncashable))
        {
            results.Add(new FinalSettlementEncashmentRules.EncashmentAssessment(
                Guid.Empty, 0, "N/A", "No encashable leave types",
                0, 0, 0, 0, null, null, null, 0, 0,
                FinalSettlementRecoveryRules.RequiresHrReview,
                "No active encashable leave types / LeaveBalance rows for the LWD year were found.",
                "n/a"));
        }

        return results;
    }

    static List<FinalSettlementEncashmentRules.StatutoryAssessment> AssessStatutory(PayLineResult? payResult)
    {
        if (payResult is null) return [];
        return payResult.Lines
            .Where(line => line.ComponentType.Equals("Deduction", StringComparison.OrdinalIgnoreCase)
                           || line.ComponentType.Equals("Employer", StringComparison.OrdinalIgnoreCase)
                           || FinalSettlementEncashmentRules.IsEmployeeStatutoryCode(line.Code))
            .Select(line => FinalSettlementEncashmentRules.MapStatutoryLine(line.Code, line.Name, line.Amount, line.ComponentType))
            .Where(item => item.Amount > 0 || item.Eligibility != FinalSettlementRecoveryRules.Excluded)
            .ToList();
    }

    static void EnsureDefaultLineKeys(List<PeopleSettlementLineDto> lines)
    {
        foreach (var template in DefaultLines())
        {
            if (lines.Any(line => string.Equals(line.Key, template.Key, StringComparison.OrdinalIgnoreCase)))
                continue;
            lines.Add(template);
        }
    }

    static void ApplyEngineLine(
        List<PeopleSettlementLineDto> lines,
        string key,
        string label,
        string kind,
        decimal amount,
        ISet<string> manualKeys)
    {
        if (manualKeys.Contains(key))
            return;
        var idx = lines.FindIndex(line => string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            lines.Add(new PeopleSettlementLineDto(key, label, kind, amount));
        else
            lines[idx] = lines[idx] with { Amount = amount, Label = lines[idx].Label, Kind = kind };
    }

    static SettlementCalculationSnapshotMapper.Snapshot BuildSnapshot(
        OffboardingRow row,
        Employee employee,
        FinalSettlementPeriodRules.EligiblePeriod period,
        PayLineResult? pay,
        AttendanceInput attendance,
        int attendanceRows,
        decimal masterSalary,
        string? structureName,
        decimal pendingSalary,
        decimal? previousEngineAmount,
        IReadOnlyList<SettlementCalculationSnapshotMapper.SnapshotRecoveryItem> recoveries,
        IReadOnlyList<string> manualLineKeys,
        IReadOnlyDictionary<string, decimal> engineLineAmounts,
        IReadOnlyList<string> warnings,
        IReadOnlyList<SettlementCalculationSnapshotMapper.SnapshotLeaveEncashment> leaveEncashments,
        IReadOnlyList<SettlementCalculationSnapshotMapper.SnapshotStatutoryItem> statutoryItems)
    {
        var earnings = pay?.Lines
            .Where(line => line.ComponentType.Equals("Earning", StringComparison.OrdinalIgnoreCase)
                           || line.ComponentType.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase))
            .Select(line => new SettlementCalculationSnapshotMapper.SnapshotComponent(line.Code, line.Name, line.ComponentType, line.Amount))
            .ToList() ?? [];
        var deductions = pay?.Lines
            .Where(line => line.ComponentType.Equals("Deduction", StringComparison.OrdinalIgnoreCase))
            .Select(line => new SettlementCalculationSnapshotMapper.SnapshotComponent(line.Code, line.Name, line.ComponentType, line.Amount))
            .ToList() ?? [];

        return new SettlementCalculationSnapshotMapper.Snapshot(
            row.PublicId,
            employee.PublicId,
            period.PeriodStart,
            period.PeriodEnd,
            period.ConfirmedLwd,
            period.PaidThroughDate,
            period.JoinDate,
            period.BasisNote,
            masterSalary > 0 ? masterSalary : pay?.MasterSalary ?? 0,
            structureName,
            pay?.GrossEarnings ?? 0,
            pay?.TotalDeductions ?? 0,
            pay?.NetPay ?? 0,
            pendingSalary,
            previousEngineAmount,
            DateTime.UtcNow,
            new SettlementCalculationSnapshotMapper.SnapshotAttendance(
                attendance.WorkingDays,
                attendance.DaysWorked,
                attendance.LeaveDays,
                attendance.LateDays,
                attendance.PaidLeaveDays,
                attendance.NightShiftDays,
                attendanceRows),
            earnings,
            deductions,
            "SalaryCalculationEngine",
            "pending_salary=GrossEarnings; leave_encashment from LeaveBalance+policy; statutory_deduction=employee PF/ESI/PT/TDS from engine (not employer).",
            recoveries,
            manualLineKeys,
            engineLineAmounts,
            warnings,
            leaveEncashments,
            statutoryItems);
    }

    static List<PeopleSettlementLineDto> DefaultLines() =>
    [
        new(FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending / notice-period salary", "EARNING", 0),
        new(FinalSettlementRecoveryRules.LeaveEncashmentLineKey, "Leave encashment", "EARNING", 0),
        new(FinalSettlementRecoveryRules.BonusLineKey, "Bonus / incentives payable", "EARNING", 0),
        new(FinalSettlementEncashmentRules.StatutoryDeductionLineKey, "Employee statutory deductions", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.NoticeRecoveryLineKey, "Notice period recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.AssetRecoveryLineKey, "Asset recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.LoanRecoveryLineKey, "Loan recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.OtherDeductionLineKey, "Other deductions", "DEDUCTION", 0)
    ];

    static List<PeopleSettlementLineDto> ParseLines(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<PeopleSettlementLineDto>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    static void ApplyTotals(FullAndFinalSettlement settlement, IReadOnlyList<PeopleSettlementLineDto> lines)
    {
        settlement.GrossAmount = lines.Where(line => line.Kind == "EARNING").Sum(line => line.Amount);
        settlement.DeductionAmount = lines.Where(line => line.Kind == "DEDUCTION").Sum(line => line.Amount);
        settlement.NetAmount = settlement.GrossAmount - settlement.DeductionAmount;
    }

    async Task<OffboardingRow> RequireCaseAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Offboardings.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
                  ?? throw new KeyNotFoundException("Offboarding case was not found.");
        if (!currentUser.IsSystemAdmin
            && currentUser.CompanyId is long companyId
            && companyId != row.CompanyId)
            throw new KeyNotFoundException("Offboarding case was not found.");
        return row;
    }

    void RequireSettlementEditor()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Create)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve))
            return;
        if (currentUser.Roles.Any(role =>
                role.Contains("HR", StringComparison.OrdinalIgnoreCase)
                || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)))
            return;
        throw new ProfileRuleException("You are not authorized to calculate settlements.");
    }

}
