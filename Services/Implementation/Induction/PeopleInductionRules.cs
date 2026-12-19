namespace Hrms.Services.Implementation.Induction;

public static class PeopleInductionRules
{
    public const string EventNewJoiner = "NewJoiner";
    public const string EventOffboarding = "Offboarding";

    public static readonly string[] ChecklistStatuses = ["InProgress", "Completed", "Cancelled"];
    public static readonly string[] ItemStatuses =
    [
        "Pending", "Assigned", "InProgress", "Issued", "WaitingForVerification",
        "Completed", "Rejected", "ReworkRequired", "Blocked", "NotApplicable", "Cancelled", "Waived"
    ];
    public static readonly string[] TaskTypes = ["MasterData", "Document", "Allocation", "Identity", "Access", "Training", "Compliance", "Activity", "Review"];
    public static readonly string[] Categories = ["HR", "IT", "Admin", "Department", "Training", "Compliance", "Survey", "Employee", "Finance", "Payroll"];
    public static readonly string[] Roles = ["HR", "IT", "Admin", "DepartmentHead", "Manager", "Employee", "Finance", "Payroll"];
    public static readonly string[] LinkedModules = ["OfferLetter", "Onboarding", "Offboarding", "EmployeeProfile", "EmployeeDocuments", "EmployeeIdCard", "Assets", "Survey", "Settlement"];
    public static readonly string[] EmploymentTypes = ["FullTime", "PartTime", "Contract", "Intern"];
    public static readonly string[] ReportTypes = ["Completion", "OverdueTasks", "DepartmentPending", "NewJoinerStatus"];
    public static readonly string[] VerifyStatuses = ["Verified", "Rejected", "ReworkRequired"];

    public static readonly (string Key, string Label)[] OnboardingStages = MyInductionRules.OnboardingStages;

    public static readonly (string Key, string Label)[] OffboardingStages =
    [
        ("Resignation", "Resignation"),
        ("NoticePeriod", "Notice Period"),
        ("ItAccessClearance", "IT Access"),
        ("AssetClearance", "Asset Clearance"),
        ("HrClearance", "HR Clearance"),
        ("FinanceSettlement", "Finance / F&F"),
        ("ExitDocuments", "Exit Documents"),
        ("FinalExit", "Final Exit")
    ];

    public static bool IsOffboarding(string? eventType) =>
        string.Equals(eventType, EventOffboarding, StringComparison.OrdinalIgnoreCase);

    public static string ProgramLabel(string? eventType) => MyInductionRules.ProgramLabel(eventType);

    public static string NormalizeEvent(string? eventType) =>
        IsOffboarding(eventType) ? EventOffboarding : EventNewJoiner;

    public static IReadOnlyList<(string Key, string Label)> StagesFor(string? eventType) =>
        IsOffboarding(eventType) ? OffboardingStages : OnboardingStages;

    public static string StageLabel(string? stage, string? eventType = null)
    {
        foreach (var item in StagesFor(eventType))
            if (item.Key == stage) return item.Label;
        return MyInductionRules.StageLabel(stage);
    }

    public static int DefaultDueDays(string? eventType) => IsOffboarding(eventType) ? 14 : 90;

    public static string DueDateBasis(string? eventType) =>
        IsOffboarding(eventType) ? "LastWorkingDate" : "EmployeeJoiningDate";

    public static bool IsResolved(string? status) => MyInductionRules.IsResolved(status);

    public static bool CountsResolved(string? status, bool requiresEvidence, long? evidenceFileId) =>
        MyInductionRules.CountsResolved(status, requiresEvidence, evidenceFileId);

    public static IReadOnlyList<NewJoinerItem> Catalog(string? eventType) =>
        IsOffboarding(eventType) ? OffboardingItems() : MyInductionRules.NewJoinerItems();

    public static IReadOnlyList<NewJoinerItem> OffboardingItems() =>
    [
        Item("OFF-RESIGN", "Resignation Request Submitted", "Completes when Offboarding case is submitted / resignation exists.", "Resignation", "MasterData", "Employee", "Employee", 0, 10, true, false, false, null, "Offboarding"),
        Item("OFF-REVIEW", "Resignation Request Reviewed", "Completes when Reporting Manager acknowledges the exit application.", "Resignation", "Review", "Department", "Manager", 0, 20, true, false, true, "Comment", "Offboarding"),
        Item("OFF-APPROVE", "Resignation Approved", "Completes when HR approves the offboarding case.", "Resignation", "Review", "HR", "HR", 0, 30, true, false, false, null, "Offboarding"),
        Item("OFF-LWD", "Last Working Day Confirmed", "Completes when confirmed LWD is set on the offboarding case.", "Resignation", "MasterData", "HR", "HR", 0, 40, true, false, false, null, "Offboarding"),
        Item("OFF-NOTICE-START", "Notice Period Start Date Recorded", "Completes when notice start is recorded on the case / resignation.", "Resignation", "MasterData", "HR", "HR", 0, 50, true, false, false, null, "Offboarding"),
        Item("OFF-NOTICE-TRACK", "Notice Period Status Tracked", "HR tracks notice remaining against last working day.", "Resignation", "Activity", "HR", "HR", 0, 60, true, false, false, null, null),
        Item("OFF-INIT", "Exit / Offboarding Checklist Initiated", "Completes when exit process is started on the offboarding case.", "Resignation", "MasterData", "HR", "HR", 0, 70, true, false, false, null, "Offboarding"),
        Item("OFF-HANDOVER-PLAN", "Work Handover Plan Submitted", "Completes when the exit handover plan is submitted on the offboarding case.", "NoticePeriod", "Activity", "Employee", "Employee", 0, 80, true, true, false, "Document", "Offboarding"),
        Item("OFF-HANDOVER-MGR", "Handover Reviewed by Reporting Manager", "Completes when the reporting manager reviews the handover plan on the case.", "NoticePeriod", "Review", "Department", "Manager", 0, 90, true, false, true, "Comment", "Offboarding"),
        Item("OFF-TASKS", "Pending Tasks / Projects Transferred", "Completes when the manager attests work transfer on the offboarding case.", "NoticePeriod", "Activity", "Department", "Manager", 0, 100, true, false, false, null, "Offboarding"),
        Item("OFF-KT", "Knowledge Transfer Completed", "Completes with work-transfer attestation on the offboarding case.", "NoticePeriod", "Activity", "Department", "Employee", 0, 110, true, false, false, null, "Offboarding"),
        Item("OFF-FILES", "Documents / Files Handover Completed", "Completes with work-transfer attestation on the offboarding case.", "NoticePeriod", "Activity", "Department", "Manager", 0, 120, true, false, false, null, "Offboarding"),
        Item("OFF-CLIENT", "Client / Customer Responsibilities Transferred", "Completes when client transfer is Completed or Not Applicable on the case.", "NoticePeriod", "Activity", "Department", "Manager", 0, 130, false, false, false, null, "Offboarding"),
        Item("OFF-HANDOVER-OK", "Handover Confirmation Received", "Completes when final handover confirmation is recorded.", "NoticePeriod", "Review", "Department", "DepartmentHead", 0, 140, true, false, true, "Comment", "Offboarding"),
        Item("OFF-EMAIL-OFF", "Official Email Access Disabled", "Auto when account deactivated on offboarding; otherwise IT marks manually.", "ItAccessClearance", "Access", "IT", "IT", 0, 150, true, false, false, null, "Offboarding"),
        Item("OFF-HRMS-OFF", "HRMS / Application Access Disabled", "IT disables application access.", "ItAccessClearance", "Access", "IT", "IT", 0, 160, true, false, false, null, null),
        Item("OFF-VPN-OFF", "VPN / Network Access Disabled", "IT disables VPN / network.", "ItAccessClearance", "Access", "IT", "IT", 0, 170, true, false, false, null, null),
        Item("OFF-SW-OFF", "System / Software Access Revoked", "IT revokes software licences and tools.", "ItAccessClearance", "Access", "IT", "IT", 0, 180, true, false, false, null, null),
        Item("OFF-BIO-OFF", "Biometric Access Disabled", "IT / Admin disable biometric access.", "ItAccessClearance", "Access", "IT", "IT", 0, 190, true, false, false, null, null),
        Item("OFF-WIFI-OFF", "Internet / Wi-Fi Access Disabled", "IT disables network access.", "ItAccessClearance", "Access", "IT", "IT", 0, 200, true, false, false, null, null),
        Item("OFF-OTHER-OFF", "Other Company Access Revoked", "Catch-all for remaining access.", "ItAccessClearance", "Access", "IT", "IT", 0, 210, false, false, false, null, null),
        Item("OFF-LAPTOP", "Laptop / Desktop Returned", "Return is recorded in Asset Management.", "AssetClearance", "Allocation", "IT", "IT", 0, 220, true, false, false, null, "Assets"),
        Item("OFF-MOBILE", "Mobile / Tablet Returned", "Complete or mark Not Applicable with reason if none issued.", "AssetClearance", "Allocation", "IT", "IT", 0, 230, false, false, false, null, "Assets"),
        Item("OFF-ID-RETURN", "ID Card Returned", "HR / Admin collect the identity card.", "AssetClearance", "Identity", "HR", "Admin", 0, 240, true, false, false, null, null),
        Item("OFF-ACCESS-CARD", "Access Card / Biometric Access Closed", "Admin / IT close physical access.", "AssetClearance", "Access", "IT", "Admin", 0, 250, true, false, false, null, null),
        Item("OFF-OTHER-ASSET", "Other Company Assets Returned", "Remaining assets returned through Asset Management.", "AssetClearance", "Allocation", "IT", "IT", 0, 260, false, false, false, null, "Assets"),
        Item("OFF-CONDITION", "Asset Condition Verified", "Condition is captured on the Asset Return record.", "AssetClearance", "Allocation", "IT", "IT", 0, 270, true, false, true, "Comment", "Assets"),
        Item("OFF-ASSET-CLEAR", "Asset Clearance Completed", "Completes when the employee has no current allocations.", "AssetClearance", "Allocation", "IT", "IT", 0, 280, true, false, false, null, "Assets"),
        Item("OFF-DOCS-HR", "Employee Documents Verified", "HR verifies the employee document file.", "HrClearance", "Document", "HR", "HR", 0, 290, true, false, false, null, "EmployeeDocuments"),
        Item("OFF-LEAVE", "Leave Balance Verified", "Read leave balances. Do not store a second balance here.", "HrClearance", "Review", "HR", "HR", 0, 300, true, false, false, null, null),
        Item("OFF-ATTEND", "Attendance Verified", "Read attendance for notice period.", "HrClearance", "Review", "HR", "HR", 0, 310, true, false, false, null, null),
        Item("OFF-NOTICE-OK", "Notice Period Verified", "HR confirms notice served or recovery applies.", "HrClearance", "Review", "HR", "HR", 0, 320, true, false, false, null, null),
        Item("OFF-INFO", "Employee Information Updated", "HR updates employee master for exit.", "HrClearance", "MasterData", "HR", "HR", 0, 330, true, false, false, null, null),
        Item("OFF-INTERVIEW", "Exit Interview Completed", "Completes when the exit interview is finalized on the offboarding case.", "HrClearance", "Review", "HR", "HR", 0, 340, true, false, false, null, "Offboarding"),
        Item("OFF-HR-CLEAR", "HR Clearance Completed", "HR signs departmental clearance.", "HrClearance", "Review", "HR", "HR", 0, 350, true, false, false, null, null),
        Item("OFF-SALARY", "Salary Dues Calculated", "Payroll calculates salary dues.", "FinanceSettlement", "Review", "Payroll", "Payroll", 7, 360, true, false, false, null, null),
        Item("OFF-ENCASH", "Leave Encashment Calculated", "Payroll leave encashment.", "FinanceSettlement", "Review", "Payroll", "Payroll", 7, 370, true, false, false, null, null),
        Item("OFF-LOAN", "Loan / Advance Recovery Verified", "Finance / payroll recovery check.", "FinanceSettlement", "Review", "Finance", "Finance", 7, 380, true, false, false, null, null),
        Item("OFF-RECOVER", "Asset / Other Recoveries Verified", "Finance confirms recoveries from asset condition.", "FinanceSettlement", "Review", "Finance", "Finance", 7, 390, true, false, false, null, null),
        Item("OFF-NOTICE-REC", "Notice Period Recovery Calculated", "Payroll notice recovery if applicable.", "FinanceSettlement", "Review", "Payroll", "Payroll", 7, 400, false, false, false, null, null),
        Item("OFF-GRATUITY", "Gratuity Eligibility Verified", "HR / payroll eligibility check.", "FinanceSettlement", "Review", "Payroll", "HR", 7, 410, true, false, false, null, null),
        Item("OFF-FF-PREP", "Full & Final Settlement Prepared", "Completes when Final Settlement Confirmation is uploaded.", "FinanceSettlement", "Review", "Finance", "Finance", 7, 420, true, false, false, null, "Offboarding"),
        Item("OFF-FF-APPR", "Final Settlement Approved", "HR / Finance approve the settlement.", "FinanceSettlement", "Review", "Finance", "Finance", 7, 430, true, false, true, "Comment", null),
        Item("OFF-FF-PAY", "Final Payment Completed", "Completes when F&F is processed / paid in Payroll.", "FinanceSettlement", "Review", "Finance", "Finance", 7, 440, false, false, false, null, "Settlement"),
        Item("OFF-RELIEVING", "Relieving Letter Generated", "Completes when relieving letter is uploaded on the offboarding case.", "ExitDocuments", "Document", "HR", "HR", 7, 450, true, true, false, "Document", "Offboarding"),
        Item("OFF-EXPERIENCE", "Experience Letter Generated", "Completes when experience letter is uploaded on the offboarding case.", "ExitDocuments", "Document", "HR", "HR", 7, 460, true, true, false, "Document", "Offboarding"),
        Item("OFF-FF-STMT", "Final Settlement Statement Generated", "Statement from Payroll / Finance.", "ExitDocuments", "Document", "Finance", "Finance", 7, 470, false, true, false, "Document", "Offboarding"),
        Item("OFF-STATUTORY", "Required Statutory Documents Provided", "Form 16 / PF / other statutory papers.", "ExitDocuments", "Document", "HR", "HR", 7, 480, false, false, false, null, null),
        Item("OFF-DOCS-DELIVER", "Exit Documents Delivered to Employee", "Completes when exit documents are emailed to personal email.", "ExitDocuments", "Activity", "HR", "HR", 7, 490, true, false, false, null, "Offboarding"),
        Item("OFF-DEPT-ALL", "All Department Clearances Completed", "HR confirms department, IT, and finance clearance.", "FinalExit", "Review", "HR", "HR", 14, 500, true, false, false, null, null),
        Item("OFF-ASSETS-ALL", "All Assets Returned", "Same source as asset clearance: no current allocations.", "FinalExit", "Allocation", "IT", "IT", 14, 510, true, false, false, null, "Assets"),
        Item("OFF-ACCESS-ALL", "All System Access Disabled", "Completes when account is deactivated on the offboarding case.", "FinalExit", "Access", "IT", "IT", 14, 520, true, false, false, null, "Offboarding"),
        Item("OFF-FF-DONE", "Final Settlement Completed", "F&F confirmation uploaded / processed.", "FinalExit", "Review", "Finance", "Finance", 14, 530, true, false, false, null, "Offboarding"),
        Item("OFF-DOCS-DONE", "Exit Documents Completed", "Relieving and experience letters ready on the case.", "FinalExit", "Document", "HR", "HR", 14, 540, true, false, false, null, "Offboarding"),
        Item("OFF-STATUS", "Employee Status Changed to Exited", "Completes when EmploymentStatus is Resigned or Terminated.", "FinalExit", "MasterData", "HR", "HR", 14, 550, true, false, false, null, "EmployeeProfile"),
        Item("OFF-EXIT-DATE", "Exit Date Updated in HRMS", "Read Employee.TerminationDate.", "FinalExit", "MasterData", "HR", "HR", 14, 560, true, false, false, null, "EmployeeProfile"),
        Item("OFF-ARCHIVE", "Employee Record Archived", "Employee.IsActive = false after exit.", "FinalExit", "MasterData", "HR", "HR", 14, 570, true, false, false, null, "EmployeeProfile"),
        Item("OFF-CLOSE", "Offboarding Checklist Closed", "HR closes the offboarding program after mandatory items are resolved.", "FinalExit", "Review", "HR", "HR", 14, 580, true, false, false, null, null)
    ];

    static NewJoinerItem Item(
        string code, string name, string description, string stage, string taskType,
        string category, string role, int dueDays, int sort, bool mandatory,
        bool evidence, bool verify, string? evidenceType, string? module) =>
        new(code, name, description, stage, taskType, category, role, dueDays, sort, mandatory, evidence, verify, evidenceType, module);
}
