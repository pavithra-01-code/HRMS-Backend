using System.Threading.RateLimiting;
using Hrms.Constant.Options;
using Hrms.Models.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace Hrms.Platform.RateLimiting;

public static class AuthRateLimitingExtensions
{
    public const string PolicyName = "auth";

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, AuthRateLimitOptions options)
    {
        var permitLimit = options.Enabled ? Math.Max(1, options.PermitLimit) : int.MaxValue;
        var window = TimeSpan.FromSeconds(Math.Max(1, options.WindowSeconds));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
                    if (seconds > 0)
                        context.HttpContext.Response.Headers.RetryAfter = seconds.ToString();
                }

                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsJsonAsync(
                    ApiResponse.Fail("Too many authentication attempts. Please try again later."),
                    cancellationToken);
            };

            limiter.AddPolicy(PolicyName, httpContext =>
            {
                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    ip,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = permitLimit,
                        Window = window,
                        QueueLimit = 0
                    });
            });
        });

        return services;
    }
}
