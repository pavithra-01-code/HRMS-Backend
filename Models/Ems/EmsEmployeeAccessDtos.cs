#nullable enable

namespace Hrms.Models.Ems;

public sealed record EmsEmployeeAccessStatsDto(
    int TotalEligibleEmployees,
    int EmsEnabledEmployees,
    int AgentsRegistered,
    int AgentsActive,
    int PendingInstallation,
    int DisabledEmployees,
    bool GlobalEmsEnabled,
    int EffectiveScreenshotIntervalSeconds);

public sealed record EmsEmployeeAccessListItemDto(
    Guid EmployeePublicId,
    string EmployeeCode,
    string FullName,
    string? Department,
    long? DepartmentId,
    string? Designation,
    string EmploymentStatus,
    bool IsActive,
    bool EmsAccessEnabled,
    string AccessSource,
    string AgentStatus,
    string TicketStatus,
    DateTime? TicketExpiresAtUtc,
    int RegisteredDeviceCount,
    DateTime? LastHeartbeatUtc,
    DateTime? LastActivityUtc,
    int? EmsEmployeeId,
    bool HasMapping);

public sealed record EmsEmployeeAccessListResultDto(
    IReadOnlyList<EmsEmployeeAccessListItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    EmsEmployeeAccessStatsDto Stats);

public sealed record EmsEmployeeAccessDeviceDto(
    int DeviceId,
    string? MachineName,
    string? OsVersion,
    string? AgentVersion,
    bool Online,
    bool IsAuthorized,
    DateTime? FirstRegisteredUtc,
    DateTime? LastHeartbeatUtc);

public sealed record EmsEmployeeAccessDetailDto(
    EmsEmployeeAccessListItemDto Summary,
    IReadOnlyList<EmsEmployeeAccessDeviceDto> Devices,
    IReadOnlyList<EmsEmployeeAccessTimelineStepDto> Timeline,
    int EffectiveScreenshotIntervalSeconds,
    string? EffectivePolicyNote);

public sealed record EmsEmployeeAccessTimelineStepDto(
    string Key,
    string Label,
    bool Completed,
    string? Detail,
    DateTime? AtUtc);

public sealed record EmsEmployeeAccessMutationRequest(Guid EmployeePublicId);

public sealed record EmsEmployeeAccessBulkRequest(IReadOnlyList<Guid> EmployeePublicIds);

public sealed record EmsEmployeeAccessBulkResultDto(
    int Requested,
    int Succeeded,
    int Skipped,
    IReadOnlyList<string> Messages);

public sealed record EmsDepartmentAccessRequest(long DepartmentId, bool Enabled);

public sealed record EmsDepartmentAccessPreviewDto(
    long DepartmentId,
    string DepartmentName,
    bool Enabled,
    int EligibleEmployeeCount,
    int WillEnableCount,
    int WillDisableCount,
    IReadOnlyList<EmsEmployeeAccessListItemDto> AffectedEmployees);

public sealed record EmsDepartmentAccessRowDto(
    long DepartmentId,
    string DepartmentName,
    bool IsEnabled,
    int EligibleEmployeeCount);

public sealed record EmsGlobalAccessRequest(bool Enabled);

public sealed record EmsEmployeeAccessTicketResultDto(
    Guid EmployeePublicId,
    string EmpCode,
    string? Ticket,
    bool TicketReleased,
    DateTime ExpiresAtUtc,
    string TicketStatus);
