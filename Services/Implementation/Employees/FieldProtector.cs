using System.Security.Cryptography;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.DataProtection;

namespace Hrms.Services.Implementation.Employees;

public sealed class FieldProtector(IDataProtectionProvider provider) : IFieldProtector
{
    readonly IDataProtector _protector = provider.CreateProtector("Hrms.EmployeeIdentity.v1");

    public string Protect(string value) => _protector.Protect(value);

    public string? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue)) return null;
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public string? Mask(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var tail = value.Length <= 4 ? value : value[^4..];
        return new string('•', Math.Max(0, value.Length - 4)) + tail;
    }
}
