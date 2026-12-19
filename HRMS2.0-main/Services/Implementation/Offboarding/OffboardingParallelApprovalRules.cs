namespace Hrms.Services.Implementation.Offboarding;

/// <summary>Parallel resignation approval statuses and overall aggregation.</summary>
public static class OffboardingParallelApprovalRules
{
    public const string RoleReportingManager = "ReportingManager";
    public const string RoleDepartmentHead = "DepartmentHead";
    public const string RoleHrApprover = "HrApprover";

    public const string StatusPending = "Pending";
    public const string StatusApproved = "Approved";
    public const string StatusRejected = "Rejected";
    public const string StatusReturned = "ReturnedForCorrection";
    public const string StatusConfigRequired = "ConfigurationRequired";

    public const string OverallAwaiting = "AwaitingApprovals";
    public const string OverallApproved = "Approved";
    public const string OverallRejected = "Rejected";
    public const string OverallReturned = "ClarificationRequested";
    public const string OverallConfigRequired = "ApproverConfigurationRequired";

    public static readonly string[] RequiredRoles =
    [
        RoleReportingManager,
        RoleDepartmentHead,
        RoleHrApprover
    ];

    public static readonly string[] ParallelCaseStatuses =
    [
        OverallAwaiting,
        OverallConfigRequired,
        "PendingManagerReview", // legacy alias treated as awaiting when parallel rows exist
        "PendingHrApproval"
    ];

    public static string AggregateOverallStatus(IEnumerable<(string Role, string Status)> slots)
    {
        var list = slots.ToList();
        if (list.Count == 0) return OverallAwaiting;
        if (list.Any(item => item.Status == StatusRejected)) return OverallRejected;
        if (list.Any(item => item.Status == StatusReturned)) return OverallReturned;
        if (list.Any(item => item.Status == StatusConfigRequired || string.IsNullOrWhiteSpace(item.Status)))
            return OverallConfigRequired;
        if (RequiredRoles.All(role =>
                list.Any(item => item.Role == role && item.Status == StatusApproved)))
            return OverallApproved;
        return OverallAwaiting;
    }

    public static int CompletedCount(IEnumerable<string> statuses) =>
        statuses.Count(status => status == StatusApproved);

    public static string DisplayRole(string role) => role switch
    {
        RoleReportingManager => "Reporting Manager",
        RoleDepartmentHead => "Department Head",
        RoleHrApprover => "HR",
        _ => role
    };
}
