using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Hrms.Services.Interface;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitLetterEmailRulesTests
{
    [Fact]
    public void Requires_verified_valid_recipient()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterEmailRules.EnsureRecipientVerified(false, "a@b.com"));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterEmailRules.EnsureRecipientVerified(true, null));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterEmailRules.EnsureRecipientVerified(true, "not-an-email"));
        ExitLetterEmailRules.EnsureRecipientVerified(true, "leavers@example.com");
    }

    [Fact]
    public void Smtp_must_be_configured()
    {
        Assert.Throws<ProfileRuleException>(() => ExitLetterEmailRules.EnsureSmtpReady(false));
        ExitLetterEmailRules.EnsureSmtpReady(true);
    }

    [Theory]
    [InlineData("Uploaded")]
    [InlineData("PendingApproval")]
    [InlineData("Approved")]
    [InlineData("Revoked")]
    public void Blocks_unpublished_or_revoked_documents(string status)
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterEmailRules.EnsureSendableDocumentStatus(status));
    }

    [Theory]
    [InlineData("Published")]
    [InlineData("Sent")]
    public void Allows_published_or_previously_sent(string status)
    {
        ExitLetterEmailRules.EnsureSendableDocumentStatus(status);
    }

    [Fact]
    public void Duplicate_and_in_progress_detection()
    {
        Assert.True(ExitLetterEmailRules.IsAlreadySent("Sent", "SENT"));
        Assert.True(ExitLetterEmailRules.IsAlreadySent("Published", "SENT"));
        Assert.False(ExitLetterEmailRules.IsAlreadySent("Published", "PENDING"));

        var now = DateTime.UtcNow;
        Assert.True(ExitLetterEmailRules.IsSendInProgress("SENDING", now.AddSeconds(-30), now));
        Assert.False(ExitLetterEmailRules.IsSendInProgress("SENDING", now.AddMinutes(-5), now));
        Assert.False(ExitLetterEmailRules.IsSendInProgress("FAILED", now, now));
    }

    [Fact]
    public void Safe_error_redacts_credential_words_and_truncates()
    {
        var safe = ExitLetterEmailRules.SafeError("Password=secret Username=admin " + new string('x', 600), 80);
        Assert.DoesNotContain("secret", safe, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("admin", safe, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("****", safe);
        Assert.True(safe.Length <= 80);
    }

    [Fact]
    public void Subject_and_body_include_version_without_internal_notes()
    {
        var subject = ExitLetterEmailRules.BuildSubject("Aetram", "OFB-1", "Relieving Letter", 2);
        Assert.Contains("v2", subject);
        Assert.Contains("OFB-1", subject);

        var body = ExitLetterEmailRules.BuildBodyHtml(
            "Ada <b>Lovelace</b>",
            "Aetram",
            "OFB-1",
            "Relieving Letter",
            2,
            "30 Nov 2026");
        Assert.Contains("Ada &lt;b&gt;Lovelace&lt;/b&gt;", body);
        Assert.Contains("provider", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("InternalHrNotes", body);
    }

    [Fact]
    public async Task Recording_email_sender_captures_successful_attachment_send()
    {
        var sender = new RecordingEmailSender { IsConfigured = true };
        await sender.SendAsync(
            "leavers@example.com",
            "Subject",
            "<p>Body</p>",
            [new EmailAttachment("relieving_letter_v1.html", "text/html", "<html>ok</html>"u8.ToArray())]);

        Assert.Single(sender.Calls);
        Assert.Equal("leavers@example.com", sender.Calls[0].To);
        Assert.Single(sender.Calls[0].Attachments);
        Assert.Equal("relieving_letter_v1.html", sender.Calls[0].Attachments[0].FileName);
    }

    [Fact]
    public async Task Recording_email_sender_can_simulate_provider_failure()
    {
        var sender = new RecordingEmailSender
        {
            IsConfigured = true,
            FailWith = new InvalidOperationException("SMTP rejected recipient")
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync("a@b.com", "S", "<p>x</p>", Array.Empty<EmailAttachment>()));
        Assert.Contains("SMTP rejected", ex.Message);
        Assert.Equal(ExitLetterEmailRules.SafeError(ex.Message), ExitLetterEmailRules.SafeError("SMTP rejected recipient"));
    }

    sealed class RecordingEmailSender : IEmailSender
    {
        public bool IsConfigured { get; set; }
        public Exception? FailWith { get; set; }
        public List<(string To, string Subject, string Body, IReadOnlyList<EmailAttachment> Attachments)> Calls { get; } = [];

        public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
            => SendAsync(toEmail, subject, htmlBody, Array.Empty<EmailAttachment>(), cancellationToken);

        public Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            IReadOnlyList<EmailAttachment> attachments,
            CancellationToken cancellationToken = default)
        {
            if (FailWith is not null)
                throw FailWith;
            Calls.Add((toEmail, subject, htmlBody, attachments.ToList()));
            return Task.CompletedTask;
        }
    }
}
