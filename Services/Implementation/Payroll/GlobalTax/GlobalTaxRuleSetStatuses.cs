#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

public static class GlobalTaxRuleSetStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Active = "Active";
    public const string Superseded = "Superseded";

    public static bool IsEditable(string status) =>
        status is Draft or Rejected;

    public static bool IsHistoricalOrLocked(string status) =>
        status is Approved or Active or Superseded or Submitted;
}

/// <summary>Pure workflow transitions for maker-checker RuleSet versions.</summary>
public static class GlobalTaxRuleSetWorkflow
{
    public static IReadOnlyList<string> CanSubmit(string status, string? sourceUrl, DateOnly effectiveFrom, DateOnly? effectiveTo, IReadOnlyList<string> bracketErrors)
    {
        var errors = new List<string>();
        if (status is not (GlobalTaxRuleSetStatuses.Draft or GlobalTaxRuleSetStatuses.Rejected))
            errors.Add($"Cannot submit from status '{status}'.");
        if (string.IsNullOrWhiteSpace(sourceUrl) || !Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            errors.Add("Official government source URL (http/https) is required before submission.");
        if (effectiveTo is DateOnly to && to < effectiveFrom)
            errors.Add("EffectiveTo must be on or after EffectiveFrom.");
        errors.AddRange(bracketErrors);
        return errors;
    }

    public static IReadOnlyList<string> CanApprove(string status, long? submittedBy, long actorUserId, bool requireMakerCheckerSeparation)
    {
        var errors = new List<string>();
        if (status != GlobalTaxRuleSetStatuses.Submitted)
            errors.Add($"Only Submitted versions can be approved (current: '{status}').");
        if (requireMakerCheckerSeparation && submittedBy is long maker && maker == actorUserId)
            errors.Add("Maker-checker separation: the submitter cannot approve their own configuration.");
        return errors;
    }

    public static IReadOnlyList<string> CanReject(string status, long? submittedBy, long actorUserId, bool requireMakerCheckerSeparation)
    {
        var errors = new List<string>();
        if (status != GlobalTaxRuleSetStatuses.Submitted)
            errors.Add($"Only Submitted versions can be rejected (current: '{status}').");
        if (requireMakerCheckerSeparation && submittedBy is long maker && maker == actorUserId)
            errors.Add("Maker-checker separation: the submitter cannot reject their own configuration.");
        return errors;
    }

    public static IReadOnlyList<string> CanActivate(string status, string? sourceUrl, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        var errors = new List<string>();
        if (status != GlobalTaxRuleSetStatuses.Approved)
            errors.Add($"Only Approved versions can be activated (current: '{status}').");
        if (string.IsNullOrWhiteSpace(sourceUrl))
            errors.Add("Source URL is required for activation.");
        if (effectiveTo is DateOnly to && to < effectiveFrom)
            errors.Add("Effective date range is invalid.");
        return errors;
    }
}
