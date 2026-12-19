using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<AttendanceRequestSetting> AttendanceRequestSettings { get; set; }

    public virtual DbSet<AttendanceRequestPolicy> AttendanceRequestPolicies { get; set; }

    public virtual DbSet<AttendanceRequestPolicyAssignment> AttendanceRequestPolicyAssignments { get; set; }

    public virtual DbSet<AttendanceRequestReminderLog> AttendanceRequestReminderLogs { get; set; }

    public virtual DbSet<VendorPunchQueueItem> VendorPunchQueue { get; set; }

    public virtual DbSet<CandidateScreening> CandidateScreenings { get; set; }

    public virtual DbSet<WorkforceOperation> WorkforceOperations { get; set; }

    public virtual DbSet<ShiftBreakConfiguration> ShiftBreakConfigurations { get; set; }

    public virtual DbSet<EmployeeBreakLog> EmployeeBreakLogs { get; set; }

    public virtual DbSet<EmployeeBreakDailySummary> EmployeeBreakDailySummaries { get; set; }

    public virtual DbSet<AttendanceEventNote> AttendanceEventNotes { get; set; }

    public virtual DbSet<EmsPolicy> EmsPolicies { get; set; }

    public virtual DbSet<EmsMenuGrant> EmsMenuGrants { get; set; }

    public virtual DbSet<EmsDevice> EmsDevices { get; set; }

    public virtual DbSet<EmsActivityMinute> EmsActivityMinutes { get; set; }

    public virtual DbSet<EmsScreenshot> EmsScreenshots { get; set; }

    public virtual DbSet<EmsScreenshotView> EmsScreenshotViews { get; set; }

    public virtual DbSet<EmsCategory> EmsCategories { get; set; }

    public virtual DbSet<EmsEmployeeMapping> EmsEmployeeMappings { get; set; }

    public virtual DbSet<EmsEmployeeAccess> EmsEmployeeAccessRows { get; set; }

    public virtual DbSet<EmsDepartmentAccess> EmsDepartmentAccessRows { get; set; }

    public virtual DbSet<EmsVisibilityGrant> EmsVisibilityGrants { get; set; }

    public virtual DbSet<EmsEnrollmentTicket> EmsEnrollmentTickets { get; set; }

    public virtual DbSet<EmsActivityMetric> EmsActivityMetrics { get; set; }

    public virtual DbSet<EmsDailySummary> EmsDailySummaries { get; set; }
}
