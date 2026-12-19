using Hrms.Models.Common;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Identity;

namespace Hrms.Platform.Middleware;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task Invoke(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AuthException ex)
        {
            await WriteAsync(context, StatusCodes.Status401Unauthorized, ApiResponse.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteAsync(context, StatusCodes.Status403Forbidden, ApiResponse.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            await WriteAsync(context, StatusCodes.Status404NotFound, ApiResponse.Fail(ex.Message));
        }
        catch (ProfileRuleException ex)
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, ApiResponse.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Request rejected.");
            await WriteAsync(context, StatusCodes.Status400BadRequest, ApiResponse.Fail(ex.Message));
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict.");
            await WriteAsync(
                context,
                StatusCodes.Status409Conflict,
                ApiResponse.Fail("This record was updated elsewhere. Please wait a moment and try again."));
        }
        catch (TaskCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Client aborted (navigation, refresh, agent disconnect, or HTTP timeout). Not a server fault.
            // Catch TaskCanceledException explicitly so VS "Break when thrown" hits a handled path sooner.
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (OperationCanceledException)
        {
            // EF/async cancel when the client disconnects before RequestAborted propagates.
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (
            context.RequestAborted.IsCancellationRequested
            || ex.Message.Contains("Operation cancelled by user", StringComparison.OrdinalIgnoreCase))
        {
            // SqlClient maps attention/abort to SqlException, not OperationCanceledException.
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (TimeoutException ex)
        {
            logger.LogWarning(ex, "Database timeout.");
            if (!context.Response.HasStarted)
                await WriteAsync(context, StatusCodes.Status504GatewayTimeout, ApiResponse.Fail("Database timed out. Try again."));
        }
        catch (Exception ex) when (
            context.RequestAborted.IsCancellationRequested
            && Hrms.DBContext.Interceptors.SqlClientCancel.IsCancel(ex))
        {
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (Exception ex)
        {
            var correlationId = context.TraceIdentifier;
            logger.LogError(ex, "Unhandled exception. CorrelationId={CorrelationId}", correlationId);

            if (context.Response.HasStarted)
                throw;

            // Surface the real exception in Development so portal/submit failures are diagnosable.
            var isDev = string.Equals(
                Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
                "Development",
                StringComparison.OrdinalIgnoreCase);
            var message = isDev
                ? $"{ex.GetType().Name}: {ex.Message}"
                : "An unexpected error occurred.";
            await WriteAsync(context, StatusCodes.Status500InternalServerError, ApiResponse.Fail(message, [correlationId]));
        }
    }

    static async Task WriteAsync(HttpContext context, int statusCode, ApiResponse body)
    {
        if (context.Response.HasStarted)
            return;
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(body);
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task Invoke(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";
        headers["Content-Security-Policy"] =
            "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; font-src 'self'; connect-src 'self'; frame-ancestors 'none'";
        return next(context);
    }
}

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task Invoke(HttpContext context)
    {
        var id = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(id))
            id = context.TraceIdentifier;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        });

        await next(context);
    }
}
