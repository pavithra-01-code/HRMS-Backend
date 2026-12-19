namespace Hrms.Services.Implementation.Employees;

/// <summary>Directory reads use the authenticated company. A request company id is not a grant.</summary>
public static class EmployeeCompanyScope
{
    public static bool Visible(long? callerCompanyId, long recordCompanyId) =>
        callerCompanyId is long company && company == recordCompanyId;
}
