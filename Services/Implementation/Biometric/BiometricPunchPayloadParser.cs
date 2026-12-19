using System.Globalization;
using System.Text.Json;

namespace Hrms.Services.Implementation.Biometric;

public sealed class BiometricPunchRequest
{
    public string DeviceId { get; set; } = "";
    public string EmployeeCode { get; set; } = "";
    public DateTime PunchTime { get; set; }
    public string? PunchTimeRaw { get; set; }
    public string PunchType { get; set; } = "IN";
}

/// <summary>
/// Accepts HRMS standard punches and vendor rows such as
/// [{ "empId": "ATM_BS084", "checkOut": "2026-07-31 00:15:44" }].
/// </summary>
public static class BiometricPunchPayloadParser
{
    public static List<BiometricPunchRequest> ParseVendorDirectBulk(JsonElement body, string defaultDeviceCode)
    {
        return body.ValueKind switch
        {
            JsonValueKind.Array => ParseArray(body, defaultDeviceCode, vendorDirect: true),
            JsonValueKind.Object when TryGet(body, "punches", "Punches", out var punches) =>
                ParseArray(punches, defaultDeviceCode, vendorDirect: true),
            JsonValueKind.Object when HasVendorKeys(body) => ExpandVendor(body, defaultDeviceCode, vendorDirect: true),
            _ => throw new InvalidOperationException("Vendor punch payload must be a JSON array or object.")
        };
    }

    public static List<BiometricPunchRequest> ParseBulk(JsonElement body, string defaultDeviceCode)
    {
        return body.ValueKind switch
        {
            JsonValueKind.Array => ParseArray(body, defaultDeviceCode, vendorDirect: false),
            JsonValueKind.Object when TryGet(body, "punches", "Punches", out var punches) =>
                ParseArray(punches, defaultDeviceCode, vendorDirect: false),
            JsonValueKind.Object when HasVendorKeys(body) => ExpandVendor(body, defaultDeviceCode, vendorDirect: false),
            JsonValueKind.Object => [ParseStandard(body, defaultDeviceCode)],
            _ => throw new InvalidOperationException("Punch payload must be a JSON object or array.")
        };
    }

    public static BiometricPunchRequest ParseSingle(JsonElement body, string defaultDeviceCode)
    {
        var list = body.ValueKind switch
        {
            JsonValueKind.Object when HasVendorKeys(body) => ExpandVendor(body, defaultDeviceCode, vendorDirect: false),
            JsonValueKind.Object => [ParseStandard(body, defaultDeviceCode)],
            _ => throw new InvalidOperationException("Single punch payload must be a JSON object.")
        };
        if (list.Count == 0) throw new InvalidOperationException("No punch data found in the request.");
        if (list.Count > 1)
            throw new InvalidOperationException("Single punch endpoint accepts one punch only. Use POST /biometric/punches for arrays.");
        return list[0];
    }

    static List<BiometricPunchRequest> ParseArray(JsonElement array, string defaultDeviceCode, bool vendorDirect)
    {
        if (array.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Punch payload must be a JSON array.");
        var punches = new List<BiometricPunchRequest>();
        foreach (var item in array.EnumerateArray())
            punches.AddRange(ExpandVendor(item, defaultDeviceCode, vendorDirect));
        return punches;
    }

    static List<BiometricPunchRequest> ExpandVendor(JsonElement item, string defaultDeviceCode, bool vendorDirect)
    {
        if (vendorDirect && TryGet(item, "employeeId", "EmployeeId", out var pk))
        {
            var numericPk = pk.ValueKind == JsonValueKind.Number
                || (pk.ValueKind == JsonValueKind.String && long.TryParse(pk.GetString(), out _));
            if (numericPk)
                throw new InvalidOperationException("employeeId (numeric PK) is not supported. Use empId as employeeCode or biometricUserId.");
        }

        var empId = GetString(item,
            "empId", "EmpId", "employeeCode", "EmployeeCode",
            "biometricUserId", "BiometricUserId", "bioUserId", "BioUserId", "mapperId", "MapperId");
        if (string.IsNullOrWhiteSpace(empId))
            throw new InvalidOperationException("Vendor punch row requires empId, employeeCode, or biometricUserId.");
        if (long.TryParse(empId, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            throw new InvalidOperationException(
                $"Numeric value '{empId}' is an internal id. Use employeeCode (e.g. ATM-BS084) or biometricUserId (e.g. ATM_BS084).");

        var deviceCode = GetString(item, "deviceId", "DeviceId", "deviceCode", "DeviceCode") ?? defaultDeviceCode;
        var punches = new List<BiometricPunchRequest>();
        var checkIn = GetDateTimeRaw(item, "checkIn", "CheckIn");
        var checkOut = GetDateTimeRaw(item, "checkOut", "CheckOut");
        var punchTime = GetDateTimeRaw(item, "punchTime", "PunchTime");
        var punchType = GetString(item, "punchType", "PunchType");

        if (checkIn is not null)
            punches.Add(Build(deviceCode, empId, checkIn.Value.Parsed, "IN", checkIn.Value.Raw));
        if (checkOut is not null)
            punches.Add(Build(deviceCode, empId, checkOut.Value.Parsed, "OUT", checkOut.Value.Raw));
        if (punchTime is not null)
            punches.Add(Build(deviceCode, empId, punchTime.Value.Parsed, string.IsNullOrWhiteSpace(punchType) ? "IN" : punchType!, punchTime.Value.Raw));

        if (punches.Count == 0)
            throw new InvalidOperationException($"Vendor punch row for '{empId}' requires checkIn, checkOut, or punchTime.");
        return punches;
    }

    static BiometricPunchRequest ParseStandard(JsonElement body, string defaultDeviceCode)
    {
        var device = GetString(body, "deviceId", "DeviceId", "deviceCode", "DeviceCode") ?? defaultDeviceCode;
        var emp = GetString(body, "employeeCode", "EmployeeCode", "empId", "EmpId")
            ?? throw new InvalidOperationException("employeeCode is required.");
        var type = GetString(body, "punchType", "PunchType") ?? "IN";
        var time = GetDateTimeRaw(body, "punchTime", "PunchTime")
            ?? throw new InvalidOperationException("punchTime is required.");
        return Build(device, emp, time.Parsed, type, time.Raw);
    }

    static BiometricPunchRequest Build(string device, string emp, DateTime time, string type, string? raw) => new()
    {
        DeviceId = device,
        EmployeeCode = emp.Trim(),
        PunchTime = time,
        PunchTimeRaw = raw,
        PunchType = type.Equals("OUT", StringComparison.OrdinalIgnoreCase) ? "OUT" : "IN"
    };

    static bool HasVendorKeys(JsonElement item) =>
        GetString(item, "empId", "EmpId", "employeeCode", "EmployeeCode", "biometricUserId", "BiometricUserId") is not null
        && (TryGet(item, "checkIn", "CheckIn", out _)
            || TryGet(item, "checkOut", "CheckOut", out _)
            || TryGet(item, "punchTime", "PunchTime", out _));

    static string? GetString(JsonElement item, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(item, name, name, out var value) || value.ValueKind != JsonValueKind.String)
                continue;
            var text = value.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        return null;
    }

    static (DateTime Parsed, string? Raw)? GetDateTimeRaw(JsonElement item, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(item, name, name, out var value) || value.ValueKind == JsonValueKind.Null)
                continue;
            if (value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(text)) continue;
                if ((text.EndsWith('Z') || HasOffset(text))
                    && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                    return (DateTime.SpecifyKind(dto.UtcDateTime, DateTimeKind.Utc), text);
                if (DateTime.TryParseExact(text,
                        ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.fff", "yyyy-MM-dd HH:mm:ss.fff"],
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
                    return (DateTime.SpecifyKind(exact, DateTimeKind.Unspecified), text);
                if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    return (DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified), text);
            }
            else if (value.TryGetDateTime(out var dt))
            {
                return (dt.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(dt, DateTimeKind.Unspecified)
                    : DateTime.SpecifyKind(dt.ToUniversalTime(), DateTimeKind.Utc), null);
            }
        }
        return null;
    }

    static bool HasOffset(string text) =>
        text.Length >= 6 && (text[^6] == '+' || text[^6] == '-') && text[^3] == ':';

    static bool TryGet(JsonElement item, string a, string b, out JsonElement value)
    {
        if (item.TryGetProperty(a, out value)) return true;
        if (!string.Equals(a, b, StringComparison.Ordinal) && item.TryGetProperty(b, out value)) return true;
        value = default;
        return false;
    }
}
