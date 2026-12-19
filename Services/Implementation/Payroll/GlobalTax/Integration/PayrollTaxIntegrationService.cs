#nullable enable
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Payroll.GlobalTax.Engine;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Integration;

public interface IPayrollTaxIntegrationService
{
    Task<ReadinessResultDto> EvaluateReadinessAsync(string countryCode, CancellationToken cancellationToken);
    Task<IntegrationRunDto> StartIntegrationAsync(StartIntegrationRequest request, CancellationToken cancellationToken);
    Task<IntegrationRunDto?> GetRunAsync(Guid publicId, CancellationToken cancellationToken);
    Task<IReadOnlyList<IntegrationRunDto>> ListRunsAsync(int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<IntegrationEmployeeDto>> ListEmployeesAsync(Guid runPublicId, CancellationToken cancellationToken);
    Task<UatSessionDto> CreateUatSessionAsync(Guid? payrollRunPublicId, string countryCode, string? taxYear, string? notes, CancellationToken cancellationToken);
    Task<UatSessionDto> StartUatAsync(Guid sessionPublicId, CancellationToken cancellationToken);
    Task<UatSessionDto> TransitionUatAsync(Guid sessionPublicId, string action, string? reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<UatSessionDto>> ListUatSessionsAsync(int take, CancellationToken cancellationToken);
    Task<ActivationDto> GetOrCreateActivationAsync(string countryCode, CancellationToken cancellationToken);
    Task<ActivationDto> RequestActivationAsync(string countryCode, string mode, string reason, DateOnly? effectiveFrom, CancellationToken cancellationToken);
    Task<ActivationDto> TransitionActivationAsync(Guid publicId, string action, string? reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<ActivationDto>> ListActivationsAsync(CancellationToken cancellationToken);
    Task<MonitoringDashboardDto> GetMonitoringAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Phase I/J/K adapter + UAT + rollout. Never writes India TDS V1 or changes payroll net pay
/// unless Production mode is explicitly unlocked (blocked while Phase H packs are Unvalidated).
/// </summary>
public sealed class PayrollTaxIntegrationService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ITaxCalculationOrchestrator orchestrator) : IPayrollTaxIntegrationService
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<ReadinessResultDto> EvaluateReadinessAsync(string countryCode, CancellationToken cancellationToken)
    {
        var companyId = scope.CompanyId;
        var country = countryCode.Trim().ToUpperInvariant();
        var legal = await ResolveLegalStatusAsync(country, cancellationToken);
        var items = new List<ReadinessItemDto>();

        var published = await db.TaxRuleVersionRecords.AsNoTracking()
            .AnyAsync(v => !v.IsDeleted && v.CompanyId == companyId && v.CountryCode == country
                           && v.Status == GlobalTaxVersionLifecycle.Published
                           && v.SnapshotPublicId != null, cancellationToken);
        items.Add(Item("published_config", "Published configuration snapshot", true, published,
            published ? "Published RuleVersion with snapshot found." : "No published snapshot.",
            "Publish a RuleVersion for this country/template."));

        var mapping = await db.TaxConfigRecords.AsNoTracking()
            .AnyAsync(r => !r.IsDeleted && r.CompanyId == companyId && r.CountryCode == country
                           && r.ScreenKey == "TaxMapping", cancellationToken);
        items.Add(Item("tax_mapping", "Tax mapping records", true, mapping,
            mapping ? "Mapping rows present." : "No Tax Mapping rows.",
            "Configure Tax Mapping for payroll components."));

        var assignment = await db.TaxConfigRecords.AsNoTracking()
            .AnyAsync(r => !r.IsDeleted && r.CompanyId == companyId && r.CountryCode == country
                           && r.ScreenKey == "Assignments", cancellationToken);
        items.Add(Item("assignment", "Tax assignment", true, assignment,
            assignment ? "Assignment present." : "No Assignments row.",
            "Create an Assignments configuration."));

        var legalOk = legal is TaxPackLegalStatuses.ApprovedForPilot or TaxPackLegalStatuses.FinanceReviewed;
        items.Add(Item("legal_pack", "Country tax pack legal validation (Phase H)", true, legalOk,
            $"Status={legal}",
            "Complete Phase H legal validation before production withholding."));

        items.Add(Item("engineering_preview", "Engineering preview strategy available", false,
            legal == TaxPackLegalStatuses.EngineeringPreviewOnly || legalOk,
            "PublishedBandPreviewStrategy may run for Preview/Parallel only.",
            null));

        items.Add(Item("withholding_flag", "globalTaxWithholding remains product-gated", true, true,
            "Product flag defaults OFF; company FeatureWithholdingEnabled required for production mode.",
            null));

        var uatApproved = await db.PayrollTaxUatSessions.AsNoTracking()
            .AnyAsync(s => !s.IsDeleted && s.CompanyId == companyId && s.CountryCode == country
                           && (s.Status == UatSessionStatuses.Approved || s.Status == UatSessionStatuses.Completed),
                cancellationToken);
        items.Add(Item("uat_approved", "Parallel UAT approved", true, uatApproved,
            uatApproved ? "UAT session approved." : "No approved UAT session.",
            "Run parallel UAT and obtain approval."));

        var passed = items.Where(i => i.Required).All(i => i.Passed);
        // Legal pack required for full Ready; without it readiness cannot pass for production.
        if (!legalOk) passed = false;

        return new ReadinessResultDto(passed, legal, items);
    }

    public async Task<IntegrationRunDto> StartIntegrationAsync(
        StartIntegrationRequest request, CancellationToken cancellationToken)
    {
        var companyId = scope.CompanyId;
        var country = request.CountryCode.Trim().ToUpperInvariant();
        var mode = string.IsNullOrWhiteSpace(request.IntegrationMode)
            ? IntegrationModes.Parallel
            : request.IntegrationMode.Trim();

        var legal = await ResolveLegalStatusAsync(country, cancellationToken);
        if (string.Equals(mode, IntegrationModes.Production, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production Global Tax withholding is blocked: Phase H country packs are not legally validated for activation, " +
                "and FeatureWithholdingEnabled + approvals are required. Use Preview or Parallel.");
        }

        if (mode is not (IntegrationModes.Preview or IntegrationModes.Parallel))
            throw new InvalidOperationException($"Unsupported integration mode '{mode}'.");

        PayrollRun? run = null;
        if (request.PayrollRunPublicId is Guid runPid)
        {
            run = await db.PayrollRuns.AsNoTracking()
                .FirstOrDefaultAsync(r => r.PublicId == runPid && r.CompanyId == companyId && !r.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Payroll run was not found for this company.");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var periodStart = run?.PeriodStart ?? new DateOnly(today.Year, today.Month, 1);
        var periodEnd = run?.PeriodEnd ?? periodStart.AddMonths(1).AddDays(-1);

        var integration = new PayrollTaxIntegrationRun
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            PayrollRunPublicId = run?.PublicId,
            PayrollRunId = run?.Id,
            CountryCode = country,
            JurisdictionCode = request.JurisdictionCode,
            TaxYear = request.TaxYear,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            IntegrationMode = mode,
            Status = IntegrationRunStatuses.Processing,
            TaxPackCode = $"{country}_PACK",
            TaxPackVersion = "preview-unvalidated",
            TaxPackLegalStatus = legal,
            AffectsNetPay = false, // always false until production unlock
            StartedDate = DateTime.UtcNow,
            RequestedBy = scope.UserId,
            CreatedDate = DateTime.UtcNow
        };
        db.PayrollTaxIntegrationRuns.Add(integration);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("IntegrationRun", integration.PublicId, "Start", null, integration.Status, cancellationToken);

        try
        {
            var lines = run is null
                ? []
                : await db.PayrollLines.AsNoTracking()
                    .Where(l => l.PayrollRunId == run.Id && l.CompanyId == companyId && !l.IsDeleted)
                    .ToListAsync(cancellationToken);

            if (lines.Count == 0 && run is not null)
            {
                integration.Status = IntegrationRunStatuses.Failed;
                integration.ErrorCode = "NO_LINES";
                integration.ErrorMessage = "Payroll run has no employee lines to integrate.";
                integration.CompletedDate = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                return MapRun(integration);
            }

            // If no payroll run, create a dry-run with empty employee set (still auditable).
            var ok = 0;
            var fail = 0;
            foreach (var line in lines)
            {
                var empResult = await ProcessEmployeeAsync(
                    integration, line, request.TemplateCode, request.IdempotencyKeyPrefix, cancellationToken);
                db.PayrollTaxIntegrationEmployees.Add(empResult);
                if (empResult.Status == "Completed") ok++;
                else fail++;
            }

            integration.EmployeeCount = lines.Count;
            integration.SuccessCount = ok;
            integration.FailureCount = fail;
            integration.Status = fail > 0 && ok == 0 ? IntegrationRunStatuses.Failed : IntegrationRunStatuses.Completed;
            integration.CompletedDate = DateTime.UtcNow;

            var first = db.PayrollTaxIntegrationEmployees.Local
                .FirstOrDefault(e => e.IntegrationRunPublicId == integration.PublicId && e.RuleVersionPublicId != null);
            if (first is not null)
            {
                integration.RuleVersionPublicId = first.RuleVersionPublicId;
                integration.ConfigSnapshotPublicId = first.ConfigSnapshotPublicId;
            }

            await db.SaveChangesAsync(cancellationToken);
            await AuditAsync("IntegrationRun", integration.PublicId, "Complete", null, integration.Status, cancellationToken);
            return MapRun(integration);
        }
        catch (Exception ex)
        {
            integration.Status = IntegrationRunStatuses.Failed;
            integration.ErrorCode = "INTEGRATION_FAILED";
            integration.ErrorMessage = ex.Message;
            integration.CompletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    async Task<PayrollTaxIntegrationEmployee> ProcessEmployeeAsync(
        PayrollTaxIntegrationRun run,
        PayrollLine line,
        string? templateCode,
        string idemPrefix,
        CancellationToken cancellationToken)
    {
        var amountRows = await (
            from c in db.PayrollLineComponents.AsNoTracking()
            join pc in db.PayrollComponents.AsNoTracking() on c.PayrollComponentId equals pc.Id
            where c.PayrollLineId == line.Id && !c.IsDeleted && !pc.IsDeleted
            group c by pc.Code into g
            select new { Code = g.Key, Amount = g.Sum(x => x.Amount) }
        ).ToListAsync(cancellationToken);
        var amounts = amountRows.ToDictionary(x => x.Code, x => x.Amount, StringComparer.OrdinalIgnoreCase);

        var existingTds = ExtractTds(line.CalculationTrace);
        var emp = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == line.EmployeeId && e.CompanyId == run.CompanyId, cancellationToken);

        var row = new PayrollTaxIntegrationEmployee
        {
            PublicId = Guid.NewGuid(),
            CompanyId = run.CompanyId,
            IntegrationRunPublicId = run.PublicId,
            EmployeeId = line.EmployeeId,
            EmployeeCode = emp?.EmployeeCode,
            EmployeeName = emp is null ? null : $"{emp.FirstName} {emp.LastName}".Trim(),
            CountryCode = run.CountryCode,
            ExistingTdsWithheld = existingTds,
            Status = "Pending",
            CreatedDate = DateTime.UtcNow
        };

        var calcReq = new TaxCalculationRequest(
            run.CompanyId,
            line.EmployeeId,
            emp?.PublicId,
            run.CountryCode,
            run.JurisdictionCode,
            run.TaxYear,
            run.PeriodStart,
            run.PeriodEnd,
            templateCode,
            TaxCalculationModes.Preview,
            $"{idemPrefix}:{run.PublicId:N}:{line.EmployeeId}",
            amounts,
            StrategyCodeHint: "PublishedBandPreview",
            PersistLedger: false); // UAT/parallel: never write production ledger as live withholding

        var outcome = await orchestrator.CalculateAsync(calcReq, cancellationToken);
        if (outcome.Status == TaxCalculationStatuses.Failed)
        {
            row.Status = "Failed";
            row.ErrorCode = outcome.ErrorCode;
            row.ErrorMessage = outcome.ErrorMessage;
            row.ReconciliationStatus = "Failed";
            row.DifferenceClass = "CalculationFailure";
            return row;
        }

        row.Status = "Completed";
        row.GlobalTaxableIncome = outcome.TaxableBase;
        row.GlobalTaxLiability = outcome.TaxLiability;
        row.GlobalTaxWithheld = outcome.TaxWithheld;
        row.CalculationPublicId = outcome.CalculationPublicId;
        row.CalcSnapshotPublicId = outcome.SnapshotPublicId;
        row.RuleVersionPublicId = outcome.RuleVersionPublicId;
        row.ConfigSnapshotPublicId = outcome.ConfigSnapshotPublicId;
        row.StrategyCode = outcome.StrategyCode;
        row.TraceSummary = string.Join("\n", outcome.Trace.Take(40));
        row.DifferenceAmount = (outcome.TaxWithheld ?? 0m) - (existingTds ?? 0m);
        var diff = ClassifyDifference(existingTds, outcome.TaxWithheld, outcome.StrategyCode);
        row.DifferenceClass = diff.Class;
        row.ReconciliationStatus = Math.Abs(row.DifferenceAmount ?? 0m) < 0.01m ? "Matched" : "Difference";
        return row;
    }

    public async Task<IntegrationRunDto?> GetRunAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await db.PayrollTaxIntegrationRuns.AsNoTracking()
            .FirstOrDefaultAsync(r => r.PublicId == publicId && r.CompanyId == scope.CompanyId && !r.IsDeleted, cancellationToken);
        return row is null ? null : MapRun(row);
    }

    public async Task<IReadOnlyList<IntegrationRunDto>> ListRunsAsync(int take, CancellationToken cancellationToken)
    {
        var rows = await db.PayrollTaxIntegrationRuns.AsNoTracking()
            .Where(r => r.CompanyId == scope.CompanyId && !r.IsDeleted)
            .OrderByDescending(r => r.CreatedDate)
            .Take(Math.Clamp(take, 1, 200))
            .ToListAsync(cancellationToken);
        return rows.Select(MapRun).ToList();
    }

    public async Task<IReadOnlyList<IntegrationEmployeeDto>> ListEmployeesAsync(
        Guid runPublicId, CancellationToken cancellationToken)
    {
        _ = await GetRunAsync(runPublicId, cancellationToken)
            ?? throw new KeyNotFoundException("Integration run was not found.");
        var rows = await db.PayrollTaxIntegrationEmployees.AsNoTracking()
            .Where(e => e.IntegrationRunPublicId == runPublicId && e.CompanyId == scope.CompanyId && !e.IsDeleted)
            .OrderBy(e => e.EmployeeCode)
            .ToListAsync(cancellationToken);
        return rows.Select(e => new IntegrationEmployeeDto(
            e.PublicId, e.EmployeeId, e.EmployeeCode, e.EmployeeName,
            e.ExistingTdsWithheld, e.GlobalTaxableIncome, e.GlobalTaxLiability, e.GlobalTaxWithheld,
            e.DifferenceAmount, e.DifferenceClass, e.Status, e.ReconciliationStatus, e.StrategyCode,
            e.CalculationPublicId, e.ErrorCode, e.ErrorMessage, e.TraceSummary)).ToList();
    }

    public async Task<UatSessionDto> CreateUatSessionAsync(
        Guid? payrollRunPublicId, string countryCode, string? taxYear, string? notes, CancellationToken cancellationToken)
    {
        var session = new PayrollTaxUatSession
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            CountryCode = countryCode.Trim().ToUpperInvariant(),
            TaxYear = taxYear,
            PayrollRunPublicId = payrollRunPublicId,
            Status = UatSessionStatuses.Draft,
            Notes = notes,
            CreatedBy = scope.UserId,
            CreatedDate = DateTime.UtcNow
        };
        if (payrollRunPublicId is Guid pid)
        {
            var run = await db.PayrollRuns.AsNoTracking()
                .FirstOrDefaultAsync(r => r.PublicId == pid && r.CompanyId == scope.CompanyId && !r.IsDeleted, cancellationToken);
            session.PayrollRunId = run?.Id;
        }
        db.PayrollTaxUatSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("UatSession", session.PublicId, "Create", null, session.Status, cancellationToken);
        return MapUat(session);
    }

    public async Task<UatSessionDto> StartUatAsync(Guid sessionPublicId, CancellationToken cancellationToken)
    {
        var session = await RequireUatAsync(sessionPublicId, cancellationToken);
        if (session.Status is not (UatSessionStatuses.Draft or UatSessionStatuses.Ready or UatSessionStatuses.Rejected))
            throw new InvalidOperationException($"Cannot start UAT from status '{session.Status}'.");

        session.Status = UatSessionStatuses.Processing;
        await db.SaveChangesAsync(cancellationToken);

        var integration = await StartIntegrationAsync(new StartIntegrationRequest(
            session.PayrollRunPublicId,
            session.CountryCode,
            IntegrationModes.Parallel,
            session.TaxYear,
            null,
            null,
            $"uat-{session.PublicId:N}"), cancellationToken);

        session.IntegrationRunPublicId = integration.PublicId;
        session.ConfigSnapshotPublicId = integration.ConfigSnapshotPublicId;
        session.TaxPackVersion = "preview-unvalidated";
        session.Status = integration.Status == IntegrationRunStatuses.Completed
            ? UatSessionStatuses.ReconciliationPending
            : UatSessionStatuses.Calculated;
        if (integration.FailureCount > 0 && integration.SuccessCount == 0)
            session.Status = UatSessionStatuses.Calculated;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("UatSession", session.PublicId, "Start", null, session.Status, cancellationToken);
        return MapUat(session);
    }

    public async Task<UatSessionDto> TransitionUatAsync(
        Guid sessionPublicId, string action, string? reason, CancellationToken cancellationToken)
    {
        var session = await RequireUatAsync(sessionPublicId, cancellationToken);
        var act = action.Trim().ToLowerInvariant();
        var legal = await ResolveLegalStatusAsync(session.CountryCode, cancellationToken);

        session.Status = (act, session.Status) switch
        {
            ("review", UatSessionStatuses.ReconciliationPending) => UatSessionStatuses.UnderReview,
            ("review", UatSessionStatuses.Calculated) => UatSessionStatuses.UnderReview,
            ("approve", UatSessionStatuses.UnderReview) => ApproveUat(session, scope.UserId, legal),
            ("approve", UatSessionStatuses.ReconciliationPending) => ApproveUat(session, scope.UserId, legal),
            ("reject", UatSessionStatuses.UnderReview) => RejectUat(session, scope.UserId, reason),
            ("reject", UatSessionStatuses.ReconciliationPending) => RejectUat(session, scope.UserId, reason),
            ("complete", UatSessionStatuses.Approved) => UatSessionStatuses.Completed,
            ("cancel", _) when session.Status is not (UatSessionStatuses.Approved or UatSessionStatuses.Completed)
                => UatSessionStatuses.Cancelled,
            _ => throw new InvalidOperationException($"Invalid UAT transition '{action}' from '{session.Status}'.")
        };

        if (session.Status == UatSessionStatuses.Completed)
            session.CompletedDate = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("UatSession", session.PublicId, act, null, session.Status, cancellationToken);
        return MapUat(session);
    }

    static string ApproveUat(PayrollTaxUatSession session, long? userId, string legal)
    {
        // Technical parallel UAT may be approved; legal accuracy for production remains blocked while Phase H incomplete.
        _ = legal;
        session.ApprovedBy = userId;
        session.ApprovedDate = DateTime.UtcNow;
        return UatSessionStatuses.Approved;
    }

    static string RejectUat(PayrollTaxUatSession session, long? userId, string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Rejection reason is required.");
        session.RejectedBy = userId;
        session.RejectionReason = reason.Trim();
        session.RejectedDate = DateTime.UtcNow;
        return UatSessionStatuses.Rejected;
    }

    public async Task<IReadOnlyList<UatSessionDto>> ListUatSessionsAsync(int take, CancellationToken cancellationToken)
    {
        var rows = await db.PayrollTaxUatSessions.AsNoTracking()
            .Where(s => s.CompanyId == scope.CompanyId && !s.IsDeleted)
            .OrderByDescending(s => s.CreatedDate)
            .Take(Math.Clamp(take, 1, 200))
            .ToListAsync(cancellationToken);
        return rows.Select(MapUat).ToList();
    }

    public async Task<ActivationDto> GetOrCreateActivationAsync(string countryCode, CancellationToken cancellationToken)
    {
        var country = countryCode.Trim().ToUpperInvariant();
        var row = await db.PayrollTaxActivations
            .FirstOrDefaultAsync(a => a.CompanyId == scope.CompanyId && a.CountryCode == country && !a.IsDeleted, cancellationToken);
        if (row is not null) return MapAct(row);

        var readiness = await EvaluateReadinessAsync(country, cancellationToken);
        row = new PayrollTaxActivation
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            CountryCode = country,
            TaxPackCode = $"{country}_PACK",
            TaxPackVersion = "preview-unvalidated",
            TaxPackLegalStatus = readiness.TaxPackLegalStatus,
            ActivationMode = IntegrationModes.Parallel,
            LifecycleStatus = readiness.Passed ? RolloutLifecycle.ReadyForUat : RolloutLifecycle.NotEligible,
            FeatureWithholdingEnabled = false,
            ReadinessJson = JsonSerializer.Serialize(readiness, JsonOpts),
            ReadinessPassed = readiness.Passed,
            CreatedDate = DateTime.UtcNow
        };
        db.PayrollTaxActivations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return MapAct(row);
    }

    public async Task<ActivationDto> RequestActivationAsync(
        string countryCode, string mode, string reason, DateOnly? effectiveFrom, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Activation reason is required.");
        if (string.Equals(mode, IntegrationModes.Production, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Production activation is blocked until Phase H legal validation and Phase K approvals are complete.");

        var row = await GetTrackedActivationAsync(countryCode, cancellationToken);
        var readiness = await EvaluateReadinessAsync(countryCode, cancellationToken);
        row.ReadinessJson = JsonSerializer.Serialize(readiness, JsonOpts);
        row.ReadinessPassed = readiness.Passed;
        row.TaxPackLegalStatus = readiness.TaxPackLegalStatus;
        row.ActivationMode = IntegrationModes.Parallel;
        row.LifecycleStatus = RolloutLifecycle.ReadyForPilot;
        row.RequestedBy = scope.UserId;
        row.RequestedDate = DateTime.UtcNow;
        row.Reason = reason.Trim();
        row.EffectiveFrom = effectiveFrom;
        row.FeatureWithholdingEnabled = false;
        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("Activation", row.PublicId, "Request", null, row.LifecycleStatus, cancellationToken);
        return MapAct(row);
    }

    public async Task<ActivationDto> TransitionActivationAsync(
        Guid publicId, string action, string? reason, CancellationToken cancellationToken)
    {
        var row = await db.PayrollTaxActivations
            .FirstOrDefaultAsync(a => a.PublicId == publicId && a.CompanyId == scope.CompanyId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Activation record was not found.");

        var act = action.Trim().ToLowerInvariant();
        switch (act)
        {
            case "approve":
                if (row.RequestedBy is long maker && scope.UserId == maker)
                    throw new InvalidOperationException("Maker-checker: requester cannot approve activation.");
                GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                    "approve", scope.IsSystemAdmin, scope.Roles, scope.Permissions);
                if (string.Equals(row.ActivationMode, IntegrationModes.Production, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Production activation remains blocked.");
                row.ApprovedBy = scope.UserId;
                row.ApprovedDate = DateTime.UtcNow;
                row.LifecycleStatus = RolloutLifecycle.PilotActive;
                // Pilot does not enable live withholding
                row.FeatureWithholdingEnabled = false;
                break;
            case "reject":
                if (string.IsNullOrWhiteSpace(reason))
                    throw new InvalidOperationException("Rejection reason is required.");
                GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                    "reject", scope.IsSystemAdmin, scope.Roles, scope.Permissions);
                row.RejectedBy = scope.UserId;
                row.RejectedDate = DateTime.UtcNow;
                row.RejectionReason = reason.Trim();
                row.LifecycleStatus = RolloutLifecycle.ReadinessPending;
                break;
            case "suspend":
                GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                    "approve", scope.IsSystemAdmin, scope.Roles, scope.Permissions);
                row.SuspendedBy = scope.UserId;
                row.SuspendedDate = DateTime.UtcNow;
                row.LifecycleStatus = RolloutLifecycle.Suspended;
                row.FeatureWithholdingEnabled = false;
                row.Reason = reason;
                break;
            case "deactivate":
            case "rollback":
                GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                    "approve", scope.IsSystemAdmin, scope.Roles, scope.Permissions);
                row.FeatureWithholdingEnabled = false;
                row.LifecycleStatus = act == "rollback" ? RolloutLifecycle.Rollback : RolloutLifecycle.Deactivated;
                row.DeactivatedBy = scope.UserId;
                row.DeactivatedDate = DateTime.UtcNow;
                if (act == "rollback")
                {
                    row.RollbackBy = scope.UserId;
                    row.RollbackDate = DateTime.UtcNow;
                }
                row.Reason = reason ?? row.Reason;
                break;
            case "activate-production":
                throw new InvalidOperationException(
                    "Production Global Tax activation is disabled in this build. Phase H legal packs and explicit authorization are required.");
            default:
                throw new InvalidOperationException($"Unknown activation action '{action}'.");
        }

        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("Activation", row.PublicId, act, null, row.LifecycleStatus, cancellationToken);
        return MapAct(row);
    }

    public async Task<IReadOnlyList<ActivationDto>> ListActivationsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.PayrollTaxActivations.AsNoTracking()
            .Where(a => a.CompanyId == scope.CompanyId && !a.IsDeleted)
            .OrderBy(a => a.CountryCode)
            .ToListAsync(cancellationToken);
        return rows.Select(MapAct).ToList();
    }

    public async Task<MonitoringDashboardDto> GetMonitoringAsync(CancellationToken cancellationToken)
    {
        var companyId = scope.CompanyId;
        var runs = await db.PayrollTaxIntegrationRuns.AsNoTracking()
            .Where(r => r.CompanyId == companyId && !r.IsDeleted).ToListAsync(cancellationToken);
        var uats = await db.PayrollTaxUatSessions.AsNoTracking()
            .Where(s => s.CompanyId == companyId && !s.IsDeleted).ToListAsync(cancellationToken);
        var acts = await db.PayrollTaxActivations.AsNoTracking()
            .Where(a => a.CompanyId == companyId && !a.IsDeleted).ToListAsync(cancellationToken);

        return new MonitoringDashboardDto(
            runs.Count,
            runs.Count(r => r.Status == IntegrationRunStatuses.Completed),
            runs.Count(r => r.Status == IntegrationRunStatuses.Failed),
            runs.Count(r => r.IntegrationMode == IntegrationModes.Parallel),
            uats.Count,
            uats.Count(s => s.Status is UatSessionStatuses.Approved or UatSessionStatuses.Completed),
            acts.Count,
            acts.Count(a => a.LifecycleStatus == RolloutLifecycle.Activated),
            acts.Count(a => a.LifecycleStatus == RolloutLifecycle.Suspended),
            acts.Count(a => a.TaxPackLegalStatus is TaxPackLegalStatuses.Unvalidated
                or TaxPackLegalStatuses.EngineeringPreviewOnly));
    }

    async Task<string> ResolveLegalStatusAsync(string country, CancellationToken cancellationToken)
    {
        // Phase H incomplete: no ApprovedForPilot packs in catalog for orchestrator strategies.
        var program = await db.GlobalTaxPrograms.AsNoTracking()
            .FirstOrDefaultAsync(p => p.CountryCode == country && !p.IsDeleted, cancellationToken);
        if (program is null) return TaxPackLegalStatuses.EngineeringPreviewOnly;
        if (!program.IsImplemented || !program.IsActive)
            return TaxPackLegalStatuses.EngineeringPreviewOnly;
        return TaxPackLegalStatuses.EngineeringPreviewOnly; // never auto-elevate without Phase H report
    }

    async Task<PayrollTaxActivation> GetTrackedActivationAsync(string countryCode, CancellationToken cancellationToken)
    {
        await GetOrCreateActivationAsync(countryCode, cancellationToken);
        return await db.PayrollTaxActivations
            .FirstAsync(a => a.CompanyId == scope.CompanyId
                             && a.CountryCode == countryCode.Trim().ToUpperInvariant()
                             && !a.IsDeleted, cancellationToken);
    }

    async Task<PayrollTaxUatSession> RequireUatAsync(Guid publicId, CancellationToken cancellationToken) =>
        await db.PayrollTaxUatSessions
            .FirstOrDefaultAsync(s => s.PublicId == publicId && s.CompanyId == scope.CompanyId && !s.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("UAT session was not found.");

    async Task AuditAsync(string entityType, Guid entityId, string action, string? prev, string? next, CancellationToken ct)
    {
        db.PayrollTaxIntegrationAudits.Add(new PayrollTaxIntegrationAudit
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            EntityType = entityType,
            EntityPublicId = entityId,
            Action = action,
            PreviousJson = prev,
            NewJson = next,
            ChangedBy = scope.UserId,
            ChangedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    static ReadinessItemDto Item(string key, string name, bool required, bool passed, string result, string? rem) =>
        new(key, name, required, passed, result, passed ? null : result, rem);

    static DifferenceClassResult ClassifyDifference(decimal? existing, decimal? global, string? strategy)
    {
        if (existing is null && global is null) return new("Unknown", "Both values missing.");
        var diff = (global ?? 0m) - (existing ?? 0m);
        if (Math.Abs(diff) < 0.01m) return new("Matched", "Within 0.01.");
        if (string.Equals(strategy, "PublishedBandPreview", StringComparison.OrdinalIgnoreCase))
            return new("TaxPackDifference", "Engineering preview strategy vs India TDS V1 — not a legal comparison.");
        return new("Unknown", "Unexplained difference; requires review.");
    }

    static decimal? ExtractTds(string? trace)
    {
        if (string.IsNullOrWhiteSpace(trace)) return null;
        var m = Regex.Match(trace, @"TDS[^\d]*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        if (m.Success && decimal.TryParse(m.Groups[1].Value, out var v)) return v;
        m = Regex.Match(trace, @"Withheld[^\d]*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        if (m.Success && decimal.TryParse(m.Groups[1].Value, out var w)) return w;
        return null;
    }

    static IntegrationRunDto MapRun(PayrollTaxIntegrationRun r) =>
        new(r.PublicId, r.CompanyId, r.PayrollRunPublicId, r.PayrollRunId, r.CountryCode, r.TaxYear,
            r.PeriodStart, r.PeriodEnd, r.IntegrationMode, r.Status, r.TaxPackLegalStatus, r.AffectsNetPay,
            r.EmployeeCount, r.SuccessCount, r.FailureCount, r.ErrorCode, r.ErrorMessage,
            r.StartedDate, r.CompletedDate, r.RuleVersionPublicId, r.ConfigSnapshotPublicId);

    static UatSessionDto MapUat(PayrollTaxUatSession s) =>
        new(s.PublicId, s.CompanyId, s.CountryCode, s.TaxYear, s.PayrollRunPublicId, s.IntegrationRunPublicId,
            s.Status, s.Notes, s.CreatedDate, s.ApprovedDate, s.CompletedDate);

    static ActivationDto MapAct(PayrollTaxActivation a) =>
        new(a.PublicId, a.CompanyId, a.CountryCode, a.ActivationMode, a.LifecycleStatus, a.TaxPackLegalStatus,
            a.FeatureWithholdingEnabled, a.ReadinessPassed, a.EffectiveFrom, a.Reason, a.CreatedDate,
            a.ApprovedDate, a.ActivatedDate);
}
