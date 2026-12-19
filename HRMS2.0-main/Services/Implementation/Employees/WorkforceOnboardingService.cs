using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed class WorkforceOnboardingService(HrmsDbContext db) : IWorkforceOnboardingService
{
    static readonly string[] Statuses = ["InProgress", "Completed", "Cancelled"];

    public async Task<WorkforceOnboardingLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new WorkforceLookupOptionDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        return new WorkforceOnboardingLookupsDto(employees, Statuses);
    }

    public async Task<WorkforceOnboardingBoardDto> GetBoardAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken)
    {
        var rows = await FilteredAsync(request, cancellationToken);
        var kpis = await KpisAsync(cancellationToken);
        return new WorkforceOnboardingBoardDto(kpis, await MapAsync(rows, cancellationToken));
    }

    public async Task<WorkforceOnboardingRowDto> InitiateAsync(InitiateOnboardingDto dto, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var open = await db.Onboardings.AnyAsync(
            row => row.EmployeeId == employee.Id && row.Status == "InProgress",
            cancellationToken);
        if (open)
            throw new ProfileRuleException("This employee already has onboarding in progress.");
        var row = new Onboarding
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            StartDate = dto.StartDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.StartDate,
            Status = "InProgress",
            CreatedDate = DateTime.UtcNow
        };
        db.Onboardings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapAsync([row], cancellationToken))[0];
    }

    public Task<WorkforceOnboardingRowDto> CompleteAsync(Guid id, CancellationToken cancellationToken) =>
        SetStatusAsync(id, "Completed", cancellationToken);

    public Task<WorkforceOnboardingRowDto> CancelAsync(Guid id, CancellationToken cancellationToken) =>
        SetStatusAsync(id, "Cancelled", cancellationToken);

    async Task<WorkforceOnboardingRowDto> SetStatusAsync(Guid id, string status, CancellationToken cancellationToken)
    {
        var row = await db.Onboardings.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Onboarding record was not found.");
        if (row.Status != "InProgress")
            throw new ProfileRuleException("Only in-progress onboarding can be updated.");
        row.Status = status;
        row.CompletedDate = status == "Completed" ? DateTime.UtcNow : null;
        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return (await MapAsync([row], cancellationToken))[0];
    }

    async Task<List<Onboarding>> FilteredAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken)
    {
        var query = db.Onboardings.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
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
            query = query.Where(row => matching.Contains(row.EmployeeId));
        }

        return await query.OrderByDescending(row => row.StartDate).ThenByDescending(row => row.Id).ToListAsync(cancellationToken);
    }

    async Task<WorkforceOnboardingKpiDto> KpisAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var rows = await db.Onboardings.AsNoTracking()
            .Select(row => new { row.Status, row.CompletedDate })
            .ToListAsync(cancellationToken);
        return new WorkforceOnboardingKpiDto(
            rows.Count,
            rows.Count(row => row.Status == "InProgress"),
            rows.Count(row => row.Status == "Completed"),
            rows.Count(row => row.Status == "Cancelled"),
            rows.Count(row => row.Status == "Completed" && row.CompletedDate >= monthStart));
    }

    async Task<IReadOnlyList<WorkforceOnboardingRowDto>> MapAsync(List<Onboarding> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var onboardingIds = rows.Select(row => row.Id).ToList();
        var people = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.FirstName, row.LastName, row.EmployeeCode, row.DepartmentId })
            .ToListAsync(cancellationToken);
        var departmentIds = people.Where(row => row.DepartmentId.HasValue).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var departments = departmentIds.Count == 0
            ? []
            : await db.Departments.AsNoTracking()
                .Where(row => departmentIds.Contains(row.Id))
                .Select(row => new { row.Id, row.Name })
                .ToListAsync(cancellationToken);
        var offerIds = rows.Where(row => row.OfferLetterId.HasValue).Select(row => row.OfferLetterId!.Value).Distinct().ToList();
        var offers = offerIds.Count == 0
            ? []
            : await db.OfferLetters.AsNoTracking()
                .Where(row => offerIds.Contains(row.Id))
                .Select(row => new { row.Id, row.OfferNumber })
                .ToListAsync(cancellationToken);
        var checklists = await db.InductionChecklists.AsNoTracking()
            .Where(row => row.OnboardingId != null && onboardingIds.Contains(row.OnboardingId.Value))
            .Select(row => new { row.Id, OnboardingId = row.OnboardingId!.Value })
            .ToListAsync(cancellationToken);
        var checklistIds = checklists.Select(row => row.Id).ToList();
        var items = checklistIds.Count == 0
            ? []
            : await db.InductionChecklistItems.AsNoTracking()
                .Where(row => checklistIds.Contains(row.InductionChecklistId))
                .Select(row => new { row.InductionChecklistId, row.Status })
                .ToListAsync(cancellationToken);
        var peopleMap = people.ToDictionary(row => row.Id);
        var deptMap = departments.ToDictionary(row => row.Id, row => row.Name);
        var offerMap = offers.ToDictionary(row => row.Id, row => row.OfferNumber);
        var checklistByOnboarding = checklists.GroupBy(row => row.OnboardingId).ToDictionary(group => group.Key, group => group.Select(item => item.Id).ToList());
        var itemByChecklist = items.GroupBy(row => row.InductionChecklistId).ToDictionary(group => group.Key, group => group.ToList());
        return rows.Select(row =>
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            var name = person is null ? "" : $"{person.FirstName} {person.LastName}".Trim();
            var department = person?.DepartmentId is long deptId && deptMap.TryGetValue(deptId, out var deptName) ? deptName : "—";
            var offer = row.OfferLetterId is long offerId && offerMap.TryGetValue(offerId, out var number) ? number : null;
            var related = checklistByOnboarding.GetValueOrDefault(row.Id) ?? [];
            var relatedItems = related.SelectMany(id => itemByChecklist.GetValueOrDefault(id) ?? []).ToList();
            var done = relatedItems.Count(item => item.Status is "Completed" or "Verified" or "Done");
            return new WorkforceOnboardingRowDto(
                row.PublicId,
                person?.PublicId ?? Guid.Empty,
                name,
                person?.EmployeeCode ?? "",
                department,
                offer,
                row.StartDate,
                row.Status,
                done,
                relatedItems.Count,
                row.CompletedDate,
                row.Status == "InProgress",
                row.Status == "InProgress");
        }).ToList();
    }
}
