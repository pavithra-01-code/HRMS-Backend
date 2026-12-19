#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>
/// Field map from Time Masters / attendance snapshot columns to payroll input variables.
/// Payroll consumes approved attendance snapshots and does NOT recalculate attendance.
/// </summary>
public sealed class TimeMastersFieldMapDto
{
    public string WorkingDays { get; set; } = "WorkingDays";
    public string PresentDays { get; set; } = "PresentDays";
    public string PaidLeave { get; set; } = "PaidLeaveDays";
    public string UnpaidLeave { get; set; } = "UnpaidLeaveDays";
    public string PayableDays { get; set; } = "PayableDays";
    public string LopDays { get; set; } = "LopDays";
    public string OvertimeHours { get; set; } = "OvertimeHours";
    public string HolidayHours { get; set; } = "HolidayHours";
}

public sealed record GlobalPayrollTimeMastersMappingActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollTimeMastersMappingDto(
    Guid Id,
    Guid LegalEntityId,
    string LegalEntityName,
    Guid? ProfileId,
    TimeMastersFieldMapDto Mapping,
    string Status,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    string ConsumptionNote,
    IReadOnlyList<GlobalPayrollTimeMastersMappingActivityDto> Activities);

public sealed class SaveGlobalPayrollTimeMastersMappingDto
{
    public Guid? Id { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid? ProfileId { get; set; }
    public TimeMastersFieldMapDto Mapping { get; set; } = new();
    public string Status { get; set; } = "Draft";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
