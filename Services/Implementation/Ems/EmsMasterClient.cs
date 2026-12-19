using System.Text;
using System.Text.Json;
using Hrms.Models.Ems;
using Hrms.Options;
using Hrms.Services.Interface;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.Ems;

public sealed class EmsMasterClient(
    IHttpClientFactory httpClientFactory,
    IOptions<EmsMasterOptions> options) : IEmsMasterClient
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    readonly EmsMasterOptions _options = options.Value;

    public Task<EmsMasterTrackerSummary> GetTrackerSummaryAsync(DateOnly date, CancellationToken cancellationToken) =>
        GetJsonAsync<EmsMasterTrackerSummary>(
            $"api/v1/hrms/tracker/summary?date={FormatDate(date)}",
            cancellationToken);

    public async Task<IReadOnlyList<EmsMasterTrackerEmployeeRow>> GetTrackerEmployeesAsync(
        DateOnly date,
        string? department,
        CancellationToken cancellationToken)
    {
        var path = $"api/v1/hrms/tracker/employees?date={FormatDate(date)}";
        if (!string.IsNullOrWhiteSpace(department))
            path += $"&department={Uri.EscapeDataString(department)}";
        var rows = await GetJsonAsync<List<EmsMasterTrackerEmployeeRow>>(path, cancellationToken);
        return rows ?? [];
    }

    public Task<EmsMasterEmployeeDetailResponse> GetEmployeeDetailAsync(
        int emsEmployeeId,
        DateOnly date,
        CancellationToken cancellationToken) =>
        GetJsonAsync<EmsMasterEmployeeDetailResponse>(
            $"api/v1/hrms/tracker/employee/{emsEmployeeId}?date={FormatDate(date)}",
            cancellationToken);

    public async Task<object?> GetEmployeeScreenshotsAsync(
        int emsEmployeeId,
        DateOnly date,
        int? hour,
        bool allDay,
        CancellationToken cancellationToken)
    {
        var path = allDay || hour is null
            ? $"api/v1/hrms/tracker/employee/{emsEmployeeId}/screenshots?date={FormatDate(date)}&allDay=true"
            : $"api/v1/hrms/tracker/employee/{emsEmployeeId}/screenshots?hour={hour.Value}&date={FormatDate(date)}";
        return await GetJsonAsync<JsonElement>(path, cancellationToken);
    }

    public async Task<(byte[] Bytes, string ContentType)> GetScreenshotImageAsync(
        Guid screenshotId,
        int emsEmployeeId,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            HttpMethod.Get,
            $"api/v1/hrms/tracker/screenshot/image?id={screenshotId}&employeeId={emsEmployeeId}",
            content: null,
            cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return (bytes, contentType);
    }

    public Task<object?> GetEmployeeApplicationsAsync(int emsEmployeeId, DateOnly date, CancellationToken cancellationToken) =>
        GetJsonElementAsync($"api/v1/hrms/tracker/employee/{emsEmployeeId}/applications?date={FormatDate(date)}", cancellationToken);

    public Task<object?> GetEmployeeUrlsAsync(int emsEmployeeId, DateOnly date, CancellationToken cancellationToken) =>
        GetJsonElementAsync($"api/v1/hrms/tracker/employee/{emsEmployeeId}/urls?date={FormatDate(date)}", cancellationToken);

    public Task<EmsMasterFleetHealthResponse> GetFleetHealthAsync(CancellationToken cancellationToken) =>
        GetJsonAsync<EmsMasterFleetHealthResponse>("api/v1/admin/fleet/health", cancellationToken);

    public async Task<EmsMasterReportPayload> GetReportAsync(
        string reportName,
        IReadOnlyDictionary<string, string?> query,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.Append("api/v1/hrms/reports/").Append(Uri.EscapeDataString(reportName.Trim()));
        var first = true;
        foreach (var pair in query)
        {
            if (string.IsNullOrWhiteSpace(pair.Value))
                continue;
            builder.Append(first ? '?' : '&');
            first = false;
            builder.Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(pair.Value));
        }

        using var response = await SendAsync(HttpMethod.Get, builder.ToString(), content: null, cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/json";
        var fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        return new EmsMasterReportPayload(bytes, contentType, fileName);
    }

    public async Task<EmsMasterEnrollmentTicketResponse> MintEnrollmentTicketAsync(
        string empCode,
        string fullName,
        string? department,
        string? designation,
        string? location,
        int ttlMinutes,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            empCode,
            fullName,
            department,
            designation,
            location,
            ttlMinutes,
        };
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await SendAsync(
            HttpMethod.Post,
            "api/v1/admin/enrollment-tickets",
            content,
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<EmsMasterEnrollmentTicketResponse>(body, JsonOptions)
            ?? throw new EmsMasterHttpException((int)response.StatusCode, "EMS Master returned an empty enrollment ticket payload.");
    }

    public async Task RevokeDeviceAsync(int deviceId, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            HttpMethod.Post,
            $"api/v1/admin/devices/{deviceId}/revoke",
            content: null,
            cancellationToken);
        _ = await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<EmsMasterHealthProbeDto> GetHealthAsync(CancellationToken cancellationToken)
    {
        var checkedAt = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
            return new EmsMasterHealthProbeDto(false, null, "EmsMaster:BaseUrl is not configured.", null, checkedAt);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var client = httpClientFactory.CreateClient("EmsMaster");
            using var response = await client.GetAsync("health", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            sw.Stop();
            return response.IsSuccessStatusCode
                ? new EmsMasterHealthProbeDto(
                    true,
                    response.StatusCode.ToString(),
                    body.Length > 200 ? body[..200] : body,
                    sw.ElapsedMilliseconds,
                    checkedAt)
                : new EmsMasterHealthProbeDto(
                    false,
                    response.StatusCode.ToString(),
                    body,
                    sw.ElapsedMilliseconds,
                    checkedAt);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new EmsMasterHealthProbeDto(false, null, ex.Message, sw.ElapsedMilliseconds, checkedAt);
        }
    }

    async Task<object?> GetJsonElementAsync(string path, CancellationToken cancellationToken) =>
        await GetJsonAsync<JsonElement>(path, cancellationToken);

    async Task<T> GetJsonAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Get, path, content: null, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var value = JsonSerializer.Deserialize<T>(json, JsonOptions);
        if (value is null)
            throw new EmsMasterHttpException((int)response.StatusCode, "EMS Master returned an empty JSON payload.");
        return value;
    }

    async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string relativePath,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("EmsMaster");
        var request = new HttpRequestMessage(method, relativePath) { Content = content };
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new EmsMasterHttpException(
                503,
                $"EMS Master is unreachable ({_options.BaseUrl}): {ex.Message}");
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmsMasterHttpException(
                504,
                $"EMS Master request timed out ({_options.BaseUrl}): {ex.Message}");
        }

        if (response.IsSuccessStatusCode)
            return response;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var statusCode = (int)response.StatusCode;
        var reason = response.ReasonPhrase;
        response.Dispose();
        throw new EmsMasterHttpException(
            statusCode,
            $"EMS Master request failed ({statusCode} {reason}): {body}");
    }

    static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd");
}