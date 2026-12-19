namespace Hrms.Models.Employees;

public sealed class EmployeeDirectoryQuery
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public List<string>? Organizations { get; set; }
    public List<string>? Departments { get; set; }
    public List<string>? Designations { get; set; }
    public List<string>? Locations { get; set; }
    public List<string>? Statuses { get; set; }
}

public sealed record EmployeeListItemDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Initials,
    string OfficialEmail,
    string Organization,
    string Department,
    string Designation,
    string Location,
    DateOnly JoinDate,
    string EmploymentType,
    string EmploymentStatus,
    bool IsActive);

public sealed record EmployeeDetailDto(
    Guid Id,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string FullName,
    string Initials,
    string OfficialEmail,
    string? PersonalEmail,
    string? Phone,
    Guid OrganizationId,
    string Organization,
    Guid DepartmentId,
    string Department,
    Guid DesignationId,
    string Designation,
    Guid LocationId,
    string Location,
    Guid? ReportingManagerId,
    string? ReportingManagerName,
    Guid? SecondaryManagerId,
    string? SecondaryManagerName,
    Guid ShiftId,
    string Shift,
    DateOnly JoinDate,
    string EmploymentType,
    string EmploymentStatus,
    bool IsActive,
    string Gender,
    DateOnly? ConfirmationDate,
    DateOnly? ProbationEndDate,
    Guid? LegalEntityId = null,
    string? LegalEntityName = null,
    Guid? CountryRegionId = null,
    string? CountryRegionName = null,
    string? BloodGroup = null);

public sealed record SaveEmployeeDto(
    string FirstName,
    string LastName,
    string OfficialEmail,
    string? PersonalEmail,
    string? Phone,
    Guid OrganizationId,
    Guid DepartmentId,
    Guid DesignationId,
    Guid LocationId,
    Guid? ReportingManagerId,
    Guid? SecondaryManagerId,
    Guid ShiftId,
    DateOnly JoinDate,
    string EmploymentType,
    string EmploymentStatus,
    bool IsActive,
    string? Password,
    DateOnly? ConfirmationDate,
    DateOnly? ProbationEndDate,
    string? RoleId,
    Guid? LegalEntityId = null,
    Guid? CountryRegionId = null,
    string? BloodGroup = null);

public sealed record DirectoryOptionDto(
    string Id,
    string Name,
    string? OrganizationId = null,
    string? Code = null,
    string? CompanyId = null);

public sealed record DirectoryLookupsDto(
    IReadOnlyList<DirectoryOptionDto> Organizations,
    IReadOnlyList<DirectoryOptionDto> Departments,
    IReadOnlyList<DirectoryOptionDto> Designations,
    IReadOnlyList<DirectoryOptionDto> Locations,
    IReadOnlyList<DirectoryOptionDto> Statuses,
    IReadOnlyList<DirectoryOptionDto> Shifts,
    IReadOnlyList<DirectoryOptionDto> EmploymentTypes,
    IReadOnlyList<DirectoryOptionDto> Managers,
    IReadOnlyList<DirectoryOptionDto> Roles,
    IReadOnlyList<DirectoryOptionDto> CountryRegions,
    IReadOnlyList<DirectoryOptionDto> LegalEntities);

public sealed record EmployeeKpiDto(string Key, string Label, int Value, string Trend, string Tone, string Icon);

public sealed record NamedCountDto(string Name, int Count);

public sealed record GrowthPointDto(int Year, int Headcount);

public sealed record LocationPinDto(
    string Name,
    string Country,
    int Count,
    double X,
    double Y,
    double? Latitude = null,
    double? Longitude = null,
    bool Remote = false);

public sealed record CoverageDto(
    int Countries,
    int Locations,
    int RemoteWorkforce,
    string LargestHub,
    IReadOnlyList<LocationPinDto> Pins,
    IReadOnlyList<NamedCountDto> LocationCounts);

public sealed record DiversityDto(
    int Men,
    int Women,
    string GenderBalanceIndex,
    int DepartmentDiversity,
    string InternationalPresence,
    string InclusionScore);

public sealed record LeaveMonthDto(string Label, int Pending, int Approved, int Rejected);

public sealed record LeaveSnapshotDto(
    int Pending,
    int Approved,
    int Rejected,
    int PendingDays,
    IReadOnlyList<LeaveMonthDto> Months);

public sealed record DirectoryInsightsDto(
    IReadOnlyList<EmployeeKpiDto> Kpis,
    IReadOnlyList<GrowthPointDto> Growth,
    IReadOnlyList<NamedCountDto> Departments,
    int VerificationPercent,
    CoverageDto Coverage,
    DiversityDto Diversity,
    LeaveSnapshotDto Leave);

public sealed record ImportPreviewDto(string FileName, string Message);

public sealed record ImportRowErrorDto(int RowNumber, string Message);

public sealed record ImportResultDto(
    string FileName,
    string Message,
    int TotalRows,
    int SuccessCount,
    int FailedCount,
    IReadOnlyList<ImportRowErrorDto> Errors);

public sealed record EmployeeExportRow(
    string EmployeeCode,
    string FullName,
    string Email,
    string Phone,
    string Department,
    string Designation,
    string Branch,
    string Organization,
    string Location,
    string ReportingManager,
    string Shift,
    string EmploymentType,
    string EmploymentStatus,
    DateOnly JoinDate,
    DateOnly? DateOfBirth,
    int? Age,
    bool IsActive);
