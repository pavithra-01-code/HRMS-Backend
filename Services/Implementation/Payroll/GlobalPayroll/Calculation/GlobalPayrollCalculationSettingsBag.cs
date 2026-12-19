#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public static class GlobalPayrollCalculationSettingsDefaults
{
    public static GlobalPayrollCalculationSettingsBagDto Create() => new()
    {
        SchemaVersion = "v1",
        Proration = new GlobalPayrollProrationSettingsDto(),
        Rounding = new GlobalPayrollRoundingSettingsDto(),
        CalculationOrder =
        [
            new() { GroupKey = "BasicEarnings", Label = "Basic Earnings", Sequence = 1, IsSystem = false, Priority = 10 },
            new() { GroupKey = "Allowances", Label = "Allowances", Sequence = 2, IsSystem = false, Priority = 20 },
            new() { GroupKey = "OtherEarnings", Label = "Other Earnings", Sequence = 3, IsSystem = false, Priority = 30 },
            new() { GroupKey = "Gross", Label = "Gross Pay (System)", Sequence = 4, IsSystem = true, Priority = 40 },
            new() { GroupKey = "PreTaxDeductions", Label = "Pre-tax Deductions", Sequence = 5, IsSystem = false, Priority = 50 },
            new() { GroupKey = "StatutoryEmployee", Label = "Statutory Employee Deductions", Sequence = 6, IsSystem = false, Priority = 60 },
            new() { GroupKey = "PostTaxDeductions", Label = "Post-tax Deductions", Sequence = 7, IsSystem = false, Priority = 70 },
            new() { GroupKey = "Net", Label = "Net Payable (System)", Sequence = 8, IsSystem = true, Priority = 80 },
            new() { GroupKey = "EmployerContributions", Label = "Employer Contributions", Sequence = 9, IsSystem = false, Priority = 90 },
            new() { GroupKey = "EmployerCost", Label = "Employer Cost (System)", Sequence = 10, IsSystem = true, Priority = 100 },
        ],
        Validation = new GlobalPayrollCalculationValidationSettingsDto(),
        Dependency = new GlobalPayrollDependencySettingsDto(),
    };
}

public static class GlobalPayrollCalculationSettingsSerializer
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static GlobalPayrollCalculationSettingsBagDto ParseOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return GlobalPayrollCalculationSettingsDefaults.Create();

        try
        {
            var bag = JsonSerializer.Deserialize<GlobalPayrollCalculationSettingsBagDto>(json, JsonOptions);
            if (bag is null) return GlobalPayrollCalculationSettingsDefaults.Create();
            Normalize(bag);
            return bag;
        }
        catch (JsonException)
        {
            return GlobalPayrollCalculationSettingsDefaults.Create();
        }
    }

    public static string Serialize(GlobalPayrollCalculationSettingsBagDto bag)
    {
        Normalize(bag);
        return JsonSerializer.Serialize(bag, JsonOptions);
    }

    public static IReadOnlyList<string> Validate(GlobalPayrollCalculationSettingsBagDto bag)
    {
        var errors = new List<string>();
        Normalize(bag);

        var bases = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CalendarDays", "WorkingDays", "FixedDivisor", "Formula",
        };
        if (!bases.Contains(bag.Proration.Basis))
            errors.Add($"Unsupported proration basis '{bag.Proration.Basis}'.");

        if (string.Equals(bag.Proration.Basis, "FixedDivisor", StringComparison.OrdinalIgnoreCase)
            && (bag.Proration.FixedDivisor is null or <= 0))
            errors.Add("Fixed divisor must be greater than zero when proration basis is FixedDivisor.");

        if (string.Equals(bag.Proration.Basis, "Formula", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(bag.Proration.FormulaCode))
            errors.Add("Formula code is required when proration basis is Formula.");

        var methods = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HalfUp", "HalfEven", "Floor", "Ceiling", "Truncate",
        };
        if (!methods.Contains(bag.Rounding.Method))
            errors.Add($"Unsupported rounding method '{bag.Rounding.Method}'.");

        if (bag.Rounding.InternalPrecision is < 0 or > 8)
            errors.Add("Internal calculation precision must be between 0 and 8.");
        if (bag.Rounding.CurrencyPrecision is < 0 or > 6)
            errors.Add("Currency decimal precision must be between 0 and 6.");
        if (bag.Rounding.InternalPrecision < bag.Rounding.CurrencyPrecision)
            errors.Add("Internal precision must be greater than or equal to currency precision.");

        var stages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PerComponent", "FinalTotal", "Both",
        };
        if (!stages.Contains(bag.Rounding.Stage))
            errors.Add($"Unsupported rounding stage '{bag.Rounding.Stage}'.");

        if (bag.CalculationOrder.Count == 0)
            errors.Add("At least one calculation order group is required.");

        var outcomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Block", "Warning", "Allowed",
        };
        void CheckOutcome(string name, string value)
        {
            if (!outcomes.Contains(value))
                errors.Add($"Validation outcome for {name} must be Block, Warning, or Allowed.");
        }

        CheckOutcome(nameof(bag.Validation.MissingRequiredInput), bag.Validation.MissingRequiredInput);
        CheckOutcome(nameof(bag.Validation.MissingFormula), bag.Validation.MissingFormula);
        CheckOutcome(nameof(bag.Validation.MissingStatutoryConfiguration), bag.Validation.MissingStatutoryConfiguration);
        CheckOutcome(nameof(bag.Validation.MissingAttendanceSnapshot), bag.Validation.MissingAttendanceSnapshot);
        CheckOutcome(nameof(bag.Validation.NegativeNetPay), bag.Validation.NegativeNetPay);
        CheckOutcome(nameof(bag.Validation.DuplicateComponent), bag.Validation.DuplicateComponent);
        CheckOutcome(nameof(bag.Validation.InvalidComponentReference), bag.Validation.InvalidComponentReference);
        CheckOutcome(nameof(bag.Validation.OutOfRangeResult), bag.Validation.OutOfRangeResult);

        // Employer contributions must remain a separate group from employee deductions.
        var er = bag.CalculationOrder.FirstOrDefault(g =>
            string.Equals(g.GroupKey, "EmployerContributions", StringComparison.OrdinalIgnoreCase));
        var ee = bag.CalculationOrder.FirstOrDefault(g =>
            g.GroupKey.Contains("Deduction", StringComparison.OrdinalIgnoreCase)
            || string.Equals(g.GroupKey, "StatutoryEmployee", StringComparison.OrdinalIgnoreCase));
        if (er is not null && ee is not null && er.Sequence == ee.Sequence)
            errors.Add("Employer contributions must not share sequence with employee deductions.");

        return errors;
    }

    public static void Normalize(GlobalPayrollCalculationSettingsBagDto bag)
    {
        bag.SchemaVersion = string.IsNullOrWhiteSpace(bag.SchemaVersion) ? "v1" : bag.SchemaVersion.Trim();
        bag.Proration ??= new GlobalPayrollProrationSettingsDto();
        bag.Rounding ??= new GlobalPayrollRoundingSettingsDto();
        bag.Validation ??= new GlobalPayrollCalculationValidationSettingsDto();
        bag.Dependency ??= new GlobalPayrollDependencySettingsDto();
        bag.CalculationOrder ??= [];

        if (bag.CalculationOrder.Count == 0)
            bag.CalculationOrder = GlobalPayrollCalculationSettingsDefaults.Create().CalculationOrder;

        bag.Proration.Basis = NormalizeToken(bag.Proration.Basis, "WorkingDays");
        bag.Rounding.Method = NormalizeToken(bag.Rounding.Method, "HalfUp");
        bag.Rounding.Stage = NormalizeToken(bag.Rounding.Stage, "PerComponent");

        bag.Validation.MissingRequiredInput = NormalizeToken(bag.Validation.MissingRequiredInput, "Block");
        bag.Validation.MissingFormula = NormalizeToken(bag.Validation.MissingFormula, "Block");
        bag.Validation.MissingStatutoryConfiguration = NormalizeToken(bag.Validation.MissingStatutoryConfiguration, "Warning");
        bag.Validation.MissingAttendanceSnapshot = NormalizeToken(bag.Validation.MissingAttendanceSnapshot, "Block");
        bag.Validation.NegativeNetPay = NormalizeToken(bag.Validation.NegativeNetPay, "Warning");
        bag.Validation.DuplicateComponent = NormalizeToken(bag.Validation.DuplicateComponent, "Block");
        bag.Validation.InvalidComponentReference = NormalizeToken(bag.Validation.InvalidComponentReference, "Block");
        bag.Validation.OutOfRangeResult = NormalizeToken(bag.Validation.OutOfRangeResult, "Warning");

        var i = 1;
        foreach (var g in bag.CalculationOrder.OrderBy(x => x.Sequence).ThenBy(x => x.Priority))
        {
            if (string.IsNullOrWhiteSpace(g.GroupKey))
                g.GroupKey = $"Group{i}";
            if (string.IsNullOrWhiteSpace(g.Label))
                g.Label = g.GroupKey;
            if (g.Sequence == 0) g.Sequence = i;
            i++;
        }
    }

    static string NormalizeToken(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

public static class GlobalPayrollCalculationRounding
{
    public static decimal Apply(
        decimal value,
        GlobalPayrollRoundingSettingsDto rounding,
        bool isFinalTotal = false)
    {
        var stage = rounding.Stage ?? "PerComponent";
        var useCurrency = isFinalTotal
            || string.Equals(stage, "FinalTotal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(stage, "Both", StringComparison.OrdinalIgnoreCase);

        if (!isFinalTotal
            && rounding.AvoidPrematureRounding
            && string.Equals(stage, "FinalTotal", StringComparison.OrdinalIgnoreCase))
        {
            return GlobalPayrollFormulaEvaluator.Round(
                value, rounding.InternalPrecision, rounding.Method);
        }

        var precision = useCurrency && isFinalTotal
            ? rounding.CurrencyPrecision
            : (!isFinalTotal && string.Equals(stage, "PerComponent", StringComparison.OrdinalIgnoreCase)
                ? rounding.CurrencyPrecision
                : rounding.InternalPrecision);

        if (!isFinalTotal && rounding.AvoidPrematureRounding
            && string.Equals(stage, "Both", StringComparison.OrdinalIgnoreCase))
            precision = rounding.InternalPrecision;

        return GlobalPayrollFormulaEvaluator.Round(value, precision, rounding.Method);
    }
}

public static class GlobalPayrollCalculationProration
{
    public static decimal? ComputeFactor(
        GlobalPayrollProrationSettingsDto proration,
        IReadOnlyDictionary<string, decimal> attendance,
        out string note)
    {
        note = "";
        decimal Get(params string[] keys)
        {
            foreach (var key in keys)
            {
                if (attendance.TryGetValue(key, out var v))
                    return v;
            }
            return 0m;
        }

        var payable = Get("Attendance.PayableDays", "PayableDays");
        var working = Get("Attendance.WorkingDays", "WorkingDays");
        var present = Get("Attendance.PresentDays", "PresentDays");
        var calendar = Get("Attendance.CalendarDays", "CalendarDays");

        switch (proration.Basis.Trim())
        {
            case "FixedDivisor":
                if (proration.FixedDivisor is null or <= 0)
                {
                    note = "Fixed divisor missing — proration not applied.";
                    return null;
                }
                var numerator = proration.UsePayableDaysInput ? payable : present;
                note = $"FixedDivisor: {numerator}/{proration.FixedDivisor}";
                return numerator / proration.FixedDivisor.Value;

            case "CalendarDays":
                if (calendar <= 0)
                {
                    note = "Calendar days missing — proration not applied.";
                    return null;
                }
                note = $"CalendarDays: {payable}/{calendar}";
                return (proration.UsePayableDaysInput ? payable : present) / calendar;

            case "Formula":
                note = "Formula proration requires engine formula evaluation; factor left as 1 for structure resolve.";
                return 1m;

            case "WorkingDays":
            default:
                if (working <= 0)
                {
                    note = "Working days missing — proration not applied.";
                    return null;
                }
                var days = proration.UsePayableDaysInput ? payable : present;
                note = $"WorkingDays: {days}/{working}";
                return days / working;
        }
    }
}
