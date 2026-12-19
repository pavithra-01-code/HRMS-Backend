using System.Text.Json;
using Xunit;

namespace Hrms.Leave.Tests;

public class InternalCareersAudienceTests
{
    [Theory]
    [InlineData("All", true)]
    [InlineData("EligibleEmployees", true)]
    [InlineData("All Eligible Active Employees", true)]
    public void All_audience_allows_any_active_employee(string audienceType, bool expected)
    {
        var json = JsonSerializer.Serialize(new { audienceType });
        Assert.Equal(expected, IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1));
    }

    [Fact]
    public void Department_audience_requires_matching_department()
    {
        var json = JsonSerializer.Serialize(new { audienceType = "Departments", departmentIds = new long[] { 10, 11 } });
        Assert.True(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1));
        Assert.False(IsEligible(json, departmentId: 99, branchId: 20, employeeId: 30, companyId: 1));
    }

    [Fact]
    public void Branch_audience_requires_matching_branch()
    {
        var json = JsonSerializer.Serialize(new { audienceType = "Selected Branches", branchIds = new long[] { 20 } });
        Assert.True(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1));
        Assert.False(IsEligible(json, departmentId: 10, branchId: 21, employeeId: 30, companyId: 1));
    }

    [Fact]
    public void Employee_audience_requires_matching_employee()
    {
        var json = JsonSerializer.Serialize(new { audienceType = "Selected Employees", employeeIds = new long[] { 30, 31 } });
        Assert.True(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1));
        Assert.False(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 99, companyId: 1));
    }

    [Fact]
    public void Employee_audience_matches_public_id()
    {
        var guid = Guid.NewGuid().ToString();
        var json = JsonSerializer.Serialize(new { audienceType = "Selected Employees", employeePublicIds = new string[] { guid } });
        Assert.True(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1, employeePublicId: Guid.Parse(guid)));
        Assert.False(IsEligible(json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1, employeePublicId: Guid.NewGuid()));
    }

    [Fact]
    public void Employee_audience_matches_custom_free_text()
    {
        var json = JsonSerializer.Serialize(new
        {
            audienceType = "Selected Employees",
            customEmployees = new[] { "jane.doe@aetram.com", "ATM-IT005" }
        });
        Assert.True(IsEligible(
            json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1,
            workEmail: "jane.doe@aetram.com"));
        Assert.True(IsEligible(
            json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1,
            employeeCode: "ATM-IT005"));
        Assert.False(IsEligible(
            json, departmentId: 10, branchId: 20, employeeId: 30, companyId: 1,
            workEmail: "other@aetram.com", employeeCode: "OTHER"));
    }

    // Mirrors InternalCareersService.IsAudienceEligible for regression coverage.
    static bool IsEligible(
        string? json,
        long? departmentId,
        long? branchId,
        long employeeId,
        long companyId,
        Guid? employeePublicId = null,
        string? workEmail = null,
        string? personalEmail = null,
        string? employeeCode = null,
        string? firstName = "Test",
        string? lastName = "User")
    {
        InternalAudienceConfig config;
        try
        {
            config = string.IsNullOrWhiteSpace(json)
                ? new InternalAudienceConfig()
                : JsonSerializer.Deserialize<InternalAudienceConfig>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }) ?? new InternalAudienceConfig();
        }
        catch (JsonException)
        {
            config = new InternalAudienceConfig();
        }

        var type = string.IsNullOrWhiteSpace(config.AudienceType) ? "All" : config.AudienceType.Trim();
        if (type is "All" or "EligibleEmployees" or "All Eligible Active Employees")
            return true;
        if (type is "Departments" or "Selected Departments")
            return config.DepartmentIds is { Count: > 0 } && departmentId is long deptId && config.DepartmentIds.Contains(deptId);
        if (type is "Branches" or "Selected Branches")
            return config.BranchIds is { Count: > 0 } && branchId is long branch && config.BranchIds.Contains(branch);
        if (type is "Employees" or "Custom Employee Groups" or "Selected Employees")
        {
            var matchNumeric = config.EmployeeIds is { Count: > 0 } && config.EmployeeIds.Contains(employeeId);
            var matchPublic = config.EmployeePublicIds is { Count: > 0 } && employeePublicId.HasValue && config.EmployeePublicIds.Any(g =>
                Guid.TryParse(g, out var p) && p == employeePublicId.Value);
            var matchCustom = config.CustomEmployees is { Count: > 0 } && config.CustomEmployees.Any(token =>
            {
                if (string.IsNullOrWhiteSpace(token)) return false;
                var needle = token.Trim();
                bool Eq(string? value) =>
                    !string.IsNullOrWhiteSpace(value)
                    && value.Trim().Equals(needle, StringComparison.OrdinalIgnoreCase);
                var fullName = $"{firstName} {lastName}".Trim();
                return Eq(workEmail) || Eq(personalEmail) || Eq(employeeCode) || Eq(fullName) || Eq(firstName) || Eq(lastName);
            });
            return matchNumeric || matchPublic || matchCustom;
        }
        if (type is "Entities" or "Selected Entities")
            return config.EntityIds is null || config.EntityIds.Count == 0 || config.EntityIds.Contains(companyId);
        return true;
    }

    sealed class InternalAudienceConfig
    {
        public string? AudienceType { get; set; }
        public List<long>? DepartmentIds { get; set; }
        public List<long>? BranchIds { get; set; }
        public List<long>? EntityIds { get; set; }
        public List<long>? EmployeeIds { get; set; }
        public List<string>? EmployeePublicIds { get; set; }
        public List<string>? CustomEmployees { get; set; }
    }
}
