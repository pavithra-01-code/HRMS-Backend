using System.Net;

namespace Hrms.Constant.Notification;

/// <summary>
/// Loads Aetram onboarding email HTML from Constant/notification and fills tokens.
/// </summary>
public static class EmailNotificationTemplates
{
    const string RelativeFolder = "Constant/notification";
    const string LayoutFileName = "OnboardingEmailLayout.html";
    const string InvitationFileName = "OnboardingInvitationEmailTemplate.html";
    const string ReminderFileName = "OnboardingReminderEmailTemplate.html";
    const string EmployeeCreatedFileName = "OnboardingEmployeeCreatedEmailTemplate.html";
    const string PasswordResetFileName = "PasswordResetEmailTemplate.html";
    const string ReferralInvitationFileName = "ReferralInvitationEmailTemplate.html";
    const string DefaultSupportUrl = "mailto:support@aetramtrades.com";

    public static string RenderInvitation(
        string candidateName,
        string portalUrl,
        string expiresAt,
        string? supportUrl = null) =>
        Wrap(
            "Your Aetram HRMS onboarding invitation",
            InvitationFileName,
            supportUrl,
            ("{{CandidateName}}", Text(candidateName)),
            ("{{PortalUrl}}", Url(portalUrl)),
            ("{{ExpiresAt}}", Text(expiresAt)));

    public static string RenderReminder(
        string candidateName,
        string portalUrl,
        string expiresAt,
        string? supportUrl = null) =>
        Wrap(
            "Reminder: complete your Aetram HRMS onboarding",
            ReminderFileName,
            supportUrl,
            ("{{CandidateName}}", Text(candidateName)),
            ("{{PortalUrl}}", Url(portalUrl)),
            ("{{ExpiresAt}}", Text(expiresAt)));

    public static string RenderEmployeeCreated(
        string candidateName,
        string employeeCode,
        string loginUsername,
        string temporaryPassword,
        string loginUrl,
        string companyName,
        string? supportUrl = null) =>
        Wrap(
            "Your Aetram HRMS employee account is ready",
            EmployeeCreatedFileName,
            supportUrl,
            ("{{CandidateName}}", Text(candidateName)),
            ("{{EmployeeCode}}", Text(employeeCode)),
            ("{{LoginUsername}}", Text(loginUsername)),
            ("{{TemporaryPassword}}", Text(temporaryPassword)),
            ("{{LoginUrl}}", Url(loginUrl)),
            ("{{CompanyName}}", Text(companyName)));

    public static string RenderPasswordReset(
        string userName,
        string resetUrl,
        string expiresAt,
        string? supportUrl = null) =>
        Wrap(
            "Reset your Aetram HRMS password",
            PasswordResetFileName,
            supportUrl,
            ("{{UserName}}", Text(userName)),
            ("{{ResetUrl}}", Url(resetUrl)),
            ("{{ExpiresAt}}", Text(expiresAt)));

    public static string RenderReferralInvitation(
        string candidateName,
        string referrerName,
        string jobTitle,
        string jobCode,
        string applicationUrl,
        string expiresAt,
        string? supportUrl = null) =>
        Wrap(
            $"Complete your application — {jobTitle}",
            ReferralInvitationFileName,
            supportUrl,
            ("{{CandidateName}}", Text(candidateName)),
            ("{{ReferrerName}}", Text(string.IsNullOrWhiteSpace(referrerName) ? "An employee" : referrerName)),
            ("{{JobTitle}}", Text(jobTitle)),
            ("{{JobCode}}", Text(jobCode)),
            ("{{ApplicationUrl}}", Url(applicationUrl)),
            ("{{ExpiresAt}}", Text(expiresAt)));

    static string Wrap(string title, string bodyFile, string? supportUrl, params (string Token, string Value)[] tokens)
    {
        var body = LoadTemplate(bodyFile);
        foreach (var (token, value) in tokens)
            body = body.Replace(token, value, StringComparison.Ordinal);

        var support = Url(string.IsNullOrWhiteSpace(supportUrl) ? DefaultSupportUrl : supportUrl);
        body = body.Replace("{{SupportUrl}}", support, StringComparison.Ordinal);

        return LoadTemplate(LayoutFileName)
            .Replace("{{EmailTitle}}", Text(title), StringComparison.Ordinal)
            .Replace("{{EmailBody}}", body, StringComparison.Ordinal)
            .Replace("{{SupportUrl}}", support, StringComparison.Ordinal)
            .Replace("{{FacebookUrl}}", "#", StringComparison.Ordinal)
            .Replace("{{InstagramUrl}}", "#", StringComparison.Ordinal)
            .Replace("{{XUrl}}", "#", StringComparison.Ordinal)
            .Replace("{{LinkedInUrl}}", "#", StringComparison.Ordinal);
    }

    static string Text(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    static string Url(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? "#" : WebUtility.HtmlEncode(trimmed);
    }

    static string LoadTemplate(string fileName)
    {
        var relative = Path.Combine(RelativeFolder.Replace('/', Path.DirectorySeparatorChar), fileName);
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, relative),
            Path.Combine(Directory.GetCurrentDirectory(), relative)
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return File.ReadAllText(path);
        }

        throw new FileNotFoundException(
            $"Email notification template was not found at '{candidates[0]}'. Ensure Constant/notification HTML is copied to the output directory.",
            candidates[0]);
    }
}
