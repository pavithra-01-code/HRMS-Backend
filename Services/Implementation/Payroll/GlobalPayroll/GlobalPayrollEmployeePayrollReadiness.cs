#nullable enable
using System.Text.Json;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public static class GlobalPayrollEmployeePayrollReadiness
{
    public static GlobalPayrollPayrollReadinessDto Evaluate(
        GpEmployeePayrollProfile profile,
        GpPayrollConfigurationProfile? configProfile,
        bool hasPublishedProfile,
        bool salaryStructureCompatible,
        IReadOnlyDictionary<string, string?> fieldValues,
        IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> fieldSchema,
        IReadOnlyList<GlobalPayrollStatutoryAssignmentDto> statutory,
        GlobalPayrollPaymentDetailsDto? payment)
    {
        var issues = new List<GlobalPayrollReadinessIssueDto>();

        if (configProfile is null || profile.ConfigurationProfileId is null)
        {
            issues.Add(Issue("PROFILE_MISSING", "Blocked",
                "Assign a published Configuration Profile before payroll.", "profile"));
        }
        else if (!hasPublishedProfile)
        {
            issues.Add(Issue("PROFILE_NOT_PUBLISHED", "Blocked",
                "Assigned Configuration Profile is not Published. Draft profiles cannot be used for production payroll.",
                "profile"));
        }

        if (profile.BaseSalary <= 0)
            issues.Add(Issue("SALARY_MISSING", "Blocked",
                "Base salary must be greater than zero.", "salary"));

        if (profile.SalaryStructureId is null)
            issues.Add(Issue("STRUCTURE_MISSING", "Blocked",
                "Select a salary structure compatible with the assigned profile.", "salary"));
        else if (!salaryStructureCompatible)
            issues.Add(Issue("STRUCTURE_INCOMPATIBLE", "Blocked",
                "Salary structure is not compatible with the assigned profile country/currency.", "salary"));

        if (profile.EffectiveFrom is null)
            issues.Add(Issue("EFFECTIVE_FROM_MISSING", "Incomplete",
                "Salary effective from date is required.", "salary"));

        if (payment is null || string.IsNullOrWhiteSpace(payment.PaymentMethod))
            issues.Add(Issue("PAYMENT_METHOD", "Blocked",
                "Payment method is required.", "payment"));
        if (payment is null || !payment.HasSensitiveValues)
            issues.Add(Issue("PAYMENT_ACCOUNT", "Blocked",
                "Bank / account payment details are required.", "payment"));

        foreach (var field in fieldSchema.Where(f =>
                     f.Required && !f.Key.StartsWith("payment.", StringComparison.OrdinalIgnoreCase)))
        {
            fieldValues.TryGetValue(field.Key, out var value);
            if (string.IsNullOrWhiteSpace(value))
            {
                issues.Add(Issue($"FIELD_{field.Key}", "Incomplete",
                    $"Required field '{field.Label}' is missing.", "fields"));
            }
        }

        var requiredStatutory = GlobalPayrollEmployeeFieldSchemaCatalog
            .StatutoryFieldsForCountry(profile.CountryCode)
            .Where(s => s.DefaultEligible)
            .ToList();
        foreach (var rule in requiredStatutory)
        {
            var assignment = statutory.FirstOrDefault(s =>
                string.Equals(s.RuleCode, rule.RuleCode, StringComparison.OrdinalIgnoreCase));
            if (assignment is null)
            {
                issues.Add(Issue($"STATUTORY_{rule.RuleCode}", "Incomplete",
                    $"Statutory eligibility for '{rule.Label}' has not been recorded.", "statutory"));
            }
        }

        if (string.Equals(profile.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            issues.Add(Issue("STATUS_DRAFT", "Warning",
                "Employee payroll setup is still Draft.", "profile"));

        var blockers = issues.Where(i => i.Severity == "Blocked").Select(i => i.Message).ToList();
        var warnings = issues.Where(i => i.Severity is "Warning" or "Incomplete").Select(i => i.Message).ToList();

        var status = blockers.Count > 0
            ? "Blocked"
            : issues.Any(i => i.Severity == "Incomplete")
                ? "Incomplete"
                : "Ready";

        return new GlobalPayrollPayrollReadinessDto(status, issues, warnings, blockers);
    }

    public static Dictionary<string, string?> ParseFieldValues(string? json)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                result[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Number => prop.Value.ToString(),
                    _ => prop.Value.ToString(),
                };
            }
        }
        catch (JsonException)
        {
        }

        return result;
    }

    static GlobalPayrollReadinessIssueDto Issue(
        string code, string severity, string message, string section) =>
        new(code, severity, message, section);
}

public static class GlobalPayrollPaymentDetailsSecurity
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public sealed class StoredPayment
    {
        public string? PaymentMethod { get; set; }
        public string? BankName { get; set; }
        public string? AccountReferenceEnc { get; set; }
        public string? AccountLast4 { get; set; }
        public string? RoutingCodeEnc { get; set; }
        public string? RoutingLast4 { get; set; }
        public string? IbanEnc { get; set; }
        public string? IbanLast4 { get; set; }
        public string? CountryPaymentId { get; set; }
        public string? CurrencyCode { get; set; }
        public DateOnly? EffectiveFrom { get; set; }
        public DateOnly? EffectiveTo { get; set; }
        /// <summary>v1 = DataProtection; legacy = base64 obfuscation.</summary>
        public string EncryptionVersion { get; set; } = "v1";
    }

    public static string? MergeAndSerialize(
        string? existingJson,
        SaveGlobalPayrollPaymentDetailsDto? incoming,
        IGlobalPayrollPaymentProtector protector)
    {
        if (incoming is null) return existingJson;

        var stored = DeserializeStored(existingJson) ?? new StoredPayment();
        stored.PaymentMethod = Trim(incoming.PaymentMethod) ?? stored.PaymentMethod;
        stored.BankName = Trim(incoming.BankName) ?? stored.BankName;
        stored.CountryPaymentId = Trim(incoming.CountryPaymentId) ?? stored.CountryPaymentId;
        stored.CurrencyCode = Trim(incoming.CurrencyCode)?.ToUpperInvariant() ?? stored.CurrencyCode;
        stored.EffectiveFrom = incoming.EffectiveFrom ?? stored.EffectiveFrom;
        stored.EffectiveTo = incoming.EffectiveTo ?? stored.EffectiveTo;
        stored.EncryptionVersion = "v1";

        if (!string.IsNullOrWhiteSpace(incoming.AccountReference))
        {
            var raw = incoming.AccountReference.Trim();
            stored.AccountReferenceEnc = protector.Protect(raw);
            stored.AccountLast4 = Last4(raw);
        }
        else if (!incoming.KeepExistingSensitive)
        {
            stored.AccountReferenceEnc = null;
            stored.AccountLast4 = null;
        }

        if (!string.IsNullOrWhiteSpace(incoming.RoutingCode))
        {
            var raw = incoming.RoutingCode.Trim();
            stored.RoutingCodeEnc = protector.Protect(raw);
            stored.RoutingLast4 = Last4(raw);
        }
        else if (!incoming.KeepExistingSensitive)
        {
            stored.RoutingCodeEnc = null;
            stored.RoutingLast4 = null;
        }

        if (!string.IsNullOrWhiteSpace(incoming.Iban))
        {
            var raw = incoming.Iban.Trim();
            stored.IbanEnc = protector.Protect(raw);
            stored.IbanLast4 = Last4(raw);
        }
        else if (!incoming.KeepExistingSensitive)
        {
            stored.IbanEnc = null;
            stored.IbanLast4 = null;
        }

        return JsonSerializer.Serialize(stored, JsonOptions);
    }

    public static GlobalPayrollPaymentDetailsDto? ToPublicDto(string? json)
    {
        var stored = DeserializeStored(json);
        if (stored is null) return null;
        var hasSensitive = !string.IsNullOrWhiteSpace(stored.AccountReferenceEnc)
            || !string.IsNullOrWhiteSpace(stored.IbanEnc)
            || !string.IsNullOrWhiteSpace(stored.RoutingCodeEnc);
        return new GlobalPayrollPaymentDetailsDto(
            stored.PaymentMethod,
            stored.BankName,
            Mask(stored.AccountLast4),
            Mask(stored.RoutingLast4),
            Mask(stored.IbanLast4),
            stored.CountryPaymentId,
            stored.CurrencyCode,
            stored.EffectiveFrom,
            stored.EffectiveTo,
            hasSensitive);
    }

    public static StoredPayment? DeserializeStored(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<StoredPayment>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static string? Last4(string value)
    {
        var cleaned = new string(value.Where(char.IsLetterOrDigit).ToArray());
        if (cleaned.Length == 0) return null;
        return cleaned.Length <= 4 ? cleaned : cleaned[^4..];
    }

    static string? Mask(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? null : $"****{last4}";

    static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
