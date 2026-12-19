using Hrms.Entities;

namespace Hrms.Services.Implementation.Ems;

/// <summary>Builds the exact JSON shape the Windows agent expects in enroll/register/heartbeat.</summary>
public static class EmsAgentProfileHelper
{
    public const string ProfileNormal = "Normal";
    public const string ProfileServerRemote = "ServerRemote";

    public static bool IsServerEmpCode(string? empCode) =>
        string.Equals(empCode?.Trim(), "SERVER", StringComparison.OrdinalIgnoreCase);

    public static string ResolveCaptureProfile(string? employeeCode) =>
        IsServerEmpCode(employeeCode) ? ProfileServerRemote : ProfileNormal;

    public static object BuildConfig(EmsDevice device, EmsPolicy? policy, string? employeeCode)
    {
        var profile = string.IsNullOrWhiteSpace(device.CaptureProfile)
            ? ResolveCaptureProfile(employeeCode)
            : device.CaptureProfile;
        var isServer = profile.Equals(ProfileServerRemote, StringComparison.OrdinalIgnoreCase);

        var interval = policy is null
            ? 300
            : Math.Clamp(policy.ScreenshotIntervalSeconds <= 0 ? 300 : policy.ScreenshotIntervalSeconds, 30, 900);
        var shots = policy is null
            ? 5
            : Math.Clamp(policy.ScreenshotsPerInterval <= 0 ? 5 : policy.ScreenshotsPerInterval, 1, 5);
        var idle = policy is null
            ? 300
            : Math.Clamp(policy.IdleThresholdSeconds <= 0 ? 300 : policy.IdleThresholdSeconds, 30, 3600);
        var blur = isServer ? false : (policy?.BlurScreenshots ?? device.BlurScreenshots);

        return new
        {
            activityPushIntervalSeconds = isServer ? 30 : 60,
            screenshotBaseIntervalSeconds = isServer ? 30 : interval,
            screenshotsPerInterval = isServer ? 1 : shots,
            screenshotJitterSeconds = isServer ? 5 : 30,
            screenshotWidth = 800,
            screenshotHeight = 450,
            screenshotJpegQuality = blur ? 45L : 75L,
            idleThresholdSeconds = idle,
            heartbeatIntervalSeconds = isServer ? 20 : 45,
            trackAllBrowserSites = true,
            blurScreenshots = blur,
            captureProfile = profile,
            trackRemoteAccess = isServer,
            updateCheckIntervalHours = 6,
            workdayStartMinutes = policy?.WorkdayStartMinutes ?? 540,
            workdayEndMinutes = policy?.WorkdayEndMinutes ?? 1080,
            trackWeekends = policy?.TrackWeekends ?? false,
        };
    }

    public static int ToAgentDeviceId(long id)
    {
        if (id <= 0 || id > int.MaxValue)
            throw new InvalidOperationException("Device id is out of agent protocol range.");
        return (int)id;
    }
}
