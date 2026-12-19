using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Induction;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Induction;

public sealed class PeopleInductionService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IWebHostEnvironment environment) : IPeopleInductionService
{
    static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx"
    };

    public Task<PeopleInductionAccessDto> GetAccessContextAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new PeopleInductionAccessDto(true, true, true, true, true, true, true, true));

    public async Task<PeopleInductionLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new PeopleInductionLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        var owners = await db.Users.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new PeopleInductionLookupItemDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.Email))
            .ToListAsync(cancellationToken);
        var companyId = currentUser.CompanyId;
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.IsActive && (companyId == null || row.CompanyId == companyId))
            .OrderBy(row => row.Code ?? row.Name)
            .ThenBy(row => row.Name)
            .Select(row => new { row.PublicId, row.Name, row.Code })
            .ToListAsync(cancellationToken);
        var uniqueDepartments = departments
            .GroupBy(row => ((row.Code ?? "") + "|" + row.Name).ToLowerInvariant())
            .Select(group => group.First())
            .Select(row => new PeopleInductionLookupItemDto(row.PublicId, row.Name, row.Code))
            .ToList();
        var designations = await db.Designations.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new PeopleInductionLookupItemDto(row.PublicId, row.Name))
            .ToListAsync(cancellationToken);
        var templates = await db.InductionChecklistTemplates.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.TemplateName)
            .Select(row => new PeopleInductionLookupItemDto(row.PublicId, row.TemplateName, row.EventType))
            .ToListAsync(cancellationToken);
        return new PeopleInductionLookupsDto(
            employees, owners, uniqueDepartments, designations, templates,
            PeopleInductionRules.EmploymentTypes, PeopleInductionRules.TaskTypes, PeopleInductionRules.Categories,
            PeopleInductionRules.Roles, PeopleInductionRules.LinkedModules, PeopleInductionRules.ChecklistStatuses,
            PeopleInductionRules.ItemStatuses, PeopleInductionRules.ReportTypes);
    }

    public async Task<PeopleInductionKpiDto> GetDashboardKpisAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var lists = await db.InductionChecklists.AsNoTracking().ToListAsync(cancellationToken);
        var openIds = lists.Where(row => row.Status == "InProgress").Select(row => row.Id).ToArray();
        var items = openIds.Length == 0
            ? []
            : await db.InductionChecklistItems.AsNoTracking()
                .Where(row => openIds.Contains(row.InductionChecklistId) && !row.IsDeleted)
                .Select(row => new { row.InductionChecklistId, row.Status, row.IsMandatory, row.RequiresEvidence, row.EvidenceFileId, row.DueDate })
                .ToListAsync(cancellationToken);
        var waiting = items.Count(row => row.Status == "WaitingForVerification");
        var mandatoryPending = items.Count(row => row.IsMandatory && !PeopleInductionRules.CountsResolved(row.Status, row.RequiresEvidence, row.EvidenceFileId));
        var overdue = lists.Count(row => row.Status == "InProgress" && row.DueDate is DateOnly due && due < today);
        return new PeopleInductionKpiDto(
            lists.Count(row => row.Status != "Cancelled"),
            lists.Count(row => row.Status == "InProgress"),
            waiting,
            overdue,
            mandatoryPending,
            lists.Count(row => row.Status == "Completed"),
            lists.Count(row => row.Status == "Completed" && row.CompletedDate >= monthStart));
    }

    public async Task<PagedResult<PeopleInductionTemplateListDto>> SearchTemplatesAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken)
    {
        var query = db.InductionChecklistTemplates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(row => row.EventType == PeopleInductionRules.NormalizeEvent(request.EventType));
        if (request.IsActive is bool active)
            query = query.Where(row => row.IsActive == active);
        if (request.DepartmentId is Guid departmentPublicId)
        {
            var departmentPk = await db.Departments.AsNoTracking()
                .Where(row => row.PublicId == departmentPublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (departmentPk is long id)
                query = query.Where(row => row.DepartmentId == id);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.TemplateCode.Contains(term) || row.TemplateName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(row => row.TemplateName)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToArray();
        var itemRows = ids.Length == 0
            ? []
            : await db.InductionChecklistTemplateItems.AsNoTracking()
                .Where(row => ids.Contains(row.InductionChecklistTemplateId) && !row.IsDeleted)
                .Select(row => new { row.InductionChecklistTemplateId, row.IsMandatory })
                .ToListAsync(cancellationToken);
        var deptIds = rows.Select(row => row.DepartmentId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var desigIds = rows.Select(row => row.DesignationId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var depts = deptIds.Length == 0
            ? []
            : await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken);
        var desigs = desigIds.Length == 0
            ? []
            : await db.Designations.AsNoTracking().Where(row => desigIds.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken);
        var items = rows.Select(row =>
        {
            var tasks = itemRows.Where(item => item.InductionChecklistTemplateId == row.Id).ToList();
            var dept = depts.FirstOrDefault(item => item.Id == row.DepartmentId)?.Name;
            var desig = desigs.FirstOrDefault(item => item.Id == row.DesignationId)?.Name;
            var scope = string.IsNullOrWhiteSpace(dept) && string.IsNullOrWhiteSpace(desig)
                ? "All"
                : string.Join(" / ", new[] { dept, desig }.Where(value => !string.IsNullOrWhiteSpace(value)));
            return new PeopleInductionTemplateListDto(
                row.PublicId, row.TemplateCode, row.TemplateName, row.EventType,
                PeopleInductionRules.ProgramLabel(row.EventType), scope, null, null, row.EmploymentType,
                tasks.Count, tasks.Count(item => item.IsMandatory), row.IsDefault, row.IsActive);
        }).ToList();
        return PagedResult<PeopleInductionTemplateListDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<PeopleInductionTemplateDetailDto> GetTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireTemplateAsync(id, cancellationToken);
        return await MapTemplateAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionTemplateDetailDto> CreateTemplateAsync(CreatePeopleInductionTemplateDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        ValidateTemplate(dto);
        var companyId = currentUser.CompanyId ?? throw new InvalidOperationException("Company is required.");
        var departmentPk = await DepartmentPkAsync(dto.DepartmentId, cancellationToken);
        var designationPk = await DesignationPkAsync(dto.DesignationId, cancellationToken);
        var row = new InductionChecklistTemplate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            TemplateCode = await NextTemplateCodeAsync(cancellationToken),
            TemplateName = dto.TemplateName.Trim(),
            Description = TrimOrNull(dto.Description, 500),
            EventType = PeopleInductionRules.NormalizeEvent(dto.EventType),
            DepartmentId = departmentPk,
            DesignationId = designationPk,
            EmploymentType = TrimOrNull(dto.EmploymentType, 30),
            IsDefault = dto.IsDefault,
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklistTemplates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceTemplateItemsAsync(row, dto.Items, userId, cancellationToken);
        if (row.IsDefault)
            await ClearOtherDefaultsAsync(row, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapTemplateAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionTemplateDetailDto> UpdateTemplateAsync(Guid id, UpdatePeopleInductionTemplateDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        ValidateTemplate(dto);
        var row = await RequireTemplateAsync(id, cancellationToken);
        row.TemplateName = dto.TemplateName.Trim();
        row.Description = TrimOrNull(dto.Description, 500);
        row.EventType = PeopleInductionRules.NormalizeEvent(dto.EventType);
        row.DepartmentId = await DepartmentPkAsync(dto.DepartmentId, cancellationToken);
        row.DesignationId = await DesignationPkAsync(dto.DesignationId, cancellationToken);
        row.EmploymentType = TrimOrNull(dto.EmploymentType, 30);
        row.IsDefault = dto.IsDefault;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = userId;
        await ReplaceTemplateItemsAsync(row, dto.Items, userId, cancellationToken);
        if (row.IsDefault)
            await ClearOtherDefaultsAsync(row, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapTemplateAsync(row, cancellationToken);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var row = await RequireTemplateAsync(id, cancellationToken);
        var referenced = await db.InductionChecklists.AsNoTracking()
            .AnyAsync(item => item.InductionChecklistTemplateId == row.Id && !item.IsDeleted, cancellationToken);
        if (referenced)
        {
            row.IsActive = false;
            row.IsDefault = false;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = userId;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var items = await db.InductionChecklistTemplateItems
            .Where(item => item.InductionChecklistTemplateId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            item.IsDeleted = true;
            item.DeletedDate = DateTime.UtcNow;
            item.DeletedBy = userId;
        }
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = userId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<PeopleInductionListDto>> SearchAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken)
    {
        var query = db.InductionChecklists.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(row => row.EventType == PeopleInductionRules.NormalizeEvent(request.EventType));
        if (request.EmployeeId is Guid employeePublicId)
        {
            var employeePk = await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == employeePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (employeePk is long id)
                query = query.Where(row => row.EmployeeId == id);
        }
        if (request.DepartmentId is Guid departmentPublicId)
        {
            var matching = await (
                from employee in db.Employees.AsNoTracking()
                join dept in db.Departments.AsNoTracking() on employee.DepartmentId equals dept.Id
                where dept.PublicId == departmentPublicId
                select employee.Id
            ).ToListAsync(cancellationToken);
            query = query.Where(row => matching.Contains(row.EmployeeId));
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            var matching = await db.Employees.AsNoTracking()
                .Where(row => row.FirstName.Contains(term) || row.LastName.Contains(term) || row.EmployeeCode.Contains(term))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            query = query.Where(row => matching.Contains(row.EmployeeId) || row.ChecklistNumber.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(row => row.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var mapped = await MapListAsync(rows, cancellationToken);
        if (request.OverdueOnly == true)
            mapped = mapped.Where(row => row.IsOverdue).ToList();
        if (request.MandatoryPendingOnly == true)
            mapped = mapped.Where(row => row.MandatoryPendingCount > 0).ToList();
        return PagedResult<PeopleInductionListDto>.Create(mapped, request.OverdueOnly == true || request.MandatoryPendingOnly == true ? mapped.Count : total, request.PageNumber, request.PageSize);
    }

    public async Task<PeopleInductionDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireChecklistAsync(id, cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> CreateAsync(CreatePeopleInductionChecklistDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var eventType = PeopleInductionRules.NormalizeEvent(dto.EventType);
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && !row.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("Select an employee.");
        var exists = await db.InductionChecklists.AnyAsync(
            row => row.EmployeeId == employee.Id && row.EventType == eventType && row.Status == "InProgress",
            cancellationToken);
        if (exists)
            throw new InvalidOperationException("An in-progress program already exists for this employee and program type.");
        var template = dto.TemplateId is Guid templateId
            ? await RequireTemplateAsync(templateId, cancellationToken)
            : await db.InductionChecklistTemplates
                .Where(row => row.EventType == eventType && row.IsActive && row.IsDefault)
                .OrderByDescending(row => row.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
        var start = dto.StartDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.StartDate;
        var ownerPk = dto.OwnerUserId is Guid ownerId
            ? await db.Users.AsNoTracking().Where(row => row.PublicId == ownerId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : userId;
        var row = new InductionChecklist
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            ChecklistNumber = await NextChecklistNumberAsync(cancellationToken),
            EmployeeId = employee.Id,
            InductionChecklistTemplateId = template?.Id,
            OwnerUserId = ownerPk,
            EventType = eventType,
            StartDate = start,
            DueDate = dto.DueDate ?? start.AddDays(PeopleInductionRules.DefaultDueDays(eventType)),
            Status = "InProgress",
            Remarks = TrimOrNull(dto.Remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklists.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        if (dto.GenerateItems)
            await CopyTemplateItemsAsync(row, template, userId, cancellationToken);
        await AddHistoryAsync(row, null, "Created", null, "InProgress", "Program created.", userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> CompleteAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var row = await RequireChecklistAsync(id, cancellationToken);
        if (row.Status != "InProgress")
            throw new InvalidOperationException("Only in-progress programs can be completed.");
        var items = await db.InductionChecklistItems.Where(item => item.InductionChecklistId == row.Id && !item.IsDeleted).ToListAsync(cancellationToken);
        if (items.Any(item => item.Status == "Blocked"))
            throw new InvalidOperationException("Resolve blocked tasks before completing.");
        if (items.Any(item => item.Status == "WaitingForVerification"))
            throw new InvalidOperationException("Waiting verification tasks must be verified first.");
        var pending = items.Where(item => item.IsMandatory && !PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId)).ToList();
        if (pending.Count > 0)
            throw new InvalidOperationException("All mandatory tasks must be resolved before completing.");
        row.Status = "Completed";
        row.CompletedDate = DateTime.UtcNow;
        row.CompletedByUserId = userId;
        row.Remarks = TrimOrNull(dto.Remarks, 1000) ?? row.Remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = userId;
        await AddHistoryAsync(row, null, "Completed", "InProgress", "Completed", dto.Remarks, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> CancelAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var remarks = TrimOrNull(dto.Remarks, 1000) ?? throw new InvalidOperationException("A cancel reason is required.");
        var row = await RequireChecklistAsync(id, cancellationToken);
        if (row.Status != "InProgress")
            throw new InvalidOperationException("Only in-progress programs can be cancelled.");
        var items = await db.InductionChecklistItems.Where(item => item.InductionChecklistId == row.Id && !item.IsDeleted && item.Status == "Pending").ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            item.Status = "Cancelled";
            item.ModifiedDate = DateTime.UtcNow;
            item.ModifiedBy = userId;
        }
        row.Status = "Cancelled";
        row.CancelledDate = DateTime.UtcNow;
        row.CancelledByUserId = userId;
        row.CancelReason = remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = userId;
        await AddHistoryAsync(row, null, "Cancelled", "InProgress", "Cancelled", remarks, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> ReopenAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var row = await RequireChecklistAsync(id, cancellationToken);
        if (row.Status == "InProgress")
            throw new InvalidOperationException("This program is already in progress.");
        var previous = row.Status;
        row.Status = "InProgress";
        row.CompletedDate = null;
        row.CompletedByUserId = null;
        row.CancelledDate = null;
        row.CancelledByUserId = null;
        row.CancelReason = null;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = userId;
        await AddHistoryAsync(row, null, "Reopened", previous, "InProgress", dto.Remarks, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> GenerateItemsAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var row = await RequireChecklistAsync(id, cancellationToken);
        if (row.Status != "InProgress")
            throw new InvalidOperationException("Tasks can only be generated for in-progress programs.");
        var template = row.InductionChecklistTemplateId is long templateId
            ? await db.InductionChecklistTemplates.FirstOrDefaultAsync(item => item.Id == templateId, cancellationToken)
            : null;
        await CopyTemplateItemsAsync(row, template, userId, cancellationToken);
        await AddHistoryAsync(row, null, "ItemsGenerated", row.Status, row.Status, "Tasks generated from template.", userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> AddItemAsync(Guid id, CreatePeopleInductionItemDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var row = await RequireChecklistAsync(id, cancellationToken);
        if (row.Status != "InProgress")
            throw new InvalidOperationException("Tasks can only be added to in-progress programs.");
        ValidateTaskName(dto.TaskName);
        var assignedPk = await UserPkAsync(dto.AssignedToUserId, cancellationToken);
        var sort = await db.InductionChecklistItems.CountAsync(item => item.InductionChecklistId == row.Id, cancellationToken);
        db.InductionChecklistItems.Add(BuildItem(row, dto, assignedPk, sort + 1, userId));
        await AddHistoryAsync(row, null, "ItemAdded", null, "Pending", dto.TaskName, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> UpdateItemAsync(Guid itemId, UpdatePeopleInductionItemDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        ValidateTaskName(dto.TaskName);
        var item = await RequireItemAsync(itemId, cancellationToken);
        var row = await RequireChecklistByPkAsync(item.InductionChecklistId, cancellationToken);
        item.TaskName = dto.TaskName.Trim();
        item.Description = TrimOrNull(dto.Description, 1000);
        item.Stage = string.IsNullOrWhiteSpace(dto.Stage) ? item.Stage : dto.Stage.Trim();
        item.TaskType = dto.TaskType.Trim();
        item.Category = dto.Category.Trim();
        item.AssignedRole = dto.AssignedRole.Trim();
        item.AssignedToUserId = await UserPkAsync(dto.AssignedToUserId, cancellationToken);
        item.DueDate = dto.DueDate;
        item.Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Medium" : dto.Priority.Trim();
        item.IsMandatory = dto.IsMandatory;
        item.RequiresEvidence = dto.RequiresEvidence;
        item.RequiresVerification = dto.RequiresVerification;
        item.LinkedModule = TrimOrNull(dto.LinkedModule, 60);
        if (!string.IsNullOrWhiteSpace(dto.Status) && PeopleInductionRules.ItemStatuses.Contains(dto.Status, StringComparer.OrdinalIgnoreCase))
            item.Status = dto.Status.Trim();
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = userId;
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> UpdateItemStatusAsync(
        Guid itemId,
        UpdatePeopleInductionItemStatusDto dto,
        Stream? evidence,
        string? fileName,
        string? contentType,
        long fileSize,
        CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var status = (dto.Status ?? "").Trim();
        if (!PeopleInductionRules.ItemStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Select a valid status.");
        var item = await RequireItemAsync(itemId, cancellationToken);
        var row = await RequireChecklistByPkAsync(item.InductionChecklistId, cancellationToken);
        if (row.Status != "InProgress")
            throw new InvalidOperationException("This program is no longer open.");
        var next = MyInductionRules.ApplyCompletionStatus(item.RequiresVerification, status);
        var remarks = TrimOrNull(dto.Remarks, 1000);
        if (next == "NotApplicable" && remarks is null)
            throw new InvalidOperationException("A reason is required when marking an item as not applicable.");
        if (next == "Waived" && item.IsMandatory && remarks is null)
            throw new InvalidOperationException("Remarks are required when waiving a mandatory item.");
        FileStorage? stored = null;
        if (evidence is not null && fileSize > 0)
            stored = await SaveEvidenceAsync(item.CompanyId, userId, evidence, fileName, contentType, fileSize, cancellationToken);
        var needsEvidence = next is "Completed" or "WaitingForVerification" or "Issued";
        if (item.RequiresEvidence && needsEvidence && item.EvidenceFileId is null && stored is null)
            throw new InvalidOperationException(MyInductionRules.EvidenceRequiredMessage);
        var previous = item.Status;
        item.Status = next;
        item.Remarks = remarks;
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = userId;
        if (stored is not null)
            item.EvidenceFileId = stored.Id;
        if (next == "WaitingForVerification")
            item.VerificationStatus = "Pending";
        if (PeopleInductionRules.IsResolved(next))
        {
            item.CompletedDate = DateTime.UtcNow;
            item.CompletedByUserId = userId;
        }
        await AddHistoryAsync(row, item, "StatusChanged", previous, next, remarks, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<PeopleInductionDetailDto> VerifyItemAsync(Guid itemId, VerifyPeopleInductionItemDto dto, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var status = (dto.VerificationStatus ?? "").Trim();
        if (!PeopleInductionRules.VerifyStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Select Verified, Rejected, or Rework Required.");
        var item = await RequireItemAsync(itemId, cancellationToken);
        var row = await RequireChecklistByPkAsync(item.InductionChecklistId, cancellationToken);
        if (item.Status != "WaitingForVerification")
            throw new InvalidOperationException("Only tasks waiting for verification can be verified.");
        item.VerificationStatus = status;
        item.Remarks = TrimOrNull(dto.Remarks, 1000) ?? item.Remarks;
        item.ModifiedDate = DateTime.UtcNow;
        item.ModifiedBy = userId;
        item.Status = status switch
        {
            "Verified" => "Completed",
            "Rejected" => "Rejected",
            _ => "ReworkRequired"
        };
        if (item.Status == "Completed")
        {
            item.CompletedDate = DateTime.UtcNow;
            item.CompletedByUserId = userId;
        }
        await AddHistoryAsync(row, item, "Verified", "WaitingForVerification", item.Status, dto.Remarks, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(row, cancellationToken);
    }

    public async Task<IReadOnlyList<PeopleInductionReportRowDto>> GetReportAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken)
    {
        var filter = new PeopleInductionFilterRequest
        {
            SearchTerm = request.SearchTerm,
            Status = request.Status,
            EventType = string.Equals(request.ReportType, "NewJoinerStatus", StringComparison.OrdinalIgnoreCase) ? PeopleInductionRules.EventNewJoiner : request.EventType,
            OverdueOnly = string.Equals(request.ReportType, "OverdueTasks", StringComparison.OrdinalIgnoreCase),
            PageNumber = 1,
            PageSize = 500
        };
        var page = await SearchAsync(filter, cancellationToken);
        if (string.Equals(request.ReportType, "DepartmentPending", StringComparison.OrdinalIgnoreCase))
        {
            return page.Items
                .Where(row => row.Status == "InProgress")
                .GroupBy(row => row.DepartmentName)
                .Select(group => new PeopleInductionReportRowDto(
                    null, $"{group.Count()} open", group.Key, group.Key, null, "InProgress",
                    group.Min(row => row.DueDate), null,
                    group.Count() == 0 ? 0 : (int)Math.Round(group.Average(row => row.ProgressPercent)),
                    group.Count(row => row.IsOverdue)))
                .OrderBy(row => row.DepartmentName)
                .ToList();
        }

        return page.Items.Select(row => new PeopleInductionReportRowDto(
            row.Id, row.ChecklistNumber, $"{row.EmployeeCode} - {row.EmployeeName}", row.DepartmentName,
            row.TemplateName, row.Status, row.DueDate, row.CompletedDate, row.ProgressPercent, row.DelayDays)).ToList();
    }

    async Task<IReadOnlyList<PeopleInductionListDto>> MapListAsync(List<InductionChecklist> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToArray();
        var templateIds = rows.Select(row => row.InductionChecklistTemplateId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var checklistIds = rows.Select(row => row.Id).ToArray();
        var employees = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.FirstName, row.LastName, row.EmployeeCode, row.DepartmentId })
            .ToListAsync(cancellationToken);
        var deptIds = employees.Select(row => row.DepartmentId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var depts = deptIds.Length == 0
            ? []
            : await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken);
        var templates = templateIds.Length == 0
            ? []
            : await db.InductionChecklistTemplates.AsNoTracking().Where(row => templateIds.Contains(row.Id)).Select(row => new { row.Id, row.TemplateName }).ToListAsync(cancellationToken);
        var items = await db.InductionChecklistItems.AsNoTracking()
            .Where(row => checklistIds.Contains(row.InductionChecklistId) && !row.IsDeleted)
            .Select(row => new { row.InductionChecklistId, row.Status, row.IsMandatory, row.RequiresEvidence, row.EvidenceFileId })
            .ToListAsync(cancellationToken);
        return rows.Select(row =>
        {
            var employee = employees.First(item => item.Id == row.EmployeeId);
            var dept = depts.FirstOrDefault(item => item.Id == employee.DepartmentId)?.Name ?? "—";
            var template = templates.FirstOrDefault(item => item.Id == row.InductionChecklistTemplateId)?.TemplateName;
            var tasks = items.Where(item => item.InductionChecklistId == row.Id).ToList();
            var completed = tasks.Count(item => PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId));
            var mandatoryPending = tasks.Count(item => item.IsMandatory && !PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId));
            var overdue = row.Status == "InProgress" && row.DueDate is DateOnly due && due < today;
            var delay = row.DueDate is DateOnly dueDate && dueDate < today ? today.DayNumber - dueDate.DayNumber : 0;
            var percent = tasks.Count == 0 ? 0 : (int)Math.Round(100d * completed / tasks.Count);
            return new PeopleInductionListDto(
                row.PublicId, row.ChecklistNumber, row.EventType, PeopleInductionRules.ProgramLabel(row.EventType),
                employee.PublicId, $"{employee.FirstName} {employee.LastName}".Trim(), employee.EmployeeCode, dept, template,
                row.StartDate, row.DueDate, row.Status, tasks.Count, completed, mandatoryPending, percent, overdue, row.CompletedDate, delay);
        }).ToList();
    }

    async Task<PeopleInductionDetailDto> MapDetailAsync(InductionChecklist row, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.AsNoTracking().FirstAsync(item => item.Id == row.EmployeeId, cancellationToken);
        var department = employee.DepartmentId is long departmentId
            ? await db.Departments.AsNoTracking().Where(item => item.Id == departmentId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var designation = employee.DesignationId is long designationId
            ? await db.Designations.AsNoTracking().Where(item => item.Id == designationId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var templateName = row.InductionChecklistTemplateId is long templateId
            ? await db.InductionChecklistTemplates.AsNoTracking().Where(item => item.Id == templateId).Select(item => item.TemplateName).FirstOrDefaultAsync(cancellationToken)
            : null;
        var items = await db.InductionChecklistItems.AsNoTracking()
            .Where(item => item.InductionChecklistId == row.Id && !item.IsDeleted)
            .OrderBy(item => item.SortOrder)
            .ToListAsync(cancellationToken);
        var userIds = items.Select(item => item.AssignedToUserId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var users = userIds.Length == 0
            ? []
            : await db.Users.AsNoTracking().Where(item => userIds.Contains(item.Id)).Select(item => new { item.Id, item.PublicId, Name = (item.FirstName + " " + item.LastName).Trim() }).ToListAsync(cancellationToken);
        var history = await db.InductionChecklistHistories.AsNoTracking()
            .Where(item => item.InductionChecklistId == row.Id)
            .OrderByDescending(item => item.ActionDate)
            .Take(40)
            .ToListAsync(cancellationToken);
        var actorIds = history.Select(item => item.ActionByUserId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var actors = actorIds.Length == 0
            ? []
            : await db.Users.AsNoTracking().Where(item => actorIds.Contains(item.Id)).Select(item => new { item.Id, Name = (item.FirstName + " " + item.LastName).Trim() }).ToListAsync(cancellationToken);
        var mappedItems = items.Select(item =>
        {
            var user = users.FirstOrDefault(userRow => userRow.Id == item.AssignedToUserId);
            var resolved = PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId);
            return new PeopleInductionItemDto(
                item.PublicId, item.ItemCode ?? "", item.TaskName, item.Description, item.Stage,
                PeopleInductionRules.StageLabel(item.Stage, row.EventType), item.TaskType, item.Category, item.AssignedRole,
                user?.PublicId, user?.Name ?? item.AssignedRole, item.DueDate, item.Status,
                MyInductionRules.DisplayStatus(item.Status, item.RequiresEvidence, item.EvidenceFileId), item.Priority,
                item.IsMandatory, item.RequiresEvidence, item.RequiresVerification, item.VerificationStatus,
                MyInductionRules.HasEvidence(item.EvidenceFileId),
                row.Status == "InProgress" && (!resolved || MyInductionRules.IsMissingEvidence(item.Status, item.RequiresEvidence, item.EvidenceFileId)),
                row.Status == "InProgress" && item.Status == "WaitingForVerification");
        }).ToList();
        var catalog = PeopleInductionRules.StagesFor(row.EventType);
        var used = items.Select(item => item.Stage).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stages = catalog.Where(stage => used.Contains(stage.Key) || items.Count == 0).Select((stage, index) =>
        {
            var stageItems = items.Where(item => item.Stage == stage.Key).ToList();
            var resolved = stageItems.Count(item => PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId));
            var started = stageItems.Any(item => item.Status is not ("Pending" or "Assigned"));
            var state = stageItems.Count == 0 ? "empty" : resolved == stageItems.Count ? "complete" : started ? "active" : "pending";
            var percent = stageItems.Count == 0 ? 0 : (int)Math.Round(100d * resolved / stageItems.Count);
            return new PeopleInductionStageDto(stage.Key, stage.Label, index + 1, resolved, stageItems.Count, state, percent);
        }).ToList();
        var mandatory = items.Where(item => item.IsMandatory).ToList();
        var mandatoryDone = mandatory.Count(item => PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId));
        var completed = items.Count(item => PeopleInductionRules.CountsResolved(item.Status, item.RequiresEvidence, item.EvidenceFileId));
        var open = row.Status == "InProgress";
        return new PeopleInductionDetailDto(
            row.PublicId, row.ChecklistNumber, row.EventType, PeopleInductionRules.ProgramLabel(row.EventType),
            employee.PublicId, $"{employee.FirstName} {employee.LastName}".Trim(), employee.EmployeeCode,
            department ?? "—", designation ?? "—", templateName, row.StartDate, row.DueDate, row.Status, row.Remarks,
            mandatoryDone, mandatory.Count, completed, items.Count, open, open, open, open, row.Status != "InProgress",
            stages, mappedItems,
            history.Select(item => new PeopleInductionHistoryDto(
                item.Id, item.Action, item.PreviousStatus, item.NewStatus, item.Remarks, item.ActionDate,
                actors.FirstOrDefault(actor => actor.Id == item.ActionByUserId)?.Name)).ToList());
    }

    async Task<PeopleInductionTemplateDetailDto> MapTemplateAsync(InductionChecklistTemplate row, CancellationToken cancellationToken)
    {
        var items = await db.InductionChecklistTemplateItems.AsNoTracking()
            .Where(item => item.InductionChecklistTemplateId == row.Id && !item.IsDeleted)
            .OrderBy(item => item.SortOrder)
            .ToListAsync(cancellationToken);
        var department = row.DepartmentId is long departmentId
            ? await db.Departments.AsNoTracking().Where(item => item.Id == departmentId).Select(item => (Guid?)item.PublicId).FirstOrDefaultAsync(cancellationToken)
            : null;
        var designation = row.DesignationId is long designationId
            ? await db.Designations.AsNoTracking().Where(item => item.Id == designationId).Select(item => (Guid?)item.PublicId).FirstOrDefaultAsync(cancellationToken)
            : null;
        return new PeopleInductionTemplateDetailDto(
            row.PublicId, row.TemplateCode, row.TemplateName, row.Description, row.EventType, department, designation,
            row.EmploymentType, row.IsDefault, row.IsActive,
            items.Select(item => new PeopleInductionTemplateItemDto(
                item.PublicId, item.ItemCode, item.TaskName, item.Description, item.Stage, item.TaskType, item.Category,
                item.AssignedRole, item.DueOffsetDays ?? 0, item.SortOrder, item.IsMandatory, item.RequiresEvidence,
                item.RequiresVerification, item.LinkedModule)).ToList());
    }

    async Task ReplaceTemplateItemsAsync(InductionChecklistTemplate template, List<CreatePeopleInductionTemplateItemDto> items, long userId, CancellationToken cancellationToken)
    {
        EnsureItemCodes(items);
        var existing = await db.InductionChecklistTemplateItems
            .Where(item => item.InductionChecklistTemplateId == template.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var item in existing)
        {
            item.IsDeleted = true;
            item.DeletedDate = DateTime.UtcNow;
            item.DeletedBy = userId;
        }
        var sort = 1;
        foreach (var item in items)
        {
            db.InductionChecklistTemplateItems.Add(new InductionChecklistTemplateItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = template.CompanyId,
                InductionChecklistTemplateId = template.Id,
                ItemCode = item.ItemCode!.Trim(),
                TaskName = item.TaskName.Trim(),
                Description = TrimOrNull(item.Description, 1000),
                Stage = string.IsNullOrWhiteSpace(item.Stage) ? "FirstDay" : item.Stage.Trim(),
                TaskType = string.IsNullOrWhiteSpace(item.TaskType) ? "Activity" : item.TaskType.Trim(),
                Category = string.IsNullOrWhiteSpace(item.Category) ? "HR" : item.Category.Trim(),
                AssignedRole = string.IsNullOrWhiteSpace(item.AssignedRole) ? "HR" : item.AssignedRole.Trim(),
                DueOffsetDays = item.DueOffsetDays,
                DueDateBasis = PeopleInductionRules.DueDateBasis(template.EventType),
                SortOrder = item.SortOrder > 0 ? item.SortOrder : sort,
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                LinkedModule = TrimOrNull(item.LinkedModule, 60),
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
            sort++;
        }
    }

    async Task CopyTemplateItemsAsync(InductionChecklist checklist, InductionChecklistTemplate? template, long userId, CancellationToken cancellationToken)
    {
        var source = template is null
            ? PeopleInductionRules.Catalog(checklist.EventType).Select(item => new CreatePeopleInductionTemplateItemDto
            {
                ItemCode = item.ItemCode,
                TaskName = item.TaskName,
                Description = item.Description,
                Stage = item.Stage,
                TaskType = item.TaskType,
                Category = item.Category,
                AssignedRole = item.AssignedRole,
                DueOffsetDays = item.DueOffsetDays,
                SortOrder = item.SortOrder,
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                LinkedModule = item.LinkedModule
            }).ToList()
            : (await db.InductionChecklistTemplateItems.AsNoTracking()
                .Where(item => item.InductionChecklistTemplateId == template.Id && !item.IsDeleted)
                .OrderBy(item => item.SortOrder)
                .ToListAsync(cancellationToken))
                .Select(item => new CreatePeopleInductionTemplateItemDto
                {
                    ItemCode = item.ItemCode,
                    TaskName = item.TaskName,
                    Description = item.Description,
                    Stage = item.Stage,
                    TaskType = item.TaskType,
                    Category = item.Category,
                    AssignedRole = item.AssignedRole,
                    DueOffsetDays = item.DueOffsetDays ?? 0,
                    SortOrder = item.SortOrder,
                    IsMandatory = item.IsMandatory,
                    RequiresEvidence = item.RequiresEvidence,
                    RequiresVerification = item.RequiresVerification,
                    LinkedModule = item.LinkedModule
                }).ToList();
        var existingCodes = await db.InductionChecklistItems.AsNoTracking()
            .Where(item => item.InductionChecklistId == checklist.Id && !item.IsDeleted)
            .Select(item => item.ItemCode)
            .ToListAsync(cancellationToken);
        var used = existingCodes.Where(code => !string.IsNullOrWhiteSpace(code)).Select(code => code!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in source)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemCode) && used.Contains(item.ItemCode))
                continue;
            db.InductionChecklistItems.Add(new InductionChecklistItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = checklist.CompanyId,
                InductionChecklistId = checklist.Id,
                ItemCode = item.ItemCode,
                TaskName = item.TaskName,
                Description = item.Description,
                Stage = item.Stage,
                TaskType = item.TaskType,
                Category = item.Category,
                AssignedRole = item.AssignedRole,
                DueDate = checklist.StartDate.AddDays(item.DueOffsetDays),
                SortOrder = item.SortOrder,
                Priority = "Medium",
                Status = "Pending",
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                VerificationStatus = "NotRequired",
                LinkedModule = item.LinkedModule,
                DueDateBasis = PeopleInductionRules.DueDateBasis(checklist.EventType),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
            if (!string.IsNullOrWhiteSpace(item.ItemCode))
                used.Add(item.ItemCode);
        }
    }

    InductionChecklistItem BuildItem(InductionChecklist checklist, CreatePeopleInductionItemDto dto, long? assignedPk, int sort, long userId) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = checklist.CompanyId,
            InductionChecklistId = checklist.Id,
            ItemCode = $"T{sort:000}",
            TaskName = dto.TaskName.Trim(),
            Description = TrimOrNull(dto.Description, 1000),
            Stage = string.IsNullOrWhiteSpace(dto.Stage) ? "FirstDay" : dto.Stage.Trim(),
            TaskType = string.IsNullOrWhiteSpace(dto.TaskType) ? "Activity" : dto.TaskType.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "HR" : dto.Category.Trim(),
            AssignedRole = string.IsNullOrWhiteSpace(dto.AssignedRole) ? "HR" : dto.AssignedRole.Trim(),
            AssignedToUserId = assignedPk,
            DueDate = dto.DueDate,
            SortOrder = sort,
            Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Medium" : dto.Priority.Trim(),
            Status = "Pending",
            IsMandatory = dto.IsMandatory,
            RequiresEvidence = dto.RequiresEvidence,
            RequiresVerification = dto.RequiresVerification,
            VerificationStatus = "NotRequired",
            LinkedModule = TrimOrNull(dto.LinkedModule, 60),
            DueDateBasis = PeopleInductionRules.DueDateBasis(checklist.EventType),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };

    async Task AddHistoryAsync(InductionChecklist checklist, InductionChecklistItem? item, string action, string? previous, string? next, string? remarks, long userId, CancellationToken cancellationToken)
    {
        db.InductionChecklistHistories.Add(new InductionChecklistHistory
        {
            CompanyId = checklist.CompanyId,
            InductionChecklistId = checklist.Id,
            InductionChecklistItemId = item?.Id,
            Action = action,
            PreviousStatus = previous,
            NewStatus = next,
            Remarks = TrimOrNull(remarks, 1000),
            ActionByUserId = userId,
            ActorType = "User",
            ActionDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        });
        await Task.CompletedTask;
    }

    async Task ClearOtherDefaultsAsync(InductionChecklistTemplate row, CancellationToken cancellationToken)
    {
        var others = await db.InductionChecklistTemplates
            .Where(item => item.Id != row.Id && item.EventType == row.EventType && item.IsDefault && item.CompanyId == row.CompanyId)
            .ToListAsync(cancellationToken);
        foreach (var item in others)
            item.IsDefault = false;
    }

    async Task<string> NextTemplateCodeAsync(CancellationToken cancellationToken)
    {
        var codes = await db.InductionChecklistTemplates.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TemplateCode.StartsWith("TPL-"))
            .Select(row => row.TemplateCode)
            .ToListAsync(cancellationToken);
        var next = 1;
        while (codes.Contains($"TPL-{next:000000}", StringComparer.OrdinalIgnoreCase))
            next++;
        return $"TPL-{next:000000}";
    }

    async Task<string> NextChecklistNumberAsync(CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"IND-{year}-";
        var codes = await db.InductionChecklists.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ChecklistNumber.StartsWith(prefix))
            .Select(row => row.ChecklistNumber)
            .ToListAsync(cancellationToken);
        var next = 1;
        while (codes.Contains($"{prefix}{next:0000}", StringComparer.OrdinalIgnoreCase))
            next++;
        return $"{prefix}{next:0000}";
    }

    async Task<FileStorage> SaveEvidenceAsync(long companyId, long userId, Stream content, string? fileName, string? contentType, long fileSize, CancellationToken cancellationToken)
    {
        if (fileSize > 8_000_000)
            throw new InvalidOperationException("Evidence file must be 8 MB or smaller.");
        var extension = Path.GetExtension(fileName ?? "");
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException("Evidence must be a PDF, JPG, PNG, DOC, or DOCX file.");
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

    async Task<InductionChecklistTemplate> RequireTemplateAsync(Guid id, CancellationToken cancellationToken) =>
        await db.InductionChecklistTemplates.FirstOrDefaultAsync(row => row.PublicId == id && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Template was not found.");

    async Task<InductionChecklist> RequireChecklistAsync(Guid id, CancellationToken cancellationToken) =>
        await db.InductionChecklists.FirstOrDefaultAsync(row => row.PublicId == id && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Checklist was not found.");

    async Task<InductionChecklist> RequireChecklistByPkAsync(long id, CancellationToken cancellationToken) =>
        await db.InductionChecklists.FirstOrDefaultAsync(row => row.Id == id && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Checklist was not found.");

    async Task<InductionChecklistItem> RequireItemAsync(Guid id, CancellationToken cancellationToken) =>
        await db.InductionChecklistItems.FirstOrDefaultAsync(row => row.PublicId == id && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Task was not found.");

    async Task<long?> DepartmentPkAsync(Guid? id, CancellationToken cancellationToken) =>
        id is Guid publicId
            ? await db.Departments.AsNoTracking().Where(row => row.PublicId == publicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : null;

    async Task<long?> DesignationPkAsync(Guid? id, CancellationToken cancellationToken) =>
        id is Guid publicId
            ? await db.Designations.AsNoTracking().Where(row => row.PublicId == publicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : null;

    async Task<long?> UserPkAsync(Guid? id, CancellationToken cancellationToken) =>
        id is Guid publicId
            ? await db.Users.AsNoTracking().Where(row => row.PublicId == publicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken)
            : null;

    static void ValidateTemplate(CreatePeopleInductionTemplateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TemplateName))
            throw new InvalidOperationException("Name is required.");
        if (dto.Items.Count == 0)
            throw new InvalidOperationException("Add at least one induction task.");
        foreach (var item in dto.Items)
            ValidateTaskName(item.TaskName);
    }

    static void ValidateTaskName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Task name is required.");
    }

    static void EnsureItemCodes(List<CreatePeopleInductionTemplateItemDto> items)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items.Where(item => !string.IsNullOrWhiteSpace(item.ItemCode)))
            used.Add(item.ItemCode!.Trim());
        var next = 1;
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemCode))
            {
                item.ItemCode = item.ItemCode.Trim();
                continue;
            }
            string code;
            do
            {
                code = $"T{next:000}";
                next++;
            } while (used.Contains(code));
            item.ItemCode = code;
            used.Add(code);
        }
    }

    static string? TrimOrNull(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    long RequireUser() => currentUser.UserId ?? throw new InvalidOperationException("Sign in is required.");
}
