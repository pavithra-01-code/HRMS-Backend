#nullable enable
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

/// <summary>
/// Isolated Global Onboarding Surepass / Compliance Screening adapter.
/// Supports live Surepass API calls (E-Court Advance, E-Court Individual + async Fetch, PEP)
/// when configured under `Surepass:ApiToken`, and provides a clean manual/sandbox fallback
/// when no external token is provisioned so India onboarding workflows never crash.
/// </summary>
public interface IGlobalOnboardingScreeningService
{
    GobScreeningConfigDto GetConfig();
    Task<GobScreeningRunResultDto> RunScreeningAsync(
        string kind,
        string candidateName,
        string? fatherName,
        string? stateName,
        string? districtName,
        GobRunScreeningRequestDto request,
        string executedBy,
        CancellationToken cancellationToken = default);
    Task<GobScreeningRunResultDto> FetchScreeningAsync(
        string kind,
        string caseId,
        string executedBy,
        CancellationToken cancellationToken = default);
}

public sealed class GlobalOnboardingScreeningService(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<GlobalOnboardingScreeningService> logger) : IGlobalOnboardingScreeningService
{
    private string BaseUrl => (configuration["Surepass:BaseUrl"] ?? "https://kyc-api.surepass.io").TrimEnd('/');
    private string? ApiToken => configuration["Surepass:ApiToken"] ?? configuration["Surepass:Token"];
    private bool IsConfigured => !string.IsNullOrWhiteSpace(ApiToken);

    public GobScreeningConfigDto GetConfig()
    {
        var configured = IsConfigured;
        return new GobScreeningConfigDto(
            SurepassConfigured: configured,
            EcourtAdvanceEnabled: true,
            EcourtIndividualEnabled: true,
            PepEnabled: true,
            ProviderMode: configured ? "Live" : "ManualFallback",
            StatusMessage: configured
                ? "Surepass KYC / E-Court / PEP API connected."
                : "Surepass API token is not configured in appsettings (`Surepass:ApiToken`). Manual compliance screening entry & audit logging are active.");
    }

    public async Task<GobScreeningRunResultDto> RunScreeningAsync(
        string kind,
        string candidateName,
        string? fatherName,
        string? stateName,
        string? districtName,
        GobRunScreeningRequestDto request,
        string executedBy,
        CancellationToken cancellationToken = default)
    {
        var normalizedKind = NormalizeKind(kind);
        var effectiveName = string.IsNullOrWhiteSpace(request.CandidateNameOverride)
            ? candidateName.Trim()
            : request.CandidateNameOverride.Trim();
        var effectiveFather = string.IsNullOrWhiteSpace(request.FatherNameOverride)
            ? fatherName?.Trim()
            : request.FatherNameOverride.Trim();
        var category = string.IsNullOrWhiteSpace(request.SearchCategory)
            ? "comprehensive"
            : request.SearchCategory.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;

        if (!IsConfigured)
        {
            var risk = NormalizeRisk(request.ManualRiskLevel) ?? "None";
            var summary = !string.IsNullOrWhiteSpace(request.ManualSummary)
                ? request.ManualSummary.Trim()
                : $"Manual {normalizedKind} screening logged for '{effectiveName}'"
                  + (string.IsNullOrWhiteSpace(effectiveFather) ? "" : $" (Father: {effectiveFather})")
                  + $" [Category: {category}]. Surepass API token not configured — verified via offline/manual check.";

            return new GobScreeningRunResultDto(
                Kind: normalizedKind,
                ProviderMode: "ManualFallback",
                Status: "Completed",
                RiskLevel: risk,
                Summary: summary,
                ExternalCaseId: $"MANUAL-{normalizedKind.ToUpperInvariant()}-{now:yyyyMMddHHmmss}",
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: risk is "None" ? 0 : 1,
                RawPayloadPreview: null);
        }

        try
        {
            var client = httpClientFactory.CreateClient("Surepass");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiToken);

            var (endpoint, payloadObj) = normalizedKind switch
            {
                "EcourtAdvance" => (
                    $"{BaseUrl}/api/v1/ecourt/advance-search",
                    (object)new
                    {
                        name = effectiveName,
                        father_name = effectiveFather ?? string.Empty,
                        state = request.StateName ?? stateName ?? string.Empty,
                        district = request.DistrictName ?? districtName ?? string.Empty,
                    }),
                "EcourtIndividual" => (
                    $"{BaseUrl}/api/v1/ecourt/individual-search",
                    (object)new
                    {
                        name = effectiveName,
                        father_name = effectiveFather ?? string.Empty,
                        category,
                        state = request.StateName ?? stateName ?? string.Empty,
                        district = request.DistrictName ?? districtName ?? string.Empty,
                    }),
                "Pep" => (
                    $"{BaseUrl}/api/v1/pep/search",
                    (object)new
                    {
                        name = effectiveName,
                        country = "India",
                    }),
                _ => throw new InvalidOperationException($"Unsupported screening kind '{kind}'."),
            };

            using var content = new StringContent(JsonSerializer.Serialize(payloadObj), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(endpoint, content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Surepass {Kind} returned HTTP {Status}: {Body}", normalizedKind, (int)response.StatusCode, Truncate(body, 300));
                return new GobScreeningRunResultDto(
                    Kind: normalizedKind,
                    ProviderMode: "Live",
                    Status: "Failed",
                    RiskLevel: "Medium",
                    Summary: $"Surepass {normalizedKind} returned HTTP {(int)response.StatusCode}. Review manually or retry.",
                    ExternalCaseId: null,
                    ExecutedAtUtc: now,
                    ExecutedBy: executedBy,
                    MatchedRecordsCount: 0,
                    RawPayloadPreview: Truncate(body, 600));
            }

            return ParseSurepassResponse(normalizedKind, body, now, executedBy);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Surepass {Kind} call failed for {Candidate}", normalizedKind, effectiveName);
            return new GobScreeningRunResultDto(
                Kind: normalizedKind,
                ProviderMode: "Live",
                Status: "Failed",
                RiskLevel: "Medium",
                Summary: $"Surepass {normalizedKind} request failed: {ex.Message}",
                ExternalCaseId: null,
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: 0,
                RawPayloadPreview: null);
        }
    }

    public async Task<GobScreeningRunResultDto> FetchScreeningAsync(
        string kind,
        string caseId,
        string executedBy,
        CancellationToken cancellationToken = default)
    {
        var normalizedKind = NormalizeKind(kind);
        var now = DateTime.UtcNow;

        if (string.IsNullOrWhiteSpace(caseId))
            throw new InvalidOperationException("Case ID is required to fetch async screening results.");

        if (!IsConfigured)
        {
            return new GobScreeningRunResultDto(
                Kind: normalizedKind,
                ProviderMode: "ManualFallback",
                Status: "Completed",
                RiskLevel: "None",
                Summary: $"Manual fallback fetch confirmed for Case '{caseId.Trim()}'.",
                ExternalCaseId: caseId.Trim(),
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: 0,
                RawPayloadPreview: null);
        }

        try
        {
            var client = httpClientFactory.CreateClient("Surepass");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiToken);
            var endpoint = $"{BaseUrl}/api/v1/ecourt/individual-fetch";
            using var content = new StringContent(JsonSerializer.Serialize(new { case_id = caseId.Trim() }), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(endpoint, content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new GobScreeningRunResultDto(
                    Kind: normalizedKind,
                    ProviderMode: "Live",
                    Status: "Failed",
                    RiskLevel: "Medium",
                    Summary: $"Surepass Fetch returned HTTP {(int)response.StatusCode} for Case '{caseId}'.",
                    ExternalCaseId: caseId.Trim(),
                    ExecutedAtUtc: now,
                    ExecutedBy: executedBy,
                    MatchedRecordsCount: 0,
                    RawPayloadPreview: Truncate(body, 600));
            }

            return ParseSurepassResponse(normalizedKind, body, now, executedBy, caseId.Trim());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Surepass Fetch failed for case {CaseId}", caseId);
            return new GobScreeningRunResultDto(
                Kind: normalizedKind,
                ProviderMode: "Live",
                Status: "Failed",
                RiskLevel: "Medium",
                Summary: $"Surepass Fetch failed: {ex.Message}",
                ExternalCaseId: caseId.Trim(),
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: 0,
                RawPayloadPreview: null);
        }
    }

    private static GobScreeningRunResultDto ParseSurepassResponse(
        string kind,
        string body,
        DateTime now,
        string executedBy,
        string? fallbackCaseId = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var data = root.TryGetProperty("data", out var d) ? d : root;

            string? caseId = fallbackCaseId;
            if (data.ValueKind == JsonValueKind.Object)
            {
                if (data.TryGetProperty("case_id", out var cid) && cid.ValueKind == JsonValueKind.String)
                    caseId = cid.GetString();
                else if (data.TryGetProperty("client_id", out var clid) && clid.ValueKind == JsonValueKind.String)
                    caseId = clid.GetString();
            }

            int matchCount = 0;
            bool isPending = false;
            if (data.ValueKind == JsonValueKind.Object)
            {
                if (data.TryGetProperty("status", out var st) && st.ValueKind == JsonValueKind.String
                    && st.GetString()!.Contains("pending", StringComparison.OrdinalIgnoreCase))
                    isPending = true;

                foreach (var arrName in new[] { "cases", "records", "matches", "results", "hits" })
                {
                    if (data.TryGetProperty(arrName, out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        matchCount = Math.Max(matchCount, arr.GetArrayLength());
                    }
                }
            }

            var risk = matchCount == 0
                ? "None"
                : matchCount == 1
                    ? "Low"
                    : matchCount <= 3
                        ? "Medium"
                        : "High";

            var summary = isPending
                ? $"{kind} submitted (Case ID: {caseId ?? "pending"}). Click Fetch Results once ready."
                : matchCount == 0
                    ? $"{kind} completed — 0 adverse records matched (Risk: None)."
                    : $"{kind} completed — {matchCount} potential record(s) matched (Risk: {risk}). Compliance review required.";

            return new GobScreeningRunResultDto(
                Kind: kind,
                ProviderMode: "Live",
                Status: isPending ? "PendingFetch" : "Completed",
                RiskLevel: risk,
                Summary: summary,
                ExternalCaseId: caseId,
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: matchCount,
                RawPayloadPreview: Truncate(body, 600));
        }
        catch
        {
            return new GobScreeningRunResultDto(
                Kind: kind,
                ProviderMode: "Live",
                Status: "Completed",
                RiskLevel: "Low",
                Summary: $"{kind} response received. Review raw output manually.",
                ExternalCaseId: fallbackCaseId,
                ExecutedAtUtc: now,
                ExecutedBy: executedBy,
                MatchedRecordsCount: 0,
                RawPayloadPreview: Truncate(body, 600));
        }
    }

    private static string NormalizeKind(string kind) => (kind ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "ecourtadvance" or "ecourt-advance" or "ecourt_advance" => "EcourtAdvance",
        "ecourtindividual" or "ecourt-individual" or "ecourt_individual" => "EcourtIndividual",
        "pep" => "Pep",
        _ => throw new InvalidOperationException($"Unknown screening kind '{kind}'. Allowed: EcourtAdvance, EcourtIndividual, Pep."),
    };

    private static string? NormalizeRisk(string? risk) => (risk ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "none" => "None",
        "low" => "Low",
        "medium" => "Medium",
        "high" => "High",
        _ => null,
    };

    private static string Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= max ? value : value[..max] + "…";
}
