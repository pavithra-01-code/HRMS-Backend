using Hrms.Models.Ems;

namespace Hrms.Services.Interface;

public interface IEmsBridgeService
{
    Task<EmsBridgeDashboardDto> GetDashboardAsync(DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmsBridgeEmployeeRowDto>> GetEmployeesAsync(
        DateOnly date,
        string? department,
        string? search,
        CancellationToken cancellationToken);

    Task<object?> GetEmployeeActivityAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken);

    Task<object?> GetEmployeeApplicationsAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken);

    Task<object?> GetEmployeeWebsitesAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken);

    Task<EmsBridgeUsagePayloadDto> GetUsageAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? department,
        string? search,
        string? category,
        string? device,
        CancellationToken cancellationToken);

    Task<EmsBridgeAnalyticsPayloadDto> GetAnalyticsAsync(
        string tab,
        DateOnly startDate,
        DateOnly endDate,
        string? department,
        Guid? employeePublicId,
        string? device,
        string? search,
        CancellationToken cancellationToken);

    Task<object?> GetEmployeeScreenshotsAsync(
        Guid employeePublicId,
        DateOnly date,
        int? hour,
        bool allDay,
        CancellationToken cancellationToken);

    Task<(byte[] Bytes, string ContentType)> GetScreenshotImageAsync(
        Guid screenshotId,
        Guid employeePublicId,
        CancellationToken cancellationToken);

    Task<EmsMasterFleetHealthResponse> GetDevicesAsync(CancellationToken cancellationToken);

    Task<EmsMasterFleetDevice?> GetDeviceAsync(int deviceId, CancellationToken cancellationToken);

    Task RevokeDeviceAsync(int deviceId, CancellationToken cancellationToken);

    Task<EmsMasterReportPayload> GetReportAsync(
        string reportName,
        IReadOnlyDictionary<string, string?> query,
        CancellationToken cancellationToken);

    Task<EmsBridgeSettingsHealthDto> GetSettingsHealthAsync(CancellationToken cancellationToken);

    Task<EmsBridgeSettingsHealthDto> TestConnectionAsync(CancellationToken cancellationToken);

    Task<EmsBridgeEnrollmentTicketResultDto> MintEnrollmentTicketAsync(
        EmsBridgeEnrollmentTicketRequest request,
        CancellationToken cancellationToken);

    Task<EmsBridgeEnrollmentStatusDto> GetEnrollmentStatusAsync(Guid? employeePublicId, CancellationToken cancellationToken);

    Task<EmsBridgeAgentDownloadDto> GetAgentDownloadAsync(CancellationToken cancellationToken);

    Task<EmsMyAgentOverviewDto> GetMyAgentOverviewAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<EmsMyAgentDeviceDto>> GetMyAgentDevicesAsync(CancellationToken cancellationToken);
}