using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Administration;
using Hrms.Models.Common;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Administration;

public sealed class LookupCategoryService(HrmsDbContext db) : ICrudService<LookupCategoryDto, LookupCategoryListDto, LookupCategoryWriteDto, LookupCategoryWriteDto>
{
    public async Task<LookupCategoryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.LookupCategories.AsNoTracking().FirstOrDefaultAsync(x => x.PublicId == id, cancellationToken);
        return row is null ? null : Map(row);
    }

    public Task<PagedResult<LookupCategoryListDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken) =>
        SearchAsync(request, cancellationToken);

    public async Task<LookupCategoryDto> CreateAsync(LookupCategoryWriteDto dto, CancellationToken cancellationToken)
    {
        var row = new LookupCategory
        {
            Code = dto.Code.Trim().ToUpperInvariant(),
            Name = dto.Name.Trim(),
            Description = dto.Description,
            IsActive = dto.IsActive
        };
        db.LookupCategories.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    public async Task<LookupCategoryDto> UpdateAsync(Guid id, LookupCategoryWriteDto dto, CancellationToken cancellationToken)
    {
        var row = await db.LookupCategories.FirstOrDefaultAsync(x => x.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Lookup category not found.");
        row.Code = dto.Code.Trim().ToUpperInvariant();
        row.Name = dto.Name.Trim();
        row.Description = dto.Description;
        row.IsActive = dto.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.LookupCategories.FirstOrDefaultAsync(x => x.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Lookup category not found.");
        db.LookupCategories.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.LookupCategories.IgnoreQueryFilters(["SoftDelete"])
            .FirstOrDefaultAsync(x => x.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Lookup category not found.");
        row.IsDeleted = false;
        row.DeletedDate = null;
        row.DeletedBy = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<LookupCategoryListDto>> SearchAsync(PagedRequest request, CancellationToken cancellationToken)
    {
        var query = db.LookupCategories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        query = request.SortDescending
            ? query.OrderByDescending(x => x.Name)
            : query.OrderBy(x => x.Name);

        var page = await query
            .Select(x => new LookupCategoryListDto(x.PublicId, x.Code, x.Name, x.IsActive))
            .ToPagedAsync(request, cancellationToken);
        return page;
    }

    static LookupCategoryDto Map(LookupCategory row) =>
        new(row.PublicId, row.Code, row.Name, row.Description, row.IsActive);
}
