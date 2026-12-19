namespace Hrms.Services.Implementation.Induction;

public static class MyInductionRules
{
    public const string EvidenceRequiredMessage = "Evidence is required to complete this task.";
    public const string EventNewJoiner = "NewJoiner";

    public static readonly string[] ItemStatuses =
    [
        "Pending", "Assigned", "InProgress", "Issued", "WaitingForVerification",
        "Completed", "Rejected", "ReworkRequired", "Blocked", "NotApplicable", "Cancelled", "Waived"
    ];

    public static readonly (string Key, string Label)[] OnboardingStages =
    [
        ("PreJoining", "Pre-Joining"),
        ("FirstDay", "First Day"),
        ("FirstWeek", "First Week"),
        ("FirstMonth", "First Month"),
        ("ThreeMonth", "3 Month"),
        ("OneYear", "One Year")
    ];

    public static bool IsResolved(string? status) =>
        status is "Completed" or "Waived" or "NotApplicable" or "Cancelled";

    public static bool HasEvidence(long? evidenceFileId) => evidenceFileId is > 0;

    public static bool IsMissingEvidence(string? status, bool requiresEvidence, long? evidenceFileId) =>
        status == "Completed" && requiresEvidence && !HasEvidence(evidenceFileId);

    public static bool CountsResolved(string? status, bool requiresEvidence, long? evidenceFileId)
    {
        if (status is "Waived" or "NotApplicable" or "Cancelled") return true;
        if (status == "Completed") return !requiresEvidence || HasEvidence(evidenceFileId);
        return false;
    }

    public static string ApplyCompletionStatus(bool requiresVerification, string requested) =>
        requested == "Completed" && requiresVerification ? "WaitingForVerification" : requested;

    public static string ProgramLabel(string? eventType) =>
        string.Equals(eventType, "Offboarding", StringComparison.OrdinalIgnoreCase) ? "Offboarding" : "Onboarding";

    public static string StageLabel(string? stage)
    {
        var match = OnboardingStages.FirstOrDefault(item => item.Key == stage);
        return string.IsNullOrEmpty(match.Label) ? Humanize(stage ?? "FirstDay") : match.Label;
    }

    public static string Humanize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "" : System.Text.RegularExpressions.Regex.Replace(value, "([a-z0-9])([A-Z])", "$1 $2");

    public static string DisplayStatus(string? status, bool requiresEvidence, long? evidenceFileId) =>
        IsMissingEvidence(status, requiresEvidence, evidenceFileId) ? "Evidence required" : Humanize(status ?? "Pending");

    public static bool IsMine(string assignedRole, long? assignedToUserId, long userId, long employeeId) =>
        string.Equals(assignedRole, "Employee", StringComparison.OrdinalIgnoreCase)
        || assignedToUserId == userId
        || assignedToUserId == employeeId;

    public static IReadOnlyList<NewJoinerItem> NewJoinerItems() =>
    [
        Item("ONB-OFFER", "Offer Letter Released through HRMS", "Confirm the offer exists in Recruitment. Do not store a second offer copy here.", "PreJoining", "Document", "HR", "HR", 0, 10, true, false, false, null, "OfferLetter"),
        Item("ONB-ESIGN", "Offer Letter e-Signed Document Received", "Reuse candidate e-sign / accepted offer. Attach evidence if the source document is outside HRMS.", "PreJoining", "Document", "HR", "HR", 0, 20, true, true, false, "Document", "OfferLetter"),
        Item("ONB-CIBIL", "CIBIL Check Cleared", "Completes when candidate CIBIL is Cleared or Exception (with MD approval) on Candidate Onboarding.", "PreJoining", "Compliance", "Compliance", "HR", 0, 22, true, false, false, null, "Onboarding"),
        Item("ONB-COMPLIANCE", "Compliance Check Cleared", "Completes when Compliance check is Cleared or Exception (with MD approval) on Candidate Onboarding.", "PreJoining", "Compliance", "Compliance", "HR", 0, 24, true, false, false, null, "Onboarding"),
        Item("ONB-BGV", "HR / BGV Check Cleared", "Completes when BGV is Cleared or Exception (with MD approval) on Candidate Onboarding.", "PreJoining", "Compliance", "HR", "HR", 0, 26, true, false, false, null, "Onboarding"),
        Item("ONB-JOIN", "Joining Date Confirmed", "Read Employee.JoinDate / offer join date. Do not re-key joining date in the checklist.", "PreJoining", "MasterData", "HR", "HR", 0, 30, true, false, false, null, "EmployeeProfile"),
        Item("ONB-RECORD", "Employee Onboarding Record Created", "Created with the employee master by Module Integration.", "PreJoining", "MasterData", "HR", "HR", 0, 40, true, false, false, null, "Onboarding"),
        Item("ONB-DOCLINK", "Onboarding Document Collection Link Sent to Employee", "Candidate invitation / portal send is the source when convert was used.", "FirstDay", "Document", "HR", "HR", 0, 50, true, false, false, null, "Onboarding"),
        Item("ONB-DOCS", "Onboarding Documents Completed by Employee", "Completes when employee documents are verified. Candidate pack remains in Candidate Onboarding until copied.", "FirstDay", "Document", "Employee", "Employee", 0, 60, true, true, true, "Document", "EmployeeDocuments"),
        Item("ONB-EMAIL-REQ", "Official Email Creation Request Sent to IT Support", "No IT ticket module. Mark complete when the request is sent.", "FirstDay", "Access", "IT", "HR", 0, 70, true, false, false, null, null),
        Item("ONB-EMAIL", "Official Email ID Created", "Completes when HRMS_User exists or Employee.Email is set. Do not recreate the login here.", "FirstDay", "Identity", "IT", "IT", 0, 80, true, false, false, null, "EmployeeProfile"),
        Item("ONB-EMAIL-COMM", "Official Email ID Communicated to Employee", "Confirm the employee received credentials. Manual until a communication log exists.", "FirstDay", "Activity", "IT", "HR", 0, 90, true, false, false, null, null),
        Item("ONB-ID-INIT", "Employee ID Card Process Initiated", "Completes when an Employee ID Card row exists.", "FirstDay", "Identity", "HR", "HR", 0, 100, true, false, false, null, "EmployeeIdCard"),
        Item("ONB-HR-IND", "HR Induction Completed", "Company policies, attendance, leave, and handbook briefing.", "FirstDay", "Activity", "HR", "HR", 0, 110, true, false, false, null, null),
        Item("ONB-BIO-REQ", "Biometric / Finger Access Request Sent to IT Support", "No access-request entity. Mark complete when the request is sent.", "FirstDay", "Access", "IT", "HR", 0, 120, true, false, false, null, null),
        Item("ONB-BIO", "Biometric / Finger Access Completed", "Completes when a biometric user map exists for the employee.", "FirstDay", "Access", "IT", "IT", 0, 130, true, false, false, null, "EmployeeProfile"),
        Item("ONB-ASSET-REQ", "Asset Request Sent to IT Support", "Completes when an Asset Request is Submitted or later. Custody stays in Asset Management.", "FirstDay", "Allocation", "IT", "HR", 0, 140, true, false, false, null, "Assets"),
        Item("ONB-ASSET-ISSUE", "Asset Issued to Employee", "Completes from Asset Allocation. Do not duplicate asset tag or serial on the checklist.", "FirstDay", "Allocation", "IT", "IT", 0, 150, true, true, true, "Attachment", "Assets"),
        Item("ONB-NET-REQ", "Internet Access Request Sent to IT Support", "No network-request entity. Mark complete when the request is sent.", "FirstDay", "Access", "IT", "HR", 0, 160, true, false, false, null, null),
        Item("ONB-NET", "Internet Access Provided", "IT confirms network / Wi-Fi access.", "FirstDay", "Access", "IT", "IT", 0, 170, true, false, false, null, null),
        Item("ONB-INTRO", "Reporting Manager / Team Introduction Completed", "Manager introduces team, buddy, and first assignment.", "FirstDay", "Activity", "Department", "Manager", 0, 180, true, false, false, null, null),
        Item("ONB-DEPT", "Employee Assigned to Department / Team", "Read Employee.DepartmentId. Do not re-assign org in the checklist.", "FirstDay", "MasterData", "HR", "HR", 0, 190, true, false, false, null, "EmployeeProfile"),
        Item("ONB-ID-ISSUE", "Employee ID Card Issued", "Completes when the ID card status is Active, Issued, or Printed.", "FirstWeek", "Identity", "HR", "HR", 7, 200, true, false, false, null, "EmployeeIdCard"),
        Item("ONB-ORIENT", "Department / Team Orientation Completed", "Reporting manager orientation for the department.", "FirstWeek", "Activity", "Department", "Manager", 7, 210, true, false, false, null, null),
        Item("ONB-ROLE", "Role & Responsibility Explained", "Manager explains role, standards, and first work.", "FirstWeek", "Activity", "Department", "Manager", 7, 220, true, false, false, null, null),
        Item("ONB-TOOLS", "Work Tools / System Access Verified", "Confirm email, assets, and access are usable.", "FirstWeek", "Access", "IT", "IT", 7, 230, true, false, true, "Comment", null),
        Item("ONB-REVIEW-INIT", "Initial Employee Onboarding Checklist Reviewed", "HR reviews open First Day / First Week items.", "FirstWeek", "Review", "HR", "HR", 7, 240, true, false, false, null, null),
        Item("ONB-MGR-30", "First-Month Performance Feedback Collected", "Manager records progress. Onboarding performance review can be used as evidence.", "FirstMonth", "Review", "Department", "Manager", 30, 250, true, false, true, "Comment", null),
        Item("ONB-EMP-FB", "Employee Feedback Collected", "HR collects joiner feedback. Survey responses auto-complete when present.", "FirstMonth", "Review", "HR", "HR", 30, 260, true, false, false, null, "Survey"),
        Item("ONB-REVIEW-30", "Initial Onboarding Review Completed", "HR and manager close the first-month review.", "FirstMonth", "Review", "HR", "HR", 30, 270, true, false, true, "Comment", null),
        Item("ONB-PENDING", "Pending Access / Asset / Documentation Items Closed", "Close remaining access, asset, and document gaps.", "FirstMonth", "Review", "HR", "HR", 30, 280, true, false, false, null, null),
        Item("ONB-MGR-90", "Three-Month Performance Feedback Collected", "Competence check-in. Does not replace PMS.", "ThreeMonth", "Review", "Department", "Manager", 90, 290, true, false, true, "Comment", null),
        Item("ONB-HOD", "Review Report Received from Team Head / HOD", "HOD / department head sign-off.", "ThreeMonth", "Review", "Department", "DepartmentHead", 90, 300, true, false, true, "Comment", null),
        Item("ONB-PROB", "Probation Review Completed", "HR reviews against Employee.ProbationEndDate.", "ThreeMonth", "Review", "HR", "HR", 90, 310, true, false, true, "Comment", null),
        Item("ONB-DEC", "Employee Confirmation Decision Recorded", "Record confirm / extend / separate. Decision stays on the employee master.", "ThreeMonth", "Review", "HR", "HR", 90, 320, true, false, false, null, null),
        Item("ONB-PERM", "Employee Status Changed from Probation to Permanent", "Completes when ConfirmationDate is set on the employee master.", "ThreeMonth", "MasterData", "HR", "HR", 90, 330, true, false, false, null, "EmployeeProfile"),
        Item("ONB-CONF-DATE", "Confirmation Date Updated in HRMS", "Source of truth is Employee.ConfirmationDate.", "ThreeMonth", "MasterData", "HR", "HR", 90, 340, true, false, false, null, "EmployeeProfile"),
        Item("ONB-CONF-LTR", "Confirmation Letter Released", "Upload or link the confirmation letter. No dedicated letter entity yet.", "ThreeMonth", "Document", "HR", "HR", 90, 350, false, true, false, "Document", null)
    ];

    static NewJoinerItem Item(
        string code, string name, string description, string stage, string taskType,
        string category, string role, int dueDays, int sort, bool mandatory,
        bool evidence, bool verify, string? evidenceType, string? module) =>
        new(code, name, description, stage, taskType, category, role, dueDays, sort, mandatory, evidence, verify, evidenceType, module);
}

public sealed record NewJoinerItem(
    string ItemCode,
    string TaskName,
    string Description,
    string Stage,
    string TaskType,
    string Category,
    string AssignedRole,
    int DueOffsetDays,
    int SortOrder,
    bool IsMandatory,
    bool RequiresEvidence,
    bool RequiresVerification,
    string? EvidenceType,
    string? LinkedModule);
