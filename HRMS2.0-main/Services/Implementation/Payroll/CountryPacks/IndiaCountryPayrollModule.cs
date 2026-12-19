namespace Hrms.Services.Implementation.Payroll.CountryPacks;

/// <summary>Approved India pack marker. Existing India calculation stays in SalaryCalculationEngine.</summary>
public sealed class IndiaCountryPayrollModule : ICountryPayrollModule
{
    public string CountryCode => "IN";
    public string PackCode => "IN-INDIA";
    public bool IsApproved => true;
}
