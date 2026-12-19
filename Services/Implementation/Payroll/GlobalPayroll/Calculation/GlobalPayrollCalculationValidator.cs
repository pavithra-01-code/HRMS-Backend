#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public sealed class GlobalPayrollCalculationValidationResult
{
    public bool IsValid { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public interface IGlobalPayrollCalculationValidator
{
    GlobalPayrollCalculationValidationResult Validate(
        GlobalPayrollResolvedCalculationInput input,
        decimal gross,
        decimal taxable,
        decimal totalDeductions,
        decimal netPay,
        decimal employerCost,
        GlobalPayrollResolvedPolicy? policy);
}

public sealed class GlobalPayrollCalculationValidator : IGlobalPayrollCalculationValidator
{
    public GlobalPayrollCalculationValidationResult Validate(
        GlobalPayrollResolvedCalculationInput input,
        decimal gross,
        decimal taxable,
        decimal totalDeductions,
        decimal netPay,
        decimal employerCost,
        GlobalPayrollResolvedPolicy? policy)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (input.PeriodEnd < input.PeriodStart)
            errors.Add("PeriodEnd cannot be earlier than PeriodStart.");

        if (input.Employee.BaseSalary < 0m)
            errors.Add("Base salary cannot be negative.");

        if (gross < 0m)
            errors.Add("Gross pay cannot be negative.");

        if (totalDeductions < 0m)
            errors.Add("Total deductions cannot be negative.");

        if (employerCost < 0m)
            errors.Add("Employer cost cannot be negative.");

        if (netPay < 0m)
        {
            var settingsOutcome = input.Configuration.CalculationSettings?.Validation.NegativeNetPay;
            var handling = !string.IsNullOrWhiteSpace(settingsOutcome)
                ? settingsOutcome.Trim()
                : policy?.NegativeNetHandling?.Trim() ?? "Warning";

            if (string.Equals(handling, "Block", StringComparison.OrdinalIgnoreCase)
                || string.Equals(handling, "Error", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Net pay is negative ({netPay}) and NegativeNetPay outcome is '{handling}'.");
            }
            else if (string.Equals(handling, "Allowed", StringComparison.OrdinalIgnoreCase))
            {
                // Explicitly allowed by published Calculation Settings / policy — still trace as note.
                warnings.Add($"Net pay is negative ({netPay}) but Allowed by configuration.");
            }
            else
            {
                warnings.Add($"Net pay is negative ({netPay}).");
            }
        }

        var dupes = input.Components
            .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (dupes.Count > 0)
        {
            var outcome = input.Configuration.CalculationSettings?.Validation.DuplicateComponent ?? "Block";
            var message = $"Duplicate component code(s): {string.Join(", ", dupes)}.";
            if (string.Equals(outcome, "Block", StringComparison.OrdinalIgnoreCase))
                errors.Add(message);
            else if (!string.Equals(outcome, "Allowed", StringComparison.OrdinalIgnoreCase))
                warnings.Add(message);
        }

        if (taxable < 0m)
            warnings.Add("Taxable amount is negative after pre-tax deductions.");

        if (input.Components.Count == 0)
            warnings.Add("No components were resolved for this employee.");

        return new GlobalPayrollCalculationValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors,
            Warnings = warnings,
        };
    }
}
