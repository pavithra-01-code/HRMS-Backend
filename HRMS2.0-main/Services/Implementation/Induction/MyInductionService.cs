using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Induction;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Induction;

public sealed class MyInductionService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IWebHostEnvironment environment) : IMyInductionService
{
    static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx"
    };

    public async Task<MyInductionDto> GetAsync(CancellationToken cancellationToken)
    {
        var actor = await TryActorAsync(cancellationToken);
        if (actor is null) return Empty();
        return await BuildAsync(actor, cancellationToken);
    }

    public async Task<MyInductionDto> UpdateItemStatusAsync(
        Guid itemId,
        UpdateInductionItemStatusDto dto,
        Stream? evidence,
        string? fileName,
        string? contentType,
        long fileSize,
        CancellationToken cancellationToken)
    {
        var actor = await TryActorAsync(cancellationToken)
            ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");
        var status = (dto.Status ?? "").Trim();
        if (!MyInductionRules.ItemStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new ProfileRuleException("Select a valid status.");

        var item = await db.InductionChecklistItems
            .FirstOrDefaultAsync(row => row.PublicId == itemId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Task was not found.");
        var checklist = await db.InductionChecklists
            .FirstOrDefaultAsync(row => row.Id == item.InductionChecklistId && row.EmployeeId == actor.Employee.Id && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Task was not found.");
        if (checklist.Status != "InProgress")
            throw new ProfileRuleException("This induction program is no longer open.");
        if (!MyInductionRules.IsMine(item.AssignedRole, item.AssignedToUserId, actor.UserId, actor.Employee.Id))
            throw new ProfileRuleException("You can only update tasks assigned to you.");

        var missing = MyInductionRules.IsMissingEvidence(item.Status, item.RequiresEvidence, item.EvidenceFileId);
        if (MyInductionRules.IsResolved(item.Status) && !missing)
            throw new ProfileRuleException("This task is already resolved.");

        var next = MyInductionRules.ApplyCompletionStatus(item.RequiresVerification, status);
        var remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
        if (next == "NotApplicable" && remarks is null)
            throw new ProfileRuleException("A reason is required when marking an item as not applicable.");
        if (next == "Waived" && item.IsMandatory && remarks is null)
            throw new ProfileRuleException("Remarks are required when waiving a mandatory item.");

        FileStorage? stored = null;
        if (evidence is not null && fileSize > 0)
            stored = await SaveEvidenceAsync(actor.Employee.CompanyId, actor.UserId, evidence, fileName, contentType, fileSize, cancellationToken);

        var needsEvidence = next is "Completed" or "WaitingForVerification" or "Issued";
        if (item.RequiresEvidence && needsEvidence && item.EvidenceFileId is null && stored is null)
            throw new ProfileRuleException(MyInductionRules.EvidenceRequiredMessage);

        var previous = item.Status;
        item.Status = next;
        item.Remarks = remarks;
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = actor.UserId;
        if (stored is not null)
            item.EvidenceFileId = stored.Id;
        if (next == "WaitingForVerification")
            item.VerificationStatus = "Pending";
        else if (MyInductionRules.IsResolved(next) && !item.RequiresVerification)
            item.VerificationStatus = "NotRequired";
        if (MyInductionRules.IsResolved(next))
        {
            item.CompletedDate = DateTime.UtcNow;
            item.CompletedByUserId = actor.UserId;
        }

        db.InductionChecklistHistories.Add(new InductionChecklistHistory
        {
            CompanyId = item.CompanyId,
            InductionChecklistId = item.InductionChecklistId,
            InductionChecklistItemId = item.Id,
            Action = previous == next ? "StatusChanged" : "StatusChanged",
            PreviousStatus = previous,
            NewStatus = next,
            Remarks = remarks,
            ActionByUserId = actor.UserId,
            ActorType = "User",
            ActionDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return await BuildAsync(actor, cancellationToken);
    }

    async Task<MyInductionDto> BuildAsync(Actor actor, CancellationToken cancellationToken)
    {
        var checklist = await db.InductionChecklists.AsNoTracking()
            .Where(row => row.EmployeeId == actor.Employee.Id && !row.IsDeleted)
            .OrderByDescending(row => row.Status == "InProgress")
            .ThenByDescending(row => row.CreatedDate)
            .Select(row => new
            {
                row.Id,
                row.ChecklistNumber,
                row.EventType,
                row.Status,
                row.DueDate
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (checklist is null) return Empty();

        var employee = actor.Employee;
        var department = employee.DepartmentId is long departmentId
            ? await db.Departments.AsNoTracking().Where(row => row.Id == departmentId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var designation = employee.DesignationId is long designationId
            ? await db.Designations.AsNoTracking().Where(row => row.Id == designationId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        var items = await db.InductionChecklistItems.AsNoTracking()
            .Where(row => row.InductionChecklistId == checklist.Id && !row.IsDeleted)
            .OrderBy(row => row.SortOrder)
            .Select(row => new ItemRow(
                row.PublicId,
                row.ItemCode,
                row.TaskName,
                row.Stage,
                row.DueDate,
                row.Status,
                row.AssignedRole,
                row.AssignedToUserId,
                row.IsMandatory,
                row.RequiresEvidence,
                row.EvidenceFileId))
            .ToListAsync(cancellationToken);

        var mandatory = items.Where(row => row.IsMandatory).ToList();
        var mandatoryDone = mandatory.Count(row => MyInductionRules.CountsResolved(row.Status, row.RequiresEvidence, row.EvidenceFileId));
        var completed = items.Count(row => MyInductionRules.CountsResolved(row.Status, row.RequiresEvidence, row.EvidenceFileId));
        var used = items.Select(row => row.Stage).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catalog = MyInductionRules.OnboardingStages.Where(stage => used.Contains(stage.Key)).ToArray();
        if (catalog.Length == 0) catalog = MyInductionRules.OnboardingStages;
        var stages = catalog.Select((stage, index) =>
        {
            var stageItems = items.Where(row => row.Stage == stage.Key).ToList();
            var resolved = stageItems.Count(row => MyInductionRules.CountsResolved(row.Status, row.RequiresEvidence, row.EvidenceFileId));
            var started = stageItems.Any(row => row.Status is not ("Pending" or "Assigned"));
            var state = stageItems.Count == 0 ? "empty" : resolved == stageItems.Count ? "complete" : started ? "active" : "pending";
            var percent = stageItems.Count == 0 ? 0 : (int)Math.Round(100d * resolved / stageItems.Count);
            return new InductionStageDto(stage.Key, stage.Label, index + 1, resolved, stageItems.Count, state, percent);
        }).ToList();

        var mine = items
            .Where(row => MyInductionRules.IsMine(row.AssignedRole, row.AssignedToUserId, actor.UserId, employee.Id))
            .Select(row =>
            {
                var resolved = MyInductionRules.CountsResolved(row.Status, row.RequiresEvidence, row.EvidenceFileId);
                var missing = MyInductionRules.IsMissingEvidence(row.Status, row.RequiresEvidence, row.EvidenceFileId);
                return new InductionTaskDto(
                    row.PublicId,
                    row.ItemCode ?? "",
                    row.TaskName,
                    row.Stage,
                    MyInductionRules.StageLabel(row.Stage),
                    row.DueDate,
                    row.Status,
                    MyInductionRules.DisplayStatus(row.Status, row.RequiresEvidence, row.EvidenceFileId),
                    row.IsMandatory,
                    row.RequiresEvidence,
                    MyInductionRules.HasEvidence(row.EvidenceFileId),
                    resolved,
                    !resolved || missing);
            })
            .ToList();

        return new MyInductionDto(
            true,
            checklist.ChecklistNumber,
            MyInductionRules.ProgramLabel(checklist.EventType),
            checklist.EventType,
            checklist.Status,
            department ?? "--",
            designation ?? "--",
            checklist.DueDate,
            mandatoryDone,
            mandatory.Count,
            completed,
            items.Count,
            items.Count == 0 ? "No tasks" : $"{completed} of {items.Count} tasks resolved",
            stages,
            mine,
            MyInductionRules.ItemStatuses);
    }

    async Task<FileStorage> SaveEvidenceAsync(
        long companyId,
        long userId,
        Stream content,
        string? fileName,
        string? contentType,
        long fileSize,
        CancellationToken cancellationToken)
    {
        if (fileSize > 8_000_000)
            throw new ProfileRuleException("Evidence file must be 8 MB or smaller.");
        var extension = Path.GetExtension(fileName ?? "");
        if (!AllowedExtensions.Contains(extension))
            throw new ProfileRuleException("Evidence must be a PDF, JPG, PNG, DOC, or DOCX file.");
        var safeName = string.IsNullOrWhiteSpace(fileName) ? $"evidence{extension}" : Path.GetFileName(fileName);
        if (safeName.Length > 260) safeName = safeName[..260];
        var publicId = Guid.NewGuid();
        var relative = Path.Combine("induction-evidence", $"{publicId:N}{extension}");
        var root = Path.Combine(environment.ContentRootPath, "App_Data");
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var file = File.Create(path))
            await content.CopyToAsync(file, cancellationToken);

        var stored = new FileStorage
        {
            PublicId = publicId,
            CompanyId = companyId,
            StorageMode = "Local",
            ObjectKey = relative.Replace('\\', '/'),
            LocalRelativePath = relative.Replace('\\', '/'),
            FileName = safeName,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            FileSizeBytes = fileSize,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    async Task<Actor?> TryActorAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) return null;
        var employee = await employees.TryAsync(cancellationToken);
        return employee is null ? null : new Actor(userId, employee);
    }

    static MyInductionDto Empty() =>
        new(false, null, "Onboarding", MyInductionRules.EventNewJoiner, "", "--", "--", null, 0, 0, 0, 0, "No tasks", [], [], MyInductionRules.ItemStatuses);

    sealed record Actor(long UserId, Employee Employee);

    sealed record ItemRow(
        Guid PublicId,
        string? ItemCode,
        string TaskName,
        string Stage,
        DateOnly? DueDate,
        string Status,
        string AssignedRole,
        long? AssignedToUserId,
        bool IsMandatory,
        bool RequiresEvidence,
        long? EvidenceFileId);
}
