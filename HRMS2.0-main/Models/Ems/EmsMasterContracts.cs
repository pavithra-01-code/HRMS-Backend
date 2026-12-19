#nullable enable
using System.Text.Json.Serialization;

namespace Hrms.Models.Ems;

public sealed class EmsMasterTrackerSummary
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("totalEmployees")]
    public int TotalEmployees { get; set; }

    [JsonPropertyName("activeTrackedEmployees")]
    public int ActiveTrackedEmployees { get; set; }

    [JsonPropertyName("totalTimeSpentFormatted")]
    public string? TotalTimeSpentFormatted { get; set; }

    [JsonPropertyName("totalMachineActiveFormatted")]
    public string? TotalMachineActiveFormatted { get; set; }

    [JsonPropertyName("totalUserActiveFormatted")]
    public string? TotalUserActiveFormatted { get; set; }

    [JsonPropertyName("systemUptimePct")]
    public decimal SystemUptimePct { get; set; }

    [JsonPropertyName("userActivePct")]
    public decimal UserActivePct { get; set; }

    [JsonPropertyName("lowActivityCount")]
    public int LowActivityCount { get; set; }
}

public sealed class EmsMasterTrackerEmployeeRow
{
    [JsonPropertyName("employeeId")]
    public int EmployeeId { get; set; }

    [JsonPropertyName("empCode")]
    public string? EmpCode { get; set; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("designation")]
    public string? Designation { get; set; }

    [JsonPropertyName("machineName")]
    public string? MachineName { get; set; }

    [JsonPropertyName("localIp")]
    public string? LocalIp { get; set; }

    [JsonPropertyName("checkIn")]
    public string? CheckIn { get; set; }

    [JsonPropertyName("checkOut")]
    public string? CheckOut { get; set; }

    [JsonPropertyName("totalDurationSeconds")]
    public long TotalDurationSeconds { get; set; }

    [JsonPropertyName("totalTimeSpent")]
    public string? TotalTimeSpent { get; set; }

    [JsonPropertyName("systemProductivityPct")]
    public decimal SystemProductivityPct { get; set; }

    [JsonPropertyName("userActiveProductivityPct")]
    public decimal UserActiveProductivityPct { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

public sealed class EmsMasterEmployeeDetailResponse
{
    [JsonPropertyName("employee")]
    public EmsMasterEmployeeInfo? Employee { get; set; }

    [JsonPropertyName("summary")]
    public EmsMasterEmployeeDaySummary? Summary { get; set; }

    [JsonPropertyName("hourlyCharts")]
    public List<EmsMasterHourlyChartPoint>? HourlyCharts { get; set; }
}

public sealed class EmsMasterEmployeeInfo
{
    [JsonPropertyName("employeeId")]
    public int EmployeeId { get; set; }

    [JsonPropertyName("empCode")]
    public string? EmpCode { get; set; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("designation")]
    public string? Designation { get; set; }
}

public sealed class EmsMasterEmployeeDaySummary
{
    [JsonPropertyName("checkIn")]
    public string? CheckIn { get; set; }

    [JsonPropertyName("checkOut")]
    public string? CheckOut { get; set; }

    [JsonPropertyName("totalDuration")]
    public string? TotalDuration { get; set; }

    [JsonPropertyName("systemProductivityPct")]
    public decimal SystemProductivityPct { get; set; }

    [JsonPropertyName("userActiveProductivityPct")]
    public decimal UserActiveProductivityPct { get; set; }
}

public sealed class EmsMasterHourlyChartPoint
{
    [JsonPropertyName("hourBlock")]
    public string? HourBlock { get; set; }

    [JsonPropertyName("displayHour")]
    public string? DisplayHour { get; set; }

    [JsonPropertyName("totalSystemMinutes")]
    public int TotalSystemMinutes { get; set; }

    [JsonPropertyName("activeUserMinutes")]
    public int ActiveUserMinutes { get; set; }

    [JsonPropertyName("idleMinutes")]
    public int IdleMinutes { get; set; }
}

public sealed class EmsMasterFleetHealthResponse
{
    [JsonPropertyName("generatedUtc")]
    public DateTime GeneratedUtc { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("online")]
    public int Online { get; set; }

    [JsonPropertyName("offline")]
    public int Offline { get; set; }

    [JsonPropertyName("devices")]
    public List<EmsMasterFleetDevice>? Devices { get; set; }
}

public sealed class EmsMasterFleetDevice
{
    [JsonPropertyName("deviceId")]
    public int DeviceId { get; set; }

    [JsonPropertyName("machineName")]
    public string? MachineName { get; set; }

    [JsonPropertyName("macAddress")]
    public string? MacAddress { get; set; }

    [JsonPropertyName("osVersion")]
    public string? OsVersion { get; set; }

    [JsonPropertyName("localIpAddress")]
    public string? LocalIpAddress { get; set; }

    [JsonPropertyName("agentVersion")]
    public string? AgentVersion { get; set; }

    [JsonPropertyName("blurScreenshots")]
    public bool BlurScreenshots { get; set; }

    [JsonPropertyName("captureProfile")]
    public string? CaptureProfile { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("isAuthorized")]
    public bool IsAuthorized { get; set; }

    [JsonPropertyName("isPrimary")]
    public bool IsPrimary { get; set; }

    [JsonPropertyName("firstRegisteredUtc")]
    public DateTime? FirstRegisteredUtc { get; set; }

    [JsonPropertyName("lastHeartbeatUtc")]
    public DateTime? LastHeartbeatUtc { get; set; }

    [JsonPropertyName("online")]
    public bool Online { get; set; }

    [JsonPropertyName("empCode")]
    public string? EmpCode { get; set; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }
}

public sealed class EmsMasterEnrollmentTicketResponse
{
    [JsonPropertyName("ticket")]
    public string? Ticket { get; set; }

    [JsonPropertyName("expiresAtUtc")]
    public DateTime ExpiresAtUtc { get; set; }

    [JsonPropertyName("empCode")]
    public string? EmpCode { get; set; }
}

public sealed class EmsMasterAppsReportRow
{
    [JsonPropertyName("employeeId")]
    public string? EmployeeId { get; set; }

    [JsonPropertyName("emsEmployeeId")]
    public int EmsEmployeeId { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("application")]
    public string? Application { get; set; }

    [JsonPropertyName("processName")]
    public string? ProcessName { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("activityDate")]
    public string? ActivityDate { get; set; }

    [JsonPropertyName("totalSeconds")]
    public long TotalSeconds { get; set; }

    [JsonPropertyName("totalTimeWorkedMinutes")]
    public int TotalTimeWorkedMinutes { get; set; }

    [JsonPropertyName("deviceName")]
    public string? DeviceName { get; set; }

    [JsonPropertyName("firstActive")]
    public string? FirstActive { get; set; }

    [JsonPropertyName("lastActive")]
    public string? LastActive { get; set; }

    [JsonPropertyName("sampleCount")]
    public int SampleCount { get; set; }
}

public sealed class EmsMasterAttendanceReportRow
{
    [JsonPropertyName("employeeId")]
    public string? EmployeeId { get; set; }

    [JsonPropertyName("emsEmployeeId")]
    public int EmsEmployeeId { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("activityDate")]
    public string? ActivityDate { get; set; }

    [JsonPropertyName("checkinDateTime")]
    public string? CheckinDateTime { get; set; }

    [JsonPropertyName("checkoutDateTime")]
    public string? CheckoutDateTime { get; set; }

    [JsonPropertyName("totalSystemUpSeconds")]
    public long TotalSystemUpSeconds { get; set; }

    [JsonPropertyName("totalUserActiveSeconds")]
    public long TotalUserActiveSeconds { get; set; }

    [JsonPropertyName("idleSeconds")]
    public long IdleSeconds { get; set; }

    [JsonPropertyName("systemProductivityPctExcludingIdle")]
    public int SystemProductivityPctExcludingIdle { get; set; }

    [JsonPropertyName("deviceName")]
    public string? DeviceName { get; set; }
}

public sealed class EmsMasterUrlsReportRow
{
    [JsonPropertyName("employeeId")]
    public string? EmployeeId { get; set; }

    [JsonPropertyName("emsEmployeeId")]
    public int EmsEmployeeId { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("department")]
    public string? Department { get; set; }

    [JsonPropertyName("domain")]
    public string? Domain { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("activityDate")]
    public string? ActivityDate { get; set; }

    [JsonPropertyName("totalSeconds")]
    public long TotalSeconds { get; set; }

    [JsonPropertyName("totalTimeWorkedMinutes")]
    public int TotalTimeWorkedMinutes { get; set; }

    [JsonPropertyName("deviceName")]
    public string? DeviceName { get; set; }

    [JsonPropertyName("firstVisited")]
    public string? FirstVisited { get; set; }

    [JsonPropertyName("lastVisited")]
    public string? LastVisited { get; set; }

    [JsonPropertyName("visitCount")]
    public int VisitCount { get; set; }
}