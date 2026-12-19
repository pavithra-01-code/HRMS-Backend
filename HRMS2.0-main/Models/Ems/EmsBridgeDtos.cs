#nullable enable

namespace Hrms.Models.Ems;

public sealed record EmsBridgeDashboardDto(
    string Date,
    EmsBridgeDashboardKpisDto Kpis,
    EmsBridgeFleetSummaryDto Fleet,
    IReadOnlyList<EmsBridgeProductivitySliceDto> ProductivityBreakdown,
    IReadOnlyList<EmsBridgeHourlyActiveDto> ActiveByHour,
    bool IntegrationEnabled = true,
    string? IntegrationMessage = null);

public sealed record EmsBridgeDashboardKpisDto(
    int TotalEmployees,
    int ActiveTrackedEmployees,
    int OnlineDevices,
    int TotalDevices,
    decimal SystemUptimePct,
    decimal UserActivePct,
    int LowActivityCount,
    int PendingEnrollmentCount,
    string? TotalTimeSpentFormatted,
    string? TotalMachineActiveFormatted,
    string? TotalUserActiveFormatted);

public sealed record EmsBridgeFleetSummaryDto(
    DateTime GeneratedUtc,
    int Total,
    int Online,
    int Offline);

public sealed record EmsBridgeProductivitySliceDto(string Key, string Label, long TotalSeconds);

public sealed record EmsBridgeHourlyActiveDto(
    string HourBlock,
    string? DisplayHour,
    int TotalSystemMinutes,
    int ActiveUserMinutes,
    int IdleMinutes);

public sealed record EmsBridgeEmployeeRowDto(
    Guid PublicId,
    int? EmsEmployeeId,
    string? EmpCode,
    string? FullName,
    string? Department,
    string? Designation,
    string? MachineName,
    string? LocalIp,
    string? CheckIn,
    string? CheckOut,
    long TotalDurationSeconds,
    string? TotalTimeSpent,
    decimal SystemProductivityPct,
    decimal UserActiveProductivityPct,
    string? Status);

public sealed record EmsBridgeEnrollmentTicketRequest(Guid? EmployeePublicId, int? TtlMinutes);

public sealed record EmsBridgeEnrollmentTicketResultDto(
    string? Ticket,
    DateTime ExpiresAtUtc,
    string EmpCode,
    bool TicketReleased);

public sealed record EmsBridgeEnrollmentStatusDto(
    Guid EmployeePublicId,
    string EmployeeCode,
    bool HasMapping,
    int? EmsEmployeeId,
    bool DeviceOnline,
    bool DeviceAuthorized,
    string? MachineName,
    DateTime? LastHeartbeatUtc,
    string? AgentVersion,
    bool AccessEnabled = false,
    string? AccessSource = null,
    string? AccessDeniedReason = null,
    string? AgentStatus = null,
    string? TicketStatus = null,
    DateTime? TicketExpiresAtUtc = null,
    int RegisteredDeviceCount = 0,
    int EffectiveScreenshotIntervalSeconds = 300);

public sealed record EmsBridgeSettingsHealthDto(
    bool IntegrationEnabled,
    string? EmsMasterBaseUrl,
    string? ConfiguredAgentVersion,
    bool AgentInstallerConfigured,
    EmsMasterHealthProbeDto? EmsMasterHealth,
    EmsBridgeSettingsCapabilitiesDto? Capabilities = null,
    string? IngestMode = null,
    bool NativeAgentIngestEnabled = false);

public sealed record EmsMasterHealthProbeDto(
    bool Reachable,
    string? Status,
    string? Detail,
    long? LatencyMilliseconds = null,
    DateTime? CheckedAtUtc = null);

public sealed record EmsBridgeSettingsCapabilitiesDto(
    int DefaultEnrollmentTicketTtlMinutes,
    int MaxEnrollmentTicketTtlMinutes,
    bool EnrollmentTicketsAreSingleUse,
    bool DeviceAuthorizationSupported,
    int EmsMasterScreenshotRetentionDays,
    int EmsMasterActivityRetentionDays,
    bool AutomaticDeviceRevokeSupported,
    bool AgentUpdatePolicySupported,
    bool CaptureOnLockSleepSupported,
    bool AuditLogRetentionConfigurable,
    int EffectiveScreenshotIntervalSeconds = 300);

public sealed record EmsBridgeAgentDownloadDto(string FullPath, string FileName, string ContentType);

/// <summary>Employee self-service EMS Agent overview for /me/ems-agent.</summary>
public sealed record EmsMyAgentOverviewDto(
    Guid EmployeePublicId,
    string EmployeeCode,
    string FullName,
    bool IntegrationEnabled,
    bool AccessEnabled,
    string AccessState,
    string? AccessSource,
    string? AccessMessage,
    string OverallAgentStatus,
    int RegisteredDeviceCount,
    int ActiveDeviceCount,
    int ActiveEnrollmentTicketCount,
    int EffectiveScreenshotIntervalSeconds,
    bool InstallerAvailable,
    string? ConfiguredAgentVersion,
    bool FleetAvailable,
    string? FleetMessage,
    EmsMyAgentPolicyDto Policy,
    EmsMyAgentEnrollmentDto Enrollment,
    IReadOnlyList<EmsMyAgentDeviceDto> Devices);

public sealed record EmsMyAgentPolicyDto(
    int ScreenshotIntervalSeconds,
    bool ActivityTracking,
    bool ApplicationUsage,
    bool WebsiteUsage,
    string ScreenshotIntervalLabel);

public sealed record EmsMyAgentEnrollmentDto(
    string TicketStatus,
    string? MaskedTicketId,
    DateTime? GeneratedAtUtc,
    DateTime? ExpiresAtUtc,
    bool CanGenerateTicket,
    string? Guidance);

public sealed record EmsMyAgentDeviceDto(
    int DeviceId,
    string? MachineName,
    string? OsVersion,
    string? AgentVersion,
    string EnrollmentStatus,
    string AgentStatus,
    bool Online,
    bool IsAuthorized,
    DateTime? FirstRegisteredUtc,
    DateTime? LastHeartbeatUtc);

public sealed record EmsMasterReportPayload(byte[] Body, string ContentType, string? FileName);

public sealed record EmsBridgeUsageApplicationRowDto(
    Guid? EmployeePublicId,
    string? EmpCode,
    string? FullName,
    string? Department,
    string Application,
    string? ProcessName,
    string Category,
    string? DeviceName,
    long TotalSeconds,
    string? FirstActive,
    string? LastActive,
    int SampleCount);

public sealed record EmsBridgeUsageWebsiteRowDto(
    Guid? EmployeePublicId,
    string? EmpCode,
    string? FullName,
    string? Department,
    string Domain,
    string Category,
    string? DeviceName,
    long TotalSeconds,
    int VisitCount,
    string? FirstVisited,
    string? LastVisited);

public sealed record EmsBridgeUsageSummaryDto(
    int TotalApplications,
    long TotalApplicationSeconds,
    long ProductiveApplicationSeconds,
    int TotalWebsites,
    long TotalWebsiteSeconds);

public sealed record EmsBridgeUsagePayloadDto(
    string StartDate,
    string EndDate,
    EmsBridgeUsageSummaryDto Summary,
    IReadOnlyList<EmsBridgeUsageApplicationRowDto> Applications,
    IReadOnlyList<EmsBridgeUsageWebsiteRowDto> Websites);

public sealed record EmsBridgeAnalyticsKpiDto(
    decimal ProductivePct,
    decimal NeutralPct,
    decimal NonProductivePct,
    long TotalTrackedSeconds,
    int EmployeesTracked);

public sealed record EmsBridgeAnalyticsTrendPointDto(
    string Date,
    decimal ProductivePct,
    decimal NeutralPct,
    decimal NonProductivePct,
    long TotalSeconds);

public sealed record EmsBridgeAnalyticsEmployeeProductivityDto(
    Guid? EmployeePublicId,
    string? EmpCode,
    string? FullName,
    string? Department,
    string? DeviceName,
    long ProductiveSeconds,
    long NeutralSeconds,
    long NonProductiveSeconds,
    long TotalSeconds,
    decimal ProductivityPct,
    string ProductivityLabel);

public sealed record EmsBridgeAnalyticsDepartmentProductivityDto(
    string Department,
    int EmployeeCount,
    long ProductiveSeconds,
    long NeutralSeconds,
    long NonProductiveSeconds,
    long TotalSeconds,
    decimal ProductivityPct);

public sealed record EmsBridgeAnalyticsActivityRowDto(
    Guid? EmployeePublicId,
    string? EmpCode,
    string? FullName,
    string? Department,
    string? DeviceName,
    string? ActivityDate,
    long ActiveSeconds,
    long IdleSeconds,
    long TotalSeconds,
    string? FirstActivity,
    string? LastActivity,
    decimal ActivityPct);

public sealed record EmsBridgeAnalyticsDeviceSummaryDto(
    int Total,
    int Online,
    int Offline,
    int Revoked);

public sealed record EmsBridgeAnalyticsPayloadDto(
    string Tab,
    string StartDate,
    string EndDate,
    EmsBridgeAnalyticsKpiDto? ProductivityKpis,
    IReadOnlyList<EmsBridgeProductivitySliceDto> ProductivityDistribution,
    IReadOnlyList<EmsBridgeAnalyticsTrendPointDto> ProductivityTrend,
    IReadOnlyList<EmsBridgeAnalyticsEmployeeProductivityDto> EmployeeProductivity,
    IReadOnlyList<EmsBridgeAnalyticsDepartmentProductivityDto> DepartmentProductivity,
    EmsBridgeUsageSummaryDto? UsageSummary,
    IReadOnlyList<EmsBridgeUsageApplicationRowDto> Applications,
    IReadOnlyList<EmsBridgeUsageWebsiteRowDto> Websites,
    IReadOnlyList<EmsBridgeAnalyticsActivityRowDto> Activity,
    EmsBridgeAnalyticsDeviceSummaryDto? DeviceSummary,
    IReadOnlyList<EmsMasterFleetDevice> Devices);