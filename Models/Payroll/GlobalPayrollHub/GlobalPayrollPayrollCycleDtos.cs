#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>
/// Versioned payroll cycle / cutoff / pay-date settings stored in
/// <c>gp.PayrollPolicyVersion.PolicyJson</c>. Does NOT duplicate Time Masters
/// work calendars, holidays, or leave calendars.
/// </summary>
public sealed class GlobalPayrollPayrollCycleSettingsDto
{
    public GlobalPayrollCycleConfigDto Cycle { get; set; } = new();
    public GlobalPayrollCutoffConfigDto Cutoffs { get; set; } = new();
    public GlobalPayrollPayDateConfigDto PayDate { get; set; } = new();
}

public sealed class GlobalPayrollCycleConfigDto
{
    /// <summary>Weekly | Biweekly | Semimonthly | FourWeekly | Monthly | Custom</summary>
    public string Frequency { get; set; } = "Monthly";

    /// <summary>CalendarMonth | FixedLength | Custom</summary>
    public string PeriodGenerationMethod { get; set; } = "CalendarMonth";

    /// <summary>MonthStart | FixedDay | Relative</summary>
    public string PeriodStartRule { get; set; } = "MonthStart";

    /// <summary>MonthEnd | FixedDay | Relative</summary>
    public string PeriodEndRule { get; set; } = "MonthEnd";

    /// <summary>Day of month that ends the first half for Semimonthly (typically 15).</summary>
    public int? SemimonthlySplitDay { get; set; } = 15;

    /// <summary>YYYYMM | Sequential | Custom</summary>
    public string PeriodNumbering { get; set; } = "YYYYMM";

    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class GlobalPayrollCutoffConfigDto
{
    public GlobalPayrollCutoffRuleDto Attendance { get; set; } = new() { DayOfMonth = 25 };
    public GlobalPayrollCutoffRuleDto Leave { get; set; } = new() { DayOfMonth = 25 };
    public GlobalPayrollCutoffRuleDto Overtime { get; set; } = new() { DayOfMonth = 25 };
    public GlobalPayrollCutoffRuleDto Incentive { get; set; } = new() { DayOfMonth = 25 };
    public GlobalPayrollCutoffRuleDto VariablePay { get; set; } = new() { DayOfMonth = 25 };
    public GlobalPayrollCutoffRuleDto Adjustment { get; set; } = new() { DayOfMonth = 25 };
}

public sealed class GlobalPayrollCutoffRuleDto
{
    /// <summary>DayOfMonth | RelativeToPeriodEnd | None</summary>
    public string Type { get; set; } = "DayOfMonth";

    public int? DayOfMonth { get; set; }
    public int? OffsetDays { get; set; }
}

public sealed class GlobalPayrollPayDateConfigDto
{
    /// <summary>FixedDay | RelativeToPeriodEnd | MonthEnd</summary>
    public string Type { get; set; } = "RelativeToPeriodEnd";

    public int? DayOfMonth { get; set; }
    public int? OffsetDays { get; set; } = 0;

    /// <summary>None | NextWorkingDay | PreviousWorkingDay</summary>
    public string WeekendAdjustment { get; set; } = "NextWorkingDay";

    /// <summary>None | NextWorkingDay | PreviousWorkingDay</summary>
    public string HolidayAdjustment { get; set; } = "NextWorkingDay";

    /// <summary>Forward | Backward</summary>
    public string AdjustmentDirection { get; set; } = "Forward";
}

public static class GlobalPayrollPayrollCycleSettingsSerializer
{
    static readonly global::System.Text.Json.JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = global::System.Text.Json.JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static GlobalPayrollPayrollCycleSettingsDto ParseOrDefault(string? policyJson)
    {
        if (string.IsNullOrWhiteSpace(policyJson))
            return new GlobalPayrollPayrollCycleSettingsDto();

        try
        {
            using var doc = global::System.Text.Json.JsonDocument.Parse(policyJson);
            if (doc.RootElement.TryGetProperty("cycle", out _)
                || doc.RootElement.TryGetProperty("Cycle", out _)
                || doc.RootElement.TryGetProperty("cutoffs", out _)
                || doc.RootElement.TryGetProperty("payDate", out _))
            {
                return global::System.Text.Json.JsonSerializer.Deserialize<GlobalPayrollPayrollCycleSettingsDto>(
                           policyJson, Options)
                       ?? new GlobalPayrollPayrollCycleSettingsDto();
            }

            // Legacy / unknown bag — keep as empty cycle settings wrapper.
            return new GlobalPayrollPayrollCycleSettingsDto();
        }
        catch (global::System.Text.Json.JsonException)
        {
            return new GlobalPayrollPayrollCycleSettingsDto();
        }
    }

    public static string Serialize(GlobalPayrollPayrollCycleSettingsDto settings) =>
        global::System.Text.Json.JsonSerializer.Serialize(settings, Options);

    /// <summary>
    /// Merge cycle settings into an existing PolicyJson object without dropping unknown keys.
    /// </summary>
    public static string MergeIntoPolicyJson(string? existingJson, GlobalPayrollPayrollCycleSettingsDto settings)
    {
        var cycleJson = global::System.Text.Json.JsonSerializer.SerializeToElement(settings, Options);
        Dictionary<string, global::System.Text.Json.JsonElement> bag;
        try
        {
            bag = string.IsNullOrWhiteSpace(existingJson)
                ? new Dictionary<string, global::System.Text.Json.JsonElement>(StringComparer.OrdinalIgnoreCase)
                : global::System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, global::System.Text.Json.JsonElement>>(
                      existingJson, Options)
                  ?? new Dictionary<string, global::System.Text.Json.JsonElement>(StringComparer.OrdinalIgnoreCase);
        }
        catch (global::System.Text.Json.JsonException)
        {
            bag = new Dictionary<string, global::System.Text.Json.JsonElement>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (var prop in cycleJson.EnumerateObject())
            bag[prop.Name] = prop.Value.Clone();

        return global::System.Text.Json.JsonSerializer.Serialize(bag, Options);
    }
}
