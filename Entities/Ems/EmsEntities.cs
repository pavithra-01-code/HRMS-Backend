#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("Policy", Schema = "ems")]
public class EmsPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public bool IsDeleted { get; set; }

    public bool Enabled { get; set; } = true;

    public bool SelfView { get; set; } = true;

    public bool BlurScreenshots { get; set; } = true;

    public bool TrackWeekends { get; set; }

    public int RetentionDays { get; set; } = 30;

    public int IdleThresholdSeconds { get; set; } = 300;

    public int ScreenshotIntervalSeconds { get; set; } = 300;

    /// <summary>How many screenshots the agent captures within each interval (default 5 every 5 minutes).</summary>
    public int ScreenshotsPerInterval { get; set; } = 5;

    /// <summary>Minutes from midnight in India Standard Time. The agent should capture inside this window.</summary>
    public int WorkdayStartMinutes { get; set; } = 540;

    public int WorkdayEndMinutes { get; set; } = 1080;

    [StringLength(1000)]
    public string? NoticeText { get; set; }

    [StringLength(64)]
    public string EnrollmentKey { get; set; } = "";

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }
}

[Table("MenuGrant", Schema = "ems")]
public class EmsMenuGrant
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public bool IsDeleted { get; set; }

    [StringLength(40)]
    public string RoleKey { get; set; } = "";

    [StringLength(40)]
    public string MenuKey { get; set; } = "";

    public bool IsEnabled { get; set; }

    public DateTime CreatedDate { get; set; }
}

[Table("Device", Schema = "ems")]
public class EmsDevice
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public bool IsDeleted { get; set; }

    [StringLength(100)]
    public string MachineName { get; set; } = "";

    [StringLength(40)]
    public string? AgentVersion { get; set; }

    [StringLength(100)]
    public string? OsVersion { get; set; }

    [StringLength(45)]
    public string? LocalIp { get; set; }

    [StringLength(45)]
    public string? PublicIp { get; set; }

    [StringLength(17)]
    public string? MacAddress { get; set; }

    [StringLength(500)]
    public string? ApiKeyHash { get; set; }

    [StringLength(16)]
    public string? ApiKeyPrefix { get; set; }

    public bool BlurScreenshots { get; set; } = true;

    [StringLength(30)]
    public string CaptureProfile { get; set; } = "Normal";

    public string? AllMacAddressesJson { get; set; }

    public bool IsPrimary { get; set; } = true;

    public bool IsActive { get; set; } = true;

    public long? ReplacedByDeviceId { get; set; }

    public DateTime? FirstRegisteredUtc { get; set; }

    public DateTime? LastHeartbeatUtc { get; set; }

    public bool IsAuthorized { get; set; } = true;

    public DateTime CreatedDate { get; set; }
}

[Table("ActivityMinute", Schema = "ems")]
public class EmsActivityMinute
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? DeviceId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime TimestampUtc { get; set; }

    public int UserActiveSeconds { get; set; }

    public int MachineActiveSeconds { get; set; }

    [StringLength(150)]
    public string? AppName { get; set; }

    [StringLength(255)]
    public string? Domain { get; set; }

    [StringLength(300)]
    public string? WindowTitle { get; set; }

    [StringLength(30)]
    public string? Category { get; set; }
}

[Table("Screenshot", Schema = "ems")]
public class EmsScreenshot
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? DeviceId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CapturedAtUtc { get; set; }

    /// <summary>Relative path under App_Data/ems-screenshots.</summary>
    [StringLength(500)]
    public string RelativePath { get; set; } = "";

    public bool Blurred { get; set; } = true;

    public int? FileSizeBytes { get; set; }

    public short? ResolutionWidth { get; set; }

    public short? ResolutionHeight { get; set; }

    [StringLength(64)]
    public string? ClientRecordId { get; set; }

    public bool IsOfflineBuffered { get; set; }

    public short? CaptureIntervalSeconds { get; set; }
}

[Table("ScreenshotView", Schema = "ems")]
public class EmsScreenshotView
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public bool IsDeleted { get; set; }

    public long ScreenshotId { get; set; }

    public long ViewerUserId { get; set; }

    public DateTime ViewedAtUtc { get; set; }
}

[Table("EmployeeMapping", Schema = "ems")]
public class EmsEmployeeMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public int EmsEmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }
}

/// <summary>Per-employee EMS eligibility override. Inherit uses department/global defaults.</summary>
[Table("EmployeeAccess", Schema = "ems")]
public class EmsEmployeeAccess
{
    public const byte AccessInherit = 0;
    public const byte AccessEnabled = 1;
    public const byte AccessDisabled = 2;

    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    /// <summary>0 = Inherit, 1 = Enabled, 2 = Disabled.</summary>
    public byte AccessMode { get; set; } = AccessInherit;

    [StringLength(16)]
    public string? LastTicketPrefix { get; set; }

    public DateTime? LastTicketExpiresAtUtc { get; set; }

    public DateTime? LastTicketGeneratedAtUtc { get; set; }

    public long? LastTicketGeneratedByUserId { get; set; }

    public long? ModifiedByUserId { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }
}

/// <summary>Department default for EMS eligibility when an employee has no individual override.</summary>
[Table("DepartmentAccess", Schema = "ems")]
public class EmsDepartmentAccess
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long DepartmentId { get; set; }

    public bool IsEnabled { get; set; }

    public long? ModifiedByUserId { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }
}

/// <summary>
/// Company-scoped "who can see what" for EMS. Configured by HR / Super Admin.
/// RoleKey: SUPER_ADMIN | HR_ADMIN | MANAGER | EMPLOYEE.
/// FeatureKey: Screenshots | AppUsage | Reports.
/// Scope is implied by role (org / team / self).
/// </summary>
[Table("VisibilityGrant", Schema = "ems")]
public class EmsVisibilityGrant
{
    public const string RoleSuperAdmin = "SUPER_ADMIN";
    public const string RoleHr = "HR_ADMIN";
    public const string RoleManager = "MANAGER";
    public const string RoleEmployee = "EMPLOYEE";

    public const string FeatureScreenshots = "Screenshots";
    public const string FeatureAppUsage = "AppUsage";
    public const string FeatureReports = "Reports";

    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public bool IsDeleted { get; set; }

    [StringLength(40)]
    public string RoleKey { get; set; } = "";

    [StringLength(40)]
    public string FeatureKey { get; set; } = "";

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }
}

/// <summary>One-time agent enrollment ticket bound to an HRMS employee (CompanyId + EmployeeId).</summary>
[Table("EnrollmentTicket", Schema = "ems")]
public class EmsEnrollmentTicket
{
    [Key]
    public Guid TicketId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = "";

    [StringLength(200)]
    public string FullName { get; set; } = "";

    [StringLength(100)]
    public string? Department { get; set; }

    [StringLength(100)]
    public string? Designation { get; set; }

    [StringLength(100)]
    public string? Location { get; set; }

    [StringLength(500)]
    public string TokenHash { get; set; } = "";

    [StringLength(16)]
    public string TokenPrefix { get; set; } = "";

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? UsedAtUtc { get; set; }

    public long? UsedByDeviceId { get; set; }

    public bool IsRevoked { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public long? CreatedByUserId { get; set; }
}

/// <summary>Granular agent activity samples (replaces minute rollup as primary ingest).</summary>
[Table("ActivityMetric", Schema = "ems")]
public class EmsActivityMetric
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long DeviceId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime TimestampUtc { get; set; }

    [StringLength(45)]
    public string? LocalIp { get; set; }

    [StringLength(45)]
    public string? PublicIp { get; set; }

    [StringLength(40)]
    public string SessionState { get; set; } = "ACTIVE_UNLOCKED";

    public byte MachineActiveSeconds { get; set; }

    public byte UserActiveSeconds { get; set; }

    [StringLength(150)]
    public string? AppName { get; set; }

    [StringLength(500)]
    public string? WindowTitle { get; set; }

    [StringLength(50)]
    public string? BrowserName { get; set; }

    [StringLength(2048)]
    public string? RawUrl { get; set; }

    [StringLength(255)]
    public string? Domain { get; set; }

    [StringLength(30)]
    public string? Category { get; set; }

    public bool IsOfflineBuffered { get; set; }

    [StringLength(64)]
    public string? ClientRecordId { get; set; }

    public int MouseEventDeltas { get; set; }

    public int KeyboardEventCount { get; set; }

    [Column(TypeName = "decimal(4,2)")]
    public decimal ProductivityWeight { get; set; } = 0.5m;
}

[Table("DailySummary", Schema = "ems")]
public class EmsDailySummary
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public bool IsDeleted { get; set; }

    public DateOnly WorkDate { get; set; }

    public int ActiveSeconds { get; set; }

    public int IdleSeconds { get; set; }

    public int ProductiveSeconds { get; set; }

    public int ScreenshotCount { get; set; }

    [StringLength(150)]
    public string? TopAppName { get; set; }

    public DateTime ComputedAtUtc { get; set; }
}

[Table("Category", Schema = "ems")]
public class EmsCategory
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public bool IsDeleted { get; set; }

    [StringLength(10)]
    public string Kind { get; set; } = "App";

    [StringLength(200)]
    public string Pattern { get; set; } = "";

    [StringLength(30)]
    public string Category { get; set; } = "Neutral";

    [Column(TypeName = "decimal(4,2)")]
    public decimal Weight { get; set; } = 0.5m;

    public DateTime CreatedDate { get; set; }
}
