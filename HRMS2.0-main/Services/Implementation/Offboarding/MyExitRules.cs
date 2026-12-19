using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Hrms.Services.Implementation.Offboarding;

public static class MyExitRules
{
    public const string InitiationEmployee = "Employee";
    public const string InitiationCompany = "Company";

    public static readonly string[] ExitReasons =
    [
        "Better Opportunity",
        "Career Growth",
        "Relocation",
        "Personal Reasons",
        "Work-Life Balance",
        "Performance / Other",
        "Other",
        // Legacy values kept accepted for already-submitted cases
        "Better Growth",
        "Better Salary",
        "Higher Education",
        "Manager Concerns",
        "Remote Work",
        "Career Change"
    ];

    /// <summary>Reasons offered on the employee resignation form (Phase 1).</summary>
    public static readonly string[] EmployeeExitReasons =
    [
        "Better Opportunity",
        "Career Growth",
        "Relocation",
        "Personal Reasons",
        "Work-Life Balance",
        "Performance / Other",
        "Other"
    ];

    public static readonly string[] NoticePeriodStatuses =
    [
        "ServedFull",
        "Waived",
        "BuyoutRequired"
    ];

    public static bool IsNoticePeriodStatus(string? value) =>
        NoticePeriodStatuses.Contains(value?.Trim() ?? "", StringComparer.OrdinalIgnoreCase);

    public static string NormalizeNoticePeriodStatus(string? value) =>
        NoticePeriodStatuses.FirstOrDefault(item => string.Equals(item, value?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? "ServedFull";

    public static string ClassifyEmploymentEntity(string? companyName, string? legalName, string? city, string? countryCode)
    {
        var hay = $"{companyName} {legalName} {city}".ToUpperInvariant();
        if (hay.Contains("DIFC", StringComparison.Ordinal)) return "DIFC";
        if (hay.Contains("ADGM", StringComparison.Ordinal)) return "ADGM";
        if (hay.Contains("FREE ZONE", StringComparison.Ordinal) || hay.Contains("FREEZONE", StringComparison.Ordinal))
            return "Other Free Zone";
        if (string.Equals(countryCode, "AE", StringComparison.OrdinalIgnoreCase)) return "Mainland";
        return string.IsNullOrWhiteSpace(companyName) ? "—" : companyName.Trim();
    }

    public static string EmployeeNextAction(string? status) => status switch
    {
        null or "" or "Draft" => "Complete and submit your resignation request.",
        "ClarificationRequested" => "Update your request and resubmit (correction required).",
        "AwaitingApprovals" or "PendingManagerReview" or "Submitted" or "PendingHrApproval"
            => "Waiting for parallel approvals (Reporting Manager, Department Head, and HR).",
        "ApproverConfigurationRequired" => "Approver assignment is incomplete. HR / Super Admin must assign missing approvers.",
        "Approved" or "NoticePeriod" => "Exit request approved. Complete work handover and follow exit checklist.",
        "ExitInProgress" or "SettlementInProgress" => "Complete clearance, feedback, and settlement steps.",
        "DocumentsReady" => "Download exit documents when published.",
        "Completed" => "Offboarding completed.",
        "Rejected" => "Request was rejected. Contact HR if you need a new case.",
        _ => "Follow the next step shown in Request Status."
    };

    public static readonly string[] OpenStatuses =
    [
        "Draft",
        "Submitted",
        "PendingManagerReview",
        "PendingHrApproval",
        "AwaitingApprovals",
        "ApproverConfigurationRequired",
        "Approved",
        "NoticePeriod",
        "ExitInProgress",
        "SettlementInProgress",
        "DocumentsReady",
        "OnHold",
        "ClarificationRequested"
    ];

    public static readonly string[] EditableCaseStatuses = ["Draft", "ClarificationRequested"];

    public static readonly string[] EditableHandoverStatuses = ["NotStarted", "PlanSubmitted"];

    public const int DefaultNoticeDays = 30;

    public static bool IsOpen(string? status) =>
        OpenStatuses.Contains(status?.Trim() ?? "", StringComparer.OrdinalIgnoreCase);

    public static bool CanShowForm(string? status) =>
        string.IsNullOrWhiteSpace(status)
        || EditableCaseStatuses.Contains(status.Trim(), StringComparer.OrdinalIgnoreCase);

    public static bool CanEditHandover(string? status) =>
        EditableHandoverStatuses.Contains(status?.Trim() ?? "NotStarted", StringComparer.OrdinalIgnoreCase);

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Trim().Length > 256) return false;
        try
        {
            var addr = new MailAddress(email.Trim());
            return string.Equals(addr.Address, email.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static bool IsExitReason(string? value) =>
        ExitReasons.Contains(value?.Trim() ?? "", StringComparer.OrdinalIgnoreCase);

    public static bool IsValidPersonalMobile(string? mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile)) return false;
        var digits = Regex.Replace(mobile.Trim(), @"[^\d+]", "");
        if (digits.Length is < 8 or > 20) return false;
        return Regex.IsMatch(digits, @"^\+?\d{7,18}$");
    }

    public static string? NormalizePersonalMobile(string? mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile)) return null;
        var trimmed = mobile.Trim();
        return trimmed.Length <= 40 ? trimmed : trimmed[..40];
    }

    public static string PhoneDialCodeForCountry(string? countryCode) =>
        string.Equals(countryCode?.Trim(), "AE", StringComparison.OrdinalIgnoreCase) ? "+971"
        : string.Equals(countryCode?.Trim(), "IN", StringComparison.OrdinalIgnoreCase) ? "+91"
        : string.Equals(countryCode?.Trim(), "US", StringComparison.OrdinalIgnoreCase) ? "+1"
        : "+91";

    public static DateOnly? ConfirmedLwd(string status, DateOnly? lastWorking) =>
        status is "Approved" or "NoticePeriod" or "ExitInProgress" or "SettlementInProgress" or "DocumentsReady" or "Completed"
            ? lastWorking
            : null;
}
