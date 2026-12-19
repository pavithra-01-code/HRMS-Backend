namespace Hrms.Services.Implementation.Payroll.CountryPacks;

public sealed class PayrollCountryPackRegistry(IEnumerable<ICountryPayrollModule> modules)
{
    readonly IReadOnlyList<ICountryPayrollModule> _modules = modules.ToList();

    public ICountryPayrollModule ResolveApproved(string? countryCode)
    {
        var code = (countryCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0)
            throw new InvalidOperationException("Payroll country code is required to resolve a country pack.");

        var match = _modules.FirstOrDefault(module =>
            module.CountryCode.Equals(code, StringComparison.OrdinalIgnoreCase) && module.IsApproved);
        if (match is null)
            throw new InvalidOperationException(
                $"No approved payroll country pack is available for '{code}'. Enable or approve a country pack before running payroll.");
        return match;
    }

    public ICountryPayrollModule? TryGet(string? countryCode) =>
        _modules.FirstOrDefault(module =>
            module.CountryCode.Equals((countryCode ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
}
