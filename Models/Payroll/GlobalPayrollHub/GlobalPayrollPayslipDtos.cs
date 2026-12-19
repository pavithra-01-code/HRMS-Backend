#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollPayslipListItemDto(
    Guid Id,
    Guid RunId,
    Guid RunLineId,
    Guid EmployeePublicId,
    long EmployeeId,
    Guid LegalEntityId,
    string LegalEntityName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string CurrencyCode,
    decimal NetPay,
    int Version,
    string Status,
    DateTime? ReleasedAt,
    DateTime CreatedDate,
    string? CountryCode = null,
    string? EmployeeCode = null,
    string? EmployeeName = null,
    decimal? GrossPay = null,
    decimal? TotalDeductions = null);

public sealed record GlobalPayrollPayslipDetailDto(
    Guid Id,
    Guid RunId,
    Guid RunLineId,
    Guid EmployeePublicId,
    long EmployeeId,
    Guid LegalEntityId,
    string LegalEntityName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string CurrencyCode,
    decimal NetPay,
    string ContentJson,
    string? PdfPath,
    int Version,
    string Status,
    DateTime? ReleasedAt,
    DateTime CreatedDate,
    DateTime? ModifiedDate);

public sealed class GenerateGlobalPayrollPayslipsDto
{
    public Guid RunId { get; set; }

    /// <summary>Optional subset of run-line public ids. When empty, all lines are generated.</summary>
    public List<Guid>? RunLineIds { get; set; }
}
