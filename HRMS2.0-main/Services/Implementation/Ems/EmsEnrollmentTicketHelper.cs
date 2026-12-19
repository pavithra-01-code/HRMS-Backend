using System.Security.Cryptography;
using System.Text;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

public static class EmsEnrollmentTicketHelper
{
    public const string TicketHeaderName = "X-EMS-Enrollment-Ticket";
    public const string LegacyTokenHeaderName = "X-EMS-Enrollment-Token";

    static readonly PasswordHasher<EmsEnrollmentTicket> Hasher = new();

    public static string GeneratePlainTicket()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return "ems-" + Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GetTokenPrefix(string plainTicket) =>
        plainTicket.Length >= 12 ? plainTicket[..12] : plainTicket;

    public static string HashTicketSecret(string plainTicket) =>
        Hasher.HashPassword(null!, plainTicket);

    public static bool VerifyTicketSecret(string plainTicket, string hash)
    {
        var result = Hasher.VerifyHashedPassword(null!, hash, plainTicket);
        if (result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded)
            return true;

        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
            return false;
        var computed = SHA256.HashData(Encoding.UTF8.GetBytes(plainTicket));
        var hex = Convert.ToHexString(computed);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hex),
            Encoding.UTF8.GetBytes(hash));
    }

    public static async Task<EmsEnrollmentTicket?> FindValidTicketAsync(
        HrmsDbContext db,
        string plainTicket,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(plainTicket) || plainTicket.Length < 8)
            return null;

        var prefix = GetTokenPrefix(plainTicket);
        // Anonymous agent enroll has no company claim — tenant query filters would hide all tickets.
        var candidates = await db.EmsEnrollmentTickets.IgnoreQueryFilters()
            .Where(t => t.TokenPrefix == prefix
                && t.UsedAtUtc == null
                && !t.IsRevoked
                && t.ExpiresAtUtc > DateTime.UtcNow)
            .ToListAsync(cancellationToken);

        foreach (var row in candidates)
        {
            if (VerifyTicketSecret(plainTicket, row.TokenHash))
                return row;
        }

        return null;
    }
}
