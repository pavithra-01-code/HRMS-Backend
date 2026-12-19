namespace Hrms.Models.Growth;

public sealed record PolicySectionDto(
    Guid Id, string Title, string? Category, int PolicyVersion, DateOnly? EffectiveDate, bool IsMandatory, string ContentHtml);

public sealed record CompanyPolicyDto(
    string? TemplateName, string? OrganizationName, bool IsDefaultTemplate, IReadOnlyList<PolicySectionDto> Policies);
