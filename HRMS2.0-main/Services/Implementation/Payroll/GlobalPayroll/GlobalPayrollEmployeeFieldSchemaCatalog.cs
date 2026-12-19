#nullable enable
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Country-configuration-driven employee field schemas.
/// Not a universal hardcoded form — schemas are keyed by country pack code.
/// </summary>
public static class GlobalPayrollEmployeeFieldSchemaCatalog
{
    public static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> ForCountry(string? countryCode)
    {
        var code = (countryCode ?? "").Trim().ToUpperInvariant();
        return code switch
        {
            "IN" => India(),
            "AE" => Uae(),
            "US" => Usa(),
            "GB" or "UK" => Uk(),
            "LK" => SriLanka(),
            _ => CommonPaymentFields(),
        };
    }

    public static IReadOnlyList<GlobalPayrollStatutoryAssignmentFieldDto> StatutoryFieldsForCountry(
        string? countryCode)
    {
        var code = (countryCode ?? "").Trim().ToUpperInvariant();
        return code switch
        {
            "IN" =>
            [
                new("PF", "Provident Fund", true, false),
                new("ESI", "ESI", true, false),
                new("PT", "Professional Tax", true, false),
            ],
            "AE" =>
            [
                new("GPSSA", "Pension / GPSSA", true, false),
                new("WPS", "WPS enrollment", true, false),
            ],
            "US" =>
            [
                new("FED_WH", "Federal withholding election", true, false),
                new("STATE_WH", "State withholding election", false, false),
                new("RETIREMENT", "Retirement election", false, false),
            ],
            "GB" or "UK" =>
            [
                new("NI", "National Insurance", true, false),
                new("PENSION", "Pension election", true, false),
                new("STUDENT_LOAN", "Student loan", false, false),
            ],
            "LK" =>
            [
                new("EPF", "EPF membership", true, false),
                new("ETF", "ETF enrolment", true, false),
                new("APIT", "APIT withholding", true, false),
            ],
            _ => [],
        };
    }

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> CommonPaymentFields() =>
    [
        Field("payment.method", "Payment method", "Dropdown", true,
            options: ["BankTransfer", "Cheque", "Cash", "WPS", "Other"]),
        Field("payment.bankName", "Bank name", "Text", true),
        Field("payment.accountReference", "Account reference", "Text", true, sensitive: true),
        Field("payment.routingCode", "Routing / bank identification", "Text", false, sensitive: true),
        Field("payment.iban", "IBAN", "Text", false, sensitive: true),
        Field("payment.currency", "Payment currency", "Text", true),
        Field("payment.effectiveFrom", "Payment effective from", "Date", true),
    ];

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> India() =>
        CommonPaymentFields().Concat(
        [
            Field("in.pan", "PAN", "Text", true, sensitive: true),
            Field("in.uan", "UAN", "Text", false, sensitive: true),
            Field("in.pfApplicable", "PF applicable", "Boolean", true),
            Field("in.esiApplicable", "ESI applicable", "Boolean", true),
            Field("in.ptApplicable", "PT applicable", "Boolean", true),
        ]).ToList();

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> Uae() =>
        CommonPaymentFields().Concat(
        [
            Field("ae.nationalityClass", "Emirati / non-Emirati", "Dropdown", true,
                options: ["Emirati", "NonEmirati"]),
            Field("ae.pensionEligible", "Pension eligible", "Boolean", true),
            Field("ae.iban", "IBAN", "Text", true, sensitive: true),
            Field("ae.wpsPersonId", "WPS person ID", "Text", false, sensitive: true),
        ]).ToList();

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> Usa() =>
        CommonPaymentFields().Concat(
        [
            Field("us.filingStatus", "Federal filing status", "Dropdown", true,
                options: ["Single", "Married", "HeadOfHousehold"]),
            Field("us.stateCode", "State code", "Text", false),
            Field("us.retirementPlan", "Retirement plan election", "Dropdown", false,
                options: ["None", "401k", "Roth401k", "SimpleIRA"]),
            Field("us.routingNumber", "ABA routing number", "Text", true, sensitive: true),
        ]).ToList();

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> Uk() =>
        CommonPaymentFields().Concat(
        [
            Field("uk.taxCode", "Tax code", "Text", true),
            Field("uk.niNumber", "National Insurance number", "Text", true, sensitive: true),
            Field("uk.pensionOptIn", "Pension opt-in", "Boolean", true),
            Field("uk.studentLoanPlan", "Student loan plan", "Dropdown", false,
                options: ["None", "Plan1", "Plan2", "Plan4", "Postgraduate"]),
            Field("uk.sortCode", "Sort code", "Text", true, sensitive: true),
        ]).ToList();

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> SriLanka() =>
        CommonPaymentFields().Concat(
        [
            Field("lk.epfNumber", "EPF member number", "Text", true, sensitive: true),
            Field("lk.nic", "NIC", "Text", true, sensitive: true),
            Field("lk.tin", "Tax identification number", "Text", false, sensitive: true),
            Field("lk.epfApplicable", "EPF applicable", "Boolean", true),
            Field("lk.etfApplicable", "ETF applicable", "Boolean", true),
        ]).ToList();

    static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Text", "Number", "Decimal", "Date", "Boolean", "Dropdown", "MultiSelect", "Document",
    };

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    sealed class SchemaBag
    {
        public string SchemaVersion { get; set; } = "v1";
        public List<GlobalPayrollEmployeeFieldDefinitionDto> Fields { get; set; } = [];
    }

    public static string SerializeForCountry(string? countryCode) =>
        Serialize(ForCountry(countryCode), "v1");

    public static string Serialize(
        IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> fields,
        string? schemaVersion = "v1") =>
        JsonSerializer.Serialize(
            new SchemaBag
            {
                SchemaVersion = string.IsNullOrWhiteSpace(schemaVersion) ? "v1" : schemaVersion.Trim(),
                Fields = fields.ToList(),
            },
            JsonOptions);

    public static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> ParseOrDefault(
        string? json,
        string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(json))
            return string.IsNullOrWhiteSpace(countryCode) ? [] : ForCountry(countryCode);

        try
        {
            var bag = JsonSerializer.Deserialize<SchemaBag>(json, JsonOptions);
            if (bag?.Fields is { Count: > 0 })
                return bag.Fields.OrderBy(f => f.DisplayOrder).ThenBy(f => f.Label).ToList();
        }
        catch (JsonException)
        {
        }

        return string.IsNullOrWhiteSpace(countryCode) ? [] : ForCountry(countryCode);
    }

    /// <summary>
    /// Validates employee-supplied field values against a schema. Returns error messages (empty = valid).
    /// When <paramref name="enforceRequired"/> is false, missing required keys are ignored so salary
    /// setup can save and leave payment/UAE statutory gaps to readiness (Incomplete/Blocked).
    /// </summary>
    public static IReadOnlyList<string> ValidateFieldValues(
        IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> schema,
        IReadOnlyDictionary<string, string?> values,
        bool enforceRequired = true)
    {
        var errors = new List<string>();
        foreach (var field in schema)
        {
            values.TryGetValue(field.Key, out var raw);
            var value = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();

            if (field.Required && value is null)
            {
                if (enforceRequired)
                    errors.Add($"Required field '{field.Key}' is missing.");
                continue;
            }

            if (value is null) continue;

            switch (field.DataType)
            {
                case "Number":
                case "Decimal":
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
                        errors.Add($"Field '{field.Key}' must be a number.");
                    else
                    {
                        if (field.MinValue is decimal min && num < min)
                            errors.Add($"Field '{field.Key}' must be >= {min}.");
                        if (field.MaxValue is decimal max && num > max)
                            errors.Add($"Field '{field.Key}' must be <= {max}.");
                    }
                    break;
                case "Date":
                    if (!DateOnly.TryParse(value, out _))
                        errors.Add($"Field '{field.Key}' must be a valid date (yyyy-MM-dd).");
                    break;
                case "Boolean":
                    if (!bool.TryParse(value, out _)
                        && value is not ("0" or "1" or "yes" or "no" or "Y" or "N"))
                        errors.Add($"Field '{field.Key}' must be a boolean.");
                    break;
                case "Dropdown":
                    if (field.Options is { Count: > 0 }
                        && !field.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
                        errors.Add($"Field '{field.Key}' value is not in the allowed options.");
                    break;
                case "MultiSelect":
                    if (field.Options is { Count: > 0 })
                    {
                        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        foreach (var part in parts)
                        {
                            if (!field.Options.Contains(part, StringComparer.OrdinalIgnoreCase))
                                errors.Add($"Field '{field.Key}' contains invalid option '{part}'.");
                        }
                    }
                    break;
            }

            if (!string.IsNullOrWhiteSpace(field.ValidationRegex))
            {
                try
                {
                    if (!Regex.IsMatch(value, field.ValidationRegex))
                        errors.Add($"Field '{field.Key}' failed validation pattern.");
                }
                catch (ArgumentException)
                {
                    errors.Add($"Field '{field.Key}' has an invalid validation regex in schema.");
                }
            }

            if (!string.IsNullOrWhiteSpace(field.VisibleWhen))
            {
                var parts = field.VisibleWhen.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2)
                {
                    values.TryGetValue(parts[0], out var dep);
                    if (!string.Equals(dep?.Trim(), parts[1], StringComparison.OrdinalIgnoreCase)
                        && field.Required)
                    {
                        // Conditional required only when visible — already handled when visible.
                    }
                }
            }
        }

        return errors;
    }

    public static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> ValidateAndNormalize(
        IEnumerable<GlobalPayrollEmployeeFieldDefinitionDto>? fields)
    {
        var list = (fields ?? []).ToList();
        if (list.Count == 0)
            throw new InvalidOperationException("At least one employee field is required.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<GlobalPayrollEmployeeFieldDefinitionDto>();
        var order = 0;
        foreach (var field in list)
        {
            if (string.IsNullOrWhiteSpace(field.Key))
                throw new InvalidOperationException("Field code is required.");
            if (string.IsNullOrWhiteSpace(field.Label))
                throw new InvalidOperationException($"Label is required for field '{field.Key}'.");
            if (!AllowedTypes.Contains(field.DataType))
                throw new InvalidOperationException(
                    $"Unsupported data type '{field.DataType}' for field '{field.Key}'.");
            if (!seen.Add(field.Key.Trim()))
                throw new InvalidOperationException($"Duplicate field code '{field.Key}'.");
            if ((field.DataType is "Dropdown" or "MultiSelect")
                && (field.Options is null || field.Options.Count == 0))
                throw new InvalidOperationException(
                    $"Dropdown/multi-select field '{field.Key}' requires options.");

            normalized.Add(field with
            {
                Key = field.Key.Trim(),
                Label = field.Label.Trim(),
                DataType = NormalizeType(field.DataType),
                DisplayOrder = field.DisplayOrder == 0 ? order++ : field.DisplayOrder,
                SchemaVersion = string.IsNullOrWhiteSpace(field.SchemaVersion) ? "v1" : field.SchemaVersion,
                AccessLevel = string.IsNullOrWhiteSpace(field.AccessLevel) ? "HR" : field.AccessLevel,
                Applicability = string.IsNullOrWhiteSpace(field.Applicability) ? "Employee" : field.Applicability,
            });
        }

        return normalized;
    }

    static string NormalizeType(string dataType) =>
        dataType.Trim().ToLowerInvariant() switch
        {
            "text" => "Text",
            "number" => "Number",
            "decimal" => "Decimal",
            "date" => "Date",
            "boolean" or "bool" => "Boolean",
            "dropdown" or "select" => "Dropdown",
            "multiselect" or "multi-select" => "MultiSelect",
            "document" or "documentreference" => "Document",
            _ => dataType.Trim(),
        };

    static GlobalPayrollEmployeeFieldDefinitionDto Field(
        string key,
        string label,
        string dataType,
        bool required,
        IReadOnlyList<string>? options = null,
        bool sensitive = false,
        string? visibleWhen = null) =>
        new(
            key,
            label,
            dataType,
            required,
            options,
            sensitive,
            visibleWhen,
            AccessLevel: "HR",
            EffectiveFromRequired: false);
}
