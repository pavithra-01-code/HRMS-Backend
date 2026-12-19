namespace Hrms.Services.Interface;

public interface IActivityLogger
{
    /// <param name="companyId">Override when the current-user context is not set yet (e.g. login).</param>
    /// <param name="userId">Override actor when the current-user context is not set yet.</param>
    Task LogAsync(
        string module,
        string action,
        string? description = null,
        string? entityName = null,
        Guid? entityPublicId = null,
        long? companyId = null,
        long? userId = null,
        CancellationToken cancellationToken = default);
}
