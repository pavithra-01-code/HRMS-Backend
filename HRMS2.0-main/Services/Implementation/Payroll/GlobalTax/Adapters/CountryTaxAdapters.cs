#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Adapters;

/// <summary>
/// India V2 payroll-program adapter. Class IsActive is always false.
/// Stage 2 calculation lives on <c>IIndiaSalaryTaxEngine</c> (preview/shadow only).
/// This adapter stays disconnected from live payroll even if catalog rows exist.
/// </summary>
public sealed class IndiaSalaryTaxV2Adapter : ITaxProgramAdapter
{
    public string CountryCode => "IN";
    public string TaxProgramCode => "IN_SALARY_TAX_V2";
    public string StrategyCode => TaxStrategyCodes.AnnualizedProjected;
    /// <summary>Calculator exists via IIndiaSalaryTaxEngine; payroll adapter path remains not production-ready.</summary>
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "India V2 payroll adapter not activated. Use /api/v1/global-tax/india preview & shadow APIs. Live path remains IndiaTdsV1 / ComputeTds."));
}

/// <summary>
/// US federal FIT payroll-program adapter. Class IsActive/IsImplemented always false.
/// Stage 3 calculation lives on <c>IUsFederalFitEngine</c> (preview/sandbox only).
/// This adapter stays disconnected from live payroll even if catalog rows exist.
/// </summary>
public sealed class UsFederalFitAdapter : ITaxProgramAdapter
{
    public string CountryCode => "US";
    public string TaxProgramCode => "US_FIT_FEDERAL";
    public string StrategyCode => TaxStrategyCodes.PercentageMethodTable;
    /// <summary>Calculator exists via IUsFederalFitEngine; payroll adapter path remains not production-ready.</summary>
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "US FIT payroll adapter not activated. Use /api/v1/global-tax/us preview & W-4 APIs. FICA/FUTA/state/local are separate stages."));
}

/// <summary>
/// Mauritius PAYE payroll-program adapter. Class IsActive/IsImplemented always false.
/// Stage 4 calculation lives on <c>IMauritiusPayeEngine</c> (preview/sandbox only).
/// This adapter stays disconnected from live payroll even if catalog rows exist.
/// </summary>
public sealed class MauritiusPayeAdapter : ITaxProgramAdapter
{
    public string CountryCode => "MU";
    public string TaxProgramCode => "MU_PAYE";
    public string StrategyCode => TaxStrategyCodes.CumulativeYtd;
    /// <summary>Calculator exists via IMauritiusPayeEngine; payroll adapter path remains not production-ready.</summary>
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "Mauritius PAYE payroll adapter not activated. Use /api/v1/global-tax/mauritius preview & EDF APIs. CSG/NSF/HRDC are separate stages."));
}

/// <summary>
/// UAE personal income tax: legal no-tax capability when catalog+company explicitly activate.
/// Class IsActive remains false so DI registration alone never enables calculation.
/// </summary>
public sealed class UaeNoPersonalIncomeTaxAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_NO_PIT";
    public string StrategyCode => TaxStrategyCodes.NoIncomeTaxWithContributions;
    public bool IsImplemented => true;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken)
    {
        var result = new PayrollTaxResult(
            CountryCode,
            TaxProgramCode,
            StrategyCode,
            TaxableBase: 0,
            WithheldAmount: 0,
            context.CurrencyCode,
            [new PayrollTaxResultComponent("AE_NO_PIT", "LegalNoTax", 0, "UAE does not levy personal income tax on individuals.")],
            [
                "AE_NO_PIT: legal no personal income tax result.",
                "Pension/social insurance and expatriate EOSG are separate programs — not applied here."
            ],
            context.EngineVersion,
            context.LegalFrameworkVersion,
            context.RuleSetRevision,
            IsLegalNoTaxResult: true);
        return Task.FromResult(result);
    }
}

/// <summary>
/// Legacy umbrella UAE social-insurance adapter. Remains inactive.
/// Stage 5 calculators live on <c>IUaeStatutoryEngine</c> (preview only) with separate program codes.
/// </summary>
public sealed class UaeSocialInsuranceAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_SOCIAL_INSURANCE";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "UAE social insurance umbrella inactive. Use /api/v1/global-tax/uae preview APIs for GPSSA/GCC/EOSG/savings."));
}

/// <summary>GPSSA Law 57 payroll adapter — inactive; calculation via IUaeStatutoryEngine only.</summary>
public sealed class UaeGpssaPensionAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_GPSSA_PENSION";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "AE_GPSSA_PENSION payroll adapter not activated. Use /api/v1/global-tax/uae preview."));
}

/// <summary>Legacy Law 7/1999 adapter — inactive.</summary>
public sealed class UaeLegacyPensionAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_LEGACY_PENSION";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "AE_LEGACY_PENSION payroll adapter not activated."));
}

/// <summary>GCC protection extension adapter — inactive.</summary>
public sealed class UaeGccSocialInsuranceAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_GCC_SOCIAL_INSURANCE";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "AE_GCC_SOCIAL_INSURANCE payroll adapter not activated."));
}

/// <summary>Expatriate EOS gratuity adapter — inactive.</summary>
public sealed class UaeEosGratuityAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_END_OF_SERVICE_GRATUITY";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "AE_END_OF_SERVICE_GRATUITY payroll adapter not activated."));
}

/// <summary>Alternative EOS savings adapter — inactive.</summary>
public sealed class UaeEosSavingsAdapter : ITaxProgramAdapter
{
    public string CountryCode => "AE";
    public string TaxProgramCode => "AE_END_OF_SERVICE_SAVINGS";
    public string StrategyCode => TaxStrategyCodes.FixedPeriodAmount;
    public bool IsImplemented => false;
    public bool IsActive => false;

    public Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken) =>
        Task.FromResult(AdapterResults.Inactive(context, TaxProgramCode, StrategyCode,
            "AE_END_OF_SERVICE_SAVINGS payroll adapter not activated."));
}

file static class AdapterResults
{
    public static PayrollTaxResult Inactive(PayrollTaxContext context, string program, string strategy, string reason) =>
        new(
            context.CountryCode,
            program,
            strategy,
            0,
            0,
            context.CurrencyCode,
            [],
            [reason],
            context.EngineVersion,
            context.LegalFrameworkVersion,
            context.RuleSetRevision,
            IsLegalNoTaxResult: false,
            Blocker: reason);
}
