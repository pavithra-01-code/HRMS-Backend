namespace Hrms.Models.Leave;

public sealed record LeaveTypeBalanceDto(
    Guid Id,
    string Code,
    string Name,
    decimal EntitledDays,
    decimal CarriedForwardDays,
    decimal UsedDays,
    decimal AvailableDays);

public sealed record UpcomingItemDto(
    string Kind,
    string Title,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsOptional,
    string? Status);

public sealed record MyLeaveSummaryDto(
    bool HasEmployeeProfile,
    decimal BookedDays,
    decimal PendingDays,
    IReadOnlyList<LeaveTypeBalanceDto> LeaveTypes,
    IReadOnlyList<UpcomingItemDto> Upcoming);

public sealed record LeaveColleagueDto(Guid Id, string Name);

public sealed record LeaveTypeOptionDto(
    Guid Id, string Code, string Name, bool RequiresCertificate, bool IsOptionalHoliday,
    bool IsDescriptionMandatory = true, int? AdvanceNoticeValue = null, int? LateSubmissionGraceDays = null);

public sealed record LeaveLookupsDto(
    string EmployeeName,
    IReadOnlyList<LeaveTypeOptionDto> LeaveTypes,
    IReadOnlyList<DateOnly> OptionalHolidays,
    IReadOnlyList<LeaveColleagueDto> Colleagues);

public sealed record LeaveRequestDto(
    Guid Id,
    Guid LeaveTypeId,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string? HandoverTo,
    string? HandoverStatus,
    string Status,
    DateOnly Submitted,
    string Reason,
    bool IsHalfDay,
    string? HalfDaySession,
    string? MedicalCertificateUrl);

public sealed record SaveLeaveRequestDto(
    Guid? Id,
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    string? HalfDaySession,
    string? Reason,
    Guid? HandoverToEmployeeId,
    string? MedicalCertificateUrl,
    string? MedicalCertificateName);
