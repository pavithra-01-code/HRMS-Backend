using Hrms.Models.Common;
using Hrms.Models.Payroll;

namespace Hrms.Services.Interface;

public interface IPeoplePayrollService
{
    Task<PeoplePayrollAccessDto> GetAccessContextAsync(CancellationToken cancellationToken);
    Task<PayrollLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PayrollDashboardDto> GetDashboardAsync(CancellationToken cancellationToken);
    Task LockPayrollAsync(CancellationToken cancellationToken);
    Task<PayrollRunKpiDto> GetRunKpisAsync(CancellationToken cancellationToken);
    Task<PagedResult<PayrollRunDto>> SearchRunsAsync(PayrollRunFilterRequest request, CancellationToken cancellationToken);
    Task<PayrollRunDetailDto> GetRunAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayrollRunDeskRowDto>> GetRunDeskAsync(CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> GetRunBoardAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> SetLineVerificationAsync(Guid id, Guid lineId, SavePayrollLineVerificationDto dto, CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> SetAttendanceReviewAsync(Guid id, Guid lineId, SavePayrollAttendanceReviewDto dto, CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> ApproveAllAttendanceAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollAttendanceDrilldownDto> GetAttendanceDrilldownAsync(Guid id, Guid lineId, CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> FetchAttendanceAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunBoardDto> UpdateDeskDetailAsync(Guid id, SavePayrollDeskDetailDto dto, CancellationToken cancellationToken);
    Task<PayrollRunDto> SendBackAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> CreateRunAsync(SavePayrollRunDto dto, CancellationToken cancellationToken);
    Task<PayrollRunDto> UpdateRunAsync(Guid id, SavePayrollRunDto dto, CancellationToken cancellationToken);
    Task<PayrollRunDto> ProcessRunAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> CancelRunAsync(Guid id, CancellationToken cancellationToken);
    Task DeleteRunAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> VerifyHrAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> ApproveFinanceAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> LockRunAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollRunDto> ReleaseRunAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollFileDto> ExportDumpAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollOversightLookupsDto> GetOversightLookupsAsync(CancellationToken cancellationToken);
    Task<PagedResult<PayrollAuditRowDto>> SearchAuditAsync(PayrollAuditFilterRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayrollMonthSummaryDto>> GetMonthlySummaryAsync(int? year, int? month, CancellationToken cancellationToken);
    Task<PayrollReportPackDto> GetReportPackAsync(int? year, int? month, Guid? departmentId, string? payGroup, CancellationToken cancellationToken);
    Task<PayrollFileDto> ExportFilteredDumpAsync(PayrollDumpFilter filter, CancellationToken cancellationToken);
    Task<PagedResult<PayslipAdminDto>> SearchPayslipsAsync(PayslipAdminFilterRequest request, CancellationToken cancellationToken);
    Task<PayslipViewDto> GetPayslipDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<PayrollFileDto> DownloadPayslipAsync(Guid id, CancellationToken cancellationToken);
}
