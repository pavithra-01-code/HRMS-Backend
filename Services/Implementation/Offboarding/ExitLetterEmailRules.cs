using System.Net.Mail;
using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 5D exit-letter email eligibility and status vocabulary.
/// SENT means the SMTP provider accepted the message — not confirmed inbox delivery.
/// </summary>
public static class ExitLetterEmailRules
{
    public const string EmailPending = "PENDING";
    public const string EmailSending = "SENDING";
    public const string EmailSent = "SENT";
    public const string EmailFailed = "FAILED";

    public const string LogSent = "SENT";
    public const string LogFailed = "FAILED";
    public const string LogSkipped = "SKIPPED";

    public const string OutcomeSent = "Sent";
    public const string OutcomeAlreadySent = "AlreadySent";
    public const string OutcomeFailed = "Failed";
    public const string OutcomeSkipped = "Skipped";

    public const string HistorySent = "ExitDocumentsSent";
    public const string HistorySendFailed = "ExitDocumentsSendFailed";

    public static readonly TimeSpan SendingClaimTimeout = TimeSpan.FromMinutes(2);

    public static void EnsureRecipientVerified(bool personalEmailVerified, string? personalEmail)
    {
        if (!personalEmailVerified)
            throw new ProfileRuleException("Verify personal email before sending exit documents.");

        EnsureRecipientValid(personalEmail);
    }

    public static void EnsureRecipientValid(string? personalEmail)
    {
        if (string.IsNullOrWhiteSpace(personalEmail))
            throw new ProfileRuleException("Personal email is required before sending exit documents.");

        var email = personalEmail.Trim();
        try
        {
            var parsed = new MailAddress(email);
            if (string.IsNullOrWhiteSpace(parsed.Address) || !parsed.Address.Contains('@', StringComparison.Ordinal))
                throw new ProfileRuleException("Personal email is not a valid recipient address.");
        }
        catch (FormatException)
        {
            throw new ProfileRuleException("Personal email is not a valid recipient address.");
        }
    }

    public static void EnsureSmtpReady(bool isConfigured)
    {
        if (!isConfigured)
            throw new ProfileRuleException(
                "Email sender is not configured. Configure SMTP before sending exit documents.");
    }

    public static void EnsureSendableDocumentStatus(string? documentStatus)
    {
        if (string.Equals(documentStatus, ExitLetterPublicationRules.StatusPublished, StringComparison.OrdinalIgnoreCase)
            || string.Equals(documentStatus, ExitLetterPublicationRules.StatusSent, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new ProfileRuleException(
            "Only published exit letters can be emailed. Approve and publish the letter first.");
    }

    public static bool IsAlreadySent(string? documentStatus, string? emailStatus) =>
        string.Equals(documentStatus, ExitLetterPublicationRules.StatusSent, StringComparison.OrdinalIgnoreCase)
        || string.Equals(emailStatus, EmailSent, StringComparison.OrdinalIgnoreCase);

    public static bool IsSendInProgress(string? emailStatus, DateTime? modifiedUtc, DateTime utcNow)
    {
        if (!string.Equals(emailStatus, EmailSending, StringComparison.OrdinalIgnoreCase))
            return false;
        if (modifiedUtc is null)
            return true;
        return utcNow - modifiedUtc.Value < SendingClaimTimeout;
    }

    public static string BuildSubject(string companyName, string caseNumber, string documentTitle, int version) =>
        $"{companyName} — {documentTitle} (v{version}) · Case {caseNumber}";

    public static string BuildBodyHtml(
        string employeeName,
        string companyName,
        string caseNumber,
        string documentTitle,
        int version,
        string lastWorkingDay)
    {
        var name = ExitLetterHtmlBuilder.Escape(employeeName);
        var company = ExitLetterHtmlBuilder.Escape(companyName);
        var caseNo = ExitLetterHtmlBuilder.Escape(caseNumber);
        var title = ExitLetterHtmlBuilder.Escape(documentTitle);
        var lwd = ExitLetterHtmlBuilder.Escape(lastWorkingDay);
        return $"""
            <p>Dear {name},</p>
            <p>Please find attached your <strong>{title}</strong> (version {version}) from <strong>{company}</strong>.</p>
            <p>Case reference: <strong>{caseNo}</strong><br/>Last working day: <strong>{lwd}</strong></p>
            <p>This message confirms that the document was accepted by our mail provider for delivery to your personal email. It does not by itself confirm that the message reached your inbox.</p>
            <p>Regards,<br/>Human Resources<br/>{company}</p>
            """;
    }

    public static string SafeError(string? message, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Email send failed.";
        var text = message.Trim();
        // Never persist credential-looking fragments (key or key=value).
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"(?i)(password|username|pwd|api[_-]?key|token)\s*=\s*\S+",
            "$1=****");
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"(?i)\b(password|username|pwd|token)\b",
            "****");
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
