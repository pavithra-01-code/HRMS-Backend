using Hrms.Models.Ems;

namespace Hrms.Services.Interface;

public interface IEmsMasterClient
{
    Task<EmsMasterTrackerSummary> GetTrackerSummaryAsync(DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmsMasterTrackerEmployeeRow>> GetTrackerEmployeesAsync(
        DateOnly date,
        string? department,
        CancellationToken cancellationToken);

    Task<EmsMasterEmployeeDetailResponse> GetEmployeeDetailAsync(
        int emsEmployeeId,
        DateOnly date,
        CancellationToken cancellationToken);

    Task<object?> GetEmployeeScreenshotsAsync(
        int emsEmployeeId,
        DateOnly date,
        int? hour,
        bool allDay,
        CancellationToken cancellationToken);

    Task<(byte[] Bytes, string ContentType)> GetScreenshotImageAsync(
        Guid screenshotId,
        int emsEmployeeId,
        CancellationToken cancellationToken);

    Task<object?> GetEmployeeApplicationsAsync(int emsEmployeeId, DateOnly date, CancellationToken cancellationToken);

    Task<object?> GetEmployeeUrlsAsync(int emsEmployeeId, DateOnly date, CancellationToken cancellationToken);

    Task<EmsMasterFleetHealthResponse> GetFleetHealthAsync(CancellationToken cancellationToken);

    Task<EmsMasterReportPayload> GetReportAsync(
        string reportName,
        IReadOnlyDictionary<string, string?> query,
        CancellationToken cancellationToken);

    Task<EmsMasterEnrollmentTicketResponse> MintEnrollmentTicketAsync(
        string empCode,
        string fullName,
        string? department,
        string? designation,
        string? location,
        int ttlMinutes,
        CancellationToken cancellationToken);

    Task RevokeDeviceAsync(int deviceId, CancellationToken cancellationToken);

    Task<EmsMasterHealthProbeDto> GetHealthAsync(CancellationToken cancellationToken);
}