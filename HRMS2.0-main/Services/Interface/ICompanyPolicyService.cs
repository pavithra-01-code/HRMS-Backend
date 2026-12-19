using Hrms.Models.Growth;

namespace Hrms.Services.Interface;

public interface ICompanyPolicyService
{
    Task<CompanyPolicyDto> GetHandbookAsync(CancellationToken cancellationToken);
}
