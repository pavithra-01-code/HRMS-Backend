using Hrms.Models.Reports;

namespace Hrms.Services.Interface;

public interface IReportsService
{
    Task<ReportsOverviewDto> OverviewAsync(CancellationToken cancellationToken);
    Task<FilingDto> FileAsync(Guid filingId, FileFilingRequestDto dto, CancellationToken cancellationToken);
    Task<ReportResultDto> RunLibraryAsync(string reportKey, CancellationToken cancellationToken);
    Task<IReadOnlyList<BuilderSourceInfoDto>> BuilderSourcesAsync(CancellationToken cancellationToken);
    Task<BuilderResultDto> PreviewBuilderAsync(BuilderConfigDto config, CancellationToken cancellationToken);
    Task<BuilderResultDto> RunBuilderAsync(BuilderConfigDto config, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomReportDto>> CustomReportsAsync(CancellationToken cancellationToken);
    Task<CustomReportDto> SaveCustomReportAsync(SaveCustomReportDto dto, CancellationToken cancellationToken);
    Task DeleteCustomReportAsync(Guid reportId, CancellationToken cancellationToken);
    Task<CustomReportRunDto> RunCustomReportAsync(Guid reportId, CancellationToken cancellationToken);
}
