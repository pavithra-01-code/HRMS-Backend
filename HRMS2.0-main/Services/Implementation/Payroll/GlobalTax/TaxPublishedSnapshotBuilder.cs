#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hrms.Entities;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Phase F — builds immutable published configuration bundles. No tax calculation.
/// </summary>
public static class TaxPublishedSnapshotBuilder
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string HashPayload(string payloadJson)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson ?? "{}"));
        return Convert.ToHexString(bytes);
    }

    public static (string BundleJson, string BundleHash) BuildBundle(
        TaxRuleVersionRecord version,
        IReadOnlyList<TaxConfigRecord> records)
    {
        var items = records
            .OrderBy(r => r.ScreenKey, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Code ?? r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new
            {
                r.PublicId,
                r.Module,
                r.ScreenKey,
                r.CountryCode,
                r.TaxSystemCode,
                r.TemplateCode,
                r.Name,
                r.Code,
                r.Status,
                r.VersionLabel,
                r.EffectiveFrom,
                r.EffectiveTo,
                r.IsSystem,
                contentHash = HashPayload(r.PayloadJson),
                payload = TryParse(r.PayloadJson)
            })
            .ToList();

        var bundle = new
        {
            schema = "aetram.tax.published-config.v1",
            ruleVersionPublicId = version.PublicId,
            version.CountryCode,
            version.TemplateCode,
            version.TaxYear,
            version.VersionNumber,
            version.EffectiveFrom,
            version.EffectiveTo,
            frozenAtUtc = DateTime.UtcNow,
            recordCount = items.Count,
            records = items
        };

        var json = JsonSerializer.Serialize(bundle, JsonOpts);
        return (json, HashPayload(json));
    }

    static object? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(json);
        }
        catch
        {
            return json;
        }
    }
}
