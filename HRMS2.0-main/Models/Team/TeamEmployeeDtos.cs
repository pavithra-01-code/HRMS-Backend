#nullable enable
namespace Hrms.Models.Team;

public sealed record TeamEmployeeRowDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Department,
    string Designation,
    string EmploymentStatus,
    bool IsActive);

public sealed class TeamEmployeeListFilter
{
    public string? Search { get; set; }
}
