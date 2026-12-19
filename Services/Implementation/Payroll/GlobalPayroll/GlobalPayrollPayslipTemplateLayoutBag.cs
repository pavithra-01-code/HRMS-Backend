#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public static class GlobalPayrollPayslipTemplateDefaults
{
    public static GlobalPayrollPayslipTemplateLayoutDto Create() => new()
    {
        SchemaVersion = "v1",
        PageSize = "A4",
        Orientation = "Portrait",
        Sections =
        [
            Section("CompanyHeader", "Company", 0, "Grid", "None", false,
            [
                Field("Company.Name", "Company Name", 0, true),
                Field("LegalEntity.Name", "Legal Entity", 1, true),
                Field("LegalEntity.Address", "Registered Address", 2, false),
            ]),
            Section("Employee", "Employee Details", 1, "Grid", "None", false,
            [
                Field("Employee.Name", "Employee Name", 0, true),
                Field("Employee.Code", "Employee Code", 1, true),
                Field("Employee.Designation", "Designation", 2, false),
                Field("Employee.Department", "Department", 3, false),
                Field("Employee.JoiningDate", "Joining Date", 4, false, "Date"),
            ]),
            Section("Payroll", "Payroll Details", 2, "Grid", "None", false,
            [
                Field("PayrollRun.Period", "Pay Period", 0, true),
                Field("PayrollRun.PayDate", "Pay Date", 1, true, "Date"),
                Field("PayrollRun.Currency", "Currency", 2, true),
                Field("PayrollRun.Frequency", "Pay Frequency", 3, false),
                Field("PayrollRun.Reference", "Payroll Reference", 4, false),
            ]),
            Section("Attendance", "Attendance Summary", 3, "Grid", "None", false,
            [
                Field("AttendanceSnapshot.CalendarDays", "Calendar Days", 0, false, "Number"),
                Field("AttendanceSnapshot.WorkingDays", "Working Days", 1, false, "Number"),
                Field("AttendanceSnapshot.PresentDays", "Present Days", 2, false, "Number"),
                Field("AttendanceSnapshot.PaidLeaveDays", "Paid Leave", 3, false, "Number"),
                Field("AttendanceSnapshot.UnpaidLeaveDays", "Unpaid Leave", 4, false, "Number"),
                Field("AttendanceSnapshot.LopDays", "LOP", 5, false, "Number"),
            ]),
            Section("Earnings", "Earnings", 4, "Table", "Earnings", true,
            [
                Field("PayrollTotals.GrossPay", "Gross Pay", 0, true, "Currency"),
            ], totalLabel: "Total Earnings"),
            Section("Deductions", "Deductions", 5, "Table", "Deductions", true,
            [
                Field("PayrollTotals.TotalEmployeeDeductions", "Total Deductions", 0, true, "Currency"),
            ], totalLabel: "Total Deductions"),
            Section("Summary", "Summary", 6, "Grid", "None", false,
            [
                Field("PayrollTotals.GrossPay", "Gross Pay", 0, true, "Currency"),
                Field("PayrollTotals.TotalEmployeeDeductions", "Total Employee Deductions", 1, true, "Currency"),
                Field("PayrollTotals.NetPay", "Net Pay", 2, true, "Currency"),
                Field("PayrollTotals.AmountInWords", "Amount in Words", 3, false),
            ]),
            Section("Footer", "Footer", 7, "List", "None", false,
            [
                Field("Company.FooterNote", "Notes", 0, false),
            ]),
        ],
    };

    static GlobalPayrollPayslipSectionDto Section(
        string type,
        string title,
        int order,
        string displayType,
        string dataSource,
        bool showTotal,
        List<GlobalPayrollPayslipFieldDto> fields,
        string? totalLabel = null) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        Type = type,
        Title = title,
        Order = order,
        DisplayType = displayType,
        DataSource = dataSource,
        ShowTotal = showTotal,
        ShowCurrency = showTotal,
        TotalLabel = totalLabel,
        Fields = fields,
    };

    static GlobalPayrollPayslipFieldDto Field(
        string bindingKey,
        string label,
        int order,
        bool required,
        string formatType = "Text") => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        BindingKey = bindingKey,
        Label = label,
        Order = order,
        Required = required,
        Format = new GlobalPayrollPayslipFormatDto
        {
            Type = formatType,
            DecimalPrecision = formatType is "Currency" or "Number" ? 2 : null,
            ShowCurrencySymbol = formatType == "Currency",
            DateFormat = formatType == "Date" ? "dd-MMM-yyyy" : null,
        },
    };
}

public static class GlobalPayrollPayslipTemplateLayoutSerializer
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    static readonly HashSet<string> SectionTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanyHeader", "Employee", "Payroll", "Attendance", "Earnings", "Deductions",
        "EmployerContributions", "Summary", "Footer", "Custom",
    };

    static readonly HashSet<string> DisplayTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Table", "List", "Grid",
    };

    static readonly HashSet<string> DataSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "None", "Earnings", "Deductions", "EmployerContributions",
    };

    static readonly HashSet<string> FormatTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Text", "Number", "Currency", "Date", "Percent",
    };

    public static GlobalPayrollPayslipTemplateLayoutDto ParseOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return GlobalPayrollPayslipTemplateDefaults.Create();

        try
        {
            var bag = JsonSerializer.Deserialize<GlobalPayrollPayslipTemplateLayoutDto>(json, JsonOptions);
            if (bag is null) return GlobalPayrollPayslipTemplateDefaults.Create();
            Normalize(bag);
            return bag;
        }
        catch (JsonException)
        {
            return GlobalPayrollPayslipTemplateDefaults.Create();
        }
    }

    public static string Serialize(GlobalPayrollPayslipTemplateLayoutDto bag)
    {
        Normalize(bag);
        return JsonSerializer.Serialize(bag, JsonOptions);
    }

    public static IReadOnlyList<string> Validate(GlobalPayrollPayslipTemplateLayoutDto bag)
    {
        var errors = new List<string>();
        Normalize(bag);

        if (!string.Equals(bag.PageSize, "A4", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(bag.PageSize, "Letter", StringComparison.OrdinalIgnoreCase))
            errors.Add($"Unsupported page size '{bag.PageSize}'.");

        if (!string.Equals(bag.Orientation, "Portrait", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(bag.Orientation, "Landscape", StringComparison.OrdinalIgnoreCase))
            errors.Add($"Unsupported orientation '{bag.Orientation}'.");

        if (bag.Sections.Count == 0)
            errors.Add("At least one section is required.");

        foreach (var section in bag.Sections)
        {
            if (!SectionTypes.Contains(section.Type))
                errors.Add($"Unsupported section type '{section.Type}'.");
            if (!DisplayTypes.Contains(section.DisplayType))
                errors.Add($"Unsupported display type '{section.DisplayType}' on section '{section.Title}'.");
            if (!DataSources.Contains(section.DataSource))
                errors.Add($"Unsupported data source '{section.DataSource}' on section '{section.Title}'.");

            foreach (var field in section.Fields)
            {
                if (string.IsNullOrWhiteSpace(field.BindingKey))
                    errors.Add($"Field '{field.Label}' is missing a binding key.");
                if (!FormatTypes.Contains(field.Format.Type))
                    errors.Add($"Unsupported format '{field.Format.Type}' on field '{field.Label}'.");
                if (field.Format.DecimalPrecision is < 0 or > 6)
                    errors.Add($"Decimal precision for '{field.Label}' must be between 0 and 6.");
            }
        }

        return errors;
    }

    public static void Normalize(GlobalPayrollPayslipTemplateLayoutDto bag)
    {
        bag.SchemaVersion = string.IsNullOrWhiteSpace(bag.SchemaVersion) ? "v1" : bag.SchemaVersion.Trim();
        bag.PageSize = string.IsNullOrWhiteSpace(bag.PageSize) ? "A4" : bag.PageSize.Trim();
        bag.Orientation = string.IsNullOrWhiteSpace(bag.Orientation) ? "Portrait" : bag.Orientation.Trim();
        bag.Sections ??= [];
        var order = 0;
        foreach (var section in bag.Sections.OrderBy(s => s.Order).ToList())
        {
            if (string.IsNullOrWhiteSpace(section.Id))
                section.Id = Guid.NewGuid().ToString("N");
            section.Order = order++;
            section.Type = string.IsNullOrWhiteSpace(section.Type) ? "Custom" : section.Type.Trim();
            section.DisplayType = string.IsNullOrWhiteSpace(section.DisplayType) ? "List" : section.DisplayType.Trim();
            section.DataSource = string.IsNullOrWhiteSpace(section.DataSource) ? "None" : section.DataSource.Trim();
            section.Columns ??= ["name", "amount"];
            section.Style ??= new GlobalPayrollPayslipStyleDto();
            section.Fields ??= [];
            var fieldOrder = 0;
            foreach (var field in section.Fields.OrderBy(f => f.Order).ToList())
            {
                if (string.IsNullOrWhiteSpace(field.Id))
                    field.Id = Guid.NewGuid().ToString("N");
                field.Order = fieldOrder++;
                field.BindingKey = (field.BindingKey ?? "").Trim();
                field.Label = string.IsNullOrWhiteSpace(field.Label) ? field.BindingKey : field.Label.Trim();
                field.Format ??= new GlobalPayrollPayslipFormatDto();
                field.Style ??= new GlobalPayrollPayslipStyleDto();
                field.Format.Type = string.IsNullOrWhiteSpace(field.Format.Type) ? "Text" : field.Format.Type.Trim();
            }

            section.Fields = section.Fields.OrderBy(f => f.Order).ToList();
        }

        bag.Sections = bag.Sections.OrderBy(s => s.Order).ToList();
    }
}
