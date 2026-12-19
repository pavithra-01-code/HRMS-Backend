using Hrms.Entities;
using Hrms.Models.Payroll;

namespace Hrms.Services.Interface;

public interface IPayrollGlobalStructureService
{
    Task<PayrollLegalEntity> EnsureDefaultIndiaLegalEntityAsync(long companyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PayrollLegalEntityDto>> ListLegalEntitiesAsync(CancellationToken cancellationToken);

    Task<PayrollLegalEntityDto> UpsertLegalEntityAsync(SavePayrollLegalEntityDto dto, CancellationToken cancellationToken);

    Task<EmployeeEmploymentAssignmentDto?> GetEmploymentAssignmentAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<EmployeeEmploymentAssignmentDto> SetEmploymentAssignmentAsync(SaveEmployeeEmploymentAssignmentDto dto, CancellationToken cancellationToken);

    /// <summary>
    /// When <see cref="PayrollRun.ReportingCurrencyCode"/> differs from run currency, copies the latest FX rate onto the run.
    /// Leaves rate null when no rate exists unless <paramref name="requireRate"/> is true.
    /// </summary>
    Task SnapshotReportingFxAsync(PayrollRun run, bool requireRate = false, CancellationToken cancellationToken = default);
}
