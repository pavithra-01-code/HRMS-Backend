#nullable enable
using System.Text.Json;
using System.Text.Json.Serialization;
using Hrms.Models.Common;

namespace Hrms.Models.Time;

public sealed class AttendanceRequestPolicyListFilter : PagedRequest
{
    public string? RequestType { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
}

public sealed record AttendanceRequestPolicyRowDto(
    Guid Id,
    string RequestType,
    string Code,
    string Name,
    string? Description,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsDefault,
    bool IsActive,
    string AppliesToLabel,
    int AssignmentCount);

public sealed record AttendanceRequestPolicyAssignmentDto(
    Guid Id,
    string TargetType,
    string TargetLabel,
    int Priority);

public sealed record AttendanceRequestPolicyDetailDto(
    Guid Id,
    string RequestType,
    string Code,
    string Name,
    string? Description,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsDefault,
    bool IsActive,
    JsonElement Rules,
    JsonElement Reminder,
    JsonElement Approval,
    IReadOnlyList<AttendanceRequestPolicyAssignmentDto> Assignments);

public sealed class SaveAttendanceRequestPolicyDto
{
    public string RequestType { get; set; } = "Regularization";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public JsonElement? Rules { get; set; }
    public JsonElement? Reminder { get; set; }
    public JsonElement? Approval { get; set; }
}

public sealed class SaveAttendanceRequestPolicyAssignmentDto
{
    public string TargetType { get; set; } = "Company";
    public string? TargetKey { get; set; }
}

public sealed record EffectiveAttendanceRequestPolicyDto(
    Guid? PolicyId,
    string RequestType,
    string PolicyCode,
    string PolicyName,
    bool IsActive,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    JsonElement Rules,
    JsonElement Reminder,
    JsonElement Approval,
    string? ApplicationDeadline,
    string? GuidanceMessage);

public static class AttendanceRequestPolicyJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public static JsonElement Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return JsonDocument.Parse("{}").RootElement.Clone();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    public static string Serialize(JsonElement? element) =>
        element is null || element.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? "{}"
            : element.Value.GetRawText();
}
