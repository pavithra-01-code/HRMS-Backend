using Hrms.Services.Interface;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Hrms.Services.Implementation.Mail;

public sealed class SmtpEmailSender(
    IIntegrationConfigResolver resolver,
    ICurrentUserService currentUser,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public bool IsConfigured =>
        resolver.GetNotification(currentUser.CompanyId).IsEmailNotification
        && resolver.GetSmtp(currentUser.CompanyId).IsConfigured;

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
        => SendAsync(toEmail, subject, htmlBody, Array.Empty<EmailAttachment>(), cancellationToken);

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        attachments ??= Array.Empty<EmailAttachment>();
        var companyId = currentUser.CompanyId;
        var notification = await resolver.GetNotificationAsync(companyId, cancellationToken).ConfigureAwait(false);
        var smtp = await resolver.GetSmtpAsync(companyId, cancellationToken).ConfigureAwait(false);

        if (!notification.IsEmailNotification)
        {
            // Plain notification mails may no-op; exit-document attachments must not pretend success.
            if (attachments.Count > 0)
                throw new InvalidOperationException(
                    "Email notifications are disabled. Exit documents were not sent.");

            logger.LogInformation(
                "Email notification skipped for {Email}. IsEmailNotification is false.",
                toEmail);
            return;
        }

        if (!smtp.IsConfigured)
            throw new InvalidOperationException(
                "SMTP is not configured. Set Host, Username, Password and From address under System → Integrations.");

        if (string.IsNullOrWhiteSpace(toEmail) || !toEmail.Contains('@', StringComparison.Ordinal))
            throw new InvalidOperationException("A valid recipient email is required.");

        foreach (var attachment in attachments)
        {
            if (attachment is null
                || string.IsNullOrWhiteSpace(attachment.FileName)
                || attachment.Content is null
                || attachment.Content.Length == 0)
            {
                throw new InvalidOperationException("Email attachments must include a file name and non-empty content.");
            }
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(smtp.FromName, smtp.FromAddress));
        message.To.Add(MailboxAddress.Parse(toEmail.Trim()));
        message.Subject = subject;

        var builder = new BodyBuilder { HtmlBody = htmlBody };
        foreach (var attachment in attachments)
        {
            var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
                ? "application/octet-stream"
                : attachment.ContentType;
            ContentType mimeType;
            try
            {
                mimeType = ContentType.Parse(contentType);
            }
            catch
            {
                mimeType = new ContentType("application", "octet-stream");
            }

            if (!string.IsNullOrWhiteSpace(attachment.ContentId))
            {
                var linked = builder.LinkedResources.Add(attachment.FileName, attachment.Content, mimeType);
                linked.ContentId = attachment.ContentId.Trim();
                linked.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
            }
            else
            {
                builder.Attachments.Add(attachment.FileName, attachment.Content, mimeType);
            }
        }

        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        client.Timeout = 15_000;
        client.CheckCertificateRevocation = false;
        client.ServerCertificateValidationCallback = static (_, certificate, _, _) => certificate is not null;

        await client.ConnectAsync(
            smtp.Host,
            smtp.Port,
            smtp.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto,
            cancellationToken).ConfigureAwait(false);

        await client.AuthenticateAsync(smtp.Username!, smtp.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
        await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
        await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Email accepted by SMTP for {Email} with {AttachmentCount} attachment(s).",
            toEmail,
            attachments.Count);
    }
}
