namespace Hrms.Services.Implementation.Leave;

/// <summary>Leave policy matching used by balance sync. A role name is not a company grant.</summary>
public static class LeaveAssignmentRules
{
    public static bool CoversYear(short policyYear, int balanceYear) => policyYear == balanceYear;

    public static bool Matches(
        long policyCompanyId,
        long employeeCompanyId,
        string targetType,
        string? employmentType,
        long? branchId,
        long? departmentId,
        long? employeeId,
        string? personEmploymentType,
        long? personBranchId,
        long? personDepartmentId,
        long personId)
    {
        if (policyCompanyId != employeeCompanyId) return false;
        return targetType == "Company"
            || targetType == "EmploymentType" && personEmploymentType == employmentType
            || targetType == "Branch" && personBranchId == branchId
            || targetType == "Department" && personDepartmentId == departmentId
            || targetType == "Employee" && personId == employeeId;
    }

    public static bool SameTarget(
        string leftType, string? leftEmployment, long? leftBranch, long? leftDepartment, long? leftEmployee,
        string rightType, string? rightEmployment, long? rightBranch, long? rightDepartment, long? rightEmployee) =>
        leftType == rightType
        && leftEmployment == rightEmployment
        && leftBranch == rightBranch
        && leftDepartment == rightDepartment
        && leftEmployee == rightEmployee;

    public static decimal Remaining(decimal entitled, decimal carried, decimal used) =>
        entitled + carried - used;
}
