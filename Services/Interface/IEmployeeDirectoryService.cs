using Hrms.Models.Common;
using Hrms.Models.Employees;

namespace Hrms.Services.Interface;

public interface IEmployeeDirectoryService
{
    Task<PagedResult<EmployeeListItemDto>> SearchAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken);
    Task<DirectoryInsightsDto> GetInsightsAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken);
    Task<DirectoryLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<EmployeeDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<EmployeeDetailDto> CreateAsync(SaveEmployeeDto dto, CancellationToken cancellationToken);
    Task<EmployeeDetailDto> UpdateAsync(Guid id, SaveEmployeeDto dto, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task RestoreAsync(Guid id, CancellationToken cancellationToken);
    Task<byte[]> ExportXlsxAsync(EmployeeDirectoryQuery query, CancellationToken cancellationToken);
    Task<byte[]> BuildImportTemplateAsync(CancellationToken cancellationToken);
    Task<ImportResultDto> BulkImportAsync(Stream fileStream, string fileName, CancellationToken cancellationToken);
}
