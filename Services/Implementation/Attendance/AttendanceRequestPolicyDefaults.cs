#nullable enable
using System.Text.Json;

namespace Hrms.Services.Implementation.Attendance;

/// <summary>Default Rules / Reminder / Approval JSON seeded from product mockups (illustrative starting values only).</summary>
public static class AttendanceRequestPolicyDefaults
{
    public static string Rules(string requestType) => requestType switch
    {
        "WorkFromHome" => """
            {
              "application": { "allowSameDay": true, "allowBackdated": false, "maxBackdatedDays": 0, "allowFuture": true, "minAdvanceNoticeDays": 1, "deadlineTime": "18:00", "deadlineExtensionDays": 30, "dayCountMode": "BusinessDays" },
              "limits": { "maxDaysPerWeek": 2, "maxDaysPerMonth": 8, "maxConsecutiveDays": 3, "maxRequestsPerMonth": null },
              "allowedDays": { "mode": "AllWorkingDays", "weekdays": [1,2,3,4,5], "restrictWeekends": true, "restrictHolidays": true, "allowOnlyApprovedRemoteDays": false },
              "validation": { "reasonMandatory": true, "minReasonLength": 10, "documentRequired": false, "documentRequiredAfterDays": null, "preventDuplicates": true, "preventOverlaps": true },
              "remoteAttendance": { "allowRemoteCheckIn": true, "allowRemoteCheckOut": true, "autoCreateOnRemoteCheckIn": false, "allowPunchBeforeApproval": true, "allowWithOnDuty": false, "allowAfterOfficeHours": false }
            }
            """,
        "OnDuty" => """
            {
              "application": { "allowSameDay": true, "allowBackdated": true, "maxBackdatedDays": 3, "allowFuture": true, "minAdvanceNoticeDays": 1, "deadlineTime": "18:00", "dayCountMode": "BusinessDays" },
              "duration": { "allowFullDay": true, "allowHalfDay": true, "allowHourly": true, "minDurationHours": 1, "maxDurationHours": 8, "maxDaysPerRequest": 5, "maxDaysPerMonth": 10 },
              "validation": { "odTypeMandatory": true, "locationMandatory": true, "clientNameMandatory": true, "purposeMandatory": true, "reasonMandatory": true, "documentRequired": false, "documentRequiredAfterDays": 2, "preventDuplicates": true, "preventOverlaps": true },
              "other": { "restrictWeekends": false, "restrictHolidays": false, "allowWithLeave": false, "allowWithWfh": false }
            }
            """,
        "HourlyPermission" => """
            {
              "application": { "allowSameDay": true, "allowBackdated": true, "maxBackdatedDays": 1, "allowFuture": true, "minAdvanceNoticeHours": 0, "deadlineBeforeStartHours": 0, "deadlineTime": null, "dayCountMode": "CalendarDays" },
              "limits": { "minDurationMinutes": 30, "maxDurationMinutes": 240, "maxRequestsPerDay": 2, "maxHoursPerDay": 4, "maxHoursPerWeek": 8, "maxHoursPerMonth": 16 },
              "validation": { "reasonMandatory": true, "minReasonLength": 10, "documentRequired": false, "documentRequiredAfterHours": 2, "preventOverlaps": true, "validateWithinShift": true, "restrictWeekends": false, "restrictHolidays": false, "allowMultipleSlotsPerDay": true },
              "attendance": { "countAsPayableWorkHours": true, "temporaryPermission": true },
              "permissionTypes": ["Personal Work", "Medical Appointment", "Bank Work", "Official Work"]
            }
            """,
        _ => """
            {
              "application": { "allowSameDay": true, "allowBackdated": true, "maxBackdatedDays": 7, "allowFuture": false, "deadlineTime": "23:59", "dayCountMode": "CalendarDays", "allowOnHolidays": true },
              "limits": { "maxRequestsPerWeek": 1, "maxRequestsPerMonth": 4, "maxRegularizedDaysPerMonth": 4, "maxCorrectionsPerDate": 1 },
              "punch": { "addNewPunch": true, "replaceFirstCheckIn": true, "replaceLastCheckOut": true, "allowCheckInCorrection": true, "allowCheckOutCorrection": true },
              "validation": { "reasonMandatory": true, "minReasonLength": 10, "documentRequired": true, "documentRequiredAfterDays": 3, "preventDuplicates": true, "preventOverlaps": true },
              "additional": { "allowOnlyOnApprovedRemoteDays": false, "restrictToWorkingDays": false, "allowOnHolidays": true },
              "lateException": { "enabled": false, "requireReason": true }
            }
            """
    };

    public static string Reminder(string requestType)
    {
        var code = "ATT_REQ_REMINDER_" + requestType.ToUpperInvariant();
        return $$"""
            {
              "enabled": false,
              "maxAttempts": 3,
              "frequencyHours": 24,
              "channels": ["InApp", "Email"],
              "timezone": "Asia/Kolkata",
              "intervals": [
                { "key": "first", "offsetValue": 2, "offsetUnit": "Days", "beforeDeadline": true },
                { "key": "second", "offsetValue": 1, "offsetUnit": "Days", "beforeDeadline": true },
                { "key": "final", "offsetValue": 3, "offsetUnit": "Hours", "beforeDeadline": true }
              ],
              "templateCode": "{{code}}",
              "escalation": { "enabled": false, "toManager": true, "toHr": false }
            }
            """;
    }

    public static string Approval() => """
        {
          "required": true,
          "managerApproval": true,
          "hrApproval": false,
          "autoApprove": false,
          "escalationHours": null
        }
        """;

    public static (string Code, string Name, string Description) Meta(string requestType) => requestType switch
    {
        "WorkFromHome" => ("WFH-STD", "WFH - Standard Policy", "Default work-from-home rules for all employees."),
        "OnDuty" => ("OD-STD", "OD - Standard", "Default on-duty rules for all employees."),
        "HourlyPermission" => ("HP-STD", "HP - Standard", "Default hourly permission rules for all employees."),
        _ => ("REG-STD", "General Regularization Policy", "Default attendance regularization rules for all employees.")
    };

    public static JsonElement EmptyObject()
    {
        using var doc = JsonDocument.Parse("{}");
        return doc.RootElement.Clone();
    }
}
