using Hrms.Entities;
using Hrms.Services.Implementation.Induction;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    async Task EnsurePeopleInductionAsync(CancellationToken cancellationToken)
    {
        var abs = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        if (abs is null) return;
        var admin = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Email == "admin@localhost" && !row.IsDeleted, cancellationToken);
        var userId = admin?.Id ?? 0;
        var joiner = await EnsureSystemTemplateAsync(abs.Id, userId, "IND-JOINER", "Employee Onboarding", PeopleInductionRules.EventNewJoiner, true, MyInductionRules.NewJoinerItems(), cancellationToken);
        var exit = await EnsureSystemTemplateAsync(abs.Id, userId, "IND-EXIT", "Employee Offboarding", PeopleInductionRules.EventOffboarding, true, PeopleInductionRules.OffboardingItems(), cancellationToken);
        var finance = await db.Departments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == abs.Id && row.Name == "Finance" && !row.IsDeleted, cancellationToken);
        var accounts = await db.Departments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Name == "Accounts" && !row.IsDeleted, cancellationToken)
            ?? finance;
        await EnsureCopyTemplateAsync(abs.Id, userId, "TPL-000002-COPY", "documentation Copy", PeopleInductionRules.EventNewJoiner, null, false, cancellationToken);
        await EnsureCopyTemplateAsync(abs.Id, userId, "TPL-000002-COPY6", "documentation Copy", PeopleInductionRules.EventNewJoiner, accounts?.Id, false, cancellationToken);
        await EnsureCopyTemplateAsync(abs.Id, userId, "TPL-000002-COPY3-COPY", "Copy", PeopleInductionRules.EventNewJoiner, null, true, cancellationToken);
        await EnsureCopyTemplateAsync(abs.Id, userId, "TPL-000002-COPY3-COPY2", "Copy", PeopleInductionRules.EventNewJoiner, null, false, cancellationToken);

        var localAdmin = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.PublicId == LocalAdminId && !row.IsDeleted, cancellationToken);
        if (localAdmin is not null && joiner is not null)
        {
            var existing = await db.InductionChecklists.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.EmployeeId == localAdmin.Id && row.EventType == PeopleInductionRules.EventNewJoiner && !row.IsDeleted, cancellationToken);
            if (existing is not null && existing.InductionChecklistTemplateId is null)
            {
                existing.InductionChecklistTemplateId = joiner.Id;
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await SeedProgramAsync(AnanyaId, joiner, PeopleInductionRules.EventNewJoiner, "IND-2026-0002", "InProgress", 12, 90, cancellationToken);
        await SeedProgramAsync(ArunId, joiner, PeopleInductionRules.EventNewJoiner, "IND-2026-0003", "InProgress", 8, 90, cancellationToken);
        await SeedProgramAsync(RahulId, exit, PeopleInductionRules.EventOffboarding, "IND-2026-0004", "InProgress", 18, 14, cancellationToken);
        await SeedProgramAsync(PriyaId, joiner, PeopleInductionRules.EventNewJoiner, "IND-2026-0005", "Completed", 40, 90, cancellationToken);
        await SeedProgramAsync(KarthikId, exit, PeopleInductionRules.EventOffboarding, "IND-2026-0006", "Completed", 50, 14, cancellationToken);
        await SeedProgramAsync(JosephId, exit, PeopleInductionRules.EventOffboarding, "IND-2026-0007", "Cancelled", 6, 14, cancellationToken);
    }

    async Task<InductionChecklistTemplate?> EnsureSystemTemplateAsync(
        long companyId,
        long userId,
        string code,
        string name,
        string eventType,
        bool isDefault,
        IReadOnlyList<NewJoinerItem> catalog,
        CancellationToken cancellationToken)
    {
        var existing = await db.InductionChecklistTemplates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.TemplateCode == code && !row.IsDeleted, cancellationToken);
        if (existing is not null) return existing;
        var row = new InductionChecklistTemplate
        {
            PublicId = Stable($"ind.tpl.{code}"),
            CompanyId = companyId,
            TemplateCode = code,
            TemplateName = name,
            Description = "Default catalogue. Hire and approved exit create instances; they do not duplicate Employee or Asset data.",
            EventType = eventType,
            IsDefault = isDefault,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklistTemplates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var item in catalog)
        {
            db.InductionChecklistTemplateItems.Add(new InductionChecklistTemplateItem
            {
                PublicId = Stable($"ind.tpl.{code}.{item.ItemCode}"),
                CompanyId = companyId,
                InductionChecklistTemplateId = row.Id,
                ItemCode = item.ItemCode,
                TaskName = item.TaskName,
                Description = item.Description,
                Stage = item.Stage,
                TaskType = item.TaskType,
                Category = item.Category,
                AssignedRole = item.AssignedRole,
                DueOffsetDays = item.DueOffsetDays,
                DueDateBasis = PeopleInductionRules.DueDateBasis(eventType),
                SortOrder = item.SortOrder,
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                EvidenceType = item.EvidenceType,
                LinkedModule = item.LinkedModule,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task EnsureCopyTemplateAsync(
        long companyId,
        long userId,
        string code,
        string name,
        string eventType,
        long? departmentId,
        bool active,
        CancellationToken cancellationToken)
    {
        if (await db.InductionChecklistTemplates.IgnoreQueryFilters().AnyAsync(row => row.TemplateCode == code && !row.IsDeleted, cancellationToken))
            return;
        var row = new InductionChecklistTemplate
        {
            PublicId = Stable($"ind.tpl.{code}"),
            CompanyId = companyId,
            TemplateCode = code,
            TemplateName = name,
            Description = "Copied onboarding catalogue variant.",
            EventType = eventType,
            DepartmentId = departmentId,
            IsDefault = false,
            IsActive = active,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklistTemplates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        db.InductionChecklistTemplateItems.Add(new InductionChecklistTemplateItem
        {
            PublicId = Stable($"ind.tpl.{code}.T001"),
            CompanyId = companyId,
            InductionChecklistTemplateId = row.Id,
            ItemCode = "T001",
            TaskName = "Documentation collection",
            Stage = "FirstDay",
            TaskType = "Document",
            Category = "HR",
            AssignedRole = "HR",
            DueOffsetDays = 0,
            DueDateBasis = PeopleInductionRules.DueDateBasis(eventType),
            SortOrder = 10,
            IsMandatory = true,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task SeedProgramAsync(
        Guid employeePublicId,
        InductionChecklistTemplate? template,
        string eventType,
        string number,
        string status,
        int completedCount,
        int dueDays,
        CancellationToken cancellationToken)
    {
        if (template is null) return;
        var employee = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && !row.IsDeleted, cancellationToken);
        if (employee is null) return;
        if (await db.InductionChecklists.IgnoreQueryFilters()
            .AnyAsync(row => row.EmployeeId == employee.Id && row.EventType == eventType && !row.IsDeleted, cancellationToken))
            return;
        var admin = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Email == "admin@localhost" && !row.IsDeleted, cancellationToken);
        var userId = admin?.Id ?? 0;
        var start = employee.JoinDate;
        var row = new InductionChecklist
        {
            PublicId = Stable($"ind.prog.{number}"),
            CompanyId = employee.CompanyId,
            ChecklistNumber = number,
            EmployeeId = employee.Id,
            InductionChecklistTemplateId = template.Id,
            OwnerUserId = userId,
            EventType = eventType,
            StartDate = start,
            DueDate = start.AddDays(dueDays),
            Status = status,
            CompletedDate = status == "Completed" ? DateTime.UtcNow.AddDays(-3) : null,
            CompletedByUserId = status == "Completed" ? userId : null,
            CancelledDate = status == "Cancelled" ? DateTime.UtcNow.AddDays(-2) : null,
            CancelledByUserId = status == "Cancelled" ? userId : null,
            CancelReason = status == "Cancelled" ? "Program cancelled during demo seed." : null,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        };
        db.InductionChecklists.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        var catalog = PeopleInductionRules.Catalog(eventType);
        var index = 0;
        foreach (var item in catalog)
        {
            var done = index < completedCount && status != "Cancelled";
            var waiting = status == "InProgress" && index == completedCount;
            db.InductionChecklistItems.Add(new InductionChecklistItem
            {
                PublicId = Stable($"ind.prog.{number}.{item.ItemCode}"),
                CompanyId = employee.CompanyId,
                InductionChecklistId = row.Id,
                ItemCode = item.ItemCode,
                TaskName = item.TaskName,
                Description = item.Description,
                Stage = item.Stage,
                TaskType = item.TaskType,
                Category = item.Category,
                AssignedRole = item.AssignedRole,
                DueDate = start.AddDays(item.DueOffsetDays),
                SortOrder = item.SortOrder,
                Priority = "Medium",
                Status = status == "Cancelled" && index >= completedCount
                    ? "Cancelled"
                    : waiting && item.RequiresVerification
                        ? "WaitingForVerification"
                        : done ? "Completed" : "Pending",
                IsMandatory = item.IsMandatory,
                RequiresEvidence = item.RequiresEvidence,
                RequiresVerification = item.RequiresVerification,
                VerificationStatus = waiting && item.RequiresVerification ? "Pending" : "NotRequired",
                EvidenceType = item.EvidenceType,
                LinkedModule = item.LinkedModule,
                DueDateBasis = PeopleInductionRules.DueDateBasis(eventType),
                CompletedDate = done ? DateTime.UtcNow.AddDays(-1) : null,
                CompletedByUserId = done ? userId : null,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
            index++;
        }
        db.InductionChecklistHistories.Add(new InductionChecklistHistory
        {
            CompanyId = employee.CompanyId,
            InductionChecklistId = row.Id,
            Action = "Created",
            NewStatus = status,
            Remarks = "Demo induction program.",
            ActionByUserId = userId,
            ActorType = "User",
            ActionDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = userId
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
