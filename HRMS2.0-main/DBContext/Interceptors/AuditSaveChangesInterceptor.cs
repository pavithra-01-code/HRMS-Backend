using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Hrms.DBContext.Interceptors;

public sealed class AuditSaveChangesInterceptor(ICurrentUserService currentUser) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    void Stamp(DbContext? context)
    {
        if (context is null) return;
        var now = DateTime.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (entry.State == EntityState.Deleted && entry.Metadata.FindProperty("IsDeleted") is not null)
            {
                entry.State = EntityState.Modified;
                entry.Property("IsDeleted").CurrentValue = true;
                if (entry.Metadata.FindProperty("DeletedDate") is not null)
                    entry.Property("DeletedDate").CurrentValue = now;
                if (entry.Metadata.FindProperty("DeletedBy") is not null)
                    entry.Property("DeletedBy").CurrentValue = userId;
            }

            if (entry.State == EntityState.Added)
            {
                if (entry.Metadata.FindProperty("CreatedDate") is not null)
                    entry.Property("CreatedDate").CurrentValue = now;
                if (entry.Metadata.FindProperty("CreatedBy") is not null && userId.HasValue)
                    entry.Property("CreatedBy").CurrentValue = userId;
                if (entry.Metadata.FindProperty("CompanyId") is not null
                    && currentUser.CompanyId is long companyId
                    && Equals(entry.Property("CompanyId").CurrentValue, 0L))
                {
                    entry.Property("CompanyId").CurrentValue = companyId;
                }
            }

            if (entry.State == EntityState.Modified)
            {
                if (entry.Metadata.FindProperty("ModifiedDate") is not null)
                    entry.Property("ModifiedDate").CurrentValue = now;
                if (entry.Metadata.FindProperty("ModifiedBy") is not null)
                    entry.Property("ModifiedBy").CurrentValue = userId;
                if (entry.Metadata.FindProperty("CreatedDate") is not null)
                    entry.Property("CreatedDate").IsModified = false;
                if (entry.Metadata.FindProperty("CreatedBy") is not null)
                    entry.Property("CreatedBy").IsModified = false;
            }
        }
    }
}

public sealed class SessionContextConnectionInterceptor(ICurrentUserService currentUser, IHttpContextAccessor accessor) : DbConnectionInterceptor
{
    public override async Task ConnectionOpenedAsync(
        System.Data.Common.DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        // Do not bind session-context SQL to RequestAborted: client navigations abort the
        // token and SqlClient surfaces "Operation cancelled by user" as SqlException, which
        // breaks the VS debugger and leaves pooled connections without tenant context.
        await SetContextAsync(connection);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    async Task SetContextAsync(System.Data.Common.DbConnection connection)
    {
        var path = accessor.HttpContext?.Request.Path.Value ?? string.Empty;
        var portal = path.Contains("candidate-onboarding-portal", StringComparison.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        // Keep bounded, but allow Remote UAT latency (8s was aborting session setup under load).
        command.CommandTimeout = 30;
        command.CommandText = """
            EXEC sp_set_session_context @key = N'CompanyId', @value = @companyId;
            EXEC sp_set_session_context @key = N'UserId', @value = @userId;
            EXEC sp_set_session_context @key = N'IsSystemAdmin', @value = @admin;
            EXEC sp_set_session_context @key = N'LegalEntityId', @value = @legalEntityId;
            EXEC sp_set_session_context @key = N'GlobalIdentityId', @value = @globalIdentityId;
            """;
        var company = command.CreateParameter();
        company.ParameterName = "@companyId";
        company.Value = currentUser.CompanyId.HasValue ? currentUser.CompanyId.Value : DBNull.Value;
        command.Parameters.Add(company);

        var user = command.CreateParameter();
        user.ParameterName = "@userId";
        user.Value = currentUser.UserId.HasValue ? currentUser.UserId.Value : DBNull.Value;
        command.Parameters.Add(user);

        var admin = command.CreateParameter();
        admin.ParameterName = "@admin";
        admin.Value = currentUser.IsSystemAdmin || portal ? 1 : 0;
        command.Parameters.Add(admin);

        var legalEntity = command.CreateParameter();
        legalEntity.ParameterName = "@legalEntityId";
        legalEntity.Value = currentUser.LegalEntityId.HasValue ? currentUser.LegalEntityId.Value : DBNull.Value;
        command.Parameters.Add(legalEntity);

        var globalIdentity = command.CreateParameter();
        globalIdentity.ParameterName = "@globalIdentityId";
        globalIdentity.Value = currentUser.GlobalIdentityId.HasValue ? currentUser.GlobalIdentityId.Value : DBNull.Value;
        command.Parameters.Add(globalIdentity);

        try
        {
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch (Exception ex) when (SqlClientCancel.IsCancel(ex))
        {
            // Do not wrap — let the caller observe cancel without a second thrown OCE under the debugger.
            if (ex is OperationCanceledException oce)
                throw oce;
            throw new OperationCanceledException("Session context setup was cancelled.", ex);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (SqlClientCancel.IsTimeout(ex))
        {
            // Anonymous/login opens must not die on a wedged remote pool — IgnoreQueryFilters login still works with RLS OFF.
            // Authenticated traffic still fails fast so callers see the connectivity problem.
            if (currentUser.UserId is null)
                return;
            throw new TimeoutException("Database session context timed out. Check SQL connectivity and stop the VS debugger if it is paused on a prior exception.", ex);
        }
    }
}

/// <summary>SqlClient often wraps request abort as SqlException ("Operation cancelled by user") instead of OCE.</summary>
internal static class SqlClientCancel
{
    public static bool IsCancel(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is OperationCanceledException)
                return true;
            if (current is Microsoft.Data.SqlClient.SqlException sql
                && sql.Message.Contains("Operation cancelled by user", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsTimeout(Microsoft.Data.SqlClient.SqlException ex) =>
        ex.Number == -2
        || ex.Message.Contains("Execution Timeout Expired", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("timeout period elapsed", StringComparison.OrdinalIgnoreCase);
}
