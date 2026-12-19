#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;

/// <summary>Mauritius income year is 1 July – 30 June (MRA).</summary>
public static class MauritiusIncomeYear
{
    public static (string Code, DateOnly Start, DateOnly End) Resolve(DateOnly paymentDate)
    {
        // Income year ending 30 June Y covers 1 Jul (Y-1) .. 30 Jun Y.
        var endYear = paymentDate.Month >= 7 ? paymentDate.Year + 1 : paymentDate.Year;
        var start = new DateOnly(endYear - 1, 7, 1);
        var end = new DateOnly(endYear, 6, 30);
        var code = $"IY{start.Year}-{end.Year % 100:00}";
        return (code, start, end);
    }

    /// <summary>
    /// Number of calendar months from July of the income year through the month containing <paramref name="periodEnd"/>, inclusive.
    /// July = 1 … June = 12. Prescribed end-of-year bonus month is treated as a 13th month by the calculator, not here.
    /// </summary>
    public static int MonthsFromJulyInclusive(DateOnly incomeYearStart, DateOnly periodEnd)
    {
        if (periodEnd < incomeYearStart) return 0;
        var months = (periodEnd.Year - incomeYearStart.Year) * 12 + (periodEnd.Month - incomeYearStart.Month) + 1;
        return Math.Clamp(months, 0, 12);
    }
}
