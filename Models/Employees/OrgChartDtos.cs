namespace Hrms.Models.Employees;

public sealed record OrgChartNodeDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Initials,
    Guid OrganizationId,
    string Organization,
    Guid? DepartmentId,
    string Department,
    Guid? DesignationId,
    string Designation,
    Guid? ReportingManagerId,
    string? ReportingManagerName,
    string EmploymentStatus,
    bool IsActive);

public sealed record ReassignManagerDto(Guid ReportingManagerId);

public sealed record OrgRoleDto(Guid DepartmentId, Guid DesignationId);
