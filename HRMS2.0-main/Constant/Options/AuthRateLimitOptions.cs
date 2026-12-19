namespace Hrms.Constant.Options;

public sealed class AuthRateLimitOptions
{
    public const string SectionName = "AuthRateLimit";

    /// <summary>When false, auth endpoints are not throttled (policy still registered for endpoint metadata).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Max login + refresh requests per client IP per window.</summary>
    public int PermitLimit { get; set; } = 20;

    public int WindowSeconds { get; set; } = 60;
}
