using Microsoft.EntityFrameworkCore;
using Hrms.Models.Common;

namespace Hrms.Services.Implementation;

public static class QueryablePaging
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PagedRequest request, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return PagedResult<T>.Create(items, total, request.PageNumber, request.PageSize);
    }
}
