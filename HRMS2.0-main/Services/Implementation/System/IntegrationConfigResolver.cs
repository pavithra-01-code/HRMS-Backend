using System.Text.Json;
using Hrms.Constant.Options;
using Hrms.DBContext;
using Hrms.Options;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.SystemDesk;

public sealed class IntegrationConfigResolver(
    HrmsDbContext db,
    IDataProtectionProvider protectionProvider,
    IOptions<SmtpOptions> smtpFallback,
    IOptions<NotificationOptions> notificationFallback,
    IOptions<BiometricOptions> biometricFallback) : IIntegrationConfigResolver
{
    readonly IDataProtector _protector = protectionProvider.CreateProtector("Hrms.IntegrationConfig.v1");
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public Task<SmtpOptions> GetSmtpAsync(long? companyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetSmtp(companyId));

    public Task<NotificationOptions> GetNotificationAsync(long? companyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetNotification(companyId));

    public Task<BiometricOptions> GetBiometricAsync(long? companyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(GetBiometric(companyId));

    public SmtpOptions GetSmtp(long? companyId)
    {
        var stored = ReadSmtpConfig(companyId);
        if (stored is null) return CloneSmtp(smtpFallback.Value);

        var fallback = smtpFallback.Value;
        return new SmtpOptions
        {
            Enabled = stored.Enabled,
            Host = NullIfEmpty(stored.Host) ?? fallback.Host,
            Port = stored.Port > 0 ? stored.Port : fallback.Port,
            UseSsl = stored.UseSsl,
            Username = NullIfEmpty(stored.Username) ?? fallback.Username,
            Password = NullIfEmpty(stored.Password) ?? fallback.Password,
            FromAddress = NullIfEmpty(stored.FromAddress) ?? fallback.FromAddress,
            FromName = NullIfEmpty(stored.FromName) ?? fallback.FromName
        };
    }

    public NotificationOptions GetNotification(long? companyId)
    {
        var stored = ReadSmtpConfig(companyId);
        if (stored is null) return new NotificationOptions { IsEmailNotification = notificationFallback.Value.IsEmailNotification };
        return new NotificationOptions { IsEmailNotification = stored.IsEmailNotification };
    }

    public BiometricOptions GetBiometric(long? companyId)
    {
        var stored = ReadBiometricConfig(companyId);
        if (stored is null) return CloneBiometric(biometricFallback.Value);
        return new BiometricOptions
        {
            VendorCompanyId = stored.VendorCompanyId ?? biometricFallback.Value.VendorCompanyId,
            DefaultTimeZoneId = string.IsNullOrWhiteSpace(stored.DefaultTimeZoneId)
                ? biometricFallback.Value.DefaultTimeZoneId
                : stored.DefaultTimeZoneId.Trim(),
            DuplicateWindowSeconds = stored.DuplicateWindowSeconds > 0
                ? stored.DuplicateWindowSeconds
                : biometricFallback.Value.DuplicateWindowSeconds
        };
    }

    public string ProtectConfig(string json) => _protector.Protect(json);

    public string? UnprotectConfig(string? encrypted)
    {
        if (string.IsNullOrWhiteSpace(encrypted)) return null;
        try
        {
            return _protector.Unprotect(encrypted);
        }
        catch
        {
            // Allow plain JSON written before encryption was enabled.
            if (encrypted.TrimStart().StartsWith('{')) return encrypted;
            return null;
        }
    }

    SmtpStoredConfig? ReadSmtpConfig(long? companyId)
    {
        if (companyId is null or <= 0) return null;
        var row = db.Integrations.AsNoTracking()
            .Where(item => item.CompanyId == companyId
                           && !item.IsDeleted
                           && item.IsActive
                           && item.IntegrationType == IntegrationCatalog.Smtp)
            .Select(item => item.ConfigEncrypted)
            .FirstOrDefault();
        var json = UnprotectConfig(row);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<SmtpStoredConfig>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    BiometricStoredConfig? ReadBiometricConfig(long? companyId)
    {
        if (companyId is null or <= 0) return null;
        var row = db.Integrations.AsNoTracking()
            .Where(item => item.CompanyId == companyId
                           && !item.IsDeleted
                           && item.IsActive
                           && item.IntegrationType == IntegrationCatalog.Attendance)
            .Select(item => item.ConfigEncrypted)
            .FirstOrDefault();
        var json = UnprotectConfig(row);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<BiometricStoredConfig>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    static SmtpOptions CloneSmtp(SmtpOptions source) => new()
    {
        Enabled = source.Enabled,
        Host = source.Host,
        Port = source.Port,
        UseSsl = source.UseSsl,
        Username = source.Username,
        Password = source.Password,
        FromAddress = source.FromAddress,
        FromName = source.FromName
    };

    static BiometricOptions CloneBiometric(BiometricOptions source) => new()
    {
        VendorCompanyId = source.VendorCompanyId,
        DefaultTimeZoneId = source.DefaultTimeZoneId,
        DuplicateWindowSeconds = source.DuplicateWindowSeconds
    };

    static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class SmtpStoredConfig
    {
        public bool Enabled { get; set; } = true;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string FromAddress { get; set; } = string.Empty;
        public string FromName { get; set; } = "Aetram HRMS";
        public bool IsEmailNotification { get; set; } = true;
    }

    public sealed class BiometricStoredConfig
    {
        public Guid? VendorCompanyId { get; set; }
        public string DefaultTimeZoneId { get; set; } = "India Standard Time";
        public int DuplicateWindowSeconds { get; set; } = 30;
    }
}
