namespace Hrms.Models.Ems;

public sealed record EmsMenuItemDto(string Key, string Label);

public sealed record EmsMenuDto(
    bool TrackingEnabled,
    bool SelfView,
    string? Notice,
    IReadOnlyList<EmsMenuItemDto> Items);

public sealed record EmsPersonRowDto(
    Guid EmployeeId,
    string Name,
    string Code,
    string? Department,
    int ActiveSeconds,
    int IdleSeconds,
    int ProductiveSeconds,
    int AppCount,
    int ScreenshotCount,
    bool Online,
    DateTime? LastSeenUtc,
    int ProductivityPercent);

public sealed record EmsBoardDto(
    string Scope,
    string Date,
    bool TrackingEnabled,
    string? Notice,
    string WorkWindow,
    string? Hint,
    int ActiveSeconds,
    int IdleSeconds,
    int ProductiveSeconds,
    int OnlineCount,
    int ProductivityPercent,
    IReadOnlyList<EmsPersonRowDto> People);

public sealed record EmsSampleDto(
    DateTime TimestampUtc,
    int ActiveSeconds,
    string? AppName,
    string? Domain,
    string? WindowTitle,
    string? Category);

public sealed record EmsAppRowDto(string Name, string? Domain, int Seconds, string? Category);

public sealed record EmsTimelineDto(
    Guid EmployeeId,
    string Name,
    string Code,
    IReadOnlyList<EmsSampleDto> Samples,
    IReadOnlyList<EmsAppRowDto> Apps);

public sealed record EmsScreenshotDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    DateTime CapturedAtUtc,
    string RelativePath,
    bool Blurred,
    int ViewCount);

public sealed record EmsDeviceRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string MachineName,
    string? AgentVersion,
    DateTime? LastHeartbeatUtc,
    bool Online,
    bool IsAuthorized,
    string? OsVersion,
    string? LocalIp);

public sealed record EmsDevicesDto(bool CanManage, IReadOnlyList<EmsDeviceRowDto> Devices);

public sealed class EmsDeviceUpdateDto
{
    public bool IsAuthorized { get; set; }
}

public sealed class EmsPolicyDto
{
    public bool Enabled { get; set; } = true;

    public bool SelfView { get; set; } = true;

    public bool BlurScreenshots { get; set; } = true;

    public bool TrackWeekends { get; set; }

    public int RetentionDays { get; set; } = 30;

    public int IdleThresholdSeconds { get; set; } = 300;

    public int ScreenshotIntervalSeconds { get; set; } = 300;

    /// <summary>Screenshots taken within each interval. Product default: 5 every 5 minutes.</summary>
    public int ScreenshotsPerInterval { get; set; } = 5;

    public int WorkdayStartMinutes { get; set; } = 540;

    public int WorkdayEndMinutes { get; set; } = 1080;

    public string? NoticeText { get; set; }
}

public sealed class EmsMenuGrantDto
{
    public string RoleKey { get; set; } = "";

    public string MenuKey { get; set; } = "";

    public bool IsEnabled { get; set; }
}

public sealed class EmsVisibilityGrantDto
{
    public string RoleKey { get; set; } = "";

    public string FeatureKey { get; set; } = "";

    public bool IsEnabled { get; set; } = true;
}

public sealed class EmsCategoryDto
{
    public string Kind { get; set; } = "App";

    public string Pattern { get; set; } = "";

    public string Category { get; set; } = "Neutral";

    public decimal Weight { get; set; } = 0.5m;
}

public sealed class EmsSettingsDto
{
    public bool CanEdit { get; set; }

    public string? EnrollmentKey { get; set; }

    public EmsPolicyDto Policy { get; set; } = new();

    public List<EmsMenuGrantDto> Grants { get; set; } = [];

    /// <summary>Who can see Screenshots / AppUsage / Reports. Configured by HR or Super Admin.</summary>
    public List<EmsVisibilityGrantDto> VisibilityGrants { get; set; } = [];

    public List<EmsCategoryDto> Categories { get; set; } = [];
}

public sealed record EmsAgentConfigDto(
    bool Enabled,
    bool BlurScreenshots,
    bool TrackWeekends,
    int RetentionDays,
    int IdleThresholdSeconds,
    int ScreenshotIntervalSeconds,
    int ScreenshotsPerInterval,
    int WorkdayStartMinutes,
    int WorkdayEndMinutes,
    string? Notice);

public sealed class EmsHeartbeatRequest
{
    public string EmployeeCode { get; set; } = "";

    public string MachineName { get; set; } = "";

    public string? AgentVersion { get; set; }

    public string? OsVersion { get; set; }

    public string? LocalIp { get; set; }
}

public sealed class EmsActivitySampleRequest
{
    public DateTime TimestampUtc { get; set; }

    public int UserActiveSeconds { get; set; }

    public int MachineActiveSeconds { get; set; }

    public string? AppName { get; set; }

    public string? Domain { get; set; }

    public string? WindowTitle { get; set; }
}

public sealed class EmsActivityIngestRequest
{
    public string EmployeeCode { get; set; } = "";

    public string MachineName { get; set; } = "";

    public string? AgentVersion { get; set; }

    public List<EmsActivitySampleRequest> Samples { get; set; } = [];
}

public sealed class EmsScreenshotIngestRequest
{
    public string EmployeeCode { get; set; } = "";

    public string MachineName { get; set; } = "";

    public DateTime CapturedAtUtc { get; set; }

    public string RelativePath { get; set; } = "";

    /// <summary>Optional JPEG or PNG, base64. Stored as a file, not in SQL. Maximum 2 MB.</summary>
    public string? ImageBase64 { get; set; }
}

public sealed record EmsScreenshotFile(string FullPath, string ContentType);

public sealed record EmsIngestResultDto(int Accepted);
