namespace Hrms.Services.Implementation.Payroll.CountryPacks;

public interface ICountryPayrollModule
{
    string CountryCode { get; }
    string PackCode { get; }
    bool IsApproved { get; }
}
