namespace Hrms.Constant;

/// <summary>Permission codes identical to sec.Permission seed in 900_SeedReference.sql. Keep this file and the seed in lockstep (CI test).</summary>
public static class Permissions
{
    public static class Organization
    {
        public const string View = "Organization.View";
        public const string Create = "Organization.Create";
        public const string Edit = "Organization.Edit";
        public const string Delete = "Organization.Delete";
        public const string Approve = "Organization.Approve";
        public const string Export = "Organization.Export";
    }

    public static class Security
    {
        public const string View = "Security.View";
        public const string Create = "Security.Create";
        public const string Edit = "Security.Edit";
        public const string Delete = "Security.Delete";
        public const string Approve = "Security.Approve";
        public const string Export = "Security.Export";
    }

    public static class Employee
    {
        public const string View = "Employee.View";
        public const string Create = "Employee.Create";
        public const string Edit = "Employee.Edit";
        public const string Delete = "Employee.Delete";
        public const string Approve = "Employee.Approve";
        public const string Export = "Employee.Export";
    }

    public static class Attendance
    {
        public const string View = "Attendance.View";
        public const string Create = "Attendance.Create";
        public const string Edit = "Attendance.Edit";
        public const string Delete = "Attendance.Delete";
        public const string Approve = "Attendance.Approve";
        public const string Export = "Attendance.Export";
    }

    public static class Leave
    {
        public const string View = "Leave.View";
        public const string Create = "Leave.Create";
        public const string Edit = "Leave.Edit";
        public const string Delete = "Leave.Delete";
        public const string Approve = "Leave.Approve";
        public const string Export = "Leave.Export";
    }

    public static class Spl
    {
        public const string ViewConfig = "Spl.ViewConfig";
        public const string ManagePolicy = "Spl.ManagePolicy";
        public const string ManageEligibility = "Spl.ManageEligibility";
        public const string GrantEntitlement = "Spl.GrantEntitlement";
        public const string Transfer = "Spl.Transfer";
        public const string ViewOwnHistory = "Spl.ViewOwnHistory";
        public const string ViewOrgHistory = "Spl.ViewOrgHistory";
        public const string ReverseTransfer = "Spl.ReverseTransfer";
        public const string ApproveTransfer = "Spl.ApproveTransfer";
        public const string ViewReports = "Spl.ViewReports";
    }

    public static class Payroll
    {
        public const string View = "Payroll.View";
        public const string Create = "Payroll.Create";
        public const string Edit = "Payroll.Edit";
        public const string Delete = "Payroll.Delete";
        public const string Approve = "Payroll.Approve";
        public const string Export = "Payroll.Export";
    }

    public static class Loan
    {
        public const string View = "Loan.View";
        public const string Apply = "Loan.Apply";
        public const string Manage = "Loan.Manage";
        public const string Approve = "Loan.Approve";
        public const string Disburse = "Loan.Disburse";
        public const string Ledger = "Loan.Ledger";
        public const string Reconcile = "Loan.Reconcile";
        public const string Report = "Loan.Report";
    }

    public static class Expense
    {
        public const string View = "Expense.View";
        public const string Create = "Expense.Create";
        public const string Edit = "Expense.Edit";
        public const string Delete = "Expense.Delete";
        public const string Approve = "Expense.Approve";
        public const string Export = "Expense.Export";
    }

    public static class Performance
    {
        public const string View = "Performance.View";
        public const string Create = "Performance.Create";
        public const string Edit = "Performance.Edit";
        public const string Delete = "Performance.Delete";
        public const string Approve = "Performance.Approve";
        public const string Export = "Performance.Export";
    }

    public static class Training
    {
        public const string View = "Training.View";
        public const string Create = "Training.Create";
        public const string Edit = "Training.Edit";
        public const string Delete = "Training.Delete";
        public const string Approve = "Training.Approve";
        public const string Export = "Training.Export";
    }

    public static class HelpDesk
    {
        public const string View = "HelpDesk.View";
        public const string Create = "HelpDesk.Create";
        public const string Edit = "HelpDesk.Edit";
        public const string Delete = "HelpDesk.Delete";
        public const string Approve = "HelpDesk.Approve";
        public const string Export = "HelpDesk.Export";
    }

    public static class Survey
    {
        public const string View = "Survey.View";
        public const string Create = "Survey.Create";
        public const string Edit = "Survey.Edit";
        public const string Delete = "Survey.Delete";
        public const string Approve = "Survey.Approve";
        public const string Export = "Survey.Export";
    }

    public static class Recruitment
    {
        public const string View = "Recruitment.View";
        public const string Create = "Recruitment.Create";
        public const string Edit = "Recruitment.Edit";
        public const string Delete = "Recruitment.Delete";
        public const string Approve = "Recruitment.Approve";
        public const string Export = "Recruitment.Export";
    }

    public static class Onboarding
    {
        public const string View = "Onboarding.View";
        public const string Create = "Onboarding.Create";
        public const string Edit = "Onboarding.Edit";
        public const string Delete = "Onboarding.Delete";
        public const string Approve = "Onboarding.Approve";
        public const string Export = "Onboarding.Export";
    }

    public static class GlobalOnboarding
    {
        public const string View = "GlobalOnboarding.View";
        public const string Configure = "GlobalOnboarding.Configure";
    }

    public static class GlobalPayroll
    {
        public const string View = "GlobalPayroll.View";
        public const string Configure = "GlobalPayroll.Configure";
        /// <summary>HR Verify → send run to finance (Approve to Finance).</summary>
        public const string HrApprove = "GlobalPayroll.HrApprove";
        /// <summary>Finance Approve → Lock → Release / release payslips.</summary>
        public const string FinanceApprove = "GlobalPayroll.FinanceApprove";
    }

    public static class Offboarding
    {
        public const string View = "Offboarding.View";
        public const string Create = "Offboarding.Create";
        public const string Edit = "Offboarding.Edit";
        public const string Delete = "Offboarding.Delete";
        public const string Approve = "Offboarding.Approve";
        public const string ManageAssets = "Offboarding.ManageAssets";
        public const string ManageFeedback = "Offboarding.ManageFeedback";
        public const string GenerateLetter = "Offboarding.GenerateLetter";
        public const string ApproveLetter = "Offboarding.ApproveLetter";
        public const string ManageSettlement = "Offboarding.ManageSettlement";
        public const string RecordPayment = "Offboarding.RecordPayment";
        public const string ViewDeactivationReadiness = "Offboarding.ViewDeactivationReadiness";
        public const string DeactivateAccount = "Offboarding.DeactivateAccount";
        public const string Complete = "Offboarding.Complete";
        public const string ApproveException = "Offboarding.ApproveException";
        public const string Export = "Offboarding.Export";
    }

    public static class Ems
    {
        public const string ViewDashboard = "Ems.ViewDashboard";
        public const string ViewSelf = "Ems.ViewSelf";
        public const string ViewTeam = "Ems.ViewTeam";
        public const string ViewOrganization = "Ems.ViewOrganization";
        public const string ViewScreenshots = "Ems.ViewScreenshots";
        public const string ManageDevices = "Ems.ManageDevices";
        public const string Configure = "Ems.Configure";
        public const string ViewReports = "Ems.ViewReports";
    }

    public static class Asset
    {
        public const string View = "Asset.View";
        public const string Create = "Asset.Create";
        public const string Edit = "Asset.Edit";
        public const string Delete = "Asset.Delete";
        public const string Approve = "Asset.Approve";
        public const string Export = "Asset.Export";
    }

    public static class Workflow
    {
        public const string View = "Workflow.View";
        public const string Create = "Workflow.Create";
        public const string Edit = "Workflow.Edit";
        public const string Delete = "Workflow.Delete";
        public const string Approve = "Workflow.Approve";
        public const string Export = "Workflow.Export";
    }

    public static class Report
    {
        public const string View = "Report.View";
        public const string Create = "Report.Create";
        public const string Edit = "Report.Edit";
        public const string Delete = "Report.Delete";
        public const string Approve = "Report.Approve";
        public const string Export = "Report.Export";
    }

    public static class Settings
    {
        public const string View = "Settings.View";
        public const string Create = "Settings.Create";
        public const string Edit = "Settings.Edit";
        public const string Delete = "Settings.Delete";
        public const string Approve = "Settings.Approve";
        public const string Export = "Settings.Export";
    }

    public static IReadOnlyList<string> All { get; } =
    [
        Organization.View,
        Organization.Create,
        Organization.Edit,
        Organization.Delete,
        Organization.Approve,
        Organization.Export,
        Security.View,
        Security.Create,
        Security.Edit,
        Security.Delete,
        Security.Approve,
        Security.Export,
        Employee.View,
        Employee.Create,
        Employee.Edit,
        Employee.Delete,
        Employee.Approve,
        Employee.Export,
        Attendance.View,
        Attendance.Create,
        Attendance.Edit,
        Attendance.Delete,
        Attendance.Approve,
        Attendance.Export,
        Leave.View,
        Leave.Create,
        Leave.Edit,
        Leave.Delete,
        Leave.Approve,
        Leave.Export,
        Spl.ViewConfig,
        Spl.ManagePolicy,
        Spl.ManageEligibility,
        Spl.GrantEntitlement,
        Spl.Transfer,
        Spl.ViewOwnHistory,
        Spl.ViewOrgHistory,
        Spl.ReverseTransfer,
        Spl.ApproveTransfer,
        Spl.ViewReports,
        Payroll.View,
        Payroll.Create,
        Payroll.Edit,
        Payroll.Delete,
        Payroll.Approve,
        Payroll.Export,
        Loan.View,
        Loan.Apply,
        Loan.Manage,
        Loan.Approve,
        Loan.Disburse,
        Loan.Ledger,
        Loan.Reconcile,
        Loan.Report,
        Expense.View,
        Expense.Create,
        Expense.Edit,
        Expense.Delete,
        Expense.Approve,
        Expense.Export,
        Performance.View,
        Performance.Create,
        Performance.Edit,
        Performance.Delete,
        Performance.Approve,
        Performance.Export,
        Training.View,
        Training.Create,
        Training.Edit,
        Training.Delete,
        Training.Approve,
        Training.Export,
        HelpDesk.View,
        HelpDesk.Create,
        HelpDesk.Edit,
        HelpDesk.Delete,
        HelpDesk.Approve,
        HelpDesk.Export,
        Survey.View,
        Survey.Create,
        Survey.Edit,
        Survey.Delete,
        Survey.Approve,
        Survey.Export,
        Recruitment.View,
        Recruitment.Create,
        Recruitment.Edit,
        Recruitment.Delete,
        Recruitment.Approve,
        Recruitment.Export,
        Onboarding.View,
        Onboarding.Create,
        Onboarding.Edit,
        Onboarding.Delete,
        Onboarding.Approve,
        Onboarding.Export,
        GlobalOnboarding.View,
        GlobalOnboarding.Configure,
        GlobalPayroll.View,
        GlobalPayroll.Configure,
        GlobalPayroll.HrApprove,
        GlobalPayroll.FinanceApprove,
        Offboarding.View,
        Offboarding.Create,
        Offboarding.Edit,
        Offboarding.Delete,
        Offboarding.Approve,
        Offboarding.ManageAssets,
        Offboarding.ManageFeedback,
        Offboarding.GenerateLetter,
        Offboarding.ApproveLetter,
        Offboarding.ManageSettlement,
        Offboarding.RecordPayment,
        Offboarding.ViewDeactivationReadiness,
        Offboarding.DeactivateAccount,
        Offboarding.Complete,
        Offboarding.ApproveException,
        Offboarding.Export,
        Ems.ViewDashboard,
        Ems.ViewSelf,
        Ems.ViewTeam,
        Ems.ViewOrganization,
        Ems.ViewScreenshots,
        Ems.ManageDevices,
        Ems.Configure,
        Ems.ViewReports,
        Asset.View,
        Asset.Create,
        Asset.Edit,
        Asset.Delete,
        Asset.Approve,
        Asset.Export,
        Workflow.View,
        Workflow.Create,
        Workflow.Edit,
        Workflow.Delete,
        Workflow.Approve,
        Workflow.Export,
        Report.View,
        Report.Create,
        Report.Edit,
        Report.Delete,
        Report.Approve,
        Report.Export,
        Settings.View,
        Settings.Create,
        Settings.Edit,
        Settings.Delete,
        Settings.Approve,
        Settings.Export,
    ];
}
