namespace Hrms.Models.Reports;

public sealed class ReportsOverviewDto
{
    public IReadOnlyList<HeadcountMonthDto> Trend { get; init; } = [];
    public IReadOnlyList<DepartmentAttritionDto> Departments { get; init; } = [];
    public IReadOnlyList<FilingDto> Filings { get; init; } = [];
    public IReadOnlyList<ReportDefinitionDto> Reports { get; init; } = [];
    public ReportsOpsSnapshotDto Ops { get; init; } = new();
}

public sealed class ReportsOpsSnapshotDto
{
    public int Employees { get; init; }
    public int PendingExpenses { get; init; }
    public int OpenTickets { get; init; }
    public int OpenJobs { get; init; }
    public int ActiveSurveys { get; init; }
    public int TrainingPrograms { get; init; }
}

public sealed record HeadcountMonthDto(string Month, int Headcount, int Joiners, int Leavers);

public sealed record DepartmentAttritionDto(string Department, int Headcount, int Leavers, double Attrition);

public sealed class FilingDto
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";
    public string Period { get; init; } = "";
    public string DueDate { get; init; } = "";
    public decimal? Amount { get; init; }
    public string? FiledOn { get; init; }
    public string? Reference { get; init; }
    public string? FiledBy { get; init; }
}

public sealed class ReportDefinitionDto
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Category { get; init; } = "";
    public string? LastRunAt { get; init; }
    public string? Href { get; init; }
}

public sealed class FileFilingRequestDto
{
    public string FiledOn { get; set; } = "";
    public string Reference { get; set; } = "";
}

public sealed class ReportResultDto
{
    public string Title { get; init; } = "";
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; init; } = [];
}

public sealed class BuilderSourceInfoDto
{
    public string Source { get; init; } = "";
    public IReadOnlyList<ReportFieldDto> Fields { get; init; } = [];
    public IReadOnlyList<string> DefaultColumns { get; init; } = [];
    public int RowCount { get; init; }
}

public sealed class ReportFieldDto
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Type { get; init; } = "TEXT";
    public IReadOnlyList<string>? Options { get; init; }
    public string? Aggregate { get; init; }
}

public sealed class BuilderConfigDto
{
    public string Source { get; set; } = "";
    public List<string> Columns { get; set; } = [];
    public List<BuilderFilterDto>? Filters { get; set; }
    public string? GroupBy { get; set; }
    public List<BuilderSortDto>? Sort { get; set; }
}

public sealed class BuilderFilterDto
{
    public string Id { get; set; } = "";
    public string Field { get; set; } = "";
    public string Operator { get; set; } = "EQ";
    public string Value { get; set; } = "";
}

public sealed class BuilderSortDto
{
    public string Field { get; set; } = "";
    public string Direction { get; set; } = "ASC";
}

public sealed class BuilderResultDto
{
    public IReadOnlyList<BuilderColumnDto> Columns { get; init; } = [];
    public IReadOnlyList<Dictionary<string, object?>> Rows { get; init; } = [];
    public int Total { get; init; }
}

public sealed class BuilderColumnDto
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
}

public sealed class CustomReportDto
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Source { get; init; } = "";
    public string Schedule { get; init; } = "NONE";
    public IReadOnlyList<string> SharedWith { get; init; } = [];
    public string? LastRunAt { get; init; }
    public BuilderConfigDto Config { get; init; } = new();
}

public sealed class SaveCustomReportDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = "";
    public string Schedule { get; set; } = "NONE";
    public List<string> SharedWith { get; set; } = [];
    public BuilderConfigDto Config { get; set; } = new();
}

public sealed class CustomReportRunDto
{
    public string Name { get; init; } = "";
    public BuilderResultDto Result { get; init; } = new();
}
