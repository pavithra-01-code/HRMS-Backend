#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollRegisterRowDto(
    Guid RunLineId,
    Guid EmployeePublicId,
    string? EmployeeCode,
    string? EmployeeName,
    decimal Gross,
    decimal Deductions,
    decimal Net,
    decimal EmployerCost,
    string Status);

public sealed record GlobalPayrollRegisterDto(
    Guid RunId,
    Guid LegalEntityId,
    string LegalEntityName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    int EmployeeCount,
    decimal TotalGross,
    decimal TotalNet,
    decimal TotalEmployerCost,
    IReadOnlyList<GlobalPayrollRegisterRowDto> Rows);

public sealed record GlobalPayrollVarianceSummaryDto(
    Guid RunId,
    int LineCount,
    int ErrorCount,
    decimal TotalGross,
    decimal TotalDeductions,
    decimal TotalNet,
    decimal TotalEmployerCost,
    decimal AverageNet,
    decimal MaxGross,
    decimal MinGross,
    IReadOnlyList<string> Notes);

public sealed record GlobalPayrollAuditTrailItemDto(
    Guid Id,
    string Source,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId,
    Guid? RelatedPublicId);

public sealed record GlobalPayrollCalculationTraceItemDto(
    Guid ResultId,
    Guid EmployeePublicId,
    long EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    string EngineVersion,
    decimal Gross,
    decimal NetPay,
    string? TraceJson,
    DateTime CreatedDate);
