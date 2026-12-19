using Hrms.Models.Payroll;

namespace Hrms.Services.Interface;

public interface IMyPayslipService
{
    Task<IReadOnlyList<MyPayslipDto>> GetAsync(int year, CancellationToken cancellationToken);
    Task<PayslipViewDto> GetDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<MyPayslipFile> DownloadAsync(Guid id, CancellationToken cancellationToken);
}
