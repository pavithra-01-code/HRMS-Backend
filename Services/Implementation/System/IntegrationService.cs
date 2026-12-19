using System.Text.Json;
using Hrms.Constant;
using Hrms.Constant.Options;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.System;
using Hrms.Options;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.SystemDesk;

public sealed class IntegrationService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IntegrationConfigResolver resolver,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpFallback,
    IOptions<NotificationOptions> notificationFallback,
    IOptions<BiometricOptions> biometricFallback) : IIntegrationService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<(IReadOnlyList<IntegrationRowDto> Items, IntegrationSummaryDto Summary)> ListAsync(
        CancellationToken cancellationToken)
    {
        await EnsureCatalogSeededAsync(cancellationToken);
        var rows = await db.Integrations.AsNoTracking()
            .Where(row => row.CompanyId == CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .ToListAsync(cancellationToken);

        var items = rows.Select(MapRow).ToList();
        var summary = new IntegrationSummaryDto(
            items.Count,
            items.Count(item => item.ConnectionStatus == "Connected"),
            items.Count(item => item.ConnectionStatus == "Disconnected"),
            items.Count(item => item.ConnectionStatus == "Inactive"));
        return (items, summary);
    }

    public async Task<IntegrationDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await EnsureCatalogSeededAsync(cancellationToken);
        var row = await RequireAsync(id, cancellationToken);
        return MapDetail(row);
    }

    public async Task<IntegrationDetailDto> SaveAsync(Guid id, SaveIntegrationDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireAsync(id, cancellationToken);
        var catalog = IntegrationCatalog.Find(row.IntegrationType)
            ?? throw new InvalidOperationException("Unknown integration type.");

        if (catalog.Placeholder)
            throw new InvalidOperationException("This integration is not configurable yet.");

        if (!string.IsNullOrWhiteSpace(dto.Name))
            row.Name = dto.Name.Trim();
        if (dto.Provider is not null)
            row.Provider = string.IsNullOrWhiteSpace(dto.Provider) ? catalog.DefaultProvider : dto.Provider.Trim();
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;

        if (row.IntegrationType == IntegrationCatalog.Smtp)
        {
            if (dto.Smtp is null) throw new InvalidOperationException("SMTP settings are required.");
            var existing = ReadSmtpStored(row) ?? SeedSmtpFromFallback();
            var password = string.IsNullOrWhiteSpace(dto.Smtp.Password)
                ? existing.Password
                : dto.Smtp.Password.Trim();
            var stored = new IntegrationConfigResolver.SmtpStoredConfig
            {
                Enabled = dto.Smtp.Enabled,
                Host = Required(dto.Smtp.Host, "Host"),
                Port = dto.Smtp.Port is > 0 and <= 65535 ? dto.Smtp.Port : 587,
                UseSsl = dto.Smtp.UseSsl,
                Username = dto.Smtp.Username?.Trim(),
                Password = password,
                FromAddress = Required(dto.Smtp.FromAddress, "From address"),
                FromName = string.IsNullOrWhiteSpace(dto.Smtp.FromName) ? "Aetram HRMS" : dto.Smtp.FromName.Trim(),
                IsEmailNotification = dto.Smtp.IsEmailNotification
            };
            row.ConfigEncrypted = resolver.ProtectConfig(JsonSerializer.Serialize(stored, JsonOptions));
        }
        else if (row.IntegrationType == IntegrationCatalog.Attendance)
        {
            if (dto.Biometric is null) throw new InvalidOperationException("Biometric settings are required.");
            var window = Math.Clamp(dto.Biometric.DuplicateWindowSeconds, 0, 300);
            var stored = new IntegrationConfigResolver.BiometricStoredConfig
            {
                VendorCompanyId = dto.Biometric.VendorCompanyId,
                DefaultTimeZoneId = string.IsNullOrWhiteSpace(dto.Biometric.DefaultTimeZoneId)
                    ? "India Standard Time"
                    : dto.Biometric.DefaultTimeZoneId.Trim(),
                DuplicateWindowSeconds = window
            };
            row.ConfigEncrypted = resolver.ProtectConfig(JsonSerializer.Serialize(stored, JsonOptions));
        }

        await db.SaveChangesAsync(cancellationToken);
        return MapDetail(row);
    }

    public async Task<IntegrationRowDto> CreateFromCatalogAsync(CreateIntegrationDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var catalog = IntegrationCatalog.Find(dto.IntegrationType)
            ?? throw new InvalidOperationException("Choose a known integration type.");

        var existing = await db.Integrations
            .FirstOrDefaultAsync(
                row => row.CompanyId == CompanyId
                       && !row.IsDeleted
                       && row.IntegrationType == catalog.IntegrationType,
                cancellationToken);
        if (existing is not null)
            throw new InvalidOperationException($"{catalog.Name} is already listed for this company.");

        var row = BuildSeedRow(catalog);
        db.Integrations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return MapRow(row);
    }

    public async Task<string> TestEmailAsync(Guid id, IntegrationTestEmailDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireAsync(id, cancellationToken);
        if (row.IntegrationType != IntegrationCatalog.Smtp)
            throw new InvalidOperationException("Test email is only available for Email Service.");
        if (!row.IsActive)
            throw new InvalidOperationException("Activate the Email Service integration before testing.");

        var email = Required(dto.ToEmail, "Email address");
        try
        {
            await emailSender.SendAsync(
                email,
                "Aetram HRMS — integration test",
                "<p>This is a test email from the Integrations page. SMTP is connected.</p>",
                cancellationToken);
            row.LastSyncDate = DateTime.UtcNow;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
            await db.SaveChangesAsync(cancellationToken);
            return "Test email sent successfully.";
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"SMTP test failed: {ex.Message}");
        }
    }

    async Task EnsureCatalogSeededAsync(CancellationToken cancellationToken)
    {
        var existingTypes = await db.Integrations.AsNoTracking()
            .Where(row => row.CompanyId == CompanyId && !row.IsDeleted)
            .Select(row => row.IntegrationType)
            .ToListAsync(cancellationToken);
        var existingSet = new HashSet<string>(existingTypes, StringComparer.OrdinalIgnoreCase);
        var added = false;
        foreach (var catalog in IntegrationCatalog.All)
        {
            if (existingSet.Contains(catalog.IntegrationType)) continue;
            db.Integrations.Add(BuildSeedRow(catalog));
            added = true;
        }

        if (added) await db.SaveChangesAsync(cancellationToken);
    }

    Integration BuildSeedRow(IntegrationCatalog.CatalogItem catalog)
    {
        string? config = null;
        var isActive = !catalog.Placeholder;
        if (catalog.IntegrationType == IntegrationCatalog.Smtp)
        {
            config = resolver.ProtectConfig(JsonSerializer.Serialize(SeedSmtpFromFallback(), JsonOptions));
            isActive = smtpFallback.Value.Enabled;
        }
        else if (catalog.IntegrationType == IntegrationCatalog.Attendance)
        {
            var bio = biometricFallback.Value;
            var stored = new IntegrationConfigResolver.BiometricStoredConfig
            {
                VendorCompanyId = bio.VendorCompanyId,
                DefaultTimeZoneId = bio.DefaultTimeZoneId,
                DuplicateWindowSeconds = bio.DuplicateWindowSeconds
            };
            config = resolver.ProtectConfig(JsonSerializer.Serialize(stored, JsonOptions));
        }

        return new Integration
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            Name = catalog.Name,
            IntegrationType = catalog.IntegrationType,
            Provider = catalog.DefaultProvider,
            ConfigEncrypted = config,
            IsActive = isActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
    }

    IntegrationConfigResolver.SmtpStoredConfig SeedSmtpFromFallback()
    {
        var smtp = smtpFallback.Value;
        return new IntegrationConfigResolver.SmtpStoredConfig
        {
            Enabled = smtp.Enabled,
            Host = smtp.Host,
            Port = smtp.Port,
            UseSsl = smtp.UseSsl,
            Username = smtp.Username,
            Password = smtp.Password,
            FromAddress = smtp.FromAddress,
            FromName = smtp.FromName,
            IsEmailNotification = notificationFallback.Value.IsEmailNotification
        };
    }

    IntegrationConfigResolver.SmtpStoredConfig? ReadSmtpStored(Integration row)
    {
        var json = resolver.UnprotectConfig(row.ConfigEncrypted);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<IntegrationConfigResolver.SmtpStoredConfig>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    IntegrationConfigResolver.BiometricStoredConfig? ReadBiometricStored(Integration row)
    {
        var json = resolver.UnprotectConfig(row.ConfigEncrypted);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<IntegrationConfigResolver.BiometricStoredConfig>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    async Task<Integration> RequireAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Integrations.FirstOrDefaultAsync(
            row => row.PublicId == id && row.CompanyId == CompanyId && !row.IsDeleted,
            cancellationToken)
        ?? throw new KeyNotFoundException("Integration was not found.");

    IntegrationRowDto MapRow(Integration row)
    {
        var catalog = IntegrationCatalog.Find(row.IntegrationType);
        var placeholder = catalog?.Placeholder == true;
        return new IntegrationRowDto(
            row.PublicId,
            row.Name,
            row.IntegrationType,
            row.Provider,
            ConnectionStatus(row, catalog),
            row.LastSyncDate,
            row.IsActive,
            placeholder);
    }

    IntegrationDetailDto MapDetail(Integration row)
    {
        var catalog = IntegrationCatalog.Find(row.IntegrationType);
        var placeholder = catalog?.Placeholder == true;
        SmtpIntegrationConfigDto? smtp = null;
        BiometricIntegrationConfigDto? biometric = null;

        if (row.IntegrationType == IntegrationCatalog.Smtp)
        {
            var stored = ReadSmtpStored(row) ?? SeedSmtpFromFallback();
            smtp = new SmtpIntegrationConfigDto(
                stored.Enabled,
                stored.Host,
                stored.Port,
                stored.UseSsl,
                stored.Username,
                !string.IsNullOrWhiteSpace(stored.Password),
                stored.FromAddress,
                stored.FromName,
                stored.IsEmailNotification);
        }
        else if (row.IntegrationType == IntegrationCatalog.Attendance)
        {
            var stored = ReadBiometricStored(row) ?? new IntegrationConfigResolver.BiometricStoredConfig
            {
                VendorCompanyId = biometricFallback.Value.VendorCompanyId,
                DefaultTimeZoneId = biometricFallback.Value.DefaultTimeZoneId,
                DuplicateWindowSeconds = biometricFallback.Value.DuplicateWindowSeconds
            };
            biometric = new BiometricIntegrationConfigDto(
                stored.VendorCompanyId,
                stored.DefaultTimeZoneId,
                stored.DuplicateWindowSeconds);
        }

        return new IntegrationDetailDto(
            row.PublicId,
            row.Name,
            row.IntegrationType,
            row.Provider,
            ConnectionStatus(row, catalog),
            row.LastSyncDate,
            row.IsActive,
            placeholder,
            smtp,
            biometric);
    }

    string ConnectionStatus(Integration row, IntegrationCatalog.CatalogItem? catalog)
    {
        if (!row.IsActive || catalog?.Placeholder == true) return "Inactive";

        if (row.IntegrationType == IntegrationCatalog.Smtp)
        {
            var stored = ReadSmtpStored(row);
            if (stored is null)
            {
                return smtpFallback.Value.IsConfigured && notificationFallback.Value.IsEmailNotification
                    ? "Connected"
                    : "Disconnected";
            }

            if (!stored.Enabled || !stored.IsEmailNotification) return "Inactive";
            var configured = !string.IsNullOrWhiteSpace(stored.Host)
                             && !string.IsNullOrWhiteSpace(stored.FromAddress)
                             && !string.IsNullOrWhiteSpace(stored.Username)
                             && !string.IsNullOrWhiteSpace(stored.Password);
            return configured ? "Connected" : "Disconnected";
        }

        if (row.IntegrationType == IntegrationCatalog.Attendance)
        {
            var stored = ReadBiometricStored(row);
            var vendorId = stored?.VendorCompanyId ?? biometricFallback.Value.VendorCompanyId;
            return vendorId is Guid id && id != Guid.Empty ? "Connected" : "Disconnected";
        }

        return "Inactive";
    }

    void RequireWrite()
    {
        if (!currentUser.IsSystemAdmin && !currentUser.Permissions.Contains(Permissions.Settings.Edit))
            throw new InvalidOperationException("You cannot change system records.");
    }

    static string Required(string? value, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException($"{label} is required.");
        return text;
    }
}
