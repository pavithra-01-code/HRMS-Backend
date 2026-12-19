using Hrms.DBContext;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed class WorkforceOffboardingService(HrmsDbContext db) : IWorkforceOffboardingService
{
    static readonly string[] Types = ["Resignation", "Termination", "EndOfContract", "Retirement", "MutualSeparation"];
    static readonly string[] Statuses =
    [
        "Submitted", "PendingManagerReview", "PendingHrApproval", "ClarificationRequested",
        "Approved", "NoticePeriod", "ExitInProgress", "Completed", "Rejected", "Cancelled", "OnHold"
    ];
    static readonly string[] PendingApproval = ["Submitted", "PendingManagerReview", "PendingHrApproval", "ClarificationRequested"];
    static readonly string[] Notice = ["Approved", "NoticePeriod"];
    static readonly string[] Exit = ["ExitInProgress", "ClearanceInProgress", "SettlementPending", "DocumentsPending"];
    static readonly string[] Closed = ["Completed", "Rejected", "Cancelled", "Withdrawn"];

    public async Task<WorkforceOffboardingLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var employees = await db.Employees.AsNoTracking()
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new WorkforceLookupOptionDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .ToListAsync(cancellationToken);
        return new WorkforceOffboardingLookupsDto(employees, Types, Statuses);
    }

    public async Task<WorkforceOffboardingBoardDto> GetBoardAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken)
    {
        var all = await db.Offboardings.AsNoTracking().ToListAsync(cancellationToken);
        var kpis = Kpis(all);
        var rows = await FilteredAsync(request, cancellationToken);
        return new WorkforceOffboardingBoardDto(kpis, await MapAsync(rows, cancellationToken));
    }

    public async Task<WorkforceOffboardingRowDto> InitiateAsync(InitiateOffboardingDto dto, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var open = await db.Offboardings.AnyAsync(
            row => row.EmployeeId == employee.Id && !Closed.Contains(row.Status),
            cancellationToken);
        if (open)
            throw new ProfileRuleException("This employee already has an open offboarding case.");
        var type = Types.Contains(dto.SeparationType) ? dto.SeparationType : throw new ProfileRuleException("Separation type is not valid.");
        var year = DateTime.UtcNow.Year;
        var prefix = $"RES-{year}-";
        var existing = await db.Offboardings.CountAsync(row => row.CaseNumber.StartsWith(prefix), cancellationToken);
        var row = new OffboardingRow
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            CaseNumber = $"{prefix}{(existing + 1):0000}",
            EmployeeId = employee.Id,
            SeparationType = type,
            Status = "Submitted",
            ResignationDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EffectiveDate = dto.EffectiveDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.EffectiveDate,
            ProposedLastWorkingDate = dto.LastWorkingDate,
            LastWorkingDate = dto.LastWorkingDate,
            Reason = Trim(dto.Reason, 1000),
            Details = Trim(dto.Details, 2000),
            PersonalEmail = employee.PersonalEmail,
            CreatedDate = DateTime.UtcNow
        };
        db.Offboardings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        db.OffboardingHistories.Add(new Hrms.Entities.OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = "Submitted",
            ToStatus = row.Status,
            Remarks = "Offboarding initiated from Workforce.",
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        return (await MapAsync([row], cancellationToken))[0];
    }

    async Task<List<OffboardingRow>> FilteredAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken)
    {
        var query = db.Offboardings.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
        if (!string.IsNullOrWhiteSpace(request.Type))
            query = query.Where(row => row.SeparationType == request.Type);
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
            query = query.Where(row => matching.Contains(row.EmployeeId) || row.CaseNumber.Contains(term));
        }

        return await query.OrderByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
    }

    static WorkforceOffboardingKpiDto Kpis(List<OffboardingRow> rows)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return new WorkforceOffboardingKpiDto(
            rows.Count(row => !Closed.Contains(row.Status)),
            rows.Count(row => PendingApproval.Contains(row.Status)),
            rows.Count(row => Notice.Contains(row.Status)),
            rows.Count(row => Exit.Contains(row.Status)),
            rows.Count(row => !Closed.Contains(row.Status) && (row.LastWorkingDate ?? row.ProposedLastWorkingDate) is DateOnly lwd && lwd < today),
            rows.Count(row => row.Status == "Completed" && row.CompletedDate >= monthStart));
    }

    async Task<IReadOnlyList<WorkforceOffboardingRowDto>> MapAsync(List<OffboardingRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var people = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.FirstName, row.LastName, row.EmployeeCode })
            .ToListAsync(cancellationToken);
        var assets = await db.AssetAllocations.AsNoTracking()
            .Where(row => employeeIds.Contains(row.EmployeeId) && row.IsCurrent)
            .GroupBy(row => row.EmployeeId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var peopleMap = people.ToDictionary(row => row.Id);
        var assetMap = assets.ToDictionary(row => row.Key, row => row.Count);
        return rows.Select(row =>
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            return new WorkforceOffboardingRowDto(
                row.PublicId,
                row.CaseNumber,
                person?.PublicId ?? Guid.Empty,
                person is null ? "" : $"{person.FirstName} {person.LastName}".Trim(),
                person?.EmployeeCode ?? "",
                row.SeparationType,
                row.LastWorkingDate ?? row.ProposedLastWorkingDate,
                row.Status,
                NextAction(row.Status),
                assetMap.GetValueOrDefault(row.EmployeeId),
                row.Reason,
                row.Details);
        }).ToList();
    }

    static string NextAction(string status) => status switch
    {
        "Submitted" or "PendingManagerReview" => "Manager approval",
        "PendingHrApproval" => "HR approval",
        "ClarificationRequested" => "Clarification",
        "Approved" or "NoticePeriod" => "Start exit",
        "ExitInProgress" => "Clearance",
        "Completed" => "Closed",
        _ => "—"
    };

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
