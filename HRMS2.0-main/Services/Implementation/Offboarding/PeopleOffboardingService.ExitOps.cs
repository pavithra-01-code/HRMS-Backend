using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed partial class PeopleOffboardingService
{
    static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<IReadOnlyList<PeopleExitAssetDto>> ListExitAssetsAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireAssetHandoverViewer();
        var row = await RequireCaseAsync(id, cancellationToken);
        return await LoadExitAssetsAsync(row.EmployeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAssetDto>> ReceiveExitAssetAsync(
        Guid id,
        Guid allocationId,
        PeopleExitAssetReceiveDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            throw new ProfileRuleException("Cannot record returns after handover clearance.");

        var allocation = await db.AssetAllocations
            .FirstOrDefaultAsync(item => item.PublicId == allocationId && item.EmployeeId == row.EmployeeId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset allocation was not found for this exit case.");
        if (!allocation.IsCurrent)
            throw new ProfileRuleException("This asset is already returned.");

        var alreadyReturned = await db.AssetReturns.AnyAsync(
            item => item.AssetAllocationId == allocation.Id,
            cancellationToken);
        if (alreadyReturned)
            throw new ProfileRuleException("A return record already exists for this asset.");

        var asset = await db.Assets.FirstAsync(item => item.Id == allocation.AssetId, cancellationToken);
        var condition = string.IsNullOrWhiteSpace(dto.ConditionAtReturn) ? "Good" : dto.ConditionAtReturn.Trim();
        if (PeopleOffboardingRules.IsAssetExceptionCondition(condition) && string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ProfileRuleException("Remarks are required when flagging a missing or damaged asset.");

        allocation.IsCurrent = false;
        allocation.AllocationStatus = "Returned";
        allocation.ActualReturnDate = DateTime.UtcNow;
        allocation.ConditionAtReturn = condition;
        allocation.RecoveryCost = dto.RecoveryCost;
        allocation.Remarks = Trim(dto.Remarks, 1000);
        allocation.ModifiedDate = DateTime.UtcNow;
        allocation.ModifiedBy = currentUser.UserId;
        // Exception conditions keep inventory out of Available until ops resolve the case.
        if (string.Equals(condition, "Missing", StringComparison.OrdinalIgnoreCase))
        {
            asset.AssetStatus = "Lost";
            asset.AssetCondition = condition;
        }
        else if (string.Equals(condition, "Damaged", StringComparison.OrdinalIgnoreCase))
        {
            asset.AssetStatus = "Damaged";
            asset.AssetCondition = condition;
        }
        else
        {
            asset.AssetStatus = "Available";
            asset.AssetCondition = allocation.ConditionAtReturn;
        }
        asset.ModifiedDate = DateTime.UtcNow;
        asset.ModifiedBy = currentUser.UserId;

        db.AssetReturns.Add(new AssetReturn
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            AssetAllocationId = allocation.Id,
            ReturnDate = DateTime.UtcNow,
            ReceivedByUserId = currentUser.UserId,
            ConditionAtReturn = allocation.ConditionAtReturn!,
            ReturnStatus = string.Equals(condition, "Missing", StringComparison.OrdinalIgnoreCase) ? "Missing" : "Available",
            RecoveryCost = dto.RecoveryCost,
            Remarks = Trim(dto.Remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

        await RaiseAssetExceptionIfNeededAsync(row, asset.AssetCode, condition, dto.Remarks, cancellationToken);

        var remaining = await db.AssetAllocations.CountAsync(
            item => item.EmployeeId == row.EmployeeId && item.IsCurrent && item.Id != allocation.Id,
            cancellationToken);
        if (remaining == 0 && !PeopleOffboardingRules.IsAssetExceptionCondition(condition))
        {
            var openExceptions = await CountOpenAssetExceptionsAsync(row.Id, cancellationToken);
            if (openExceptions == 0)
            {
                var task = await db.ClearanceTasks
                    .FirstOrDefaultAsync(item => item.OffboardingId == row.Id && item.TaskCode == "ASSETSRETURNED", cancellationToken);
                if (task is not null && task.Status != "COMPLETED")
                {
                    task.Status = "COMPLETED";
                    task.CompletedByUserId = currentUser.UserId;
                    task.CompletedAt = DateTime.UtcNow;
                    task.ModifiedDate = DateTime.UtcNow;
                    task.ModifiedBy = currentUser.UserId;
                }
            }
        }

        if (package.Status is "Draft" or "REJECTED")
        {
            package.ModifiedDate = DateTime.UtcNow;
            package.ModifiedBy = currentUser.UserId;
        }

        await HistoryAsync(row, "ExitAssetReceived", row.Status, row.Status,
            $"{asset.AssetCode} verified returned ({condition}).", cancellationToken);
        return await LoadExitAssetsAsync(row.EmployeeId, cancellationToken);
    }

    public async Task<PeopleSettlementDto> GetSettlementAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireSettlementViewer();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await EnsureSettlementDraftAsync(row, cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<PeopleSettlementDto> UpsertSettlementAsync(Guid id, UpsertPeopleSettlementDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await EnsureSettlementDraftAsync(row, cancellationToken);
        ExitSettlementRules.EnsureEditable(settlement.Status);

        var lines = NormalizeLines(dto.Lines);
        var previousLines = ParseLines(settlement.LinesJson);
        var snap = SettlementCalculationSnapshotMapper.Parse(settlement.CalculationSnapshotJson);
        var priorPending = previousLines.FirstOrDefault(line =>
            string.Equals(line.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase))?.Amount;
        var nextPending = lines.FirstOrDefault(line =>
            string.Equals(line.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase))?.Amount;

        var exclusions = dto.RecoveryExclusions ?? [];
        foreach (var exclusion in exclusions)
            FinalSettlementRecoveryRules.EnsureExclusionReason(exclusion.Reason);

        if (snap is not null)
        {
            var manual = FinalSettlementRecoveryRules.DetectManualLineKeys(
                snap.EngineLineAmounts,
                lines.Select(line => (line.Key, line.Amount)).ToList(),
                snap.ManualLineKeys);
            var recoveryItems = (snap.Recoveries ?? []).Select(item =>
            {
                var match = exclusions.FirstOrDefault(ex => ex.SourceId == item.SourceId);
                if (match is null) return item;
                return item with
                {
                    AppliedAmount = 0,
                    Eligibility = FinalSettlementRecoveryRules.Excluded,
                    ExclusionReason = match.Reason.Trim(),
                    Explanation = $"{item.Explanation} Excluded by HR."
                };
            }).ToList();

            // Zero excluded source line contributions only when the whole line was engine-driven and fully excluded.
            foreach (var exclusion in exclusions)
            {
                var source = recoveryItems.FirstOrDefault(item => item.SourceId == exclusion.SourceId);
                if (source is null) continue;
                if (!manual.Contains(source.LineKey)
                    && snap.EngineLineAmounts is not null
                    && snap.EngineLineAmounts.TryGetValue(source.LineKey, out var engineAmt)
                    && Math.Abs(engineAmt - source.SuggestedAmount) < 0.009m)
                {
                    var idx = lines.FindIndex(line =>
                        string.Equals(line.Key, source.LineKey, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0) lines[idx] = lines[idx] with { Amount = 0 };
                    manual.Add(source.LineKey);
                }
                else
                    manual.Add(source.LineKey);
            }

            snap = snap with { ManualLineKeys = manual.ToList(), Recoveries = recoveryItems };
            settlement.CalculationSnapshotJson = JsonSerializer.Serialize(snap, SettlementCalculationSnapshotMapper.JsonOpts);
        }

        ApplyTotals(settlement, lines);
        settlement.SettlementDate = dto.SettlementDate ?? settlement.SettlementDate;
        settlement.PaymentReference = Trim(dto.PaymentReference, 100);
        settlement.Remarks = Trim(dto.Remarks, 1000);
        settlement.LinesJson = JsonSerializer.Serialize(lines, JsonOpts);
        var hasAmounts = lines.Any(line => line.Amount != 0);
        var from = settlement.Status;
        settlement.Status = ExitSettlementRules.StatusAfterEdit(from, hasAmounts);
        settlement.ModifiedDate = DateTime.UtcNow;
        settlement.ModifiedBy = currentUser.UserId;
        if (row.Status == "ExitInProgress")
            row.Status = "SettlementInProgress";

        if (exclusions.Count > 0)
        {
            await HistoryAsync(
                row,
                "SettlementRecoveryExcluded",
                from,
                settlement.Status,
                string.Join("; ", exclusions.Select(item => $"{item.SourceId:N}={item.Reason.Trim()}")),
                cancellationToken);
        }

        var historyRemarks = "Settlement lines saved.";
        if (snap is not null
            && priorPending is decimal before
            && nextPending is decimal after
            && Math.Abs(before - after) > 0.009m)
        {
            historyRemarks =
                $"Manual pending_salary adjustment {before:0.00} → {after:0.00} (engine amount {snap.PendingSalaryAmount:0.00}).";
            await HistoryAsync(row, "SettlementManualAdjustment", from, settlement.Status, historyRemarks, cancellationToken);
        }
        else if (exclusions.Count == 0)
            await HistoryAsync(row, "SettlementUpdated", from, settlement.Status, historyRemarks, cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<PeopleSettlementDto> SubmitSettlementAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementEditor();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await EnsureSettlementDraftAsync(row, cancellationToken);
        ExitSettlementRules.EnsureCanSubmit(settlement.Status);
        var lines = ParseLines(settlement.LinesJson);
        ExitSettlementRules.EnsureHasLinesForSubmit(
            settlement.GrossAmount,
            settlement.DeductionAmount,
            settlement.NetAmount,
            lines.Any(line => line.Amount != 0));
        var from = settlement.Status;
        settlement.Status = ExitSettlementRules.StatusAfterSubmit();
        settlement.Remarks = Trim(dto.Remarks, 1000) ?? settlement.Remarks;
        settlement.ModifiedDate = DateTime.UtcNow;
        settlement.ModifiedBy = currentUser.UserId;
        if (row.Status is "ExitInProgress" or "SettlementInProgress")
            row.Status = "SettlementInProgress";
        await HistoryAsync(row, "SettlementSubmitted", from, settlement.Status, dto.Remarks ?? "Submitted for approval.", cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<PeopleSettlementDto> ApproveSettlementAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementApprover();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await EnsureSettlementDraftAsync(row, cancellationToken);
        ExitSettlementRules.EnsureCanApprove(settlement.Status);
        ExitSettlementRules.EnsureSeparationOfDuties(settlement.ModifiedBy, currentUser.UserId, currentUser.IsSystemAdmin);
        var from = settlement.Status;
        settlement.Status = ExitSettlementRules.StatusAfterApprove();
        settlement.ProcessedDate = DateTime.UtcNow;
        settlement.ProcessedByUserId = currentUser.UserId;
        settlement.Remarks = Trim(dto.Remarks, 1000) ?? settlement.Remarks;
        settlement.ModifiedDate = DateTime.UtcNow;
        settlement.ModifiedBy = currentUser.UserId;
        if (row.Status is "ExitInProgress" or "SettlementInProgress")
            row.Status = "SettlementInProgress";
        await HistoryAsync(row, "SettlementApproved", from, settlement.Status, dto.Remarks ?? "Settlement approved.", cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<PeopleSettlementDto> RejectSettlementAsync(Guid id, PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken)
    {
        RequireSettlementApprover();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await EnsureSettlementDraftAsync(row, cancellationToken);
        ExitSettlementRules.EnsureCanReject(settlement.Status);
        var remarks = Trim(dto.Remarks, 1000);
        ExitSettlementRules.EnsureRejectionRemarks(remarks);
        var from = settlement.Status;
        settlement.Status = ExitSettlementRules.StatusAfterReject();
        settlement.Remarks = remarks;
        settlement.ModifiedDate = DateTime.UtcNow;
        settlement.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "SettlementRejected", from, settlement.Status, remarks, cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<PeopleSettlementDto> MarkSettlementPaidAsync(
        Guid id,
        MarkSettlementPaidDto dto,
        IFormFile? evidence,
        CancellationToken cancellationToken)
    {
        RequireSettlementPaymentRecorder();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var settlement = await db.FullAndFinalSettlements
                .FirstOrDefaultAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Settlement was not found.");

            var reference = Trim(dto.TransactionReference, 100);
            var decision = ExitSettlementPaymentRules.Assess(
                settlement.NetAmount,
                dto.ConfirmedAmount,
                dto.ConfirmZeroBalance);

            if (ExitSettlementPaymentRules.SamePaymentIdempotent(
                    settlement.Status,
                    settlement.PaymentReference,
                    reference,
                    settlement.PaidAmount,
                    decision.PaidAmount))
            {
                await tx.CommitAsync(cancellationToken);
                return await MapSettlementAsync(row, settlement, cancellationToken);
            }

            ExitSettlementRules.EnsureCanMarkPaid(settlement.Status);

            if (decision.Outcome == ExitSettlementPaymentRules.OutcomeNegativeHold)
            {
                var holdFrom = settlement.Status;
                settlement.Status = ExitSettlementRules.StatusAfterNegativePaymentHold();
                settlement.PaymentRemarks = Trim(dto.Remarks, 1000) ?? decision.Explanation;
                settlement.ModifiedDate = DateTime.UtcNow;
                settlement.ModifiedBy = currentUser.UserId;
                await HistoryAsync(
                    row,
                    "SettlementPaymentRejected",
                    holdFrom,
                    settlement.Status,
                    decision.Explanation,
                    cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return await MapSettlementAsync(row, settlement, cancellationToken);
            }

            var mode = ExitSettlementPaymentRules.NormalizePaymentMode(dto.PaymentMode);
            ExitSettlementPaymentRules.EnsurePaymentDate(dto.PaymentDate, DateOnly.FromDateTime(DateTime.UtcNow));
            var referenceRequired = decision.Outcome == ExitSettlementPaymentRules.OutcomePay;
            ExitSettlementPaymentRules.EnsureTransactionReference(reference, referenceRequired);

            if (!string.IsNullOrWhiteSpace(reference))
            {
                // Load matching refs then evaluate status in memory — EF cannot translate IsDuplicatePaymentStatus().
                var matchingStatuses = await db.FullAndFinalSettlements.AsNoTracking()
                    .Where(item =>
                        item.CompanyId == row.CompanyId
                        && item.Id != settlement.Id
                        && !item.IsDeleted
                        && item.PaymentReference == reference)
                    .Select(item => item.Status)
                    .ToListAsync(cancellationToken);
                if (matchingStatuses.Any(ExitSettlementPaymentRules.IsDuplicatePaymentStatus))
                    throw new ProfileRuleException("This transaction reference is already used on another paid settlement.");
            }

            long? evidenceFileId = null;
            if (evidence is not null)
            {
                ExitSettlementRules.EnsureConfirmationFile(evidence.FileName, evidence.Length);
                try
                {
                    var stored = await StoreSettlementConfirmationAsync(row, evidence, cancellationToken);
                    evidenceFileId = stored.Id;
                    db.OffboardingDocuments.Add(new OffboardingDocument
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = row.CompanyId,
                        OffboardingId = row.Id,
                        DocumentType = ExitSettlementPaymentRules.PaymentEvidenceDocumentType,
                        FileStorageId = stored.Id,
                        DocumentStatus = "Uploaded",
                        EmailStatus = "PENDING",
                        UploadedByUserId = currentUser.UserId,
                        UploadedDate = DateTime.UtcNow,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId
                    });
                }
                catch (Exception ex) when (ex is not ProfileRuleException and not KeyNotFoundException)
                {
                    throw new ProfileRuleException(
                        "Payment evidence could not be stored. Settlement remains Approved and was not marked Paid.");
                }
            }

            var from = settlement.Status;
            settlement.Status = ExitSettlementRules.StatusAfterPaid();
            settlement.PaymentMode = mode;
            settlement.PaymentDate = dto.PaymentDate;
            settlement.PaidAmount = decision.PaidAmount;
            settlement.PaidAt = DateTime.UtcNow;
            settlement.PaidByUserId = currentUser.UserId;
            settlement.PaymentReference = reference ?? settlement.PaymentReference;
            settlement.PaymentRemarks = Trim(dto.Remarks, 1000) ?? decision.Explanation;
            settlement.PaymentEvidenceFileStorageId = evidenceFileId ?? settlement.PaymentEvidenceFileStorageId;
            settlement.ModifiedDate = DateTime.UtcNow;
            settlement.ModifiedBy = currentUser.UserId;

            if (row.Status is "ExitInProgress" or "SettlementInProgress")
                row.Status = "SettlementInProgress";

            var auditRemark =
                $"approvedNet={decision.AuthoritativeNet:0.00}; paid={decision.PaidAmount:0.00}; " +
                $"mode={mode}; date={dto.PaymentDate:yyyy-MM-dd}; ref={(reference is null ? "(none)" : "recorded")}";
            await HistoryAsync(row, "SettlementPaymentRecorded", from, settlement.Status, auditRemark, cancellationToken);
            await HistoryAsync(
                row,
                "SettlementMarkedPaid",
                from,
                settlement.Status,
                decision.Explanation,
                cancellationToken);

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return await MapSettlementAsync(row, settlement, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new ProfileRuleException(
                "Settlement was updated concurrently. Refresh and retry payment recording.");
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new ProfileRuleException(
                "Payment could not be saved (possible duplicate transaction reference). Settlement remains Approved.");
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PeopleSettlementDto> CompleteSettlementAsync(
        Guid id,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireSettlementPaymentRecorder();
        var row = await RequireSettlementCaseAsync(id, cancellationToken);
        var settlement = await db.FullAndFinalSettlements
            .FirstOrDefaultAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Settlement was not found.");

        ExitSettlementRules.EnsureCanCompleteSettlement(settlement.Status);
        var from = settlement.Status;
        settlement.Status = ExitSettlementRules.StatusAfterCompleted();
        settlement.Remarks = Trim(dto.Remarks, 1000) ?? settlement.Remarks;
        settlement.ModifiedDate = DateTime.UtcNow;
        settlement.ModifiedBy = currentUser.UserId;
        await HistoryAsync(
            row,
            "SettlementCompleted",
            from,
            settlement.Status,
            dto.Remarks ?? "Settlement completed after payment recording.",
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSettlementAsync(row, settlement, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAssetDto>> UpdateExitAssetAsync(
        Guid id,
        Guid allocationId,
        PeopleExitAssetUpdateDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var allocation = await db.AssetAllocations
            .FirstOrDefaultAsync(item => item.PublicId == allocationId && item.EmployeeId == row.EmployeeId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset allocation was not found for this exit case.");
        if (!allocation.IsCurrent)
            throw new ProfileRuleException("This asset is already returned.");

        allocation.ConditionAtReturn = string.IsNullOrWhiteSpace(dto.ConditionAtReturn)
            ? allocation.ConditionAtReturn
            : dto.ConditionAtReturn.Trim();
        allocation.Remarks = Trim(dto.Remarks, 1000) ?? allocation.Remarks;
        if (dto.MarkReturnRequested)
        {
            allocation.AllocationStatus = "ReturnRequested";
            allocation.ReturnRequestDate ??= DateTime.UtcNow;
            allocation.ReturnRequestReason = Trim(dto.Remarks, 1000) ?? allocation.ReturnRequestReason;
        }
        allocation.ModifiedDate = DateTime.UtcNow;
        allocation.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "ExitAssetUpdated", row.Status, row.Status, $"{allocation.PublicId:N} updated.", cancellationToken);
        return await LoadExitAssetsAsync(row.EmployeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAssetDto>> ReceiveAllExitAssetsAsync(
        Guid id,
        PeopleExitAssetReceiveDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var open = await db.AssetAllocations.AsNoTracking()
            .Where(item => item.EmployeeId == row.EmployeeId && item.IsCurrent)
            .Select(item => item.PublicId)
            .ToListAsync(cancellationToken);
        IReadOnlyList<PeopleExitAssetDto> latest = await LoadExitAssetsAsync(row.EmployeeId, cancellationToken);
        foreach (var allocationId in open)
            latest = await ReceiveExitAssetAsync(id, allocationId, dto, cancellationToken);
        return latest;
    }

    public const string AssetEvidenceDocumentType = "ASSET_EVIDENCE";

    public async Task<IReadOnlyList<MyExitAttachmentDto>> ListAssetEvidenceAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireAssetHandoverViewer();
        var row = await RequireCaseAsync(id, cancellationToken);
        return await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.OffboardingId == row.Id
                  && doc.DocumentType == AssetEvidenceDocumentType
                  && !doc.IsDeleted
            orderby doc.UploadedDate descending, doc.CreatedDate descending
            select new MyExitAttachmentDto(
                doc.PublicId,
                file.FileName,
                file.ContentType,
                file.FileSizeBytes,
                doc.DocumentStatus,
                doc.UploadedDate ?? doc.CreatedDate)
        ).ToListAsync(cancellationToken);
    }

    public async Task<MyExitAttachmentDto> UploadAssetEvidenceAsync(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        if (file is null || file.Length <= 0)
            throw new ProfileRuleException("Choose a file to upload.");
        if (file.Length > 10 * 1024 * 1024)
            throw new ProfileRuleException("File must be 10 MB or smaller.");

        var row = await RequireCaseAsync(id, cancellationToken);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            throw new ProfileRuleException("Evidence must be a PDF, JPG, or PNG file.");

        var safeName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(safeName)) safeName = $"evidence{extension}";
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

        var doc = new OffboardingDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            DocumentType = AssetEvidenceDocumentType,
            FileStorageId = stored.Id,
            DocumentStatus = "Uploaded",
            EmailStatus = "PENDING",
            UploadedByUserId = currentUser.UserId,
            UploadedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.OffboardingDocuments.Add(doc);
        await HistoryAsync(row, "AssetEvidenceUploaded", row.Status, row.Status, stored.FileName, cancellationToken);
        return new MyExitAttachmentDto(
            doc.PublicId,
            stored.FileName,
            stored.ContentType,
            stored.FileSizeBytes,
            doc.DocumentStatus,
            doc.UploadedDate ?? doc.CreatedDate);
    }

    async Task<IReadOnlyList<PeopleExitAssetDto>> LoadExitAssetsAsync(long employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where allocation.EmployeeId == employeeId
            orderby allocation.IsCurrent descending, allocation.AllocatedDate descending
            select new
            {
                allocation.PublicId,
                AllocationId = allocation.Id,
                asset.AssetCode,
                asset.AssetName,
                allocation.AllocationStatus,
                allocation.AllocatedDate,
                allocation.IsCurrent,
                allocation.ReturnRequestDate,
                AssetCategory = category != null ? category.CategoryName : null,
                asset.SerialNumber,
                allocation.ConditionAtReturn,
                allocation.Remarks,
                allocation.ActualReturnDate
            }).ToListAsync(cancellationToken);

        var allocationIds = rows.Select(item => item.AllocationId).ToList();
        Dictionary<long, string> verifiers;
        if (allocationIds.Count == 0)
        {
            verifiers = new Dictionary<long, string>();
        }
        else
        {
            var verifierRows = await (
                from ret in db.AssetReturns.AsNoTracking()
                join user in db.Users.AsNoTracking() on ret.ReceivedByUserId equals user.Id into users
                from user in users.DefaultIfEmpty()
                join emp in db.Employees.AsNoTracking() on user.EmployeeId equals emp.Id into emps
                from emp in emps.DefaultIfEmpty()
                where allocationIds.Contains(ret.AssetAllocationId) && ret.ReceivedByUserId != null
                select new
                {
                    ret.AssetAllocationId,
                    Name = emp != null
                        ? (emp.FirstName + " " + emp.LastName).Trim()
                        : user != null
                            ? (user.FirstName + " " + user.LastName).Trim()
                            : null
                }).ToListAsync(cancellationToken);
            verifiers = verifierRows
                .Where(item => !string.IsNullOrWhiteSpace(item.Name))
                .GroupBy(item => item.AssetAllocationId)
                .ToDictionary(group => group.Key, group => group.First().Name!);
        }

        return rows.Select(item => new PeopleExitAssetDto(
            item.PublicId,
            item.AllocationId,
            item.AssetCode,
            item.AssetName,
            item.AllocationStatus,
            item.AllocatedDate,
            item.IsCurrent,
            item.ReturnRequestDate,
            item.AssetCategory,
            item.SerialNumber,
            item.ConditionAtReturn,
            item.Remarks,
            item.ActualReturnDate,
            verifiers.TryGetValue(item.AllocationId, out var name) ? name : null)).ToList();
    }

    async Task<FullAndFinalSettlement> EnsureSettlementDraftAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var existing = await db.FullAndFinalSettlements.FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        if (existing is not null) return existing;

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
        await HistoryAsync(row, "SettlementCreated", null, ExitSettlementRules.Draft, "Settlement draft created.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return settlement;
    }

    async Task<PeopleSettlementDto> MapSettlementAsync(
        OffboardingRow row,
        FullAndFinalSettlement settlement,
        CancellationToken cancellationToken)
    {
        var lines = ParseLines(settlement.LinesJson);
        if (lines.Count == 0) lines = DefaultLines();
        var identities = await db.EmployeeIdentities.AsNoTracking()
            .Where(item => item.EmployeeId == row.EmployeeId
                           && (item.IdentityType == "UAN" || item.IdentityType == "PAN"))
            .Select(item => new { item.IdentityType, item.NumberMasked })
            .ToListAsync(cancellationToken);
        var uan = identities.FirstOrDefault(item => item.IdentityType == "UAN")?.NumberMasked;
        var pan = identities.FirstOrDefault(item => item.IdentityType == "PAN")?.NumberMasked;
        var status = settlement.Status;
        var editor = CanEditSettlement();
        var approver = CanApproveSettlement();
        var paymentRecorder = CanRecordSettlementPayment();
        var canEdit = editor && ExitSettlementRules.IsEditable(status);
        var canSubmit = editor && ExitSettlementRules.CanSubmit(status)
                        && (settlement.GrossAmount != 0 || settlement.DeductionAmount != 0 || settlement.NetAmount != 0
                            || lines.Any(line => line.Amount != 0));
        var canApprove = approver && ExitSettlementRules.CanApprove(status);
        var canReject = approver && ExitSettlementRules.CanReject(status);
        var canCalculate = editor && ExitSettlementRules.CanCalculate(status);
        var canMarkPaid = paymentRecorder && ExitSettlementRules.CanMarkPaid(status);
        var canCompleteSettlement = paymentRecorder && ExitSettlementRules.CanCompleteSettlement(status);

        string? calculatedByName = null;
        string? paidByName = null;
        if (settlement.CalculatedByUserId is long calcUserId)
        {
            var calcUser = await db.Users.AsNoTracking()
                .Where(user => user.Id == calcUserId)
                .Select(user => new { user.FirstName, user.LastName, user.Email })
                .FirstOrDefaultAsync(cancellationToken);
            if (calcUser is not null)
            {
                var name = $"{calcUser.FirstName} {calcUser.LastName}".Trim();
                calculatedByName = string.IsNullOrWhiteSpace(name) ? calcUser.Email : name;
            }
        }
        if (settlement.PaidByUserId is long paidUserId)
        {
            var paidUser = await db.Users.AsNoTracking()
                .Where(user => user.Id == paidUserId)
                .Select(user => new { user.FirstName, user.LastName, user.Email })
                .FirstOrDefaultAsync(cancellationToken);
            if (paidUser is not null)
            {
                var name = $"{paidUser.FirstName} {paidUser.LastName}".Trim();
                paidByName = string.IsNullOrWhiteSpace(name) ? paidUser.Email : name;
            }
        }
        var calculation = SettlementCalculationSnapshotMapper.ToDto(settlement, lines, calculatedByName);

        Guid? evidenceDocId = null;
        if (settlement.PaymentEvidenceFileStorageId is not null)
        {
            evidenceDocId = await db.OffboardingDocuments.AsNoTracking()
                .Where(doc => doc.OffboardingId == row.Id
                              && doc.FileStorageId == settlement.PaymentEvidenceFileStorageId
                              && !doc.IsDeleted)
                .Select(doc => (Guid?)doc.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var payment = new PeopleSettlementPaymentDto(
            settlement.NetAmount,
            settlement.PaidAmount,
            settlement.PaymentDate,
            settlement.PaymentMode,
            settlement.PaymentReference,
            settlement.PaidAt,
            paidByName,
            settlement.PaymentRemarks,
            settlement.NetAmount == 0 && ExitSettlementRules.IsPaidOrCompleted(status),
            ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.OnHold) && settlement.NetAmount < 0,
            evidenceDocId);

        var confirmations = await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.OffboardingId == row.Id
                  && doc.DocumentType == ExitSettlementRules.ConfirmationDocumentType
                  && !doc.IsDeleted
            orderby doc.UploadedDate ?? doc.CreatedDate
            select new PeopleSettlementConfirmationDto(
                doc.PublicId,
                file.FileName ?? "settlement-confirmation",
                file.ContentType ?? "application/octet-stream",
                file.FileSizeBytes,
                doc.DocumentStatus,
                doc.UploadedDate ?? doc.CreatedDate)
        ).ToListAsync(cancellationToken);

        var historyRaw = await db.OffboardingHistories.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id
                           && (item.Action.StartsWith("Settlement") || item.Action == "SettlementUploaded"))
            .OrderByDescending(item => item.CreatedDate)
            .Take(40)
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

        return new PeopleSettlementDto(
            settlement.PublicId,
            settlement.Status,
            settlement.SettlementDate,
            settlement.GrossAmount,
            settlement.DeductionAmount,
            settlement.NetAmount,
            settlement.PaymentReference,
            settlement.Remarks,
            uan,
            pan,
            lines,
            canEdit,
            canSubmit,
            canApprove,
            canReject,
            confirmations,
            history,
            canCalculate,
            calculation,
            row.LastWorkingDate,
            canMarkPaid,
            canCompleteSettlement,
            payment);
    }

    static List<PeopleSettlementLineDto> DefaultLines() =>
    [
        new(FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending / notice-period salary", "EARNING", 0),
        new(FinalSettlementRecoveryRules.LeaveEncashmentLineKey, "Leave encashment", "EARNING", 0),
        new(FinalSettlementRecoveryRules.BonusLineKey, "Bonus / incentives payable", "EARNING", 0),
        new(FinalSettlementRecoveryRules.NoticeRecoveryLineKey, "Notice period recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.AssetRecoveryLineKey, "Asset recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.LoanRecoveryLineKey, "Loan recovery", "DEDUCTION", 0),
        new(FinalSettlementRecoveryRules.OtherDeductionLineKey, "Other deductions", "DEDUCTION", 0)
    ];

    static List<PeopleSettlementLineDto> NormalizeLines(IEnumerable<PeopleSettlementLineDto>? lines)
    {
        var list = (lines ?? [])
            .Where(line => !string.IsNullOrWhiteSpace(line.Label))
            .Select(line => new PeopleSettlementLineDto(
                string.IsNullOrWhiteSpace(line.Key) ? Guid.NewGuid().ToString("N")[..8] : line.Key.Trim(),
                line.Label.Trim(),
                string.Equals(line.Kind, "DEDUCTION", StringComparison.OrdinalIgnoreCase) ? "DEDUCTION" : "EARNING",
                Math.Round(line.Amount, 2)))
            .ToList();
        return list.Count == 0 ? DefaultLines() : list;
    }

    static List<PeopleSettlementLineDto> ParseLines(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return NormalizeLines(JsonSerializer.Deserialize<List<PeopleSettlementLineDto>>(json, JsonOpts));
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

    async Task<string> BuildLetterHtmlAsync(OffboardingRow row, string type, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.AsNoTracking().FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.CompanyId, cancellationToken);
        var designation = employee.DesignationId is long designationId
            ? await db.Designations.AsNoTracking().Where(item => item.Id == designationId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var department = employee.DepartmentId is long departmentId
            ? await db.Departments.AsNoTracking().Where(item => item.Id == departmentId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var settings = await db.HrDocumentSettings.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId && item.IsActive)
            .OrderByDescending(item => item.ModifiedDate ?? item.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        var name = $"{employee.FirstName} {employee.LastName}".Trim();
        var companyName = company?.Name ?? "the organisation";
        var lwd = row.LastWorkingDate?.ToString("dd MMM yyyy")
                  ?? row.ProposedLastWorkingDate?.ToString("dd MMM yyyy")
                  ?? "—";
        var doj = employee.JoinDate.ToString("dd MMM yyyy");
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("dd MMM yyyy");
        return ExitLetterHtmlBuilder.Build(
            type,
            row.CaseNumber,
            name,
            employee.EmployeeCode,
            companyName,
            designation,
            department,
            doj,
            lwd,
            row.SeparationType,
            today,
            settings?.AuthorizedSignatoryName,
            settings?.AuthorizedSignatoryDesignation);
    }

    async Task<string> BuildSettlementHtmlAsync(OffboardingRow row, FullAndFinalSettlement settlement, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.AsNoTracking().FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
        var name = $"{employee.FirstName} {employee.LastName}".Trim();
        var lines = ParseLines(settlement.LinesJson);
        if (lines.Count == 0) lines = DefaultLines();
        var rowsHtml = string.Join("", lines.Select(line =>
            $"<tr><td>{Escape(line.Label)}</td><td>{Escape(line.Kind)}</td><td style=\"text-align:right\">{line.Amount:0.00}</td></tr>"));
        return $$"""
                <!DOCTYPE html><html><head><meta charset="utf-8"/><title>Final Settlement</title>
                <style>body{font-family:Segoe UI,Arial,sans-serif;max-width:720px;margin:32px auto}
                table{width:100%;border-collapse:collapse} td,th{border:1px solid #ddd;padding:8px;font-size:13px}
                th{background:#f5f5f5;text-align:left}</style></head><body>
                <h1>Full &amp; Final Settlement</h1>
                <p>{{Escape(name)}} ({{Escape(employee.EmployeeCode)}}) · Case {{Escape(row.CaseNumber)}}</p>
                <table><thead><tr><th>Component</th><th>Kind</th><th>Amount</th></tr></thead>
                <tbody>{{rowsHtml}}</tbody>
                <tfoot>
                  <tr><td colspan="2"><strong>Gross</strong></td><td style="text-align:right"><strong>{{settlement.GrossAmount:0.00}}</strong></td></tr>
                  <tr><td colspan="2"><strong>Deductions</strong></td><td style="text-align:right"><strong>{{settlement.DeductionAmount:0.00}}</strong></td></tr>
                  <tr><td colspan="2"><strong>Net payable</strong></td><td style="text-align:right"><strong>{{settlement.NetAmount:0.00}}</strong></td></tr>
                </tfoot></table>
                <p>Status: {{Escape(settlement.Status)}}</p>
                </body></html>
                """;
    }

    async Task<FileStorage> StoreHtmlAsync(OffboardingRow row, string fileName, string html, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(env.ContentRootPath, "uploads", "offboarding", row.PublicId.ToString("N"));
        Directory.CreateDirectory(folder);
        var storedName = $"{Guid.NewGuid():N}.html";
        var path = Path.Combine(folder, storedName);
        var bytes = Encoding.UTF8.GetBytes(html);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        var relative = Path.Combine("uploads", "offboarding", row.PublicId.ToString("N"), storedName).Replace('\\', '/');
        var file = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = fileName,
            ContentType = "text/html",
            FileSizeBytes = bytes.LongLength,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.FileStorages.Add(file);
        await db.SaveChangesAsync(cancellationToken);
        return file;
    }

    async Task<string?> ReadStoredHtmlAsync(long fileStorageId, CancellationToken cancellationToken)
    {
        var stored = await ReadStoredFileAsync(fileStorageId, cancellationToken);
        return stored is null ? null : Encoding.UTF8.GetString(stored.Value.Content);
    }

    async Task<(byte[] Content, string FileName, string ContentType)?> ReadStoredFileAsync(
        long fileStorageId,
        CancellationToken cancellationToken)
    {
        var file = await db.FileStorages.AsNoTracking().FirstOrDefaultAsync(item => item.Id == fileStorageId, cancellationToken);
        if (file is null) return null;
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        if (string.IsNullOrWhiteSpace(relative) || relative.StartsWith("virtual/", StringComparison.OrdinalIgnoreCase))
            return null;

        // Confine reads to the offboarding upload root — never follow rooted or .. paths outside it.
        var uploadRoot = Path.GetFullPath(Path.Combine(env.ContentRootPath, "uploads", "offboarding"));
        var candidate = Path.IsPathRooted(relative)
            ? relative
            : Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(candidate);
        }
        catch
        {
            return null;
        }

        var rootPrefix = uploadRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(fullPath, uploadRoot, StringComparison.OrdinalIgnoreCase))
            return null;

        if (!File.Exists(fullPath)) return null;
        var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        if (bytes.Length == 0) return null;
        return (
            bytes,
            string.IsNullOrWhiteSpace(file.FileName) ? Path.GetFileName(fullPath) : file.FileName,
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
    }

    static string Escape(string? value) => ExitLetterHtmlBuilder.Escape(value);
}
