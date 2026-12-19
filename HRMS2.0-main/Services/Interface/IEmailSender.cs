namespace Hrms.Services.Interface;

public interface IEmailSender
{
    bool IsConfigured { get; }

    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends HTML mail with optional binary attachments. Callers must treat a completed task as
    /// provider acceptance only — not confirmed inbox delivery.
    /// </summary>
    Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default);
}
