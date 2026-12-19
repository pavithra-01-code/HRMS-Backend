using Hrms.Entities;

namespace Hrms.Services.Interface;

public interface IEmsAgentIngestService
{
    Task<object> CheckRemapAsync(string empCode, string primaryMac, EmsEnrollmentTicket? ticket, CancellationToken cancellationToken);

    Task<object> EnrollAsync(EmsAgentEnrollRequest request, EmsEnrollmentTicket? ticket, string clientIp, CancellationToken cancellationToken);

    Task<object?> HeartbeatAsync(long deviceId, string? localIp, string? agentVersion, string? sessionState, string clientIp, CancellationToken cancellationToken);

    Task<object> PushActivityAsync(long authDeviceId, EmsAgentActivityRequest dto, string clientIp, CancellationToken cancellationToken);

    Task<object> PushActivityBatchAsync(long authDeviceId, IReadOnlyList<EmsAgentActivityRequest> items, string clientIp, CancellationToken cancellationToken);

    Task<object> SaveScreenshotJsonAsync(long authDeviceId, EmsAgentScreenshotJsonRequest request, CancellationToken cancellationToken);

    Task<(string PlainTicket, DateTime ExpiresAtUtc)> MintLocalTicketAsync(
        long companyId,
        long employeeId,
        string employeeCode,
        string fullName,
        string? department,
        string? designation,
        string? location,
        int ttlMinutes,
        long? createdByUserId,
        CancellationToken cancellationToken);
}

public sealed record EmsAgentEnrollRequest(
    string FullName,
    string EmpCode,
    string Location,
    bool BlurScreenshots,
    string MachineName,
    string OsVersion,
    string AgentVersion,
    string? LocalIpAddress,
    List<string> MacAddresses,
    bool ConfirmRemap = false);

public sealed record EmsAgentActivityRequest(
    int DeviceId,
    DateTime TimestampUtc,
    string? LocalIpAddress,
    string? SessionState,
    byte MachineActiveSeconds,
    byte UserActiveSeconds,
    string? ForegroundProcess,
    string? WindowTitle,
    string? BrowserName,
    string? BrowserUrl,
    bool IsOfflineBuffered,
    string? ClientRecordId,
    int MouseEventDeltas = 0,
    int KeyboardEventCount = 0);

public sealed record EmsAgentScreenshotJsonRequest(
    int DeviceId,
    DateTime CapturedAtUtc,
    short ResolutionWidth,
    short ResolutionHeight,
    bool IsOfflineBuffered,
    string? ClientRecordId,
    bool BlurApplied,
    string ImageBase64);
