namespace Hrms.Models.System;

public sealed record IntegrationSummaryDto(
    int Total,
    int Connected,
    int Disconnected,
    int Inactive);

public sealed record IntegrationRowDto(
    Guid Id,
    string Name,
    string IntegrationType,
    string? Provider,
    string ConnectionStatus,
    DateTime? LastSyncDate,
    bool IsActive,
    bool IsPlaceholder);

public sealed record IntegrationDetailDto(
    Guid Id,
    string Name,
    string IntegrationType,
    string? Provider,
    string ConnectionStatus,
    DateTime? LastSyncDate,
    bool IsActive,
    bool IsPlaceholder,
    SmtpIntegrationConfigDto? Smtp,
    BiometricIntegrationConfigDto? Biometric);

public sealed record SmtpIntegrationConfigDto(
    bool Enabled,
    string Host,
    int Port,
    bool UseSsl,
    string? Username,
    bool HasPassword,
    string FromAddress,
    string FromName,
    bool IsEmailNotification);

public sealed record BiometricIntegrationConfigDto(
    Guid? VendorCompanyId,
    string DefaultTimeZoneId,
    int DuplicateWindowSeconds);

public sealed record SaveIntegrationDto(
    string? Name,
    string? Provider,
    bool IsActive,
    SaveSmtpIntegrationDto? Smtp,
    SaveBiometricIntegrationDto? Biometric);

public sealed record SaveSmtpIntegrationDto(
    bool Enabled,
    string Host,
    int Port,
    bool UseSsl,
    string? Username,
    /// <summary>Omit or leave empty to keep the existing password.</summary>
    string? Password,
    string FromAddress,
    string FromName,
    bool IsEmailNotification);

public sealed record SaveBiometricIntegrationDto(
    Guid? VendorCompanyId,
    string DefaultTimeZoneId,
    int DuplicateWindowSeconds);

public sealed record CreateIntegrationDto(string IntegrationType);

public sealed record IntegrationTestEmailDto(string ToEmail);
