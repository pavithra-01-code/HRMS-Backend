using System.Collections.Concurrent;
using Hrms.Services.Interface;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Replays a recent refresh result when the same refresh cookie is sent twice (concurrent 401 retries or double tab).
/// </summary>
public sealed class RefreshRotationCache
{
    static readonly TimeSpan Retention = TimeSpan.FromMinutes(2);
    readonly ConcurrentDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    public AuthResult? TryGet(string presentedTokenHash)
    {
        if (string.IsNullOrEmpty(presentedTokenHash))
            return null;
        if (!_entries.TryGetValue(presentedTokenHash, out var entry))
            return null;
        if (entry.ExpiresAt <= DateTime.UtcNow)
        {
            _entries.TryRemove(presentedTokenHash, out _);
            return null;
        }

        return entry.Result;
    }

    public void Store(string presentedTokenHash, AuthResult result)
    {
        if (string.IsNullOrEmpty(presentedTokenHash))
            return;
        _entries[presentedTokenHash] = new CacheEntry(result, DateTime.UtcNow.Add(Retention));
    }

    sealed record CacheEntry(AuthResult Result, DateTime ExpiresAt);
}
