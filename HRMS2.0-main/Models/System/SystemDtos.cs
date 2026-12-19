using Hrms.Models.Common;

namespace Hrms.Models.System;

public sealed record SystemLookupDto(string Id, string Name, string? Extra = null);

public sealed record TriggerOptionDto(string Code, string Name, string Category);

public sealed record SystemLookupsDto(
    IReadOnlyList<SystemLookupDto> Templates,
    IReadOnlyList<SystemLookupDto> Roles,
    IReadOnlyList<SystemLookupDto> Departments,
    IReadOnlyList<SystemLookupDto> Employees,
    IReadOnlyList<TriggerOptionDto> Triggers,
    IReadOnlyList<SystemLookupDto>? Designations = null,
    IReadOnlyList<SystemLookupDto>? Organizations = null);

public sealed class SystemListFilter : PagedRequest
{
    public string? Status { get; set; }
    public string? Type { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    /// <summary>Audit: filter by entity / module name.</summary>
    public string? Module { get; set; }
    /// <summary>Audit: filter by action code (Insert/Update/Delete/…).</summary>
    public string? Action { get; set; }
    /// <summary>Audit: filter by user public id.</summary>
    public Guid? UserId { get; set; }
}

public sealed record EmailTemplateRowDto(Guid Id, string Name, string Subject, bool IsActive);

public sealed record EmailTemplateDetailDto(Guid Id, string Code, string Name, string Subject, string BodyHtml, bool IsActive);

public sealed record SaveEmailTemplateDto(string Name, string Subject, string Body, bool IsActive);

/// <summary>Company-wide email chrome (Header / Details / Footer), same idea as payslip look.</summary>
public sealed record EmailLookDto(
    string Brand,
    string? LogoBase64,
    string SupportUrl,
    string SupportLabel,
    string NoteText,
    string SampleBody,
    string FooterTitle,
    string FacebookUrl,
    string InstagramUrl,
    string XUrl,
    string LinkedInUrl);

public sealed record SaveEmailLookDto(
    string Brand,
    string? LogoBase64,
    string SupportUrl,
    string SupportLabel,
    string NoteText,
    string SampleBody,
    string FooterTitle,
    string FacebookUrl,
    string InstagramUrl,
    string XUrl,
    string LinkedInUrl);

public sealed record RecipientDto(string Type, string? TargetId, string? TargetName);

public sealed record NotificationRuleRowDto(
    Guid Id, string Name, string TriggerCode, string TriggerLabel, string? RunAtLocalTime, string? EmailTemplateName, int RecipientCount, bool IsActive);

public sealed record NotificationRuleDetailDto(
    Guid Id, string Name, string TriggerCode, Guid EmailTemplateId, string? RunAtLocalTime, bool IsActive, IReadOnlyList<RecipientDto> Recipients);

public sealed record SaveNotificationRuleDto(
    string Name, string TriggerCode, Guid EmailTemplateId, string? RunAtLocalTime, bool IsActive, IReadOnlyList<RecipientDto> Recipients);

public sealed record TestEmailDto(string ToEmail);

public sealed record AuditLogRowDto(
    DateTime CreatedDate,
    string? UserName,
    string? UserId,
    string EntityName,
    string Action,
    string? Details,
    string? IpAddress);
