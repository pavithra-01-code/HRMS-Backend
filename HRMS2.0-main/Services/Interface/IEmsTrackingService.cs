using Hrms.Models.Ems;

namespace Hrms.Services.Interface;

public interface IEmsTrackingService
{
    Task<EmsMenuDto> GetMenuAsync(CancellationToken cancellationToken);

    Task<EmsBoardDto> GetBoardAsync(string scope, DateOnly date, int offsetMinutes, CancellationToken cancellationToken);

    Task<EmsTimelineDto> GetTimelineAsync(string scope, DateOnly date, int offsetMinutes, Guid employeeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmsScreenshotDto>> GetScreenshotsAsync(string scope, DateOnly date, int offsetMinutes, Guid? employeeId, CancellationToken cancellationToken);

    Task<EmsScreenshotDto> OpenScreenshotAsync(Guid id, CancellationToken cancellationToken);

    Task<EmsScreenshotFile?> OpenScreenshotFileAsync(Guid id, CancellationToken cancellationToken);

    Task<EmsDevicesDto> GetDevicesAsync(CancellationToken cancellationToken);

    Task<EmsDeviceRowDto> UpdateDeviceAsync(Guid id, EmsDeviceUpdateDto request, CancellationToken cancellationToken);

    Task<EmsSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);

    Task<EmsSettingsDto> SaveSettingsAsync(EmsSettingsDto request, CancellationToken cancellationToken);

    Task<EmsSettingsDto> RotateEnrollmentKeyAsync(CancellationToken cancellationToken);

    Task<EmsAgentConfigDto> GetAgentConfigAsync(string enrollmentKey, CancellationToken cancellationToken);

    Task<EmsIngestResultDto> IngestHeartbeatAsync(string enrollmentKey, EmsHeartbeatRequest request, CancellationToken cancellationToken);

    Task<EmsIngestResultDto> IngestActivityAsync(string enrollmentKey, EmsActivityIngestRequest request, CancellationToken cancellationToken);

    Task<EmsIngestResultDto> IngestScreenshotAsync(string enrollmentKey, EmsScreenshotIngestRequest request, CancellationToken cancellationToken);
}
