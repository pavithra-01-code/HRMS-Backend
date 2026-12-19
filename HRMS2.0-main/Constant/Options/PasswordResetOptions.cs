namespace Hrms.Constant.Options;

public sealed class PasswordResetOptions
{
    public const string SectionName = "PasswordReset";

    /// <summary>How long a reset link stays valid.</summary>
    public int TokenLifetimeHours { get; set; } = 1;

    /// <summary>Wrong-password attempts before the account is locked.</summary>
    public int MaxFailedAccessAttempts { get; set; } = 3;

    /// <summary>How long a locked account stays locked.</summary>
    public int LockoutMinutes { get; set; } = 15;
}
