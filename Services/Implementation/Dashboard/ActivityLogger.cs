using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Implementation.Dashboard;

public sealed class ActivityLogger(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IHttpContextAccessor httpContextAccessor,
    ILogger<ActivityLogger> logger) : IActivityLogger
{
    public async Task LogAsync(
        string module,
        string action,
        string? description = null,
        string? entityName = null,
        Guid? entityPublicId = null,
        long? companyId = null,
        long? userId = null,
        CancellationToken cancellationToken = default)
    {
        var resolvedCompanyId = companyId ?? currentUser.CompanyId;
        if (resolvedCompanyId is not long company)
            return;

        var resolvedUserId = userId ?? currentUser.UserId;

        try
        {
            var ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
            db.ActivityLogs.Add(new ActivityLog
            {
                CompanyId = company,
                UserId = resolvedUserId,
                Module = Truncate(module, 60),
                Action = Truncate(string.IsNullOrWhiteSpace(action) ? "Action" : action.Trim(), 100)!,
                EntityName = Truncate(entityName, 100),
                EntityPublicId = entityPublicId,
                Description = Truncate(description, 1000),
                IpAddress = Truncate(ip, 64),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = resolvedUserId
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to write activity log for {Module}/{Action}", module, action);
        }
    }

    static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
