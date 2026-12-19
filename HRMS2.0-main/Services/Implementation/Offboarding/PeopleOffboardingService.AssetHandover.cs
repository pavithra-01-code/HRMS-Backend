using Hrms.Constant;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed partial class PeopleOffboardingService
{
    static readonly string[] AssetHandoverHistoryActions =
    [
        "AssetHandoverSaved",
        "AssetHandoverSubmitted",
        "AssetHandoverApproved",
        "AssetHandoverRejected",
        "ChecklistItemDraftSaved",
        "ExitAssetAdded",
        "ExitAssetReceived",
        "ExitAssetUpdated",
        "ExitAssetsMarkedForReturn",
        "AssetEvidenceUploaded",
        "AssetExceptionRaised",
        "AssetExceptionResolved"
    ];

    public async Task<PeopleAssetHandoverBoardDto> GetAssetHandoverBoardAsync(
        PeopleAssetHandoverBoardRequest request,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverViewer();

        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize <= 0 ? 20 : request.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim();
        var statusFilter = string.IsNullOrWhiteSpace(request.HandoverStatus) ? null : request.HandoverStatus.Trim();

        var cases = await (
            from ofb in db.Offboardings.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on ofb.EmployeeId equals emp.Id
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into depts
            from dept in depts.DefaultIfEmpty()
            join desig in db.Designations.AsNoTracking() on emp.DesignationId equals desig.Id into desigs
            from desig in desigs.DefaultIfEmpty()
            join mgr in db.Employees.AsNoTracking() on emp.ReportingManagerId equals mgr.Id into mgrs
            from mgr in mgrs.DefaultIfEmpty()
            join pkg in db.AssetHandovers.AsNoTracking().Where(item => !item.IsDeleted)
                on ofb.Id equals pkg.OffboardingId into pkgs
            from pkg in pkgs.DefaultIfEmpty()
            where PeopleOffboardingRules.AssetHandoverEligibleStatuses.Contains(ofb.Status)
            select new
            {
                ofb.Id,
                ofb.PublicId,
                ofb.CaseNumber,
                ofb.Status,
                ofb.LastWorkingDate,
                ofb.ProposedLastWorkingDate,
                ofb.ModifiedDate,
                EmployeeName = (emp.FirstName + " " + emp.LastName).Trim(),
                emp.EmployeeCode,
                EmployeeId = emp.Id,
                DepartmentName = dept != null ? dept.Name : null,
                DesignationName = desig != null ? desig.Name : null,
                ManagerName = mgr != null ? (mgr.FirstName + " " + mgr.LastName).Trim() : null,
                PackageStatus = pkg != null ? pkg.Status : null,
                PackageModified = pkg != null ? pkg.ModifiedDate ?? pkg.CreatedDate : (DateTime?)null
            }).ToListAsync(cancellationToken);

        var employeeIds = cases.Select(item => item.EmployeeId).Distinct().ToList();
        var ofbIds = cases.Select(item => item.Id).ToList();

        var allocationRows = employeeIds.Count == 0
            ? []
            : await db.AssetAllocations.AsNoTracking()
                .Where(item => employeeIds.Contains(item.EmployeeId))
                .Select(item => new { item.EmployeeId, item.IsCurrent, item.AllocationStatus })
                .ToListAsync(cancellationToken);

        var exceptionRows = ofbIds.Count == 0
            ? []
            : await db.OffboardingExceptions.AsNoTracking()
                .Where(item => ofbIds.Contains(item.OffboardingId)
                               && item.Status == "OPEN"
                               && (item.Category == "Asset" || item.Category.StartsWith("Asset")))
                .Select(item => item.OffboardingId)
                .ToListAsync(cancellationToken);

        var allocationByEmployee = allocationRows
            .GroupBy(item => item.EmployeeId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var all = group.ToList();
                    var pending = all.Count(item => item.IsCurrent
                        && !string.Equals(item.AllocationStatus, "Returned", StringComparison.OrdinalIgnoreCase));
                    var returned = all.Count - pending;
                    return (Assigned: all.Count, Returned: returned, Pending: pending);
                });

        var exceptionByCase = exceptionRows
            .GroupBy(id => id)
            .ToDictionary(group => group.Key, group => group.Count());

        var rows = cases.Select(item =>
        {
            allocationByEmployee.TryGetValue(item.EmployeeId, out var assets);
            exceptionByCase.TryGetValue(item.Id, out var exceptionCount);
            var lwd = item.LastWorkingDate ?? item.ProposedLastWorkingDate;
            var due = lwd;
            var label = PeopleOffboardingRules.MapAssetHandoverStatusLabel(
                item.PackageStatus, assets.Assigned, assets.Pending);
            return new PeopleAssetHandoverBoardRowDto(
                item.PublicId,
                item.CaseNumber,
                item.EmployeeName,
                item.EmployeeCode,
                item.DepartmentName,
                item.DesignationName,
                item.ManagerName,
                lwd,
                due,
                assets.Assigned,
                assets.Returned,
                assets.Pending,
                exceptionCount,
                label,
                item.PackageStatus ?? "None",
                item.PackageModified ?? item.ModifiedDate);
        }).ToList();

        if (search is not null)
        {
            rows = rows.Where(item =>
                item.CaseNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.EmployeeName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.EmployeeCode.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (item.DepartmentName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (item.DesignationName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        if (statusFilter is not null)
        {
            if (statusFilter.Equals("Exceptions", StringComparison.OrdinalIgnoreCase)
                || statusFilter.Equals("With Exceptions", StringComparison.OrdinalIgnoreCase))
                rows = rows.Where(item => item.ExceptionCount > 0).ToList();
            else
                rows = rows.Where(item =>
                    item.HandoverStatus.Equals(statusFilter, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var summary = new PeopleAssetHandoverBoardSummaryDto(
            rows.Count,
            rows.Count(item => item.HandoverStatus == PeopleOffboardingRules.HandoverNotStarted),
            rows.Count(item => item.HandoverStatus == PeopleOffboardingRules.HandoverInProgress),
            rows.Count(item => item.HandoverStatus == PeopleOffboardingRules.HandoverPendingVerification),
            rows.Count(item => item.HandoverStatus == PeopleOffboardingRules.HandoverCleared),
            rows.Count(item => item.ExceptionCount > 0));

        var total = rows.Count;
        var pageItems = rows
            .OrderBy(item => item.HandoverDueDate ?? DateOnly.MaxValue)
            .ThenBy(item => item.EmployeeName)
            .Skip((page - 1) * size)
            .Take(size)
            .ToList();

        return new PeopleAssetHandoverBoardDto(summary, pageItems, total, page, size);
    }

    public async Task<PeopleAssetHandoverPackageDto> GetAssetHandoverAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireAssetHandoverViewer();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> SaveAssetHandoverAsync(
        Guid id,
        UpsertPeopleAssetHandoverDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            throw new ProfileRuleException("Approved asset handover cannot be edited.");

        await ApplyAssetHandoverFieldsAsync(package, dto, cancellationToken);
        // Recovery: rejected packages return to Draft on save so ops can re-submit.
        if (package.Status is "REJECTED")
            package.Status = "Draft";
        package.ModifiedDate = DateTime.UtcNow;
        package.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "AssetHandoverSaved", row.Status, row.Status, "Asset handover draft saved.", cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> SubmitAssetHandoverAsync(
        Guid id,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            throw new ProfileRuleException("Asset handover is already approved.");
        if (package.Status is "PENDING_APPROVAL")
            return await MapAssetHandoverAsync(row, package, cancellationToken);
        if (package.Status is not ("Draft" or "REJECTED"))
            throw new ProfileRuleException("Asset handover cannot be submitted from the current status.");

        if (package.HandoverDate is null)
            throw new ProfileRuleException("Set the handover date before submitting.");
        if (string.IsNullOrWhiteSpace(package.HandoverLocation))
            throw new ProfileRuleException("Set the handover location before submitting.");
        if (package.ReceivedByUserId is null)
            throw new ProfileRuleException("Assign who received the assets before submitting.");

        var pending = await db.AssetHandoverItems.CountAsync(
            item => item.AssetHandoverId == package.Id && !item.IsDeleted
                    && item.ReturnStatus != "Returned" && item.VerifiedByUserId == null,
            cancellationToken);
        if (pending > 0)
            throw new ProfileRuleException("Mark all checklist assets as returned before submitting for approval.");

        var assigned = await db.AssetHandoverItems.CountAsync(
            item => item.AssetHandoverId == package.Id && !item.IsDeleted, cancellationToken);
        if (assigned == 0)
            throw new ProfileRuleException("There are no assets on the checklist to submit.");

        var openExceptions = await CountOpenAssetExceptionsAsync(row.Id, cancellationToken);
        if (openExceptions > 0)
            throw new ProfileRuleException("Resolve or waive open asset exceptions before submitting for clearance.");

        package.Status = "PENDING_APPROVAL";
        package.SubmittedDate = DateTime.UtcNow;
        package.SubmittedByUserId = currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(dto.Remarks))
            package.Remarks = Trim(dto.Remarks, 500);
        package.ModifiedDate = DateTime.UtcNow;
        package.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "AssetHandoverSubmitted", row.Status, row.Status, dto.Remarks ?? "Submitted for clearance approval.", cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> ApproveAssetHandoverAsync(
        Guid id,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverApprover();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            return await MapAssetHandoverAsync(row, package, cancellationToken);
        if (package.Status is not "PENDING_APPROVAL")
            throw new ProfileRuleException("Asset handover must be submitted for verification before it can be cleared.");

        var openExceptions = await CountOpenAssetExceptionsAsync(row.Id, cancellationToken);
        if (openExceptions > 0)
            throw new ProfileRuleException("Cannot clear handover while asset exceptions remain unresolved.");

        // Approving verifies any remaining checklist lines as Returned in one transaction.
        var pendingItems = await db.AssetHandoverItems
            .Where(item => item.AssetHandoverId == package.Id && !item.IsDeleted
                           && item.VerifiedByUserId == null
                           && item.ReturnStatus != "Returned")
            .Select(item => item.PublicId)
            .ToListAsync(cancellationToken);
        var receive = new PeopleExitAssetReceiveDto
        {
            ConditionAtReturn = "Good",
            Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? "Approved — assets verified returned." : dto.Remarks
        };

        await using (var tx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                foreach (var itemId in pendingItems)
                    await VerifyChecklistItemCoreAsync(row, itemId, receive, cancellationToken);

                openExceptions = await CountOpenAssetExceptionsAsync(row.Id, cancellationToken);
                if (openExceptions > 0)
                    throw new ProfileRuleException("Cannot clear handover while asset exceptions remain unresolved.");

                package.Status = "APPROVED";
                package.ApprovedDate = DateTime.UtcNow;
                package.ApprovedByUserId = currentUser.UserId;
                if (!string.IsNullOrWhiteSpace(dto.Remarks))
                    package.Remarks = Trim(dto.Remarks, 500) ?? package.Remarks;
                package.ModifiedDate = DateTime.UtcNow;
                package.ModifiedBy = currentUser.UserId;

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

                await HistoryAsync(row, "AssetHandoverApproved", row.Status, row.Status, dto.Remarks ?? "Asset handover approved.", cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch
            {
                await tx.RollbackAsync(cancellationToken);
                throw;
            }
        }

        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> RejectAssetHandoverAsync(
        Guid id,
        PeopleOffboardingRemarksDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverApprover();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        var remarks = Trim(dto.Remarks, 500);
        var next = AssetHandoverOpsRules.ApplyReject(package.Status, remarks ?? string.Empty);
        var from = package.Status;
        package.Status = next;
        package.Remarks = remarks;
        package.ApprovedDate = null;
        package.ApprovedByUserId = null;
        package.ModifiedDate = DateTime.UtcNow;
        package.ModifiedBy = currentUser.UserId;
        await HistoryAsync(row, "AssetHandoverRejected", from, next, remarks!, cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> VerifyChecklistItemAsync(
        Guid id,
        Guid checklistItemId,
        PeopleExitAssetReceiveDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await VerifyChecklistItemCoreAsync(row, checklistItemId, dto, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }

        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> UpdateChecklistItemAsync(
        Guid id,
        Guid checklistItemId,
        PeopleAssetHandoverItemUpdateDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        AssetHandoverOpsRules.EnsureDraftEditable(package.Status);

        var item = await db.AssetHandoverItems
            .FirstOrDefaultAsync(
                rowItem => rowItem.PublicId == checklistItemId && rowItem.AssetHandoverId == package.Id && !rowItem.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Checklist asset was not found.");

        if (AssetHandoverOpsRules.IsAlreadyVerified(item.ReturnStatus, item.VerifiedByUserId))
            throw new ProfileRuleException("Verified assets cannot be draft-edited. Clear verification is not allowed via draft save.");

        var (condition, note) = AssetHandoverOpsRules.NormalizeDraftFields(dto.ConditionAtReturn, dto.Remarks);
        if (condition is not null)
            item.ConditionAtReturn = condition;
        if (note is not null)
            item.Remarks = note;
        // Explicitly do not mark returned / set verifier / touch allocations.
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = currentUser.UserId;

        await HistoryAsync(row, "ChecklistItemDraftSaved", row.Status, row.Status,
            $"{item.AssetCode ?? item.AssetName} draft updated.", cancellationToken);
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAvailableAssetDto>> ListAvailableExitAssetsAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        return await (
            from asset in db.Assets.AsNoTracking()
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where asset.CompanyId == row.CompanyId
                  && asset.AssetStatus == "Available"
                  && !asset.IsDeleted
            orderby asset.AssetName, asset.AssetCode
            select new PeopleExitAvailableAssetDto(
                asset.PublicId,
                asset.Id,
                asset.AssetCode,
                asset.AssetName,
                category != null ? category.CategoryName : null,
                asset.SerialNumber)
        ).Take(200).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleAssignableExitAssetDto>> ListAssignableExitAssetsAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        var linkedAllocationIds = await db.AssetHandoverItems.AsNoTracking()
            .Where(item => item.AssetHandoverId == package.Id && !item.IsDeleted && item.AssetAllocationId != null)
            .Select(item => item.AssetAllocationId!.Value)
            .ToListAsync(cancellationToken);

        return await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where allocation.EmployeeId == row.EmployeeId
                  && allocation.IsCurrent
                  && !linkedAllocationIds.Contains(allocation.Id)
            orderby allocation.AllocatedDate descending
            select new PeopleAssignableExitAssetDto(
                allocation.PublicId,
                asset.AssetCode,
                asset.AssetName,
                category != null ? category.CategoryName : null,
                asset.SerialNumber,
                allocation.AllocatedDate,
                allocation.ConditionAtAllocation ?? asset.AssetCondition)
        ).Take(200).ToListAsync(cancellationToken);
    }

    public async Task<PeopleAssetHandoverPackageDto> AddChecklistAssetAsync(
        Guid id,
        PeopleExitAssetChecklistAddDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            throw new ProfileRuleException("Cannot add assets after handover clearance.");

        var mode = (dto.Mode ?? "assigned").Trim().ToLowerInvariant();
        if (mode is "assigned")
        {
            if (dto.AllocationId is null || dto.AllocationId == Guid.Empty)
                throw new ProfileRuleException("Select an assigned asset.");
            var allocation = await (
                from a in db.AssetAllocations
                join asset in db.Assets on a.AssetId equals asset.Id
                join category in db.AssetCategories on asset.AssetCategoryId equals category.Id into categories
                from category in categories.DefaultIfEmpty()
                where a.PublicId == dto.AllocationId && a.EmployeeId == row.EmployeeId && a.IsCurrent
                select new { Allocation = a, Asset = asset, CategoryName = category != null ? category.CategoryName : null }
            ).FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Assigned asset was not found for this employee.");

            var exists = await db.AssetHandoverItems.AnyAsync(
                item => item.AssetHandoverId == package.Id && !item.IsDeleted && item.AssetAllocationId == allocation.Allocation.Id,
                cancellationToken);
            if (exists)
                throw new ProfileRuleException("That asset is already on the checklist.");

            db.AssetHandoverItems.Add(new AssetHandoverItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                AssetHandoverId = package.Id,
                AssetAllocationId = allocation.Allocation.Id,
                IsManual = false,
                AssetName = allocation.Asset.AssetName,
                AssetCategory = allocation.CategoryName,
                AssetCode = allocation.Asset.AssetCode,
                SerialNumber = allocation.Asset.SerialNumber,
                AssignedDate = allocation.Allocation.AllocatedDate,
                ExpectedCondition = string.IsNullOrWhiteSpace(dto.ExpectedCondition)
                    ? (allocation.Allocation.ConditionAtAllocation ?? "Good")
                    : dto.ExpectedCondition.Trim(),
                IsMandatory = dto.IsMandatory,
                Remarks = Trim(dto.Remarks, 250),
                ReturnStatus = "Pending",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            await HistoryAsync(row, "ExitAssetAdded", row.Status, row.Status,
                $"{allocation.Asset.AssetCode} added to checklist.", cancellationToken);
        }
        else if (mode is "manual")
        {
            var name = Trim(dto.AssetName, 200);
            if (string.IsNullOrWhiteSpace(name))
                throw new ProfileRuleException("Asset name is required for a manual checklist item.");
            db.AssetHandoverItems.Add(new AssetHandoverItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                AssetHandoverId = package.Id,
                AssetAllocationId = null,
                IsManual = true,
                AssetName = name!,
                AssetCategory = Trim(dto.AssetCategory, 100),
                AssetCode = Trim(dto.AssetCode, 80),
                SerialNumber = Trim(dto.SerialNumber, 100),
                AssignedDate = null,
                ExpectedCondition = string.IsNullOrWhiteSpace(dto.ExpectedCondition) ? "Good" : dto.ExpectedCondition.Trim(),
                IsMandatory = dto.IsMandatory,
                Remarks = Trim(dto.Remarks, 250),
                ReturnStatus = "Pending",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            await HistoryAsync(row, "ExitAssetAdded", row.Status, row.Status,
                $"Manual asset '{name}' added to checklist.", cancellationToken);
        }
        else
            throw new ProfileRuleException("Choose assigned or manual mode.");

        package.ModifiedDate = DateTime.UtcNow;
        package.ModifiedBy = currentUser.UserId;
        return await MapAssetHandoverAsync(row, package, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAssetDto>> AddExitAssetAsync(
        Guid id,
        PeopleExitAssetAddDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        if (dto.AssetId == Guid.Empty)
            throw new ProfileRuleException("Select an asset to add.");

        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        if (package.Status is "APPROVED")
            throw new ProfileRuleException("Cannot add assets after handover clearance.");

        var asset = await db.Assets.FirstOrDefaultAsync(
            item => item.PublicId == dto.AssetId && item.CompanyId == row.CompanyId && !item.IsDeleted,
            cancellationToken) ?? throw new KeyNotFoundException("Asset was not found.");
        if (!string.Equals(asset.AssetStatus, "Available", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("That asset is not available to assign.");

        var already = await db.AssetAllocations.AnyAsync(
            item => item.EmployeeId == row.EmployeeId && item.AssetId == asset.Id && item.IsCurrent,
            cancellationToken);
        if (already)
            throw new ProfileRuleException("This asset is already assigned to the employee.");

        var previous = asset.AssetStatus;
        var allocation = new AssetAllocation
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            AssetId = asset.Id,
            EmployeeId = row.EmployeeId,
            AllocatedDate = DateTime.UtcNow,
            ConditionAtAllocation = string.IsNullOrWhiteSpace(dto.ConditionAtAllocation) ? "Good" : dto.ConditionAtAllocation.Trim(),
            AllocationStatus = "Allocated",
            IsCurrent = true,
            AllocatedByUserId = currentUser.UserId,
            Remarks = Trim(dto.Remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.AssetAllocations.Add(allocation);
        asset.AssetStatus = "Allocated";
        asset.ModifiedDate = DateTime.UtcNow;
        asset.ModifiedBy = currentUser.UserId;
        db.AssetHistories.Add(new AssetHistory
        {
            CompanyId = row.CompanyId,
            AssetId = asset.Id,
            ActionDate = DateTime.UtcNow,
            Action = "Allocated",
            PreviousStatus = previous,
            NewStatus = "Allocated",
            NewEmployeeId = row.EmployeeId,
            ProcessedByUserId = currentUser.UserId,
            Remarks = Trim(dto.Remarks, 1000) ?? "Added to exit asset handover checklist.",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

        await HistoryAsync(row, "ExitAssetAdded", row.Status, row.Status, $"{asset.AssetCode} added to checklist.", cancellationToken);
        return await LoadExitAssetsAsync(row.EmployeeId, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleExitAssetDto>> MarkExitAssetsReturnedAsync(
        Guid id,
        PeopleExitAssetMarkReturnedDto dto,
        CancellationToken cancellationToken)
    {
        RequireAssetHandoverOperator();
        var row = await RequireCaseAsync(id, cancellationToken);
        RequireAssetHandoverCaseEligible(row);
        var itemIds = (dto.ChecklistItemIds ?? [])
            .Concat(dto.AllocationIds ?? [])
            .Where(item => item != Guid.Empty)
            .Distinct()
            .ToList();
        if (itemIds.Count == 0)
            throw new ProfileRuleException("Select at least one checklist asset to mark as returned.");

        var receive = new PeopleExitAssetReceiveDto
        {
            ConditionAtReturn = dto.ConditionAtReturn,
            Remarks = dto.Remarks
        };

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var itemId in itemIds)
                await VerifyChecklistItemCoreAsync(row, itemId, receive, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }

        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        return await LoadChecklistAssetsAsync(package.Id, cancellationToken);
    }

    async Task VerifyChecklistItemCoreAsync(
        OffboardingRow row,
        Guid itemPublicId,
        PeopleExitAssetReceiveDto dto,
        CancellationToken cancellationToken)
    {
        var package = await EnsureAssetHandoverDraftAsync(row, cancellationToken);
        AssetHandoverOpsRules.EnsureCanVerify(package.Status);

        var item = await db.AssetHandoverItems
            .FirstOrDefaultAsync(
                rowItem => rowItem.PublicId == itemPublicId && !rowItem.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Checklist asset was not found.");
        AssetHandoverOpsRules.EnsureItemBelongsToPackage(item.AssetHandoverId, package.Id);
        AssetHandoverOpsRules.EnsureNotAlreadyVerified(item.ReturnStatus, item.VerifiedByUserId);

        // Re-read for concurrent duplicate verification.
        await db.Entry(item).ReloadAsync(cancellationToken);
        AssetHandoverOpsRules.EnsureNotAlreadyVerified(item.ReturnStatus, item.VerifiedByUserId);

        var condition = string.IsNullOrWhiteSpace(dto.ConditionAtReturn)
            ? (item.ExpectedCondition ?? item.ConditionAtReturn ?? "Good")
            : dto.ConditionAtReturn.Trim();
        if (PeopleOffboardingRules.IsAssetExceptionCondition(condition) && string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ProfileRuleException("Remarks are required when flagging a missing or damaged asset.");

        if (item.AssetAllocationId is long allocationId)
        {
            var allocation = await db.AssetAllocations.FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
            if (allocation is not null)
            {
                if (allocation.EmployeeId != row.EmployeeId)
                    throw new ProfileRuleException("Checklist asset allocation does not belong to this offboarding employee.");

                if (allocation.IsCurrent)
                {
                    var alreadyReturned = await db.AssetReturns.AnyAsync(r => r.AssetAllocationId == allocation.Id, cancellationToken);
                    if (!alreadyReturned)
                    {
                        var asset = await db.Assets.FirstAsync(a => a.Id == allocation.AssetId, cancellationToken);
                        allocation.IsCurrent = false;
                        allocation.AllocationStatus = "Returned";
                        allocation.ActualReturnDate = DateTime.UtcNow;
                        allocation.ConditionAtReturn = condition;
                        allocation.Remarks = Trim(dto.Remarks, 1000);
                        allocation.ModifiedDate = DateTime.UtcNow;
                        allocation.ModifiedBy = currentUser.UserId;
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
                            asset.AssetCondition = condition;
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
                            ConditionAtReturn = condition,
                            ReturnStatus = string.Equals(condition, "Missing", StringComparison.OrdinalIgnoreCase) ? "Missing" : "Available",
                            Remarks = Trim(dto.Remarks, 1000),
                            CreatedDate = DateTime.UtcNow,
                            CreatedBy = currentUser.UserId
                        });
                    }
                }
            }
        }

        item.ReturnStatus = PeopleOffboardingRules.IsAssetExceptionCondition(condition) ? condition : "Returned";
        item.ConditionAtReturn = condition;
        item.ActualReturnDate = DateTime.UtcNow;
        item.VerifiedByUserId = currentUser.UserId;
        item.VerifiedDate = DateTime.UtcNow;
        item.Remarks = Trim(dto.Remarks, 250) ?? item.Remarks;
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = currentUser.UserId;
        await RaiseAssetExceptionIfNeededAsync(row, item.AssetCode ?? item.AssetName, condition, dto.Remarks, cancellationToken);
        await HistoryAsync(row, "ExitAssetReceived", row.Status, row.Status,
            $"{item.AssetCode ?? item.AssetName} verified returned ({condition}).", cancellationToken);
    }

    void RequireAssetHandoverViewer()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.ManageAssets)
            || currentUser.Permissions.Contains(Permissions.Offboarding.View)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve))
            return;
        if (currentUser.Roles.Any(IsAssetHandoverRole))
            return;
        throw new ProfileRuleException("You are not authorized to view asset handover.");
    }

    void RequireAssetHandoverOperator()
    {
        if (currentUser.IsSystemAdmin) return;
        // Offboarding.View alone is insufficient for mutations (Phase 8.1).
        if (currentUser.Permissions.Contains(Permissions.Offboarding.ManageAssets)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve))
            return;
        if (currentUser.Roles.Any(IsAssetHandoverRole))
            return;
        throw new ProfileRuleException("You are not authorized to manage asset handover.");
    }

    void RequireAssetHandoverApprover()
    {
        if (currentUser.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.Offboarding.ManageAssets)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
            || currentUser.Permissions.Contains(Permissions.Offboarding.Edit))
            return;
        if (currentUser.Roles.Any(IsAssetHandoverRole))
            return;
        throw new ProfileRuleException("You are not authorized to clear asset handover.");
    }

    static bool IsAssetHandoverRole(string role) =>
        role.Contains("HR", StringComparison.OrdinalIgnoreCase)
        || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)
        || role.Contains("TEAM LEAD", StringComparison.OrdinalIgnoreCase)
        || role.Contains("PROJECT MANAGER", StringComparison.OrdinalIgnoreCase)
        || role.Contains("MANAGER", StringComparison.OrdinalIgnoreCase);

    static void RequireAssetHandoverCaseEligible(OffboardingRow row)
    {
        if (!PeopleOffboardingRules.IsAssetHandoverEligible(row.Status))
            throw new ProfileRuleException(
                "Asset handover is available only after the offboarding case is approved.");
    }

    Task<int> CountOpenAssetExceptionsAsync(long offboardingId, CancellationToken cancellationToken) =>
        db.OffboardingExceptions.CountAsync(
            item => item.OffboardingId == offboardingId
                    && item.Status == "OPEN"
                    && (item.Category == "Asset" || item.Category.StartsWith("Asset")),
            cancellationToken);

    async Task ApplyAssetHandoverFieldsAsync(
        AssetHandover package,
        UpsertPeopleAssetHandoverDto dto,
        CancellationToken cancellationToken)
    {
        package.HandoverDate = dto.HandoverDate ?? package.HandoverDate;
        package.HandoverLocation = Trim(dto.HandoverLocation, 200) ?? package.HandoverLocation;
        package.Remarks = Trim(dto.Remarks, 500) ?? package.Remarks;

        if (dto.ReceivedByUserId is Guid receiverPublicId)
        {
            if (receiverPublicId == Guid.Empty)
            {
                package.ReceivedByUserId = null;
            }
            else
            {
                var userId = await db.Users.AsNoTracking()
                    .Where(item => item.PublicId == receiverPublicId && item.IsActive)
                    .Select(item => (long?)item.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new ProfileRuleException("Received-by user was not found.");
                package.ReceivedByUserId = userId;
            }
        }
    }

    async Task<AssetHandover> EnsureAssetHandoverDraftAsync(OffboardingRow row, CancellationToken cancellationToken)
    {
        var existing = await db.AssetHandovers.FirstOrDefaultAsync(
            item => item.OffboardingId == row.Id && !item.IsDeleted,
            cancellationToken);
        if (existing is not null)
        {
            await SeedChecklistFromAllocationsAsync(existing, row, cancellationToken);
            return existing;
        }

        var package = new AssetHandover
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            HandoverDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Draft",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.AssetHandovers.Add(package);
        await db.SaveChangesAsync(cancellationToken);
        await SeedChecklistFromAllocationsAsync(package, row, cancellationToken);
        await HistoryAsync(row, "AssetHandoverSaved", row.Status, row.Status, "Asset handover checklist created.", cancellationToken);
        return package;
    }

    async Task SeedChecklistFromAllocationsAsync(
        AssetHandover package,
        OffboardingRow row,
        CancellationToken cancellationToken)
    {
        var linked = await db.AssetHandoverItems.AsNoTracking()
            .Where(item => item.AssetHandoverId == package.Id && !item.IsDeleted && item.AssetAllocationId != null)
            .Select(item => item.AssetAllocationId!.Value)
            .ToListAsync(cancellationToken);

        var fresh = await (
            from allocation in db.AssetAllocations.AsNoTracking()
            join asset in db.Assets.AsNoTracking() on allocation.AssetId equals asset.Id
            join category in db.AssetCategories.AsNoTracking() on asset.AssetCategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            where allocation.EmployeeId == row.EmployeeId
                  && allocation.IsCurrent
                  && !linked.Contains(allocation.Id)
            select new
            {
                AllocationId = allocation.Id,
                allocation.AllocatedDate,
                allocation.ConditionAtAllocation,
                allocation.AllocationStatus,
                allocation.IsCurrent,
                asset.AssetName,
                asset.AssetCode,
                asset.SerialNumber,
                CategoryName = category != null ? category.CategoryName : null
            }).ToListAsync(cancellationToken);

        if (fresh.Count == 0) return;

        foreach (var rowItem in fresh)
        {
            db.AssetHandoverItems.Add(new AssetHandoverItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                AssetHandoverId = package.Id,
                AssetAllocationId = rowItem.AllocationId,
                IsManual = false,
                AssetName = rowItem.AssetName,
                AssetCategory = rowItem.CategoryName,
                AssetCode = rowItem.AssetCode,
                SerialNumber = rowItem.SerialNumber,
                AssignedDate = rowItem.AllocatedDate,
                ExpectedCondition = rowItem.ConditionAtAllocation ?? "Good",
                IsMandatory = true,
                ReturnStatus = "Pending",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<IReadOnlyList<PeopleExitAssetDto>> LoadChecklistAssetsAsync(
        long packageId,
        CancellationToken cancellationToken)
    {
        var items = await db.AssetHandoverItems.AsNoTracking()
            .Where(item => item.AssetHandoverId == packageId && !item.IsDeleted)
            .OrderByDescending(item => item.ReturnStatus == "Pending")
            .ThenBy(item => item.AssetName)
            .ToListAsync(cancellationToken);

        var verifierIds = items.Where(item => item.VerifiedByUserId.HasValue)
            .Select(item => item.VerifiedByUserId!.Value).Distinct().ToList();
        var names = verifierIds.Count == 0
            ? new Dictionary<long, string>()
            : await (
                from user in db.Users.AsNoTracking()
                join emp in db.Employees.AsNoTracking() on user.EmployeeId equals emp.Id into emps
                from emp in emps.DefaultIfEmpty()
                where verifierIds.Contains(user.Id)
                select new
                {
                    user.Id,
                    Name = emp != null
                        ? (emp.FirstName + " " + emp.LastName).Trim()
                        : (user.FirstName + " " + user.LastName).Trim()
                }).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);

        var allocationIds = items.Where(item => item.AssetAllocationId.HasValue)
            .Select(item => item.AssetAllocationId!.Value).Distinct().ToList();
        var allocationPublic = allocationIds.Count == 0
            ? new Dictionary<long, Guid>()
            : await db.AssetAllocations.AsNoTracking()
                .Where(item => allocationIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.PublicId, cancellationToken);

        return items.Select(item =>
        {
            var returned = string.Equals(item.ReturnStatus, "Returned", StringComparison.OrdinalIgnoreCase)
                           || item.VerifiedByUserId is not null;
            var allocationPublicId = item.AssetAllocationId is long aid && allocationPublic.TryGetValue(aid, out var pid)
                ? pid
                : (Guid?)null;
            return new PeopleExitAssetDto(
                item.PublicId,
                item.AssetAllocationId ?? 0,
                item.AssetCode ?? (item.IsManual ? "MANUAL" : "—"),
                item.AssetName,
                item.ReturnStatus,
                item.AssignedDate ?? item.CreatedDate,
                !returned,
                null,
                item.AssetCategory,
                item.SerialNumber,
                item.ConditionAtReturn ?? item.ExpectedCondition,
                item.Remarks,
                item.ActualReturnDate,
                item.VerifiedByUserId is long vid && names.TryGetValue(vid, out var name) ? name : null,
                item.IsManual,
                item.IsMandatory,
                allocationPublicId);
        }).ToList();
    }

    async Task RaiseAssetExceptionIfNeededAsync(
        OffboardingRow row,
        string assetCode,
        string? condition,
        string? remarks,
        CancellationToken cancellationToken)
    {
        if (!PeopleOffboardingRules.IsAssetExceptionCondition(condition))
            return;
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ProfileRuleException("Remarks are required when flagging a missing or damaged asset.");

        var reason = $"{condition}: {assetCode}. {remarks}".Trim();
        var duplicate = await db.OffboardingExceptions.AnyAsync(
            item => item.OffboardingId == row.Id
                    && item.Status == "OPEN"
                    && item.Category == "Asset"
                    && item.Reason == reason,
            cancellationToken);
        if (duplicate) return;

        db.OffboardingExceptions.Add(new OffboardingException
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Category = "Asset",
            Severity = "High",
            Reason = Trim(reason, 2000) ?? reason,
            Status = "OPEN",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await HistoryAsync(row, "AssetExceptionRaised", row.Status, row.Status, reason, cancellationToken);
    }

    async Task<PeopleAssetHandoverPackageDto> MapAssetHandoverAsync(
        OffboardingRow row,
        AssetHandover package,
        CancellationToken cancellationToken)
    {
        var assets = await LoadChecklistAssetsAsync(package.Id, cancellationToken);
        var evidence = await ListAssetEvidenceAsync(row.PublicId, cancellationToken);
        var current = assets.ToList();
        var openCurrent = current.Count(item => item.IsCurrent
            && !string.Equals(item.AllocationStatus, "Returned", StringComparison.OrdinalIgnoreCase));
        var clearedAmongCurrent = current.Count(item =>
            !item.IsCurrent || string.Equals(item.AllocationStatus, "Returned", StringComparison.OrdinalIgnoreCase));

        var employee = await (
            from emp in db.Employees.AsNoTracking()
            join dept in db.Departments.AsNoTracking() on emp.DepartmentId equals dept.Id into depts
            from dept in depts.DefaultIfEmpty()
            join desig in db.Designations.AsNoTracking() on emp.DesignationId equals desig.Id into desigs
            from desig in desigs.DefaultIfEmpty()
            where emp.Id == row.EmployeeId
            select new
            {
                emp.ReportingManagerId,
                Name = (emp.FirstName + " " + emp.LastName).Trim(),
                emp.EmployeeCode,
                DepartmentName = dept != null ? dept.Name : null,
                DesignationName = desig != null ? desig.Name : null
            }).FirstAsync(cancellationToken);

        string? managerName = null;
        if (employee.ReportingManagerId is long managerId)
        {
            managerName = await db.Employees.AsNoTracking()
                .Where(item => item.Id == managerId)
                .Select(item => (item.FirstName + " " + item.LastName).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }

        string? receivedByName = null;
        Guid? receivedByPublicId = null;
        if (package.ReceivedByUserId is long receivedUserId)
        {
            var receiver = await (
                from user in db.Users.AsNoTracking()
                join emp in db.Employees.AsNoTracking() on user.EmployeeId equals emp.Id into emps
                from emp in emps.DefaultIfEmpty()
                where user.Id == receivedUserId
                select new
                {
                    user.PublicId,
                    Name = emp != null
                        ? (emp.FirstName + " " + emp.LastName).Trim()
                        : (user.FirstName + " " + user.LastName).Trim()
                }).FirstOrDefaultAsync(cancellationToken);
            if (receiver is not null)
            {
                receivedByPublicId = receiver.PublicId;
                receivedByName = receiver.Name;
            }
        }

        var locations = await db.Branches.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId && item.IsActive && !item.IsDeleted)
            .OrderBy(item => item.Name)
            .Select(item => item.Name)
            .Take(50)
            .ToListAsync(cancellationToken);
        if (locations.Count == 0)
            locations = ["Head Office", "IT Desk"];

        var receivers = await (
            from user in db.Users.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on user.EmployeeId equals emp.Id into emps
            from emp in emps.DefaultIfEmpty()
            join desig in db.Designations.AsNoTracking() on emp.DesignationId equals desig.Id into desigs
            from desig in desigs.DefaultIfEmpty()
            where user.CompanyId == row.CompanyId && user.IsActive && !user.IsDeleted
            orderby user.FirstName, user.LastName
            select new PeopleAssetHandoverReceiverDto(
                user.PublicId,
                emp != null ? (emp.FirstName + " " + emp.LastName).Trim() : (user.FirstName + " " + user.LastName).Trim(),
                desig != null ? desig.Name : null)
        ).Take(100).ToListAsync(cancellationToken);

        var exceptions = await db.OffboardingExceptions.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id
                           && (item.Category == "Asset" || item.Category.StartsWith("Asset")))
            .OrderByDescending(item => item.CreatedDate)
            .Select(item => new PeopleOffboardingExceptionDto(
                item.PublicId, item.Category, item.Severity, item.Reason, item.Status, item.Resolution))
            .ToListAsync(cancellationToken);
        var openExceptionCount = exceptions.Count(item =>
            string.Equals(item.Status, "OPEN", StringComparison.OrdinalIgnoreCase));

        var historyRaw = await db.OffboardingHistories.AsNoTracking()
            .Where(item => item.OffboardingId == row.Id && AssetHandoverHistoryActions.Contains(item.Action))
            .OrderByDescending(item => item.CreatedDate)
            .Take(100)
            .Select(item => new { item.Id, item.Action, item.FromStatus, item.ToStatus, item.Remarks, item.CreatedDate, item.CreatedBy })
            .ToListAsync(cancellationToken);
        var actorIds = historyRaw.Where(item => item.CreatedBy.HasValue).Select(item => item.CreatedBy!.Value).Distinct().ToList();
        var actorNames = actorIds.Count == 0
            ? new Dictionary<long, string>()
            : await (
                from user in db.Users.AsNoTracking()
                join emp in db.Employees.AsNoTracking() on user.EmployeeId equals emp.Id into emps
                from emp in emps.DefaultIfEmpty()
                where actorIds.Contains(user.Id)
                select new
                {
                    user.Id,
                    Name = emp != null
                        ? (emp.FirstName + " " + emp.LastName).Trim()
                        : (user.FirstName + " " + user.LastName).Trim()
                }).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var history = historyRaw.Select(item => new PeopleAssetHandoverHistoryDto(
            item.Id,
            item.Action,
            item.FromStatus,
            item.ToStatus,
            item.Remarks,
            item.CreatedDate,
            item.CreatedBy is long uid && actorNames.TryGetValue(uid, out var name) ? name : null)).ToList();

        var hasAssets = current.Count > 0;
        var detailsFilled = package.HandoverDate is not null && !string.IsNullOrWhiteSpace(package.HandoverLocation);
        var receivedBySet = package.ReceivedByUserId is not null;
        var returnsStarted = clearedAmongCurrent > 0 || assets.Any(item => !item.IsCurrent);
        var hasEvidence = evidence.Count > 0;
        var submitted = package.Status is "PENDING_APPROVAL" or "APPROVED";
        var approved = package.Status == "APPROVED";

        var activities = new List<PeopleAssetHandoverActivityDto>
        {
            new("checklist", "Checklist prepared", hasAssets),
            new("details", "Handover details filled", detailsFilled),
            new("receiver", "Received by assigned", receivedBySet),
            new("returns", "Asset returns recorded", returnsStarted),
            new("evidence", "Evidence uploaded", hasEvidence),
            new("exceptions", "Exceptions cleared", hasAssets && openExceptionCount == 0),
            new("approval", approved ? "Handover cleared" : "Submit for verification", submitted)
        };

        var completed = activities.Count(item => item.Completed);
        var stepIndex = approved ? 2 : submitted ? 1 : 0;
        var canEdit = AssetHandoverOpsRules.IsEditablePackage(package.Status);
        // Employee submit → PENDING_APPROVAL; HR/ops can approve from the drawer (auto-marks returns).
        var canSubmit = canEdit && detailsFilled && receivedBySet && openCurrent == 0 && hasAssets && openExceptionCount == 0;
        var canApprove = AssetHandoverOpsRules.CanApprovePackage(package.Status, openExceptionCount, hasAssets);
        var canReject = AssetHandoverOpsRules.CanRejectPackage(package.Status);
        var canMark = (canEdit || AssetHandoverOpsRules.IsPendingVerification(package.Status)) && openCurrent > 0;
        var lwd = row.LastWorkingDate ?? row.ProposedLastWorkingDate;
        var due = lwd;
        var label = PeopleOffboardingRules.MapAssetHandoverStatusLabel(package.Status, current.Count, openCurrent);

        return new PeopleAssetHandoverPackageDto(
            package.PublicId,
            package.Status,
            package.HandoverDate,
            package.HandoverLocation,
            receivedByPublicId,
            receivedByName,
            package.Remarks,
            managerName,
            locations,
            receivers,
            assets,
            evidence,
            activities,
            clearedAmongCurrent,
            current.Count,
            completed,
            activities.Count,
            stepIndex,
            canEdit,
            canSubmit,
            canApprove,
            canMark,
            canReject,
            label,
            row.CaseNumber,
            employee.Name,
            employee.EmployeeCode,
            employee.DepartmentName,
            employee.DesignationName,
            lwd,
            due,
            openCurrent,
            openExceptionCount,
            exceptions,
            history);
    }
}
