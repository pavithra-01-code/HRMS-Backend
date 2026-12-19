namespace Hrms.Services.Implementation.SystemDesk;

public static class IntegrationCatalog
{
    public const string Smtp = "SMTP";
    public const string Sms = "SMS";
    public const string Attendance = "Attendance";
    public const string Payroll = "Payroll";
    public const string Messaging = "Messaging";

    public static readonly CatalogItem[] All =
    [
        new(Smtp, "Email Service", "Microsoft 365", Placeholder: false),
        new(Sms, "SMS Gateway", "Twilio", Placeholder: true),
        new(Attendance, "Biometric Attendance", "ZKTeco", Placeholder: false),
        new(Payroll, "Payroll Sync", "SAP", Placeholder: true),
        new(Messaging, "WhatsApp Alerts", "Meta WhatsApp", Placeholder: true),
    ];

    public static CatalogItem? Find(string? integrationType) =>
        All.FirstOrDefault(item =>
            string.Equals(item.IntegrationType, integrationType, StringComparison.OrdinalIgnoreCase));

    public sealed record CatalogItem(
        string IntegrationType,
        string Name,
        string DefaultProvider,
        bool Placeholder);
}
