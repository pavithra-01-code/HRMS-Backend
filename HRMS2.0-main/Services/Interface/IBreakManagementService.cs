#nullable enable
using Hrms.Models.Break;
using Hrms.Models.Common;

namespace Hrms.Services.Interface;

public interface IBreakManagementService
{
    Task<BreakConfigurationSummaryDto> ListConfigurationsAsync(Guid? shiftId, CancellationToken cancellationToken);

    Task<BreakConfigurationRowDto> GetConfigurationAsync(Guid id, CancellationToken cancellationToken);

    Task<BreakConfigurationRowDto> SaveConfigurationAsync(Guid? id, SaveBreakConfigurationDto dto, CancellationToken cancellationToken);

    Task SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);

    Task DeleteConfigurationAsync(Guid id, CancellationToken cancellationToken);

    Task<BreakConfigurationSummaryDto> CopyToShiftAsync(CopyBreakConfigurationDto dto, CancellationToken cancellationToken);

    Task<BreakConfigurationSummaryDto> SeedDefaultsAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<EmployeeBreakTodayDto> GetTodayAsync(CancellationToken cancellationToken);

    /// <summary>Employee self-service break analysis for a specific attendance date (own records only).</summary>
    Task<EmployeeBreakTodayDto> GetDayAsync(DateOnly date, CancellationToken cancellationToken);

    Task<EmployeeBreakTodayDto> StartBreakAsync(StartBreakDto dto, CancellationToken cancellationToken);

    Task<EmployeeBreakTodayDto> EndBreakAsync(EndBreakDto dto, CancellationToken cancellationToken);

    Task<PagedResult<EmployeeBreakHistoryRowDto>> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<BreakMonitorPageDto> MonitorAsync(
        DateOnly start,
        DateOnly end,
        Guid? departmentId,
        Guid? locationId,
        Guid? shiftId,
        Guid? employeeId,
        string? breakName,
        string? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<BreakDetailDto> GetMonitorDetailAsync(Guid summaryId, CancellationToken cancellationToken);

    Task<BreakDetailDto> ReviewAsync(Guid summaryId, BreakReviewDto dto, CancellationToken cancellationToken);
}
