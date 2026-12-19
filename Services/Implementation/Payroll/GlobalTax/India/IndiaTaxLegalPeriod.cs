#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.India;

/// <summary>
/// Resolves which Indian legal framework governs a salary payment date.
/// Official transition FAQ: sum paid/credited on or before 31 Mar 2026 → Act 1961;
/// on or after 1 Apr 2026 → Act 2025 (s.392 for salaries).
/// </summary>
public static class IndiaTaxLegalPeriod
{
    public static readonly DateOnly Act2025InForceFrom = new(2026, 4, 1);

    public const string Act1961 = "Income-tax-Act-1961";
    public const string Act2025 = "Income-tax-Act-2025";
    public const string WithholdingSection392 = "s.392(1)";

    public static string ResolveLegalFramework(DateOnly paymentDate) =>
        paymentDate >= Act2025InForceFrom ? Act2025 : Act1961;

    public static string ResolveTaxPeriodCode(DateOnly paymentDate)
    {
        var fyStart = paymentDate.Month >= 4 ? paymentDate.Year : paymentDate.Year - 1;
        return $"{fyStart}-{(fyStart + 1) % 100:00}";
    }

    public static string? ResolveWithholdingSection(DateOnly paymentDate) =>
        paymentDate >= Act2025InForceFrom ? WithholdingSection392 : "s.192";

    public static int RemainingSalaryPaymentsAfterCurrent(DateOnly periodStart)
    {
        // India salary tax year Apr–Mar. Count remaining months after current month in the tax year.
        var month = periodStart.Month;
        var fyEndMonthIndex = month >= 4 ? (3 + 12) : 3; // March
        var currentIndex = month >= 4 ? month : month + 12;
        return Math.Max(0, fyEndMonthIndex - currentIndex);
    }
}
