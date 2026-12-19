namespace Hrms.Services.Implementation.Payroll.CountryPacks;

/// <summary>UAE pack stub — not approved for production runs yet.</summary>
public sealed class UaeCountryPayrollModule : ICountryPayrollModule
{
    public string CountryCode => "AE";
    public string PackCode => "AE-UAE";
    public bool IsApproved => false;
}
