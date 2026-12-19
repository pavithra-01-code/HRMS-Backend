namespace Hrms.Constant.Options;

public sealed class NotificationOptions
{
    public const string SectionName = "Notification";

    /// <summary>
    /// When false, notification email is skipped. When true, the configured sender delivers it.
    /// Defaults to true when the section is omitted so existing mail delivery stays unchanged.
    /// </summary>
    public bool IsEmailNotification { get; set; } = true;
}
