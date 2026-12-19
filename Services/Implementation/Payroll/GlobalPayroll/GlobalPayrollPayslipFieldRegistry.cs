#nullable enable
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Approved payslip binding keys. Core groups are static; country-specific and component
/// bindings are loaded from published configuration (never hardcoded country UI branches).
/// </summary>
public static class GlobalPayrollPayslipFieldRegistry
{
    public static async Task<IReadOnlyList<GlobalPayrollPayslipFieldBindingDto>> BuildAsync(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope,
        Guid? configurationProfileId,
        string? countryCode,
        CancellationToken ct)
    {
        var country = (countryCode ?? "IN").Trim().ToUpperInvariant();

        if (configurationProfileId is Guid pid && pid != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.CountryPack)
                .Include(p => p.CountryPackVersion)
                .Include(p => p.LegalEntity)
                .FirstOrDefaultAsync(p => p.PublicId == pid, ct);
            if (profile is not null)
            {
                country = profile.CountryPack?.CountryCode
                    ?? profile.LegalEntity.CountryCode
                    ?? country;
            }
        }

        var bindings = new List<GlobalPayrollPayslipFieldBindingDto>();
        bindings.AddRange(CoreBindings());

        // Country-specific employee fields from catalog / pack schema.
        string? schemaJson = null;
        if (configurationProfileId is Guid cpId && cpId != Guid.Empty)
        {
            var packVersion = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.PublicId == cpId)
                .Select(p => p.CountryPackVersion.EmployeeFieldSchemaJson)
                .FirstOrDefaultAsync(ct);
            schemaJson = packVersion;
        }

        var employeeFields = string.IsNullOrWhiteSpace(schemaJson)
            ? GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry(country)
            : GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(schemaJson, country);

        foreach (var field in employeeFields)
        {
            var sensitive = field.Sensitive;
            var allowed = !sensitive; // sensitive excluded from payslip by default
            bindings.Add(new GlobalPayrollPayslipFieldBindingDto(
                $"CountrySpecificFields.{field.Key}",
                "CountrySpecificFields",
                field.Label,
                MapDataType(field.DataType),
                sensitive,
                sensitive,
                null,
                allowed));
        }

        // Global components → earnings / deductions / employer contributions.
        var components = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .Where(c => c.Status == "Published" || c.Status == "Active" || c.Status == "Draft")
            .OrderBy(c => c.Code)
            .Take(500)
            .ToListAsync(ct);

        foreach (var component in components)
        {
            var (group, prefix) = MapComponentGroup(component.Category);
            bindings.Add(new GlobalPayrollPayslipFieldBindingDto(
                $"{prefix}.{component.Code}",
                group,
                component.Name,
                "Currency",
                false,
                false,
                component.Code,
                true));
        }

        // Totals always available.
        bindings.AddRange(
        [
            Bind("Earnings.Total", "Earnings", "Earnings Total", "Currency"),
            Bind("EmployeeDeductions.Total", "EmployeeDeductions", "Deductions Total", "Currency"),
            Bind("EmployerContributions.Total", "EmployerContributions", "Employer Contributions Total", "Currency"),
            Bind("EmployerContributions.EmployerCost", "EmployerContributions", "Employer Cost", "Currency"),
        ]);

        return bindings
            .GroupBy(b => b.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(b => b.Group)
            .ThenBy(b => b.Label)
            .ToList();
    }

    public static IReadOnlyDictionary<string, string> BuildSyntheticValues(
        string scenario,
        string currencyCode,
        IReadOnlyList<GlobalPayrollPayslipFieldBindingDto> bindings)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Company.Name"] = "Aetram Technologies (Synthetic)",
            ["Company.Logo"] = "",
            ["Company.Contact"] = "support@aetram.example",
            ["Company.FooterNote"] = "This is synthetic preview data — not a real payslip.",
            ["LegalEntity.Name"] = "Aetram Technologies FZ-LLC",
            ["LegalEntity.Address"] = "Dubai, UAE (synthetic)",
            ["Employee.Name"] = "Sample Employee",
            ["Employee.Code"] = "EMP-SYN-001",
            ["Employee.Designation"] = "Software Engineer",
            ["Employee.Department"] = "Engineering",
            ["Employee.JoiningDate"] = "2024-01-15",
            ["PayrollRun.Period"] = "01-Nov-2026 – 30-Nov-2026",
            ["PayrollRun.PayDate"] = "2026-11-28",
            ["PayrollRun.Currency"] = currencyCode,
            ["PayrollRun.Frequency"] = "Monthly",
            ["PayrollRun.Reference"] = "SYN-RUN-001",
            ["AttendanceSnapshot.CalendarDays"] = "30",
            ["AttendanceSnapshot.WorkingDays"] = "22",
            ["AttendanceSnapshot.PresentDays"] = "22",
            ["AttendanceSnapshot.PaidLeaveDays"] = "0",
            ["AttendanceSnapshot.UnpaidLeaveDays"] = "0",
            ["AttendanceSnapshot.LopDays"] = "0",
            ["AttendanceSnapshot.OvertimeHours"] = "0",
            ["AttendanceSnapshot.HolidayHours"] = "0",
            ["PayrollTotals.GrossPay"] = "12000.00",
            ["PayrollTotals.TotalEmployeeDeductions"] = "1500.00",
            ["PayrollTotals.NetPay"] = "10500.00",
            ["PayrollTotals.AmountInWords"] = "Ten Thousand Five Hundred Only",
            ["Earnings.Total"] = "12000.00",
            ["EmployeeDeductions.Total"] = "1500.00",
            ["EmployerContributions.Total"] = "800.00",
            ["EmployerContributions.EmployerCost"] = "12800.00",
        };

        switch ((scenario ?? "Regular").Trim())
        {
            case "PartialPeriod":
                values["AttendanceSnapshot.PresentDays"] = "12";
                values["AttendanceSnapshot.WorkingDays"] = "22";
                values["PayrollTotals.GrossPay"] = "6545.45";
                values["PayrollTotals.TotalEmployeeDeductions"] = "820.00";
                values["PayrollTotals.NetPay"] = "5725.45";
                values["Earnings.Total"] = "6545.45";
                values["EmployeeDeductions.Total"] = "820.00";
                break;
            case "WithDeductions":
                values["PayrollTotals.TotalEmployeeDeductions"] = "3200.00";
                values["PayrollTotals.NetPay"] = "8800.00";
                values["EmployeeDeductions.Total"] = "3200.00";
                break;
            case "WithOvertime":
                values["AttendanceSnapshot.OvertimeHours"] = "8";
                values["PayrollTotals.GrossPay"] = "13200.00";
                values["PayrollTotals.NetPay"] = "11700.00";
                values["Earnings.Total"] = "13200.00";
                break;
            case "WithLeave":
                values["AttendanceSnapshot.PaidLeaveDays"] = "2";
                values["AttendanceSnapshot.UnpaidLeaveDays"] = "1";
                values["AttendanceSnapshot.LopDays"] = "1";
                values["AttendanceSnapshot.PresentDays"] = "19";
                values["PayrollTotals.GrossPay"] = "11454.55";
                values["PayrollTotals.NetPay"] = "9954.55";
                values["Earnings.Total"] = "11454.55";
                break;
        }

        foreach (var binding in bindings)
        {
            if (values.ContainsKey(binding.Key)) continue;
            if (!binding.AllowedOnPayslip)
            {
                values[binding.Key] = binding.MaskByDefault ? "••••••••" : "";
                continue;
            }

            values[binding.Key] = binding.DataType switch
            {
                "Currency" => "100.00",
                "Number" => "1",
                "Date" => "2026-11-01",
                "Percent" => "0.00",
                _ => $"[{binding.Label}]",
            };
        }

        return values;
    }

    static IEnumerable<GlobalPayrollPayslipFieldBindingDto> CoreBindings() =>
    [
        Bind("Company.Logo", "Company", "Company Logo", "Text"),
        Bind("Company.Name", "Company", "Company Name", "Text"),
        Bind("Company.Contact", "Company", "Contact Details", "Text"),
        Bind("Company.FooterNote", "Company", "Footer Note", "Text"),
        Bind("LegalEntity.Name", "LegalEntity", "Legal Entity Name", "Text"),
        Bind("LegalEntity.Address", "LegalEntity", "Registered Address", "Text"),
        Bind("Employee.Name", "Employee", "Employee Name", "Text"),
        Bind("Employee.Code", "Employee", "Employee Code", "Text"),
        Bind("Employee.Designation", "Employee", "Designation", "Text"),
        Bind("Employee.Department", "Employee", "Department", "Text"),
        Bind("Employee.JoiningDate", "Employee", "Joining Date", "Date"),
        Bind("PayrollRun.Period", "PayrollRun", "Payroll Period", "Text"),
        Bind("PayrollRun.PayDate", "PayrollRun", "Pay Date", "Date"),
        Bind("PayrollRun.Currency", "PayrollRun", "Currency", "Text"),
        Bind("PayrollRun.Frequency", "PayrollRun", "Pay Frequency", "Text"),
        Bind("PayrollRun.Reference", "PayrollRun", "Payroll Reference", "Text"),
        Bind("AttendanceSnapshot.CalendarDays", "AttendanceSnapshot", "Calendar Days", "Number"),
        Bind("AttendanceSnapshot.WorkingDays", "AttendanceSnapshot", "Working Days", "Number"),
        Bind("AttendanceSnapshot.PresentDays", "AttendanceSnapshot", "Present Days", "Number"),
        Bind("AttendanceSnapshot.PaidLeaveDays", "AttendanceSnapshot", "Paid Leave", "Number"),
        Bind("AttendanceSnapshot.UnpaidLeaveDays", "AttendanceSnapshot", "Unpaid Leave", "Number"),
        Bind("AttendanceSnapshot.LopDays", "AttendanceSnapshot", "LOP", "Number"),
        Bind("AttendanceSnapshot.OvertimeHours", "AttendanceSnapshot", "Overtime Hours", "Number"),
        Bind("AttendanceSnapshot.HolidayHours", "AttendanceSnapshot", "Holiday Hours", "Number"),
        Bind("PayrollTotals.GrossPay", "PayrollTotals", "Gross Pay", "Currency"),
        Bind("PayrollTotals.TotalEmployeeDeductions", "PayrollTotals", "Total Employee Deductions", "Currency"),
        Bind("PayrollTotals.NetPay", "PayrollTotals", "Net Pay", "Currency"),
        Bind("PayrollTotals.AmountInWords", "PayrollTotals", "Amount in Words", "Text"),
    ];

    static GlobalPayrollPayslipFieldBindingDto Bind(
        string key,
        string group,
        string label,
        string dataType,
        bool sensitive = false,
        bool allowed = true) =>
        new(key, group, label, dataType, sensitive, sensitive, null, allowed);

    static (string Group, string Prefix) MapComponentGroup(string category)
    {
        if (category.Contains("earn", StringComparison.OrdinalIgnoreCase)
            || category.Contains("allow", StringComparison.OrdinalIgnoreCase)
            || category.Contains("benefit", StringComparison.OrdinalIgnoreCase)
            || category.Contains("reimburse", StringComparison.OrdinalIgnoreCase))
            return ("Earnings", "Earnings");

        if (category.Contains("contrib", StringComparison.OrdinalIgnoreCase)
            || category.Contains("employer", StringComparison.OrdinalIgnoreCase))
            return ("EmployerContributions", "EmployerContributions");

        return ("EmployeeDeductions", "EmployeeDeductions");
    }

    static string MapDataType(string? fieldType) =>
        (fieldType ?? "Text").Trim().ToLowerInvariant() switch
        {
            "number" or "decimal" or "integer" => "Number",
            "date" or "datetime" => "Date",
            "currency" or "money" => "Currency",
            "percent" or "percentage" => "Percent",
            "boolean" or "checkbox" => "Text",
            _ => "Text",
        };
}
