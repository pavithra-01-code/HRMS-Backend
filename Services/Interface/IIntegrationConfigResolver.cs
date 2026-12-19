using Hrms.Constant.Options;
using Hrms.Options;

namespace Hrms.Services.Interface;

/// <summary>
/// Resolves SMTP / notification / biometric settings from plt.Integration (DB) with appsettings fallback.
/// </summary>
public interface IIntegrationConfigResolver
{
    Task<SmtpOptions> GetSmtpAsync(long? companyId, CancellationToken cancellationToken = default);
    Task<NotificationOptions> GetNotificationAsync(long? companyId, CancellationToken cancellationToken = default);
    Task<BiometricOptions> GetBiometricAsync(long? companyId, CancellationToken cancellationToken = default);

    /// <summary>Sync snapshot for cheap IsConfigured checks.</summary>
    SmtpOptions GetSmtp(long? companyId);

    NotificationOptions GetNotification(long? companyId);
    BiometricOptions GetBiometric(long? companyId);
}
