using System.Text.Json;
using Hrms.Platform.Auth;
using Hrms.Services.Implementation.Biometric;

namespace Hrms.Services.Interface;

public interface IBiometricIngestService
{
    Task<BiometricPunchResultDto> IngestAsync(
        BiometricPunchRequest request,
        BiometricDeviceAuthContext? device,
        long companyId,
        string source,
        CancellationToken cancellationToken);

    Task<BiometricBulkResultDto> IngestBulkAsync(
        IReadOnlyList<BiometricPunchRequest> requests,
        BiometricDeviceAuthContext? device,
        long companyId,
        string source,
        CancellationToken cancellationToken);

    Task<long?> ResolveVendorCompanyIdAsync(CancellationToken cancellationToken);
}

public sealed record BiometricPunchResultDto(
    string EmployeeCode,
    string? DeviceId,
    string PunchType,
    string? PunchTime,
    string Status,
    string Message);

public sealed record BiometricBulkResultDto(
    int Accepted,
    int Processed,
    int Failed,
    string Message,
    IReadOnlyList<BiometricPunchResultDto> Results);
