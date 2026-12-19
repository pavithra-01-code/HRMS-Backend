using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using ExitRecord = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class MyExitService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IWebHostEnvironment environment,
    IEmailSender emailSender,
    IOffboardingParallelApprovalService parallelApprovals,
    ILogger<MyExitService> logger) : IMyExitService
{
    public const string SupportingDocumentType = "EMPLOYEE_SUPPORTING";
    public const string AssetEvidenceDocumentType = "ASSET_EVIDENCE";
    const long MaxAttachmentBytes = 10 * 1024 * 1024;

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<MyExitContextDto> GetContextAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        if (employeeId is null)
            return new MyExitContextDto(false, "Link your employee profile to use My Exit, or contact HR.", null, "", null, null, null, null, null, null, null, null, MyExitRules.DefaultNoticeDays, false, null, null, MyExitRules.EmployeeExitReasons);

        var profile = await ProfileAsync(employeeId.Value, cancellationToken);
        var open = await OpenCaseAsync(employeeId.Value, cancellationToken);
        // Rejected/closed cases are not "open", but employees still need to see the latest outcome.
        var visible = open ?? await LatestCaseAsync(employeeId.Value, cancellationToken);
        var noticeDays = await NoticeDaysForResignationAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expectedLwd = today.AddDays(noticeDays);
        var dial = await PhoneDialCodeAsync(cancellationToken);
        var company = await db.Companies.AsNoTracking()
            .Where(row => row.Id == CompanyId)
            .Select(row => new { row.Name, row.LegalName, row.City, row.CountryCode, row.Email, row.Phone })
            .FirstOrDefaultAsync(cancellationToken);
        var classification = MyExitRules.ClassifyEmploymentEntity(
            company?.Name, company?.LegalName, company?.City ?? profile.Place, company?.CountryCode);
        return new MyExitContextDto(
            true, null, profile.PublicId, profile.Name, profile.Code, profile.Title, profile.Department, profile.Place,
            profile.JoinDate, profile.Manager, profile.WorkEmail, profile.PersonalEmail, noticeDays,
            open is not null, visible?.PublicId, visible?.Status, MyExitRules.EmployeeExitReasons,
            !string.IsNullOrWhiteSpace(profile.Manager), dial, profile.Phone,
            expectedLwd.ToString("yyyy-MM-dd"),
            company?.LegalName ?? company?.Name,
            classification,
            null,
            profile.SecondaryManager,
            !string.IsNullOrWhiteSpace(profile.SecondaryManager),
            company?.Email ?? "hr@aetramgroup.com",
            company?.Phone);
    }

    public async Task<MyExitCaseDto?> GetCaseAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken)
            ?? await LatestCaseAsync(employeeId, cancellationToken);
        if (row is null) return null;
        if (row.Status is not ("Draft" or "Withdrawn" or "Cancelled"))
            await parallelApprovals.SeedLegacyIfMissingAsync(row, cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<MyExitCaseDto> SaveDraftAsync(SubmitMyExitDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var existing = await OpenCaseAsync(employeeId, cancellationToken);
        ExitRecord row;
        if (existing is null)
        {
            row = await EnsureDraftCaseAsync(employeeId, cancellationToken);
        }
        else
        {
            if (!MyExitRules.CanShowForm(existing.Status))
                throw new InvalidOperationException(
                    $"You already have an active offboarding request ({existing.CaseNumber}) with status {existing.Status}. Draft edits are not allowed.");
            row = existing;
            if (!string.Equals(row.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(row.Status, "ClarificationRequested", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Only draft or clarification cases can be saved as draft.");
            }
        }

        ApplyFormFields(row, dto, requireComplete: false);
        row.InitiationType = MyExitRules.InitiationEmployee;
        row.SeparationType = "Resignation";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        if (string.Equals(row.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            AddHistory(row, "DraftSaved", row.Status, row.Status, "Employee saved exit draft.");
        await db.SaveChangesAsync(cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<MyExitCaseDto> SubmitAsync(SubmitMyExitDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var profile = await ProfileAsync(employeeId, cancellationToken);
        if (string.IsNullOrWhiteSpace(profile.Manager))
            throw new InvalidOperationException(
                "A reporting manager is required before you can submit a resignation. Contact HR to assign your manager.");

        ValidateSubmitFields(dto, profile.WorkEmail);
        if (!dto.DeclarationAccepted)
            throw new InvalidOperationException("You must accept the employee declaration before submitting.");
        var noticeDays = dto.NoticePeriodDays ?? await NoticeDaysForResignationAsync(cancellationToken);
        if (noticeDays is < 0 or > 365) throw new InvalidOperationException("Notice days must be between 0 and 365.");

        var existing = await OpenCaseAsync(employeeId, cancellationToken);
        ExitRecord row;
        if (existing is null)
        {
            row = new ExitRecord
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                EmployeeId = employeeId,
                CaseNumber = await NextCaseNumberAsync(cancellationToken),
                SeparationType = "Resignation",
                InitiationType = MyExitRules.InitiationEmployee,
                Status = OffboardingParallelApprovalRules.OverallAwaiting,
                EffectiveDate = dto.ResignationDate!.Value,
                NoticePeriodStartDate = dto.ResignationDate,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.Offboardings.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            AddHistory(row, "Submitted", null, row.Status, "Exit application submitted for parallel approvals.");
        }
        else
        {
            if (!MyExitRules.CanShowForm(existing.Status))
                throw new InvalidOperationException(
                    $"You already have an active offboarding request ({existing.CaseNumber}) with status {existing.Status}. Duplicate requests are not allowed.");
            var from = existing.Status;
            existing.Status = OffboardingParallelApprovalRules.OverallAwaiting;
            existing.InitiationType ??= MyExitRules.InitiationEmployee;
            existing.ModifiedDate = DateTime.UtcNow;
            existing.ModifiedBy = currentUser.UserId;
            row = existing;
            AddHistory(row, "Resubmitted", from, row.Status, "Exit application updated and resubmitted for parallel approvals.");
            // Reset prior parallel slots on correction resubmit — keep history rows; recreate assignments.
            var prior = await db.OffboardingParallelApprovals
                .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
                .ToListAsync(cancellationToken);
            foreach (var slot in prior)
            {
                slot.IsDeleted = true;
                slot.ModifiedDate = DateTime.UtcNow;
                slot.ModifiedBy = currentUser.UserId;
            }
        }

        ApplyFormFields(row, dto, requireComplete: true);
        row.SeparationType = "Resignation";
        row.InitiationType = MyExitRules.InitiationEmployee;
        row.NoticePeriodDays = noticeDays;
        row.EffectiveDate = dto.ResignationDate!.Value;
        row.NoticePeriodStartDate = dto.ResignationDate;
        row.DeclarationAcceptedAt = DateTime.UtcNow;
        AddHistory(row, "DeclarationAccepted", row.Status, row.Status,
            $"Employee {employeeId} accepted resignation declaration at {row.DeclarationAcceptedAt:u}.");
        await db.SaveChangesAsync(cancellationToken);
        await parallelApprovals.InitializeForCaseAsync(row, cancellationToken);
        await NotifyManagerSubmittedAsync(employeeId, row, profile.Name, cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    void ValidateSubmitFields(SubmitMyExitDto dto, string? workEmail)
    {
        var email = (dto.PersonalEmail ?? "").Trim();
        if (!MyExitRules.IsValidEmail(email)) throw new InvalidOperationException("A valid personal email is required.");
        if (!string.IsNullOrWhiteSpace(workEmail) && MyExitRules.NormalizeEmail(email) == MyExitRules.NormalizeEmail(workEmail))
            throw new InvalidOperationException("Use a personal email. Company email cannot receive exit letters.");
        if (!MyExitRules.IsValidPersonalMobile(dto.PersonalMobile))
            throw new InvalidOperationException("A valid personal mobile number is required.");
        if (!MyExitRules.IsExitReason(dto.Reason)) throw new InvalidOperationException("Reason for leaving is required.");
        if ((string.Equals(dto.Reason, "Other", StringComparison.OrdinalIgnoreCase)
             || string.Equals(dto.Reason, "Performance / Other", StringComparison.OrdinalIgnoreCase))
            && string.IsNullOrWhiteSpace(dto.OtherReason))
            throw new InvalidOperationException("Please specify the other reason.");
        if (dto.ResignationDate is null) throw new InvalidOperationException("Resignation date is required.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dto.ResignationDate.Value > today)
            throw new InvalidOperationException("Resignation / notice date cannot be in the future.");
        if (dto.ProposedLastWorkingDate is null)
            throw new InvalidOperationException("Last working date is required.");
        if (dto.ProposedLastWorkingDate.Value < today)
            throw new InvalidOperationException("Last working date cannot be in the past.");
        if (dto.ProposedLastWorkingDate.Value < dto.ResignationDate.Value)
            throw new InvalidOperationException("Last working date cannot be before the resignation date.");
        if (!string.IsNullOrWhiteSpace(dto.Details) && dto.Details.Trim().Length > 500)
            throw new InvalidOperationException("Additional comments cannot exceed 500 characters.");
        if (!string.IsNullOrWhiteSpace(dto.NoticePeriodStatus) && !MyExitRules.IsNoticePeriodStatus(dto.NoticePeriodStatus))
            throw new InvalidOperationException("Notice period status must be Served Full, Waived, or Buyout Required.");
        if (string.Equals(dto.Reason, "Performance / Other", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(dto.OtherReason))
            throw new InvalidOperationException("Please specify details for Performance / Other.");
    }

    void ApplyFormFields(ExitRecord row, SubmitMyExitDto dto, bool requireComplete)
    {
        if (!string.IsNullOrWhiteSpace(dto.PersonalEmail))
            row.PersonalEmail = dto.PersonalEmail.Trim();
        else if (requireComplete)
            row.PersonalEmail = (dto.PersonalEmail ?? "").Trim();

        var mobile = MyExitRules.NormalizePersonalMobile(dto.PersonalMobile);
        if (mobile is not null || requireComplete)
            row.PersonalMobile = mobile;

        if (dto.ResignationDate is not null)
        {
            row.ResignationDate = dto.ResignationDate;
            row.EffectiveDate = dto.ResignationDate.Value;
            row.NoticePeriodStartDate ??= dto.ResignationDate;
        }
        if (dto.ProposedLastWorkingDate is not null)
            row.ProposedLastWorkingDate = dto.ProposedLastWorkingDate;
        if (dto.NoticePeriodDays is not null)
            row.NoticePeriodDays = dto.NoticePeriodDays;
        if (!string.IsNullOrWhiteSpace(dto.NoticePeriodStatus) || requireComplete)
            row.NoticePeriodStatus = MyExitRules.NormalizeNoticePeriodStatus(dto.NoticePeriodStatus);
        if (!string.IsNullOrWhiteSpace(dto.Reason))
            row.Reason = dto.Reason.Trim();
        row.OtherReason = string.IsNullOrWhiteSpace(dto.OtherReason) ? null : dto.OtherReason.Trim();
        var details = string.IsNullOrWhiteSpace(dto.Details) ? null : dto.Details.Trim();
        if (details is { Length: > 500 }) details = details[..500];
        row.Details = details;
        if (dto.ExitForm is not null)
            row.ExitFormJson = JsonSerializer.Serialize(dto.ExitForm, Json);
    }

    public async Task<MyExitCaseDto> SubmitHandoverAsync(SubmitExitHandoverDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken) ?? throw new KeyNotFoundException("Exit application was not found.");
        var handover = await db.WorkHandovers.FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        if (handover is null)
        {
            handover = new WorkHandover
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                OffboardingId = row.Id,
                Status = "PlanSubmitted",
                HandoverStatus = "PlanSubmitted",
                ClientTransferStatus = "Pending",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.WorkHandovers.Add(handover);
        }
        else if (!MyExitRules.CanEditHandover(handover.HandoverStatus))
        {
            throw new InvalidOperationException("The handover plan can no longer be edited.");
        }

        handover.Status = "PlanSubmitted";
        handover.HandoverStatus = "PlanSubmitted";
        handover.CriticalSystems = Trim(dto.CriticalSystems, 2000);
        handover.PendingApprovals = Trim(dto.PendingApprovals, 2000);
        handover.KeyContacts = Trim(dto.KeyContacts, 1000);
        handover.DocsLocation = Trim(dto.DocsLocation, 1000);
        handover.PlanNotes = JsonSerializer.Serialize(new HandoverBag(Trim(dto.Recipient, 500), Trim(dto.OpenItemsJson, 2000), Trim(dto.Notes, 2000)), Json);
        handover.PlanSubmittedDate = DateTime.UtcNow;
        handover.PlanSubmittedByUserId = currentUser.UserId;
        handover.ModifiedDate = DateTime.UtcNow;
        handover.ModifiedBy = currentUser.UserId;
        AddHistory(row, "HandoverSubmitted", row.Status, row.Status, "Work handover plan submitted.");
        await db.SaveChangesAsync(cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAttachmentDto>> ListAttachmentsAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken);
        if (row is null) return [];
        return await LoadAttachmentsAsync(row.Id, cancellationToken);
    }

    public async Task<MyExitAttachmentDto> UploadAttachmentAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length <= 0)
            throw new InvalidOperationException("Choose a file to upload.");
        if (file.Length > MaxAttachmentBytes)
            throw new InvalidOperationException("File must be 10 MB or smaller.");

        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await EnsureDraftCaseAsync(employeeId, cancellationToken);
        if (!MyExitRules.CanShowForm(row.Status))
            throw new InvalidOperationException("Attachments can only be changed while the request is still editable.");

        var stored = await StoreAttachmentAsync(file, row.PublicId, cancellationToken);
        var doc = new OffboardingDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            OffboardingId = row.Id,
            DocumentType = SupportingDocumentType,
            FileStorageId = stored.Id,
            DocumentStatus = "Uploaded",
            EmailStatus = "PENDING",
            UploadedByUserId = currentUser.UserId,
            UploadedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.OffboardingDocuments.Add(doc);
        AddHistory(row, "AttachmentUploaded", row.Status, row.Status, stored.FileName);
        await db.SaveChangesAsync(cancellationToken);
        return new MyExitAttachmentDto(
            doc.PublicId,
            stored.FileName,
            stored.ContentType,
            stored.FileSizeBytes,
            doc.DocumentStatus,
            doc.UploadedDate ?? doc.CreatedDate);
    }

    public async Task DeleteAttachmentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken)
            ?? throw new KeyNotFoundException("Exit application was not found.");
        if (!MyExitRules.CanShowForm(row.Status))
            throw new InvalidOperationException("Attachments can only be changed while the request is still editable.");

        var doc = await db.OffboardingDocuments
            .FirstOrDefaultAsync(
                item => item.PublicId == documentId
                        && item.OffboardingId == row.Id
                        && item.DocumentType == SupportingDocumentType
                        && !item.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Attachment was not found.");

        doc.IsDeleted = true;
        doc.DeletedDate = DateTime.UtcNow;
        doc.DeletedBy = currentUser.UserId;
        doc.ModifiedDate = DateTime.UtcNow;
        doc.ModifiedBy = currentUser.UserId;
        AddHistory(row, "AttachmentRemoved", row.Status, row.Status, doc.PublicId.ToString("N"));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAssetDto>> ListAssetsAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        return await LoadAssetsAsync(employeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAssetDto>> UpdateAssetAsync(Guid allocationId, MyExitAssetUpdateDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var allocation = await db.AssetAllocations
            .FirstOrDefaultAsync(item => item.PublicId == allocationId && item.EmployeeId == employeeId && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset allocation was not found.");
        if (!allocation.IsCurrent)
            throw new InvalidOperationException("This asset is already returned.");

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

        var openCase = await OpenCaseAsync(employeeId, cancellationToken);
        if (openCase is not null)
            AddHistory(openCase, "ExitAssetUpdated", openCase.Status, openCase.Status, allocation.PublicId.ToString("N"));
        await db.SaveChangesAsync(cancellationToken);
        return await LoadAssetsAsync(employeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAssetDto>> AcknowledgeAssetAsync(Guid allocationId, MyExitAssetAcknowledgeDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var allocation = await db.AssetAllocations
            .FirstOrDefaultAsync(item => item.PublicId == allocationId && item.EmployeeId == employeeId && item.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset allocation was not found.");
        if (!allocation.IsCurrent)
            throw new InvalidOperationException("This asset is already returned.");
        if (allocation.EmployeeAcknowledged)
            throw new InvalidOperationException("This asset was already acknowledged.");
        if (!dto.ConfirmReceipt && !dto.ReportIssue)
            throw new InvalidOperationException("Confirm receipt before acknowledging.");

        var condition = string.IsNullOrWhiteSpace(dto.ConditionAtReceipt)
            ? allocation.ConditionAtAllocation
            : dto.ConditionAtReceipt.Trim();
        allocation.EmployeeAcknowledged = true;
        allocation.AcknowledgedDate = DateTime.UtcNow;
        allocation.AcknowledgementIp = null;
        allocation.AcknowledgementText = dto.ReportIssue
            ? Trim($"ISSUE REPORTED. {dto.Remarks}", 2000)
            : Trim(dto.Remarks, 2000)
              ?? "I confirm that I have received this company asset and that the asset details and condition shown are correct.";
        allocation.ConditionAtReturn = condition;
        if (allocation.AllocationStatus == "PendingAcknowledgement")
            allocation.AllocationStatus = "Allocated";
        allocation.ModifiedDate = DateTime.UtcNow;
        allocation.ModifiedBy = currentUser.UserId;

        var openCase = await OpenCaseAsync(employeeId, cancellationToken);
        if (openCase is not null)
            AddHistory(
                openCase,
                dto.ReportIssue ? "ExitAssetIssueReported" : "ExitAssetAcknowledged",
                openCase.Status,
                openCase.Status,
                allocation.PublicId.ToString("N"));
        await db.SaveChangesAsync(cancellationToken);
        return await LoadAssetsAsync(employeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAssetDto>> MarkAllAssetsReturnRequestedAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var open = await db.AssetAllocations
            .Where(item => item.EmployeeId == employeeId && item.IsCurrent)
            .ToListAsync(cancellationToken);
        foreach (var allocation in open)
        {
            allocation.AllocationStatus = "ReturnRequested";
            allocation.ReturnRequestDate ??= DateTime.UtcNow;
            allocation.ConditionAtReturn ??= "Good";
            allocation.ModifiedDate = DateTime.UtcNow;
            allocation.ModifiedBy = currentUser.UserId;
        }
        var openCase = await OpenCaseAsync(employeeId, cancellationToken);
        if (openCase is not null)
            AddHistory(openCase, "ExitAssetsMarkedForReturn", openCase.Status, openCase.Status, $"{open.Count} assets");
        await db.SaveChangesAsync(cancellationToken);
        return await LoadAssetsAsync(employeeId, cancellationToken);
    }

    public async Task<MyExitCaseDto> SubmitAssetHandoverAsync(SubmitMyExitAssetHandoverDto dto, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken)
            ?? throw new InvalidOperationException("Submit a relieving request and get it approved before asset handover.");
        if (!PeopleOffboardingRules.IsAssetHandoverEligible(row.Status))
            throw new InvalidOperationException("Asset handover is available only after your exit request is approved.");

        await MarkAllAssetsReturnRequestedAsync(cancellationToken);

        var package = await db.AssetHandovers.FirstOrDefaultAsync(
            item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
        if (package is null)
        {
            package = new AssetHandover
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                HandoverDate = dto.HandoverDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                Status = "Draft",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.AssetHandovers.Add(package);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (package.Status is "APPROVED")
            throw new InvalidOperationException("Asset handover is already cleared.");

        // Seed checklist from current allocations not already listed.
        var linked = await db.AssetHandoverItems.AsNoTracking()
            .Where(item => item.AssetHandoverId == package.Id && !item.IsDeleted && item.AssetAllocationId != null)
            .Select(item => item.AssetAllocationId!.Value)
            .ToListAsync(cancellationToken);
        var fresh = await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where allocation.EmployeeId == employeeId && allocation.IsCurrent && !linked.Contains(allocation.Id)
            select new
            {
                AllocationId = allocation.Id,
                allocation.AllocatedDate,
                allocation.ConditionAtAllocation,
                asset.AssetName,
                asset.AssetCode,
                asset.SerialNumber,
                CategoryName = category != null ? category.CategoryName : null
            }).ToListAsync(cancellationToken);
        foreach (var item in fresh)
        {
            db.AssetHandoverItems.Add(new AssetHandoverItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                AssetHandoverId = package.Id,
                AssetAllocationId = item.AllocationId,
                IsManual = false,
                AssetName = item.AssetName,
                AssetCategory = item.CategoryName,
                AssetCode = item.AssetCode,
                SerialNumber = item.SerialNumber,
                AssignedDate = item.AllocatedDate,
                ExpectedCondition = item.ConditionAtAllocation ?? "Good",
                IsMandatory = true,
                ReturnStatus = "Pending",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        package.HandoverDate = dto.HandoverDate ?? package.HandoverDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        package.HandoverLocation = string.IsNullOrWhiteSpace(dto.HandoverLocation)
            ? (package.HandoverLocation ?? "Office / IT desk")
            : dto.HandoverLocation.Trim();
        if (package.HandoverLocation.Length > 200)
            package.HandoverLocation = package.HandoverLocation[..200];
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
            package.Remarks = dto.Remarks.Trim().Length <= 500 ? dto.Remarks.Trim() : dto.Remarks.Trim()[..500];
        package.Status = "PENDING_APPROVAL";
        package.SubmittedDate = DateTime.UtcNow;
        package.SubmittedByUserId = currentUser.UserId;
        package.ModifiedDate = DateTime.UtcNow;
        package.ModifiedBy = currentUser.UserId;

        AddHistory(row, "AssetHandoverSubmitted", row.Status, row.Status,
            dto.Remarks ?? "Employee submitted asset handover for verification.");
        await db.SaveChangesAsync(cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitAttachmentDto>> ListAssetEvidenceAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken);
        if (row is null) return [];
        return await LoadAttachmentsByTypeAsync(row.Id, AssetEvidenceDocumentType, cancellationToken);
    }

    public async Task<MyExitAttachmentDto> UploadAssetEvidenceAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length <= 0)
            throw new InvalidOperationException("Choose a file to upload.");
        if (file.Length > MaxAttachmentBytes)
            throw new InvalidOperationException("File must be 10 MB or smaller.");

        var employeeId = await EmployeeIdAsync(cancellationToken) ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await EnsureDraftCaseAsync(employeeId, cancellationToken);
        var stored = await StoreAttachmentAsync(file, row.PublicId, cancellationToken);
        var doc = new OffboardingDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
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
        AddHistory(row, "AssetEvidenceUploaded", row.Status, row.Status, stored.FileName);
        await db.SaveChangesAsync(cancellationToken);
        return new MyExitAttachmentDto(
            doc.PublicId,
            stored.FileName,
            stored.ContentType,
            stored.FileSizeBytes,
            doc.DocumentStatus,
            doc.UploadedDate ?? doc.CreatedDate);
    }

    public async Task<MyExitSettlementSummaryDto> GetSettlementSummaryAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken)
            ?? throw new InvalidOperationException("Exit is not available for this account.");
        var row = await OpenCaseAsync(employeeId, cancellationToken)
            ?? await LatestCaseAsync(employeeId, cancellationToken);
        if (row is null)
            return new MyExitSettlementSummaryDto(false, "No exit case found.", null, null, null, null, null, null, false, false);

        var settlement = await db.FullAndFinalSettlements.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && !item.IsDeleted)
            .OrderByDescending(item => item.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (settlement is null)
        {
            var ready = row.Status is "SettlementInProgress" or "DocumentsReady" or "Completed";
            return new MyExitSettlementSummaryDto(
                false,
                ready
                    ? "Settlement is in progress with HR. Details will appear here when published."
                    : "Final settlement is not available yet for your exit case.",
                null, null, null, null, null, null, false, false);
        }

        var published = settlement.Status is not ("Draft" or "Pending");
        if (!published && row.Status is not ("Completed" or "DocumentsReady"))
            return new MyExitSettlementSummaryDto(false, "Settlement is being prepared by HR.", settlement.Status, null, null, null, null, null, false, false);

        return new MyExitSettlementSummaryDto(
            true,
            null,
            settlement.Status,
            settlement.GrossAmount,
            settlement.NetAmount,
            settlement.DeductionAmount,
            settlement.PaymentReference is null ? settlement.Status : "Paid",
            settlement.PaymentDate,
            false,
            false);
    }

    public async Task<IReadOnlyList<MyExitLetterDto>> ListMyExitLettersAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        if (employeeId is null)
            return [];

        var companyId = CompanyId;
        var rows = await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on doc.OffboardingId equals ofb.Id
            where ofb.EmployeeId == employeeId
                  && ofb.CompanyId == companyId
                  && doc.CompanyId == companyId
                  && !doc.IsDeleted
                  && (doc.DocumentType == ExitLetterGenerationRules.RelievingLetter
                      || doc.DocumentType == ExitLetterGenerationRules.ExperienceLetter)
                  && (doc.DocumentStatus == ExitLetterPublicationRules.StatusPublished
                      || doc.DocumentStatus == ExitLetterPublicationRules.StatusSent)
            orderby doc.DocumentType, doc.DocumentVersion descending
            select new
            {
                doc.PublicId,
                doc.DocumentType,
                doc.DocumentVersion,
                doc.DocumentStatus,
                doc.PublishedDate,
                doc.SentDate
            }).ToListAsync(cancellationToken);

        return rows.Select(row =>
        {
            var version = row.DocumentVersion < 1 ? 1 : row.DocumentVersion;
            return new MyExitLetterDto(
                row.PublicId,
                row.DocumentType,
                ExitLetterGenerationRules.DocumentTitle(row.DocumentType),
                version,
                row.DocumentStatus,
                row.PublishedDate,
                row.SentDate,
                CanDownload: true);
        }).ToList();
    }

    public async Task<MyExitLetterFileDto> DownloadMyExitLetterAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");
        var companyId = CompanyId;

        var owned = await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on doc.OffboardingId equals ofb.Id
            where doc.PublicId == documentId
                  && ofb.EmployeeId == employeeId
                  && ofb.CompanyId == companyId
                  && doc.CompanyId == companyId
                  && !doc.IsDeleted
            select new
            {
                doc.DocumentType,
                doc.DocumentStatus,
                doc.DocumentVersion,
                doc.FileStorageId,
                ofb.EmployeeId,
                DocumentCompanyId = doc.CompanyId
            }).FirstOrDefaultAsync(cancellationToken);

        // Uniform not-found for missing, wrong company, or wrong employee — no existence leak.
        if (owned is null)
            throw new KeyNotFoundException("Document was not found.");

        ExitLetterEmployeeAccessRules.EnsureOwned(owned.EmployeeId, employeeId, owned.DocumentCompanyId, companyId);
        ExitLetterEmployeeAccessRules.EnsureLetterType(owned.DocumentType);
        ExitLetterEmployeeAccessRules.EnsureDownloadableStatus(owned.DocumentStatus);

        var stored = await ReadStoredLetterBytesAsync(owned.FileStorageId, cancellationToken)
            ?? throw new ProfileRuleException(
                "This letter file is temporarily unavailable. Please contact HR.");

        var version = owned.DocumentVersion < 1 ? 1 : owned.DocumentVersion;
        return new MyExitLetterFileDto(
            stored.Content,
            ExitLetterEmployeeAccessRules.SafeDownloadFileName(owned.DocumentType, version),
            ExitLetterEmployeeAccessRules.ContentTypeOrHtml(stored.ContentType));
    }

    async Task<IReadOnlyList<MyExitAssetDto>> LoadAssetsAsync(long employeeId, CancellationToken cancellationToken)
    {
        var allocations = await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where allocation.EmployeeId == employeeId && allocation.CompanyId == CompanyId
            orderby allocation.IsCurrent descending, allocation.AllocatedDate descending
            select new MyExitAssetDto(
                allocation.PublicId,
                allocation.Id,
                asset.AssetCode,
                asset.AssetName,
                allocation.AllocationStatus,
                allocation.AllocatedDate,
                allocation.IsCurrent,
                allocation.ReturnRequestDate,
                category != null ? category.CategoryName : null,
                asset.SerialNumber,
                allocation.ConditionAtReturn,
                allocation.Remarks,
                allocation.ActualReturnDate,
                allocation.EmployeeAcknowledged,
                allocation.ConditionAtAllocation,
                allocation.ExpectedReturnDate,
                asset.Brand,
                asset.ModelNumber,
                category != null ? category.RequiresAcknowledgement : allocation.AllocationStatus == "PendingAcknowledgement",
                allocation.AcknowledgedDate)
        ).ToListAsync(cancellationToken);

        // Also include manual / unlinked AssetHandoverItems (including Returned items) from the employee's offboarding handover.
        var existingAllocationIds = allocations.Select(a => a.AllocationId).ToHashSet();
        var handoverItems = await (
            from offboarding in db.Offboardings.AsNoTracking()
            join handover in db.AssetHandovers.AsNoTracking() on offboarding.Id equals handover.OffboardingId
            join item in db.AssetHandoverItems.AsNoTracking() on handover.Id equals item.AssetHandoverId
            where offboarding.EmployeeId == employeeId
                  && offboarding.CompanyId == CompanyId
                  && !offboarding.IsDeleted
                  && !handover.IsDeleted
                  && !item.IsDeleted
                  && (item.AssetAllocationId == null || !existingAllocationIds.Contains(item.AssetAllocationId.Value))
            orderby item.CreatedDate descending
            select item
        ).ToListAsync(cancellationToken);

        foreach (var item in handoverItems)
        {
            var isReturned = string.Equals(item.ReturnStatus, "Returned", StringComparison.OrdinalIgnoreCase);
            allocations.Add(new MyExitAssetDto(
                item.PublicId,
                item.AssetAllocationId ?? item.Id,
                item.AssetCode ?? $"ITEM-{item.Id}",
                item.AssetName,
                string.IsNullOrWhiteSpace(item.ReturnStatus) ? "Pending" : item.ReturnStatus,
                item.AssignedDate ?? item.CreatedDate,
                !isReturned,
                null,
                item.AssetCategory,
                item.SerialNumber,
                item.ConditionAtReturn ?? item.ExpectedCondition,
                item.Remarks,
                item.ActualReturnDate,
                isReturned,
                item.ExpectedCondition,
                null,
                null,
                null,
                false,
                null));
        }

        return allocations;
    }

    async Task<IReadOnlyList<MyExitAttachmentDto>> LoadAttachmentsByTypeAsync(long offboardingId, string documentType, CancellationToken cancellationToken)
    {
        return await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.OffboardingId == offboardingId
                  && doc.DocumentType == documentType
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

    async Task<ExitRecord> EnsureDraftCaseAsync(long employeeId, CancellationToken cancellationToken)
    {
        var existing = await OpenCaseAsync(employeeId, cancellationToken);
        if (existing is not null) return existing;

        var noticeDays = await NoticeDaysForResignationAsync(cancellationToken);
        var row = new ExitRecord
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            EmployeeId = employeeId,
            CaseNumber = await NextCaseNumberAsync(cancellationToken),
            SeparationType = "Resignation",
            InitiationType = MyExitRules.InitiationEmployee,
            Status = "Draft",
            EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow),
            NoticePeriodDays = noticeDays,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Offboardings.Add(row);
        AddHistory(row, "DraftCreated", null, row.Status, "Draft exit request created.");
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task<IReadOnlyList<MyExitAttachmentDto>> LoadAttachmentsAsync(long offboardingId, CancellationToken cancellationToken)
    {
        return await (
            from doc in db.OffboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.OffboardingId == offboardingId
                  && doc.DocumentType == SupportingDocumentType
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

    async Task<FileStorage> StoreAttachmentAsync(IFormFile upload, Guid casePublicId, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            throw new InvalidOperationException("Attachment must be a PDF, JPG, or PNG file.");
        var safeName = Path.GetFileName(upload.FileName);
        if (string.IsNullOrWhiteSpace(safeName)) safeName = $"attachment{extension}";
        var relative = Path.Combine("uploads", "offboarding", casePublicId.ToString("N"), $"{Guid.NewGuid():N}{extension}")
            .Replace('\\', '/');
        var path = Path.Combine(environment.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = File.Create(path))
            await upload.CopyToAsync(stream, cancellationToken);

        var stored = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = safeName.Length <= 260 ? safeName : safeName[..260],
            ContentType = string.IsNullOrWhiteSpace(upload.ContentType) ? "application/octet-stream" : upload.ContentType,
            FileSizeBytes = upload.Length,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    async Task<(byte[] Content, string ContentType)?> ReadStoredLetterBytesAsync(
        long fileStorageId,
        CancellationToken cancellationToken)
    {
        var file = await db.FileStorages.AsNoTracking().FirstOrDefaultAsync(item => item.Id == fileStorageId, cancellationToken);
        if (file is null) return null;
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        if (string.IsNullOrWhiteSpace(relative) || relative.StartsWith("virtual/", StringComparison.OrdinalIgnoreCase))
            return null;

        // Confine reads to the offboarding upload root — never follow rooted or .. paths outside it.
        var uploadRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "uploads", "offboarding"));
        var candidate = Path.IsPathRooted(relative)
            ? relative
            : Path.Combine(environment.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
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
        return (bytes, ExitLetterEmployeeAccessRules.ContentTypeOrHtml(file.ContentType));
    }

    async Task<long?> EmployeeIdAsync(CancellationToken cancellationToken) =>
        (await employees.TryAsync(cancellationToken))?.Id;

    async Task<Profile> ProfileAsync(long employeeId, CancellationToken cancellationToken)
    {
        var row = await (
            from employee in db.Employees.AsNoTracking()
            join department in db.Departments.AsNoTracking() on employee.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            join designation in db.Designations.AsNoTracking() on employee.DesignationId equals designation.Id into designations
            from designation in designations.DefaultIfEmpty()
            join branch in db.Branches.AsNoTracking() on employee.BranchId equals branch.Id into branches
            from branch in branches.DefaultIfEmpty()
            where employee.Id == employeeId
            select new { employee.PublicId, employee.FirstName, employee.LastName, employee.EmployeeCode, employee.JoinDate, employee.WorkEmail, employee.PersonalEmail, employee.Phone, employee.ReportingManagerId, employee.SecondaryManagerId, Department = department.Name, Title = designation.Name, Place = branch.Name }
        ).FirstOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Employee profile was not found.");
        string? manager = null;
        string? secondary = null;
        if (row.ReportingManagerId is long managerId)
        {
            // Manager may sit in another legal entity; ignore tenant filter for display/validation.
            manager = await db.Employees.AsNoTracking().IgnoreQueryFilters()
                .Where(item => item.Id == managerId && !item.IsDeleted)
                .Select(item => (item.FirstName + " " + item.LastName).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (row.SecondaryManagerId is long secondaryId)
        {
            secondary = await db.Employees.AsNoTracking().IgnoreQueryFilters()
                .Where(item => item.Id == secondaryId && !item.IsDeleted)
                .Select(item => (item.FirstName + " " + item.LastName).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }
        return new Profile(row.PublicId, $"{row.FirstName} {row.LastName}".Trim(), row.EmployeeCode, row.Title, row.Department, row.Place, row.JoinDate, manager, row.WorkEmail, row.PersonalEmail, row.Phone, secondary);
    }

    async Task<int> NoticeDaysForResignationAsync(CancellationToken cancellationToken)
    {
        var policy = await db.OffboardingNoticePolicies.AsNoTracking()
            .Where(row => row.CompanyId == CompanyId && row.SeparationType == "Resignation" && row.IsActive && !row.IsDeleted)
            .Select(row => (int?)row.NoticeDays)
            .FirstOrDefaultAsync(cancellationToken);
        return policy ?? MyExitRules.DefaultNoticeDays;
    }

    async Task<string> PhoneDialCodeAsync(CancellationToken cancellationToken)
    {
        var country = await db.Companies.AsNoTracking()
            .Where(row => row.Id == CompanyId)
            .Select(row => row.CountryCode)
            .FirstOrDefaultAsync(cancellationToken);
        return MyExitRules.PhoneDialCodeForCountry(country);
    }

    /// <summary>
    /// Allocates the next EX-yyyy-nnn case number for the company by max existing suffix
    /// (count-based allocation collides after deletes and unique CaseNumber index fails).
    /// </summary>
    async Task<string> NextCaseNumberAsync(CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"EX-{year}-";
        var existing = await db.Offboardings.AsNoTracking()
            .Where(item => item.CompanyId == CompanyId && item.CaseNumber.StartsWith(prefix))
            .Select(item => item.CaseNumber)
            .ToListAsync(cancellationToken);

        var max = 0;
        foreach (var caseNumber in existing)
        {
            var suffix = caseNumber.Length > prefix.Length ? caseNumber[prefix.Length..] : string.Empty;
            if (int.TryParse(suffix, out var value) && value > max)
                max = value;
        }

        return $"{prefix}{(max + 1):000}";
    }

    async Task<ExitRecord?> OpenCaseAsync(long employeeId, CancellationToken cancellationToken)
    {
        var rows = await db.Offboardings.Where(row => row.EmployeeId == employeeId && row.CompanyId == CompanyId)
            .OrderByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
        return rows.FirstOrDefault(row => MyExitRules.IsOpen(row.Status));
    }

    async Task<ExitRecord?> LatestCaseAsync(long employeeId, CancellationToken cancellationToken)
        => await db.Offboardings
            .Where(row => row.EmployeeId == employeeId && row.CompanyId == CompanyId)
            .OrderByDescending(row => row.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);

    async Task<MyExitCaseDto> MapAsync(ExitRecord row, CancellationToken cancellationToken)
    {
        var handover = await db.WorkHandovers.AsNoTracking().FirstOrDefaultAsync(item => item.OffboardingId == row.Id, cancellationToken);
        var history = await db.OffboardingHistories.AsNoTracking().Where(item => item.OffboardingId == row.Id)
            .OrderBy(item => item.CreatedDate)
            .Select(item => new ExitHistoryDto(item.Action, item.ToStatus, item.CreatedDate, item.Remarks))
            .ToListAsync(cancellationToken);
        var bag = ReadBag(handover?.PlanNotes);
        ExitFormDto? form = null;
        if (!string.IsNullOrWhiteSpace(row.ExitFormJson))
            form = JsonSerializer.Deserialize<ExitFormDto>(row.ExitFormJson, Json);

        var assetPackage = await db.AssetHandovers.AsNoTracking()
            .FirstOrDefaultAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
        var assignedCount = 0;
        var pendingCount = 0;
        if (assetPackage is not null)
        {
            assignedCount = await db.AssetHandoverItems.AsNoTracking()
                .CountAsync(item => item.AssetHandoverId == assetPackage.Id && !item.IsDeleted, cancellationToken);
            pendingCount = await db.AssetHandoverItems.AsNoTracking()
                .CountAsync(item => item.AssetHandoverId == assetPackage.Id && !item.IsDeleted
                                    && item.ReturnStatus != "Returned" && item.VerifiedByUserId == null, cancellationToken);
        }
        else
        {
            assignedCount = await db.AssetAllocations.AsNoTracking()
                .CountAsync(item => item.EmployeeId == row.EmployeeId && item.IsCurrent, cancellationToken);
            pendingCount = assignedCount;
        }
        var assetLabel = PeopleOffboardingRules.MapAssetHandoverStatusLabel(
            assetPackage?.Status, assignedCount, pendingCount);

        var noticeDays = row.NoticePeriodDays ?? MyExitRules.DefaultNoticeDays;
        var noticeStart = row.NoticePeriodStartDate ?? row.ResignationDate;
        DateOnly? contractualEnd = noticeStart?.AddDays(noticeDays);
        var profile = await ProfileAsync(row.EmployeeId, cancellationToken);

        var parallel = await parallelApprovals.GetSummaryAsync(row.Id, cancellationToken);

        return new MyExitCaseDto(
            row.PublicId, row.CaseNumber, row.SeparationType, row.Status, row.PersonalEmail, row.ResignationDate, row.EffectiveDate,
            row.NoticePeriodDays, row.ProposedLastWorkingDate, row.LastWorkingDate, MyExitRules.ConfirmedLwd(row.Status, row.LastWorkingDate),
            row.Reason, row.OtherReason, row.Details, row.ManagerReviewedDate, row.ApprovedDate, row.ClarificationRemarks, form,
            handover?.HandoverStatus ?? "NotStarted", bag.Recipient, handover?.KeyContacts, handover?.CriticalSystems, bag.OpenItems,
            handover?.PendingApprovals, handover?.DocsLocation, bag.Notes, history,
            assetPackage?.Status,
            assetLabel,
            row.InitiationType,
            row.PersonalMobile,
            row.NoticePeriodStatus,
            row.DeclarationAcceptedAt,
            noticeStart,
            contractualEnd,
            MyExitRules.EmployeeNextAction(row.Status),
            profile.Manager,
            profile.SecondaryManager,
            row.ManagerRemarks,
            row.ApprovalRemarks,
            parallel);
    }

    void AddHistory(ExitRecord row, string action, string? from, string? to, string remarks) =>
        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Remarks = remarks,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

    async Task NotifyManagerSubmittedAsync(long employeeId, ExitRecord row, string employeeName, CancellationToken cancellationToken)
    {
        try
        {
            var managerEmail = await (
                from employee in db.Employees.AsNoTracking()
                join manager in db.Employees.AsNoTracking() on employee.ReportingManagerId equals manager.Id
                where employee.Id == employeeId
                select manager.WorkEmail
            ).FirstOrDefaultAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(managerEmail) || !emailSender.IsConfigured) return;
            var subject = $"Offboarding request {row.CaseNumber} awaiting your review";
            var body = $"""
                <p>Hello,</p>
                <p><strong>{System.Net.WebUtility.HtmlEncode(employeeName)}</strong> submitted offboarding request <strong>{row.CaseNumber}</strong>.</p>
                <p>Proposed last working date: <strong>{row.ProposedLastWorkingDate:dd MMM yyyy}</strong></p>
                <p>Please review it under Team → Approvals → Offboarding Approvals in AETRAM HRMS.</p>
                """;
            await emailSender.SendAsync(managerEmail, subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not email manager for offboarding case {CaseNumber}", row.CaseNumber);
        }
    }

    static HandoverBag ReadBag(string? planNotes)
    {
        if (string.IsNullOrWhiteSpace(planNotes) || !planNotes.TrimStart().StartsWith('{')) return new HandoverBag(null, null, planNotes);
        try { return JsonSerializer.Deserialize<HandoverBag>(planNotes, Json) ?? new HandoverBag(null, null, null); }
        catch { return new HandoverBag(null, null, planNotes); }
    }

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }

    sealed record Profile(Guid PublicId, string Name, string Code, string? Title, string? Department, string? Place, DateOnly JoinDate, string? Manager, string? WorkEmail, string? PersonalEmail, string? Phone, string? SecondaryManager);
    sealed record HandoverBag(string? Recipient, string? OpenItems, string? Notes);
}
