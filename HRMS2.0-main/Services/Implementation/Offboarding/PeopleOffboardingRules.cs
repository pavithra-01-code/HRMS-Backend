namespace Hrms.Services.Implementation.Offboarding;

public static class PeopleOffboardingRules
{
    public static readonly string[] SeparationTypes =
    [
        "Resignation", "Termination", "EndOfContract", "Retirement",
        "Absconding", "MutualSeparation", "DeathInService", "Redundancy", "ProbationExit", "Other"
    ];

    /// <summary>Company-initiated types (HR / Super Admin desk). Employees cannot start these.</summary>
    public static readonly string[] CompanyInitiatedTypes =
    [
        "Termination", "EndOfContract", "Redundancy", "ProbationExit", "Absconding", "Other", "Retirement", "DeathInService", "MutualSeparation"
    ];

    public static readonly string[] Statuses =
    [
        "Draft", "Submitted", "PendingManagerReview", "PendingHrApproval", "AwaitingApprovals",
        "ApproverConfigurationRequired", "Approved",
        "NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady",
        "Completed", "OnHold", "Withdrawn", "Cancelled", "Rejected", "ClarificationRequested"
    ];

    public static readonly string[] ExitReasons =
    [
        "Better Growth", "Better Salary", "Higher Education", "Relocation", "Personal Reasons",
        "Manager Concerns", "Work-Life Balance", "Remote Work", "Career Change", "Other"
    ];

    public static readonly string[] OpenStatuses =
    [
        "Draft", "Submitted", "PendingManagerReview", "PendingHrApproval", "AwaitingApprovals",
        "ApproverConfigurationRequired", "Approved",
        "NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady",
        "OnHold", "ClarificationRequested"
    ];

    public static readonly string[] TerminalStatuses = ["Completed", "Withdrawn", "Cancelled", "Rejected"];
    public static readonly string[] PendingApproval = ["Draft", "Submitted", "PendingManagerReview", "PendingHrApproval", "AwaitingApprovals", "ApproverConfigurationRequired", "ClarificationRequested"];
    public static readonly string[] Notice = ["Approved", "NoticePeriod"];
    public static readonly string[] Exit = ["ExitInProgress", "SettlementInProgress", "DocumentsReady"];
    public static readonly string[] InterviewStage = ["Approved", "NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady"];
    public static readonly string[] ClearanceStage = ["NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady"];
    /// <summary>
    /// Employee Offboarding desk — includes Completed so closed cases remain visible with history.
    /// </summary>
    public static readonly string[] ActiveStage =
    [
        "Approved", "NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady", "OnHold", "Completed"
    ];
    public static readonly string[] SettlementStage = ["ExitInProgress", "SettlementInProgress", "DocumentsReady"];
    /// <summary>Legacy alias list — prefer <see cref="ExitSettlementRules.SettlementComplete"/>.</summary>
    public static readonly string[] SettlementDone =
    [
        ExitSettlementRules.Approved,
        ExitSettlementRules.Paid,
        ExitSettlementRules.Completed,
        ExitSettlementRules.ExceptionApproved,
        ExitSettlementRules.LegacyApproved,
        ExitSettlementRules.LegacyPaid,
        ExitSettlementRules.LegacyProcessed,
        ExitSettlementRules.LegacyCompleted,
        ExitSettlementRules.LegacyVerified,
        ExitSettlementRules.LegacyNotRequired
    ];

    /// <summary>Case statuses that may open / work Asset Handover (Phase 2 approved+ only).</summary>
    public static readonly string[] AssetHandoverEligibleStatuses =
    [
        "Approved", "NoticePeriod", "ExitInProgress", "SettlementInProgress", "DocumentsReady", "OnHold"
    ];

    public const string HandoverNotStarted = "Not Started";
    public const string HandoverInProgress = "In Progress";
    public const string HandoverPendingVerification = "Pending Verification";
    /// <summary>UI label when package is APPROVED (assets verified returned).</summary>
    public const string HandoverCleared = "Returned";

    public static bool IsOpen(string status) => OpenStatuses.Contains(status);
    public static bool IsTerminal(string status) => TerminalStatuses.Contains(status);

    public static bool IsAssetHandoverEligible(string? caseStatus) =>
        caseStatus is not null && AssetHandoverEligibleStatuses.Contains(caseStatus);

    public static bool IsAssetExceptionCondition(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition)) return false;
        var value = condition.Trim();
        return value.Equals("Damaged", StringComparison.OrdinalIgnoreCase)
               || value.Equals("Missing", StringComparison.OrdinalIgnoreCase)
               || value.Equals("Not Assigned", StringComparison.OrdinalIgnoreCase)
               || value.Equals("Incorrect Assignment", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Maps package + counts to UI handover status (DB keeps Draft / PENDING_APPROVAL / APPROVED).</summary>
    public static string MapAssetHandoverStatusLabel(string? packageStatus, int assignedCount, int pendingCount)
    {
        if (string.Equals(packageStatus, "APPROVED", StringComparison.OrdinalIgnoreCase))
            return HandoverCleared;
        if (string.Equals(packageStatus, "PENDING_APPROVAL", StringComparison.OrdinalIgnoreCase))
            return HandoverPendingVerification;
        if (string.IsNullOrWhiteSpace(packageStatus) || assignedCount == 0)
            return HandoverNotStarted;
        if (pendingCount > 0 || string.Equals(packageStatus, "Draft", StringComparison.OrdinalIgnoreCase)
            || string.Equals(packageStatus, "REJECTED", StringComparison.OrdinalIgnoreCase))
            return HandoverInProgress;
        return HandoverInProgress;
    }

    public static string NormalizeType(string? value) =>
        SeparationTypes.FirstOrDefault(item => string.Equals(item, value?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? "Resignation";

    public static int DefaultNoticeDays(string type) => type switch
    {
        "Absconding" or "DeathInService" or "Termination" or "EndOfContract" or "Redundancy" or "ProbationExit" => 0,
        "Retirement" => 90,
        _ => 30
    };

    public static bool IsCompanyInitiated(string? type) =>
        CompanyInitiatedTypes.Contains(type?.Trim() ?? "", StringComparer.OrdinalIgnoreCase);

    public static string EmploymentStatusOnExit(string type) =>
        type is "Termination" or "Absconding" or "DeathInService" ? "Terminated" : "Resigned";

    public static bool SettlementComplete(string? status) =>
        ExitSettlementRules.SettlementComplete(status);

    public static (string Key, string Title) ResolveStep(
        string status,
        string handoverStatus,
        int openExceptions,
        int openAssets,
        bool interviewDone,
        bool settlementDone,
        bool relieving,
        bool experience,
        bool lettersPublished,
        bool emailVerified,
        bool lettersSent,
        bool deactivated)
    {
        if (status is "Cancelled" or "Withdrawn" or "Rejected")
            return ("closed", "Case closed");
        if (status == "Completed")
            return ("complete", "Offboarding completed");
        if (status == "OnHold")
            return ("hold", "Case on hold");
        if (status is "Draft" or "ClarificationRequested")
            return ("submit", "Submit application");
        if (status is "Submitted" or "PendingManagerReview")
            return ("manager", "Manager approval");
        if (status == "PendingHrApproval")
            return ("hr", "HR approval & LWD");
        if (status is "Approved" or "NoticePeriod")
            return ("startExit", "Start exit process");
        if (handoverStatus != "Confirmed")
            return ("handover", "Work handover");
        if (openExceptions > 0 || openAssets > 0)
            return ("clearance", "Clearance checklist");
        if (!interviewDone)
            return ("interview", "Exit interview");
        if (!settlementDone)
            return ("settlement", "Final settlement");
        if (!relieving || !experience || !lettersPublished)
            return ("letters", "Exit documents");
        if (!emailVerified || !lettersSent)
            return ("email", "Send to personal email");
        if (!deactivated)
            return ("deactivate", "Deactivate account");
        return ("complete", "Complete offboarding");
    }
}
