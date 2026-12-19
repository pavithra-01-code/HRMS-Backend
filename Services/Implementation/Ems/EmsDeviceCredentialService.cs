using System.Security.Cryptography;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

public interface IEmsDeviceCredentialService
{
    string GenerateApiKey();
    string GetPrefix(string apiKey);
    string HashApiKey(string apiKey);
    bool VerifyApiKey(string apiKey, string hash);
    Task<EmsDevice?> FindAuthorizedDeviceByApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);
}

public sealed class EmsDeviceCredentialService(HrmsDbContext db) : IEmsDeviceCredentialService
{
    readonly PasswordHasher<EmsDevice> _hasher = new();

    public string GenerateApiKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public string GetPrefix(string apiKey) =>
        apiKey.Length >= 8 ? apiKey[..8] : apiKey;

    public string HashApiKey(string apiKey) =>
        _hasher.HashPassword(null!, apiKey);

    public bool VerifyApiKey(string apiKey, string hash)
    {
        var result = _hasher.VerifyHashedPassword(null!, hash, apiKey);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public async Task<EmsDevice?> FindAuthorizedDeviceByApiKeyAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return null;
        var prefix = GetPrefix(apiKey);
        List<EmsDevice> candidates;
        try
        {
            candidates = await db.EmsDevices.IgnoreQueryFilters()
                .Where(d => d.ApiKeyPrefix == prefix && d.IsAuthorized && d.IsActive && !d.IsDeleted && d.ApiKeyHash != null)
                .ToListAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Client/agent aborted mid-auth — treat as no match instead of crashing the request pipeline.
            return null;
        }

        foreach (var device in candidates)
        {
            if (VerifyApiKey(apiKey, device.ApiKeyHash!))
                return device;
        }

        return null;
    }
}
