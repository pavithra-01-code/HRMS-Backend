#nullable enable
using System.Security.Cryptography;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Managed encryption for GP payment fields using ASP.NET Core Data Protection
/// (key ring / rotation). Purpose string isolates GP payment ciphertext.
/// </summary>
public interface IGlobalPayrollPaymentProtector
{
    string Protect(string plaintext);
    string? Unprotect(string? ciphertext);
    string MaskLast4(string? last4);
}

public sealed class GlobalPayrollPaymentProtector(IDataProtectionProvider provider)
    : IGlobalPayrollPaymentProtector
{
    // Purpose acts as a cryptographic partition; rotating DataProtection keys
    // is handled by the shared key ring (file system / Azure / configured provider).
    readonly IDataProtector _protector = provider.CreateProtector("Hrms.GlobalPayroll.Payment.v1");

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
            throw new ArgumentException("Cannot protect empty payment value.", nameof(plaintext));
        return _protector.Protect(plaintext);
    }

    public string? Unprotect(string? ciphertext)
    {
        if (string.IsNullOrWhiteSpace(ciphertext)) return null;
        try
        {
            return _protector.Unprotect(ciphertext);
        }
        catch (CryptographicException)
        {
            // Legacy base64 obfuscation fallback (pre-managed encryption).
            try
            {
                return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(ciphertext));
            }
            catch
            {
                return null;
            }
        }
    }

    public string MaskLast4(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? "****" : $"****{last4}";
}

public interface IGlobalPayrollPaymentRevealService
{
    Task<GlobalPayrollPaymentRevealDto> RevealAsync(Guid employeePayrollSetupId, CancellationToken ct);
}

public sealed record GlobalPayrollPaymentRevealDto(
    Guid SetupId,
    string? AccountReference,
    string? RoutingCode,
    string? Iban,
    DateTime RevealedAtUtc);

public sealed class GlobalPayrollPaymentRevealService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollPaymentProtector protector) : IGlobalPayrollPaymentRevealService
{
    public async Task<GlobalPayrollPaymentRevealDto> RevealAsync(
        Guid employeePayrollSetupId,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope),
                currentUser,
                p => p.LegalEntityId)
            .FirstOrDefaultAsync(p => p.PublicId == employeePayrollSetupId, ct)
            ?? throw new KeyNotFoundException("Employee payroll setup was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "employee payroll setup");
        LegalEntityScope.EnsureAuthorized(currentUser, profile.CompanyId, profile.LegalEntityId);

        var stored = GlobalPayrollPaymentDetailsSecurity.DeserializeStored(profile.PaymentDetailsJson);
        var account = protector.Unprotect(stored?.AccountReferenceEnc);
        var routing = protector.Unprotect(stored?.RoutingCodeEnc);
        var iban = protector.Unprotect(stored?.IbanEnc);

        db.AuditLogs.Add(new AuditLog
        {
            CompanyId = scope.CompanyId,
            UserId = scope.UserId,
            EntityName = "gp.EmployeePayrollProfile.Payment",
            EntityKey = profile.PublicId.ToString("N"),
            Action = "Reveal",
            NewValues = "{\"fields\":[\"account\",\"routing\",\"iban\"],\"masked\":false}",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        });
        await db.SaveChangesAsync(ct);

        return new GlobalPayrollPaymentRevealDto(
            profile.PublicId,
            account,
            routing,
            iban,
            DateTime.UtcNow);
    }
}
