#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public static class GlobalOnboardingRuntimeHelpers
{
    public static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static string HashToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim())));

    public static GobStructuredStageConfigDto ParseStageConfig(string countryCode, GobCandidateAssignmentStage stage)
    {
        if (!string.IsNullOrWhiteSpace(stage.StageSnapshotJson) && stage.StageSnapshotJson.Trim() != "{}")
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(stage.StageSnapshotJson, JsonOpts);
                if (parsed is not null)
                    return parsed;
            }
            catch (JsonException) { }
        }
        return GlobalOnboardingStarterData.BuildStarterStageConfig(countryCode, stage.StageCode);
    }

    public static GobStageCapabilityRuntimeState ParseCapabilityState(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "{}")
            return new GobStageCapabilityRuntimeState();
        try
        {
            return JsonSerializer.Deserialize<GobStageCapabilityRuntimeState>(json, JsonOpts)
                ?? new GobStageCapabilityRuntimeState();
        }
        catch (JsonException)
        {
            return new GobStageCapabilityRuntimeState();
        }
    }

    public static JsonElement ParseFormData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return JsonSerializer.SerializeToElement(new Dictionary<string, object>());
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object>());
        }
    }

    /// <summary>
    /// Prefills target form data from a source stage (typically Candidate Registration).
    /// - Repeatable section arrays are copied by section key (family, education, …).
    /// - Scalar fields with AutofillFrom* copy by field code when empty.
    /// Existing non-empty target values are never overwritten.
    /// </summary>
    public static JsonElement MergeAutofillFormData(
        JsonElement targetForm,
        JsonElement sourceForm,
        IReadOnlyList<GobFormFieldDto>? targetFields,
        IReadOnlyList<GobFormSectionConfigDto>? targetSections = null)
    {
        var merged = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

        if (targetForm.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in targetForm.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();
        }

        if (sourceForm.ValueKind != JsonValueKind.Object)
            return JsonSerializer.SerializeToElement(merged);

        static bool IsEmpty(JsonElement el) =>
            el.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            || (el.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(el.GetString()))
            || (el.ValueKind == JsonValueKind.Array && el.GetArrayLength() == 0);

        // Copy repeatable arrays by section key when target is empty.
        var repeatableKeys = (targetSections ?? [])
            .Where(s => s.Repeatable && s.Enabled)
            .Select(s => s.Key)
            .Concat(["family", "education", "education_records", "work_experience", "employment_records", "references", "emergency_contacts", "skills"])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var key in repeatableKeys)
        {
            if (merged.TryGetValue(key, out var existing) && !IsEmpty(existing))
                continue;
            if (TryGetPropIgnoreCase(sourceForm, key, out var srcArr) && srcArr.ValueKind == JsonValueKind.Array && srcArr.GetArrayLength() > 0)
                merged[key] = srcArr.Clone();
        }

        // Normalize education / experience aliases so Induction sections can bind.
        if (!merged.ContainsKey("education") && merged.TryGetValue("education_records", out var eduAlias))
            merged["education"] = eduAlias.Clone();
        if (!merged.ContainsKey("work_experience") && merged.TryGetValue("employment_records", out var expAlias))
            merged["work_experience"] = expAlias.Clone();

        // Scalar autofill from field metadata.
        foreach (var field in targetFields ?? [])
        {
            if (string.IsNullOrWhiteSpace(field.AutofillFromStageCode) && string.IsNullOrWhiteSpace(field.AutofillFromFieldCode))
                continue;

            // Skip template fields that belong to repeatable sections (data lives in arrays).
            var sectionIsRepeatable = (targetSections ?? []).Any(s =>
                s.Repeatable && s.Title.Equals(field.Section, StringComparison.OrdinalIgnoreCase));
            if (sectionIsRepeatable)
                continue;

            if (merged.TryGetValue(field.Code, out var cur) && !IsEmpty(cur))
                continue;

            var sourceCode = string.IsNullOrWhiteSpace(field.AutofillFromFieldCode) ? field.Code : field.AutofillFromFieldCode!;
            if (TryGetPropIgnoreCase(sourceForm, sourceCode, out var srcVal) && !IsEmpty(srcVal))
                merged[field.Code] = srcVal.Clone();
        }

        // Derived Induction helpers from Registration family / emergency.
        if (!merged.TryGetValue("FATHER_NAME", out var father) || IsEmpty(father))
        {
            var fatherName = FindFamilyMemberName(sourceForm, "Father")
                ?? FindFamilyMemberName(sourceForm, "Husband");
            if (!string.IsNullOrWhiteSpace(fatherName))
                merged["FATHER_NAME"] = JsonSerializer.SerializeToElement(fatherName);
        }

        if (!merged.TryGetValue("EMERGENCY_CONTACT_NAME", out var emgName) || IsEmpty(emgName))
        {
            var (n, p) = FindEmergencyContact(sourceForm);
            if (!string.IsNullOrWhiteSpace(n))
                merged["EMERGENCY_CONTACT_NAME"] = JsonSerializer.SerializeToElement(n);
            if (!string.IsNullOrWhiteSpace(p)
                && (!merged.TryGetValue("EMERGENCY_CONTACT_PHONE", out var emgPhone) || IsEmpty(emgPhone)))
                merged["EMERGENCY_CONTACT_PHONE"] = JsonSerializer.SerializeToElement(p);
        }

        // Identity numbers often live on IDENTITY_DOCUMENTS; also accept Registration keys.
        foreach (var idCode in new[] { "PAN_NUMBER", "AADHAAR_NUMBER", "PASSPORT_NUMBER", "UAN_NUMBER", "BANK_ACCOUNT_NUMBER", "IFSC_CODE" })
        {
            if (merged.TryGetValue(idCode, out var existingId) && !IsEmpty(existingId))
                continue;
            if (TryGetPropIgnoreCase(sourceForm, idCode, out var srcId) && !IsEmpty(srcId))
                merged[idCode] = srcId.Clone();
        }

        return JsonSerializer.SerializeToElement(merged);
    }

    private static bool TryGetPropIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string? FindFamilyMemberName(JsonElement sourceForm, string relationship)
    {
        foreach (var key in new[] { "family", "family_members" })
        {
            if (!TryGetPropIgnoreCase(sourceForm, key, out var arr) || arr.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var row in arr.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object) continue;
                var rel = TryReadStringProperty(row, "RELATIONSHIP") ?? TryReadStringProperty(row, "FAMILY_RELATIONSHIP");
                if (rel is not null && rel.Equals(relationship, StringComparison.OrdinalIgnoreCase))
                    return TryReadStringProperty(row, "DEPENDENT_NAME") ?? TryReadStringProperty(row, "NAME");
            }
        }
        return null;
    }

    private static (string? Name, string? Phone) FindEmergencyContact(JsonElement sourceForm)
    {
        if (TryGetPropIgnoreCase(sourceForm, "emergency_contacts", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in arr.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object) continue;
                var name = TryReadStringProperty(row, "DEPENDENT_NAME")
                    ?? TryReadStringProperty(row, "NAME")
                    ?? TryReadStringProperty(row, "CONTACT_NAME");
                var phone = TryReadStringProperty(row, "CONTACT_PHONE")
                    ?? TryReadStringProperty(row, "PHONE");
                if (!string.IsNullOrWhiteSpace(name) || !string.IsNullOrWhiteSpace(phone))
                    return (name, phone);
            }
        }

        // Fall back to family member flagged as emergency contact.
        if (TryGetPropIgnoreCase(sourceForm, "family", out var fam) && fam.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in fam.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object) continue;
                if (!TryReadBoolProperty(row, "USE_AS_EMERGENCY_CONTACT")) continue;
                return (
                    TryReadStringProperty(row, "DEPENDENT_NAME"),
                    TryReadStringProperty(row, "CONTACT_PHONE"));
            }
        }

        return (null, null);
    }

    public static IReadOnlyList<GobFormSectionConfigDto> ResolveFormSections(GobStructuredStageConfigDto cfg)
    {
        if (cfg.FormSectionConfigs is { Count: > 0 } rich)
            return rich.Where(s => s.Enabled).OrderBy(s => s.SortOrder).ToList();

        var titles = (cfg.FormSections is { Count: > 0 } sList
            ? sList
            : (cfg.FormFields ?? []).Select(f => f.Section).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

        if (titles.Count == 0)
            titles = ["General"];

        return titles.Select((t, i) => new GobFormSectionConfigDto(
            Id: $"sec-{i + 1}",
            Key: t.ToLowerInvariant().Replace(' ', '_'),
            Title: t,
            Description: null,
            Repeatable: false,
            MinItems: 0,
            MaxItems: 1,
            Enabled: true,
            ConditionSummary: null,
            SortOrder: i + 1)).ToList();
    }

    /// <summary>
    /// HR Confirmation / allotted emp-code fields belong on Convert to employee, never the candidate portal.
    /// </summary>
    public static bool IsHrOnlyFormSection(GobFormSectionConfigDto section)
    {
        var key = section.Key ?? string.Empty;
        var title = section.Title ?? string.Empty;
        return key.Equals("hr_confirmation", StringComparison.OrdinalIgnoreCase)
            || title.Contains("HR Confirmation", StringComparison.OrdinalIgnoreCase)
            || title.Contains("(Internal)", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCandidatePortalFormField(GobFormFieldDto field)
    {
        if (!field.Enabled)
            return false;

        var code = field.Code ?? string.Empty;
        // Convert-to-employee / HR allotment fields — never show on candidate Induction.
        if (code.Equals("HR_CONFIRMED_JOINING_DATE", StringComparison.OrdinalIgnoreCase)
            || code.Equals("HR_ALLOTTED_EMPLOYEE_CODE", StringComparison.OrdinalIgnoreCase)
            || code.Equals("HR_DOCUMENTS_RECEIVED_NOTES", StringComparison.OrdinalIgnoreCase)
            || code.Equals("EMPLOYEE_CODE", StringComparison.OrdinalIgnoreCase))
            return false;

        var section = field.Section ?? string.Empty;
        return !section.Contains("HR Confirmation", StringComparison.OrdinalIgnoreCase)
            && !section.Contains("(Internal)", StringComparison.OrdinalIgnoreCase);
    }

    public static (IReadOnlyList<GobFormSectionConfigDto> Sections, IReadOnlyList<GobFormFieldDto> Fields)
        FilterFormForCandidatePortal(GobStructuredStageConfigDto cfg)
    {
        var fields = (cfg.FormFields ?? [])
            .Where(IsCandidatePortalFormField)
            .OrderBy(f => f.SortOrder)
            .ToList();

        var fieldSections = fields
            .Select(f => f.Section)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var sections = ResolveFormSections(cfg)
            .Where(s => !IsHrOnlyFormSection(s) && fieldSections.Contains(s.Title))
            .ToList();

        return (sections, fields);
    }

    private static readonly HashSet<string> HrOnlyFormDataKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "HR_CONFIRMED_JOINING_DATE",
        "HR_ALLOTTED_EMPLOYEE_CODE",
        "HR_DOCUMENTS_RECEIVED_NOTES",
        "EMPLOYEE_CODE",
    };

    public static JsonElement StripHrOnlyFormDataKeys(JsonElement formData)
    {
        if (formData.ValueKind != JsonValueKind.Object)
            return formData;

        var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in formData.EnumerateObject())
        {
            if (HrOnlyFormDataKeys.Contains(prop.Name))
                continue;
            dict[prop.Name] = prop.Value.Clone();
        }

        return JsonSerializer.SerializeToElement(dict, JsonOpts);
    }

    /// <summary>
    /// Strips correct option indices & explanations from Quiz capability before sending to Candidate Portal.
    /// </summary>
    public static GobStageCapabilitiesConfigDto SanitizeCapabilitiesForCandidate(GobStageCapabilitiesConfigDto? caps)
    {
        if (caps is null) return new GobStageCapabilitiesConfigDto();

        GobQuizCapabilityDto? sanitizedQuiz = caps.Quiz is null
            ? null
            : caps.Quiz with
            {
                Questions = (caps.Quiz.Questions ?? [])
                    .Select(q => q with { CorrectOptionIndex = -1, Explanation = null })
                    .ToList(),
            };

        GobTasksCapabilityDto? sanitizedTasks = caps.Tasks is null
            ? null
            : caps.Tasks with
            {
                Tasks = (caps.Tasks.Tasks ?? []).Where(t => t.CandidateVisible).OrderBy(t => t.SortOrder).ToList(),
            };

        return caps with
        {
            Quiz = sanitizedQuiz,
            Tasks = sanitizedTasks,
        };
    }

    public static int CountEnabledCapabilities(GobStageCapabilitiesConfigDto? caps, bool candidateOnly)
    {
        if (caps is null) return 0;
        int n = 0;
        if (caps.Policies?.Enabled == true) n++;
        if (caps.Videos?.Enabled == true) n++;
        if (caps.Quiz?.Enabled == true) n++;
        if (caps.Acknowledgement?.Enabled == true) n++;
        if (caps.ESign?.Enabled == true) n++;
        if (caps.Photo?.Enabled == true) n++;
        if (caps.Verification?.Enabled == true && (!candidateOnly || caps.Verification.RequireCandidateConsent)) n++;
        if (caps.Tasks?.Enabled == true && (!candidateOnly || (caps.Tasks.Tasks ?? []).Any(t => t.CandidateVisible))) n++;
        if (caps.Integration?.Enabled == true && !candidateOnly) n++;
        if (caps.CustomActivity?.Enabled == true) n++;
        return n;
    }

    public static readonly HashSet<string> SupportedActivityTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "FORM",
        "DOCUMENT",
        "POLICY",
        "VIDEO",
        "QUIZ",
        "PHOTO",
        "ESIGN",
        "ACKNOWLEDGEMENT",
        "VERIFICATION_CONSENT",
        "TASK",
        "INTEGRATION",
        "CUSTOM_ACTIVITY",
        "FINAL_REVIEW",
    };

    /// <summary>
    /// Compatibility adapter & resolver: returns persisted Stage-to-Activity mappings if present,
    /// or non-destructively synthesizes ordered activity mappings from existing capabilities/forms/documents.
    /// </summary>
    public static IReadOnlyList<GobStageActivityMappingDto> ResolveStageActivities(
        string stageCode,
        string stageType,
        GobStructuredStageConfigDto cfg,
        bool candidateOnly = false)
    {
        List<GobStageActivityMappingDto> resolved;
        if (cfg.Activities is { Count: > 0 } explicitList)
        {
            resolved = explicitList
                .Where(a => a.Enabled)
                .OrderBy(a => a.SortOrder)
                .ToList();
        }
        else
        {
            resolved = [];
            int order = 1;
            var code = (stageCode ?? string.Empty).ToUpperInvariant();
            var type = (stageType ?? string.Empty).ToLowerInvariant();
            var caps = cfg.Capabilities;

            bool hasForms = (cfg.FormFields ?? []).Any(f => f.Enabled);
            bool hasDocs = (cfg.Documents ?? []).Count > 0;
            bool isFinal = code.Contains("FINAL") || type == "review";

            if (hasForms)
            {
                bool anyCandidateField = (cfg.FormFields ?? []).Any(f => f.Enabled && f.CandidateEditable);
                var formVisibility = code.Contains("PAYROLL") || !anyCandidateField ? "InternalHR" : "Candidate";
                resolved.Add(new GobStageActivityMappingDto(
                    "act-form", "FORM", "FORM", "Dynamic Form", true, true, true, order++, formVisibility));
            }
            if (hasDocs)
            {
                bool anyCandidateDoc = (cfg.Documents ?? []).Any(d => d.Enabled && d.CandidateUpload);
                var docVisibility = anyCandidateDoc ? "Candidate" : "InternalHR";
                resolved.Add(new GobStageActivityMappingDto(
                    "act-document", "DOCUMENT", "DOCUMENT", "Document Collection", true,
                    (cfg.Documents ?? []).Any(d => d.Enabled && d.Mandatory),
                    code.Contains("IDENTITY") || type.Contains("document"), order++, docVisibility));
            }
            if (caps?.Policies is { Enabled: true } pol)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-policy", "POLICY", "POLICY", "Policy Reading & Acknowledgement", true, pol.Required,
                    code.Contains("INDUCTION") || code == "POLICIES", pol.Order > 0 ? pol.Order : order++, "Candidate"));
            }
            if (caps?.Videos is { Enabled: true } vid)
            {
                var deps = vid.RequirePoliciesFirst && caps.Policies?.Enabled == true ? new[] { "POLICY" } : null;
                resolved.Add(new GobStageActivityMappingDto(
                    "act-video", "VIDEO", "VIDEO", "Video Learning", true, vid.Required,
                    code.Contains("INDUCTION") || code == "VIDEOS", vid.Order > 0 ? vid.Order : order++, "Candidate", deps));
            }
            if (caps?.Quiz is { Enabled: true } qz)
            {
                var deps = new List<string>();
                if (qz.RequirePoliciesFirst && caps.Policies?.Enabled == true) deps.Add("POLICY");
                if (qz.RequireVideosFirst && caps.Videos?.Enabled == true) deps.Add("VIDEO");
                resolved.Add(new GobStageActivityMappingDto(
                    "act-quiz", "QUIZ", "QUIZ", string.IsNullOrWhiteSpace(qz.Title) ? "Quiz / Assessment" : qz.Title,
                    true, qz.Required, code.Contains("INDUCTION") || code == "QUIZ", qz.Order > 0 ? qz.Order : order++, "Candidate",
                    deps.Count > 0 ? deps : null));
            }
            if (caps?.Photo is { Enabled: true } ph)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-photo", "PHOTO", "PHOTO", "Photo Capture / Upload", true, ph.Required,
                    code.Contains("PHOTO"), ph.Order > 0 ? ph.Order : order++, "Candidate"));
            }
            if (caps?.ESign is { Enabled: true } es)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-esign", "ESIGN", "ESIGN", string.IsNullOrWhiteSpace(es.DocumentTitle) ? "Electronic Signature" : es.DocumentTitle,
                    true, es.Required, code.Contains("ESIGN") || code.Contains("OFFER"), es.Order > 0 ? es.Order : order++, "Candidate"));
            }
            if (caps?.Acknowledgement is { Enabled: true } ack)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-ack", "ACKNOWLEDGEMENT", "ACKNOWLEDGEMENT",
                    string.IsNullOrWhiteSpace(ack.Title) ? "Candidate Acknowledgement" : ack.Title,
                    true, ack.Required, isFinal, ack.Order > 0 ? ack.Order : order++, "Candidate"));
            }
            if (caps?.Verification is { Enabled: true } ver)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-verification", "VERIFICATION_CONSENT", "VERIFICATION_CONSENT", "Verification Consent",
                    true, ver.Required, code.Contains("BGV") || code.Contains("COMPLIANCE") || code.Contains("CREDIT"),
                    ver.Order > 0 ? ver.Order : order++, ver.RequireCandidateConsent ? "Both" : "InternalHR"));
            }
            if (caps?.Tasks is { Enabled: true } tsk)
            {
                bool anyCandTask = (tsk.Tasks ?? []).Any(t => t.CandidateVisible);
                resolved.Add(new GobStageActivityMappingDto(
                    "act-tasks", "TASK", "TASK", "Task Checklist", true, tsk.Required, false,
                    tsk.Order > 0 ? tsk.Order : order++, anyCandTask ? "Both" : "InternalHR"));
            }
            if (caps?.Integration is { Enabled: true } integ)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-integration", "INTEGRATION", "INTEGRATION", "System Integration", true, integ.Required, false,
                    integ.Order > 0 ? integ.Order : order++, "InternalHR"));
            }
            if (caps?.CustomActivity is { Enabled: true } cust)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-custom", "CUSTOM_ACTIVITY", "CUSTOM_ACTIVITY",
                    string.IsNullOrWhiteSpace(cust.Title) ? "Custom Activity" : cust.Title,
                    true, cust.Required, false, cust.Order > 0 ? cust.Order : order++, "Candidate"));
            }
            if (isFinal)
            {
                resolved.Add(new GobStageActivityMappingDto(
                    "act-final-review", "FINAL_REVIEW", "FINAL_REVIEW", "Final Review & Submission",
                    true, true, true, 1, "Candidate"));
            }

            resolved = resolved.OrderBy(a => a.SortOrder).ToList();
        }

        if (candidateOnly)
        {
            resolved = resolved
                .Where(a => !a.Visibility.Equals("InternalHR", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return resolved;
    }

    /// <summary>
    /// Validates explicit stage activity mappings for unsupported types, missing prerequisites, and circular dependencies.
    /// </summary>
    public static List<GobValidationIssueDto> ValidateStageActivities(
        GobStructuredStageConfigDto cfg,
        Guid stageId,
        string stageName)
    {
        var issues = new List<GobValidationIssueDto>();
        if (cfg.Activities is null || cfg.Activities.Count == 0)
            return issues;

        var byCode = new Dictionary<string, GobStageActivityMappingDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var act in cfg.Activities)
        {
            if (!SupportedActivityTypes.Contains(act.ActivityType))
            {
                issues.Add(new GobValidationIssueDto(
                    "ACT_UNSUPPORTED_TYPE", "Error",
                    $"Activity '{act.DisplayName}' uses unsupported type '{act.ActivityType}' on stage '{stageName}'.",
                    stageId, stageName));
            }
            if (!string.IsNullOrWhiteSpace(act.ActivityCode))
                byCode[act.ActivityCode] = act;
        }

        // Validate missing prerequisites & dependency cycles among enabled activities
        var graph = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var act in cfg.Activities.Where(a => a.Enabled))
        {
            var deps = new List<string>();
            foreach (var depCode in act.DependsOnActivityCodes ?? [])
            {
                if (!byCode.TryGetValue(depCode, out var target))
                {
                    issues.Add(new GobValidationIssueDto(
                        "ACT_MISSING_PREREQUISITE", "Error",
                        $"Activity '{act.DisplayName}' on '{stageName}' references missing prerequisite '{depCode}'.",
                        stageId, stageName));
                    continue;
                }
                // Disabled prerequisites are automatically bypassed at runtime; only link enabled edges
                if (target.Enabled)
                    deps.Add(depCode);
            }
            graph[act.ActivityCode] = deps;
        }

        // DFS cycle detection across enabled activities
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool HasCycle(string node)
        {
            if (visited.Contains(node)) return false;
            if (!visiting.Add(node)) return true;
            if (graph.TryGetValue(node, out var nexts))
            {
                foreach (var n in nexts)
                {
                    if (HasCycle(n)) return true;
                }
            }
            visiting.Remove(node);
            visited.Add(node);
            return false;
        }

        foreach (var code in graph.Keys)
        {
            if (HasCycle(code))
            {
                issues.Add(new GobValidationIssueDto(
                    "ACT_CIRCULAR_DEPENDENCY", "Error",
                    $"Circular activity dependency detected inside stage '{stageName}'.",
                    stageId, stageName));
                break;
            }
        }

        return issues;
    }

    /// <summary>
    /// Computes authoritative backend prerequisite gates (honoring both explicit Activities[] dependencies and legacy capability flags).
    /// Disabled prerequisites are automatically bypassed so stages never dead-lock.
    /// </summary>
    public static GobPortalPrerequisiteGateDto EvaluateCapabilityGates(
        GobStructuredStageConfigDto cfg,
        GobStageCapabilityRuntimeState state,
        IReadOnlyList<GobCandidateQuizAttempt> quizAttempts)
    {
        var caps = cfg.Capabilities;

        // 1. Compute completion status for each capability independently
        bool policiesComplete = true;
        if (caps?.Policies is { Enabled: true } polCap)
        {
            var mandatoryPolicies = (polCap.Policies ?? []).Where(p => p.Mandatory).ToList();
            foreach (var p in mandatoryPolicies)
            {
                var st = state.Policies.FirstOrDefault(x => x.PolicyId.Equals(p.Id, StringComparison.OrdinalIgnoreCase));
                if (st is null || !st.Acknowledged || (p.RequireFullRead && !st.ReadCompleted))
                {
                    policiesComplete = false;
                    break;
                }
            }
        }

        bool videosComplete = true;
        if (caps?.Videos is { Enabled: true } vidCap)
        {
            var mandatoryVideos = (vidCap.Videos ?? []).Where(v => v.Mandatory).ToList();
            foreach (var v in mandatoryVideos)
            {
                var st = state.Videos.FirstOrDefault(x => x.VideoId.Equals(v.Id, StringComparison.OrdinalIgnoreCase));
                if (st is null || !st.Completed || st.WatchPercent < v.MinWatchPercent)
                {
                    videosComplete = false;
                    break;
                }
            }
        }

        bool quizComplete = caps?.Quiz is not { Enabled: true }
            || state.QuizOverride?.HrApprovedOverride == true
            || quizAttempts.Any(a => a.Passed || a.IsHrOverride);
        bool ackComplete = caps?.Acknowledgement is not { Enabled: true } || state.Acknowledgement?.Acknowledged == true;
        bool esignComplete = caps?.ESign is not { Enabled: true } || state.ESign?.Signed == true;
        bool photoComplete = caps?.Photo is not { Enabled: true } || state.Photo?.Uploaded == true;
        bool verConsentComplete = caps?.Verification is not { Enabled: true, RequireCandidateConsent: true } || state.Verification?.ConsentGiven == true;
        bool customComplete = caps?.CustomActivity is not { Enabled: true, RequireConfirmation: true } || state.CustomActivity?.Confirmed == true;

        bool IsTypeComplete(string activityType) => activityType.ToUpperInvariant() switch
        {
            "POLICY" => policiesComplete,
            "VIDEO" => videosComplete,
            "QUIZ" => quizComplete,
            "ACKNOWLEDGEMENT" => ackComplete,
            "ESIGN" => esignComplete,
            "PHOTO" => photoComplete,
            "VERIFICATION_CONSENT" => verConsentComplete,
            "CUSTOM_ACTIVITY" => customComplete,
            _ => true,
        };

        bool IsTypeEnabled(string activityType) => activityType.ToUpperInvariant() switch
        {
            "POLICY" => caps?.Policies?.Enabled == true,
            "VIDEO" => caps?.Videos?.Enabled == true,
            "QUIZ" => caps?.Quiz?.Enabled == true,
            "ACKNOWLEDGEMENT" => caps?.Acknowledgement?.Enabled == true,
            "ESIGN" => caps?.ESign?.Enabled == true,
            "PHOTO" => caps?.Photo?.Enabled == true,
            "VERIFICATION_CONSENT" => caps?.Verification?.Enabled == true,
            "TASK" => caps?.Tasks?.Enabled == true,
            "CUSTOM_ACTIVITY" => caps?.CustomActivity?.Enabled == true,
            _ => true,
        };

        // 2. Build dynamic ActivityGates if explicit Activities[] are present
        var activityGates = new Dictionary<string, GobActivityGateDto>(StringComparer.OrdinalIgnoreCase);
        bool hasExplicitActivities = cfg.Activities is { Count: > 0 };
        if (hasExplicitActivities)
        {
            var enabledByCode = cfg.Activities!
                .Where(a => a.Enabled && IsTypeEnabled(a.ActivityType) && !string.IsNullOrWhiteSpace(a.ActivityCode))
                .GroupBy(a => a.ActivityCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var act in enabledByCode.Values)
            {
                bool unlocked = true;
                string? lockReason = null;
                foreach (var depCode in act.DependsOnActivityCodes ?? [])
                {
                    // Skip disabled prerequisites automatically!
                    if (!enabledByCode.TryGetValue(depCode, out var depAct))
                        continue;
                    if (!IsTypeComplete(depAct.ActivityType))
                    {
                        unlocked = false;
                        lockReason = $"Complete '{depAct.DisplayName}' before starting '{act.DisplayName}'.";
                        break;
                    }
                }
                activityGates[act.ActivityType] = new GobActivityGateDto(
                    act.ActivityCode,
                    act.ActivityType,
                    unlocked,
                    lockReason,
                    IsTypeComplete(act.ActivityType));
            }
        }

        // 3. Resolve Videos & Quiz unlock state (honor explicit Activities[] gates if configured, else legacy flags)
        bool videosUnlocked = true;
        string? videosLockReason = null;
        if (activityGates.TryGetValue("VIDEO", out var vidGate))
        {
            videosUnlocked = vidGate.Unlocked;
            videosLockReason = vidGate.LockReason;
        }
        else if (!hasExplicitActivities && caps?.Videos is { Enabled: true, RequirePoliciesFirst: true } && caps.Policies?.Enabled == true && !policiesComplete)
        {
            videosUnlocked = false;
            videosLockReason = "Read and acknowledge all mandatory policies before watching orientation videos.";
        }

        bool quizUnlocked = true;
        string? quizLockReason = null;
        if (activityGates.TryGetValue("QUIZ", out var quizGate))
        {
            quizUnlocked = quizGate.Unlocked;
            quizLockReason = quizGate.LockReason;
        }
        else if (!hasExplicitActivities && caps?.Quiz is { Enabled: true } quizCap)
        {
            if (quizCap.RequirePoliciesFirst && caps.Policies?.Enabled == true && !policiesComplete)
            {
                quizUnlocked = false;
                quizLockReason = "Complete and acknowledge all mandatory policies before attempting the assessment.";
            }
            else if (quizCap.RequireVideosFirst && caps.Videos?.Enabled == true && !videosComplete)
            {
                quizUnlocked = false;
                quizLockReason = "Watch all mandatory orientation videos to the required threshold before attempting the assessment.";
            }
        }

        return new GobPortalPrerequisiteGateDto(
            PoliciesComplete: policiesComplete,
            VideosUnlocked: videosUnlocked,
            VideosLockReason: videosLockReason,
            VideosComplete: videosComplete,
            QuizUnlocked: quizUnlocked,
            QuizLockReason: quizLockReason,
            QuizComplete: quizComplete,
            AcknowledgementComplete: ackComplete,
            ESignComplete: esignComplete,
            PhotoComplete: photoComplete,
            ActivityGates: activityGates.Count > 0 ? activityGates : null);
    }

    /// <summary>
    /// Validates all mandatory fields, mandatory documents, and mandatory enabled capabilities on stage submission.
    /// </summary>
    public static List<string> ValidateCandidateStageSubmission(
        GobStructuredStageConfigDto cfg,
        JsonElement formData,
        GobStageCapabilityRuntimeState capState,
        IReadOnlyList<GobCandidateDocumentSubmission> uploadedDocs,
        IReadOnlyList<GobCandidateQuizAttempt> quizAttempts)
    {
        var errors = new List<string>();
        var sections = ResolveFormSections(cfg);
        var repeatableSectionTitles = sections.Where(s => s.Repeatable).Select(s => s.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 1. Validate required form fields, regex/length/numeric constraints (non-repeatable + repeatable sections)
        var allEnabledFields = (cfg.FormFields ?? []).Where(f => f.Enabled && !f.ReadOnly).ToList();
        var enabledFields = allEnabledFields.Where(f => f.Required).ToList();
        var isFresher = TryReadBoolProperty(formData, "IS_FRESHER");

        foreach (var field in allEnabledFields)
        {
            if (repeatableSectionTitles.Contains(field.Section))
                continue; // validated below against repeatable entries

            bool hasVal = HasNonEmptyProperty(formData, field.Code);
            if (field.Required && !hasVal)
            {
                errors.Add($"Required field '{field.Label}' is missing.");
                continue;
            }
            if (hasVal)
            {
                ValidateFieldConstraints(field, TryReadStringProperty(formData, field.Code), field.Label, errors);
            }
        }

        foreach (var sec in sections.Where(s => s.Repeatable))
        {
            var rows = GetRepeatableRows(formData, sec.Key);
            bool skipMinForFresher = isFresher && (sec.Key.Equals("work_experience", StringComparison.OrdinalIgnoreCase)
                || sec.Key.Equals("employment_records", StringComparison.OrdinalIgnoreCase));
            if (!skipMinForFresher && sec.MinItems > 0 && rows.Count < sec.MinItems)
            {
                errors.Add($"Section '{sec.Title}' requires at least {sec.MinItems} entry.");
                continue;
            }
            if (skipMinForFresher)
                continue;
            var secFields = allEnabledFields.Where(f => f.Section.Equals(sec.Title, StringComparison.OrdinalIgnoreCase)).ToList();
            var uniqueCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var uniqueTargets = (sec.UniqueValues ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
            {
                foreach (var rf in secFields)
                {
                    bool hasVal = HasNonEmptyProperty(rows[i], rf.Code);
                    if (rf.Required && !hasVal)
                    {
                        errors.Add($"'{sec.Title}' entry #{i + 1} is missing required field '{rf.Label}'.");
                        continue;
                    }
                    if (hasVal)
                    {
                        ValidateFieldConstraints(rf, TryReadStringProperty(rows[i], rf.Code), $"'{sec.Title}' entry #{i + 1} '{rf.Label}'", errors);
                    }
                }

                if (!string.IsNullOrWhiteSpace(sec.UniqueFieldCode) && uniqueTargets.Count > 0)
                {
                    var val = TryReadStringProperty(rows[i], sec.UniqueFieldCode);
                    if (!string.IsNullOrWhiteSpace(val) && uniqueTargets.Contains(val))
                    {
                        uniqueCounts[val] = uniqueCounts.GetValueOrDefault(val) + 1;
                        if (uniqueCounts[val] == 2)
                            errors.Add($"{val} entry already exists in '{sec.Title}' and cannot be duplicated.");
                    }
                }
            }
        }

        // 1b. Evaluate configured stage ValidationRules (V1 India business rules + custom regex/format rules)
        EvaluateValidationRules(cfg.ValidationRules, formData, isFresher, errors);

        // 2. Validate mandatory, conditional, and expiry-constrained documents
        var candidateDocs = (cfg.Documents ?? []).Where(d => d.Enabled && d.CandidateUpload).ToList();
        var educationRows = GetEducationRows(formData);
        foreach (var doc in candidateDocs)
        {
            bool conditionallyRequired = !string.IsNullOrWhiteSpace(doc.ConditionalFieldCode)
                && HasNonEmptyProperty(formData, doc.ConditionalFieldCode);
            bool isRequired = doc.Mandatory || conditionallyRequired;
            bool isEducationCertificate = IsEducationCertificateDocument(doc);

            var matching = uploadedDocs.Where(u => !u.IsDeleted && u.DocumentCode.Equals(doc.Code, StringComparison.OrdinalIgnoreCase)).ToList();

            // Education certificates are per education entry (Side = Entry-{key}).
            if (isEducationCertificate && educationRows.Count > 0)
            {
                for (var i = 0; i < educationRows.Count; i++)
                {
                    var row = educationRows[i];
                    var entryKey = TryReadStringProperty(row, "_entryKey");
                    var qual = TryReadStringProperty(row, "QUALIFICATION")
                        ?? TryReadStringProperty(row, "EDUCATION_TYPE")
                        ?? $"Education #{i + 1}";
                    var hasForEntry = !string.IsNullOrWhiteSpace(entryKey)
                        && matching.Any(m =>
                            !string.IsNullOrWhiteSpace(m.Side)
                            && m.Side.Equals($"Entry-{entryKey}", StringComparison.OrdinalIgnoreCase));
                    // Legacy Single upload counts only when there is exactly one education row.
                    if (!hasForEntry && educationRows.Count == 1
                        && matching.Any(m =>
                            !string.IsNullOrWhiteSpace(m.Side)
                            && m.Side.Equals("Single", StringComparison.OrdinalIgnoreCase)))
                    {
                        hasForEntry = true;
                    }

                    if (isRequired && !hasForEntry)
                        errors.Add($"Upload a certificate for education entry '{qual}'.");
                }

                continue;
            }

            if (isRequired && matching.Count == 0)
            {
                errors.Add(conditionallyRequired && !doc.Mandatory
                    ? $"Document '{doc.Name}' is required because '{doc.ConditionalFieldCode}' was provided."
                    : $"Mandatory document '{doc.Name}' has not been uploaded.");
                continue;
            }

            if (matching.Count > 0 && doc.FrontBackUpload
                && (!matching.Any(m => !string.IsNullOrWhiteSpace(m.Side) && m.Side.Equals("Front", StringComparison.OrdinalIgnoreCase))
                    || !matching.Any(m => !string.IsNullOrWhiteSpace(m.Side) && m.Side.Equals("Back", StringComparison.OrdinalIgnoreCase))))
            {
                // Allow Single upload as fallback only if candidate didn't separate sides, otherwise require front & back
                if (!matching.Any(m => !string.IsNullOrWhiteSpace(m.Side) && m.Side.Equals("Single", StringComparison.OrdinalIgnoreCase)))
                    errors.Add($"Document '{doc.Name}' requires both Front and Back uploads.");
            }

            if (matching.Count > 0 && doc.ValidateExpiry && doc.MinExpiryMonths is > 0)
            {
                var minExpiry = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddMonths(doc.MinExpiryMonths.Value));
                var latest = matching.OrderByDescending(m => m.CreatedDate).First();
                if (!latest.ExpiryDate.HasValue)
                    errors.Add($"Expiry date is required for '{doc.Name}'.");
                else if (latest.ExpiryDate.Value < minExpiry)
                    errors.Add($"'{doc.Name}' must be valid for at least {doc.MinExpiryMonths.Value} months from today (minimum expiry {minExpiry:yyyy-MM-dd}).");
            }
        }

        // 3. Validate mandatory enabled capabilities
        var gates = EvaluateCapabilityGates(cfg, capState, quizAttempts);
        var caps = cfg.Capabilities;
        if (caps?.Policies is { Enabled: true, Required: true } && !gates.PoliciesComplete)
            errors.Add("All mandatory policies must be read and acknowledged.");
        if (caps?.Videos is { Enabled: true, Required: true } && !gates.VideosComplete)
            errors.Add("All mandatory orientation videos must be watched to the required threshold.");
        if (caps?.Quiz is { Enabled: true, Required: true } && !gates.QuizComplete)
            errors.Add($"You must pass the assessment (minimum {caps.Quiz.PassingScorePercent}%) before completing this stage.");
        if (caps?.Acknowledgement is { Enabled: true, Required: true } && !gates.AcknowledgementComplete)
            errors.Add("Candidate acknowledgement is required.");
        if (caps?.ESign is { Enabled: true, Required: true } && !gates.ESignComplete)
            errors.Add("Electronic signature is required.");
        if (caps?.Photo is { Enabled: true, Required: true } && !gates.PhotoComplete)
            errors.Add("Candidate photograph upload is required.");
        if (caps?.Verification is { Enabled: true, RequireCandidateConsent: true } && capState.Verification?.ConsentGiven != true)
            errors.Add("Verification consent is required.");
        if (caps?.Tasks is { Enabled: true, Required: true })
        {
            foreach (var t in (caps.Tasks.Tasks ?? []).Where(x => x.CandidateVisible && x.Mandatory))
            {
                var st = capState.Tasks.FirstOrDefault(x => x.TaskId.Equals(t.Id, StringComparison.OrdinalIgnoreCase));
                if (st is null || !st.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                    errors.Add($"Mandatory task '{t.Title}' is not completed.");
            }
        }
        if (caps?.CustomActivity is { Enabled: true, Required: true, RequireConfirmation: true } && capState.CustomActivity?.Confirmed != true)
            errors.Add($"Custom activity '{caps.CustomActivity.Title}' must be confirmed.");

        return errors;
    }

    /// <summary>
    /// Stage counts as progress for HR Review / checklist once the candidate has submitted
    /// (or HR has approved/completed). Must stay aligned with portal IsStageSubmittedOrDone
    /// and assignment CompletedCount filters — otherwise Submitted packs look empty in HR Review.
    /// </summary>
    public static bool IsStageDone(GobCandidateAssignmentStage stage) =>
        stage.IsExceptionApproved ||
        stage.StageStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase) ||
        stage.StageStatus.Equals("UnderReview", StringComparison.OrdinalIgnoreCase) ||
        stage.StageStatus.Equals("Resubmitted", StringComparison.OrdinalIgnoreCase) ||
        stage.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
        stage.StageStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ||
        stage.StageStatus.Equals("Exception", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Evaluates structured no-code stage conditions against candidate/hiring context attributes.
    /// Returns true if the stage is applicable; false if it should be marked NotApplicable.
    /// </summary>
    public static bool EvaluateConditions(
        GobConditionGroupDto? group,
        IReadOnlyDictionary<string, string?> context)
    {
        if (group is null || group.Rules is null || group.Rules.Count == 0)
            return true;

        bool isOr = string.Equals(group.Combinator, "OR", StringComparison.OrdinalIgnoreCase);
        bool anyTrue = false;

        foreach (var rule in group.Rules)
        {
            var matched = EvaluateSingleRule(rule, context);
            if (isOr && matched) return true;
            if (!isOr && !matched) return false;
            if (matched) anyTrue = true;
        }

        return isOr ? anyTrue : true;
    }

    private static bool EvaluateSingleRule(
        GobConditionRuleDto rule,
        IReadOnlyDictionary<string, string?> context)
    {
        context.TryGetValue(rule.Field.Trim(), out var actualRaw);
        if (actualRaw is null)
        {
            var matchKey = context.Keys.FirstOrDefault(k =>
                k.Replace(" ", "").Equals(rule.Field.Trim().Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            if (matchKey is not null) actualRaw = context[matchKey];
        }

        var actual = (actualRaw ?? string.Empty).Trim();
        var expected = (rule.Value ?? string.Empty).Trim();

        return rule.Operator.Trim().ToLowerInvariant() switch
        {
            "equals" => actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
            "notequals" => !actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
            "isempty" => string.IsNullOrWhiteSpace(actual),
            "isnotempty" => !string.IsNullOrWhiteSpace(actual),
            "contains" => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
            "in" => expected.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(v => v.Equals(actual, StringComparison.OrdinalIgnoreCase)),
            "notin" => !expected.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(v => v.Equals(actual, StringComparison.OrdinalIgnoreCase)),
            "greaterthan" => decimal.TryParse(actual, out var aGt) && decimal.TryParse(expected, out var eGt) && aGt > eGt,
            "lessthan" => decimal.TryParse(actual, out var aLt) && decimal.TryParse(expected, out var eLt) && aLt < eLt,
            _ => true,
        };
    }

    /// <summary>
    /// Dynamically evaluates Final Checklist strictly from applicable, mandatory stages on the assignment snapshot.
    /// Optional, disabled, or non-applicable stages NEVER block completion!
    /// </summary>
    public static GobFinalChecklistDto BuildFinalChecklist(GobCandidateAssignment assignment)
    {
        var applicable = assignment.Stages
            .Where(s => s.IsApplicable && !s.StageCode.Equals("FINAL_CHECKLIST", StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.StageOrder)
            .ToList();

        var items = new List<GobFinalChecklistItemDto>();
        var blockers = new List<string>();

        int mandatoryCount = 0;
        int mandatoryCompleted = 0;
        int optionalCount = 0;

        foreach (var st in applicable)
        {
            bool done = IsStageDone(st);
            if (st.IsMandatory)
            {
                mandatoryCount++;
                if (done) mandatoryCompleted++;
                else blockers.Add($"Mandatory stage '{st.StageNameSnapshot}' is currently '{st.StageStatus}'.");
            }
            else
            {
                optionalCount++;
            }

            string reason = st.IsExceptionApproved
                ? $"Cleared via authorized exception ({st.ExceptionReason ?? "Approved"})"
                : done
                    ? "Satisfied"
                    : st.IsMandatory
                        ? $"Pending mandatory completion ({st.StageStatus})"
                        : $"Optional stage ({st.StageStatus}) — does not block completion";

            items.Add(new GobFinalChecklistItemDto(
                st.PublicId,
                st.StageCode,
                st.StageNameSnapshot,
                st.StageOwner,
                st.IsMandatory,
                st.CandidateVisible,
                st.StageStatus,
                done || !st.IsMandatory,
                st.IsExceptionApproved,
                reason));
        }

        bool allMandatorySatisfied = blockers.Count == 0;
        bool isFinalApproved = assignment.FinalApprovedAtUtc.HasValue;
        bool isConverted = assignment.ConvertedEmployeeId.HasValue;

        return new GobFinalChecklistDto(
            AssignmentId: assignment.PublicId,
            TotalApplicableStages: applicable.Count,
            MandatoryStagesCount: mandatoryCount,
            MandatoryCompletedCount: mandatoryCompleted,
            OptionalStagesCount: optionalCount,
            AllMandatoryGatesSatisfied: allMandatorySatisfied,
            IsFinalApproved: isFinalApproved,
            FinalApprovedAtUtc: assignment.FinalApprovedAtUtc,
            FinalApprovedByName: assignment.FinalApprovedByName,
            FinalReviewNotes: assignment.FinalReviewNotes,
            IsEligibleForEmployeeConversion: allMandatorySatisfied && isFinalApproved && !isConverted,
            IsConvertedToEmployee: isConverted,
            ConvertedEmployeeId: assignment.ConvertedEmployeeId,
            ConvertedEmployeeCode: assignment.ConvertedEmployeeCode,
            ConvertedEmployeePublicId: null,
            ConvertedAtUtc: assignment.ConvertedAtUtc,
            Blockers: blockers,
            Items: items);
    }

    private static bool HasNonEmptyProperty(JsonElement obj, string key)
    {
        if (obj.ValueKind != JsonValueKind.Object) return false;
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind switch
                {
                    JsonValueKind.Null or JsonValueKind.Undefined => false,
                    JsonValueKind.String => !string.IsNullOrWhiteSpace(prop.Value.GetString()),
                    JsonValueKind.Array => prop.Value.GetArrayLength() > 0,
                    _ => true,
                };
            }
        }
        return false;
    }

    private static string? TryReadStringProperty(JsonElement obj, string key)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString()?.Trim(),
                    JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => prop.Value.ToString(),
                    _ => null,
                };
            }
        }
        return null;
    }

    private static List<JsonElement> GetRepeatableRows(JsonElement formData, string sectionKey)
    {
        if (formData.ValueKind != JsonValueKind.Object) return [];
        foreach (var prop in formData.EnumerateObject())
        {
            if (prop.Name.Equals(sectionKey, StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.Array)
            {
                var list = new List<JsonElement>();
                foreach (var el in prop.Value.EnumerateArray())
                    list.Add(el);
                return list;
            }
        }
        return [];
    }

    private static List<JsonElement> GetEducationRows(JsonElement formData)
    {
        var rows = GetRepeatableRows(formData, "education");
        if (rows.Count == 0)
            rows = GetRepeatableRows(formData, "education_records");
        return rows;
    }

    private static bool IsEducationCertificateDocument(GobDocumentRequirementDto doc)
    {
        var code = doc.Code ?? string.Empty;
        // Primary per-entry education certificate docs (not optional mark sheets / supporting certs).
        return code.Equals("EDUCATION_CERTIFICATE", StringComparison.OrdinalIgnoreCase)
            || code.Equals("DEGREE_CERTIFICATE", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryReadBoolProperty(JsonElement obj, string key)
    {
        if (obj.ValueKind != JsonValueKind.Object) return false;
        foreach (var prop in obj.EnumerateObject())
        {
            if (!prop.Name.Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            return prop.Value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number => prop.Value.TryGetInt32(out var n) && n != 0,
                JsonValueKind.String => prop.Value.GetString()?.Trim() is string s &&
                    (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1" || s.Equals("yes", StringComparison.OrdinalIgnoreCase)),
                _ => false,
            };
        }
        return false;
    }

    private static void ValidateFieldConstraints(
        GobFormFieldDto field,
        string? rawValue,
        string displayLabel,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return;
        var val = rawValue.Trim();

        if (field.MinLength is > 0 && val.Length < field.MinLength.Value)
            errors.Add($"{displayLabel} must be at least {field.MinLength.Value} characters.");

        if (field.MaxLength is > 0 && val.Length > field.MaxLength.Value)
            errors.Add($"{displayLabel} must not exceed {field.MaxLength.Value} characters.");

        if ((field.Min.HasValue || field.Max.HasValue)
            && double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var num))
        {
            if (field.Min.HasValue && num < field.Min.Value)
                errors.Add($"{displayLabel} must be at least {field.Min.Value}.");
            if (field.Max.HasValue && num > field.Max.Value)
                errors.Add($"{displayLabel} must not exceed {field.Max.Value}.");
        }

        if (!string.IsNullOrWhiteSpace(field.RegexPattern))
        {
            try
            {
                if (!Regex.IsMatch(val, field.RegexPattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                {
                    errors.Add(!string.IsNullOrWhiteSpace(field.HelpText)
                        ? $"{displayLabel}: {field.HelpText}"
                        : $"{displayLabel} is not in a valid format.");
                }
            }
            catch (RegexMatchTimeoutException) { }
            catch (ArgumentException) { }
        }
    }

    private static void EvaluateValidationRules(
        IReadOnlyList<GobValidationRuleDto>? rules,
        JsonElement formData,
        bool isFresher,
        List<string> errors)
    {
        if (rules is null || rules.Count == 0) return;

        foreach (var rule in rules.Where(r => r.Enabled))
        {
            var rt = (rule.RuleType ?? string.Empty).Trim().ToLowerInvariant();
            switch (rt)
            {
                case "regex":
                    if (!string.IsNullOrWhiteSpace(rule.TargetCode) && !string.IsNullOrWhiteSpace(rule.Value))
                    {
                        var v = TryReadStringProperty(formData, rule.TargetCode);
                        if (!string.IsNullOrWhiteSpace(v))
                        {
                            try
                            {
                                if (!Regex.IsMatch(v, rule.Value, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                                    errors.Add(rule.ErrorMessage);
                            }
                            catch (ArgumentException) { }
                            catch (RegexMatchTimeoutException) { }
                        }
                    }
                    break;

                case "format":
                    if (!string.IsNullOrWhiteSpace(rule.TargetCode) && !string.IsNullOrWhiteSpace(rule.Value))
                    {
                        var v = TryReadStringProperty(formData, rule.TargetCode);
                        if (!string.IsNullOrWhiteSpace(v) && !MatchesNamedFormat(rule.Value, v))
                            errors.Add(rule.ErrorMessage);
                    }
                    break;

                case "nomineerequired":
                {
                    var famRows = GetRepeatableRows(formData, string.IsNullOrWhiteSpace(rule.TargetCode) ? "family" : rule.TargetCode);
                    bool hasNominee = famRows.Any(row =>
                        TryReadBoolProperty(row, "IS_NOMINEE")
                        && !string.IsNullOrWhiteSpace(TryReadStringProperty(row, "DEPENDENT_NAME")));
                    if (!hasNominee)
                        errors.Add(string.IsNullOrWhiteSpace(rule.ErrorMessage)
                            ? "At least one family member must be marked as a statutory Nominee."
                            : rule.ErrorMessage);
                    break;
                }

                case "referencesrolerequired":
                {
                    var refRows = GetRepeatableRows(formData, string.IsNullOrWhiteSpace(rule.TargetCode) ? "references" : rule.TargetCode);
                    int completeCount = 0;
                    bool hasManager = false;
                    bool hasTeamLead = false;
                    foreach (var row in refRows)
                    {
                        var name = TryReadStringProperty(row, "REFERENCE_NAME");
                        var org = TryReadStringProperty(row, "ORGANIZATION") ?? TryReadStringProperty(row, "REFERENCE_ORGANIZATION");
                        var phone = TryReadStringProperty(row, "PHONE") ?? TryReadStringProperty(row, "REFERENCE_PHONE");
                        var desig = TryReadStringProperty(row, "DESIGNATION") ?? TryReadStringProperty(row, "REFERENCE_DESIGNATION");
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(org) || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(desig))
                            continue;
                        completeCount++;
                        if (desig.Equals("Manager", StringComparison.OrdinalIgnoreCase)) hasManager = true;
                        if (desig.Equals("Team Lead", StringComparison.OrdinalIgnoreCase)
                            || desig.Equals("TeamLead", StringComparison.OrdinalIgnoreCase)
                            || desig.Equals("TL", StringComparison.OrdinalIgnoreCase))
                            hasTeamLead = true;
                    }
                    if (completeCount < 2 || !hasManager || !hasTeamLead)
                        errors.Add(string.IsNullOrWhiteSpace(rule.ErrorMessage)
                            ? "Provide at least 2 complete professional references including both 1 Manager and 1 Team Lead."
                            : rule.ErrorMessage);
                    break;
                }

                case "experienceorfresher":
                {
                    if (isFresher) break;
                    var expRows = GetRepeatableRows(formData, string.IsNullOrWhiteSpace(rule.TargetCode) ? "work_experience" : rule.TargetCode);
                    if (expRows.Count == 0 && string.IsNullOrWhiteSpace(rule.TargetCode))
                        expRows = GetRepeatableRows(formData, "employment_records");
                    bool hasCompleteExp = expRows.Any(row =>
                        (!string.IsNullOrWhiteSpace(TryReadStringProperty(row, "COMPANY_NAME"))
                            || !string.IsNullOrWhiteSpace(TryReadStringProperty(row, "EMPLOYER_NAME")))
                        && !string.IsNullOrWhiteSpace(TryReadStringProperty(row, "START_DATE")));
                    if (!hasCompleteExp)
                        errors.Add(string.IsNullOrWhiteSpace(rule.ErrorMessage)
                            ? "Add at least one prior employment record or confirm that you are a Fresher."
                            : rule.ErrorMessage);
                    break;
                }

                case "gapexplanationrequired":
                {
                    if (isFresher) break;
                    var gapRows = GetRepeatableRows(formData, string.IsNullOrWhiteSpace(rule.TargetCode) ? "experience_gaps" : rule.TargetCode);
                    if (gapRows.Any(g => string.IsNullOrWhiteSpace(TryReadStringProperty(g, "GAP_EXPLANATION"))
                        && string.IsNullOrWhiteSpace(TryReadStringProperty(g, "description"))))
                    {
                        errors.Add(string.IsNullOrWhiteSpace(rule.ErrorMessage)
                            ? "Describe each detected professional employment gap before continuing."
                            : rule.ErrorMessage);
                    }
                    break;
                }
            }
        }
    }

    public static bool MatchesNamedFormat(string formatName, string value)
    {
        var v = value.Trim();
        return formatName.Trim().ToUpperInvariant() switch
        {
            "INDIA_AADHAAR" => Regex.IsMatch(v.Replace(" ", ""), @"^\d{12}$", RegexOptions.CultureInvariant),
            "INDIA_PAN" => Regex.IsMatch(v.ToUpperInvariant(), @"^[A-Z]{5}\d{4}[A-Z]$", RegexOptions.CultureInvariant),
            "INDIA_MOBILE" => Regex.IsMatch(Regex.Replace(v, @"[\s\-()]", ""), @"^(\+?91)?[6-9]\d{9}$", RegexOptions.CultureInvariant),
            "INDIA_PIN" => Regex.IsMatch(v, @"^\d{6}$", RegexOptions.CultureInvariant),
            "INDIA_IFSC" => Regex.IsMatch(v.ToUpperInvariant(), @"^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.CultureInvariant),
            "INDIA_UAN" => Regex.IsMatch(v.Replace(" ", ""), @"^\d{12}$", RegexOptions.CultureInvariant),
            "PERSON_NAME" => Regex.IsMatch(v, @"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", RegexOptions.CultureInvariant),
            _ => true,
        };
    }

    /// <summary>
    /// Ported from HRMS V1 CandOnboardProfileSync: when a Family row has USE_AS_EMERGENCY_CONTACT = true,
    /// keeps the Emergency Contact fields automatically synchronized inside FormDataJson.
    /// </summary>
    public static string SyncDependentEmergencyContacts(string? formDataJson)
    {
        if (string.IsNullOrWhiteSpace(formDataJson)) return "{}";
        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(formDataJson, JsonOpts);
            if (dict is null || !dict.TryGetValue("family", out var famEl) || famEl.ValueKind != JsonValueKind.Array)
                return formDataJson;

            JsonElement? chosen = null;
            foreach (var row in famEl.EnumerateArray())
            {
                if (TryReadBoolProperty(row, "USE_AS_EMERGENCY_CONTACT")
                    && !string.IsNullOrWhiteSpace(TryReadStringProperty(row, "DEPENDENT_NAME")))
                {
                    chosen = row;
                    break;
                }
            }
            if (chosen is null) return formDataJson;

            var name = TryReadStringProperty(chosen.Value, "DEPENDENT_NAME");
            var rel = TryReadStringProperty(chosen.Value, "FAMILY_RELATIONSHIP")
                ?? TryReadStringProperty(chosen.Value, "RELATIONSHIP");
            var phone = TryReadStringProperty(chosen.Value, "FAMILY_CONTACT")
                ?? TryReadStringProperty(chosen.Value, "CONTACT_PHONE")
                ?? TryReadStringProperty(chosen.Value, "PHONE");

            if (!string.IsNullOrWhiteSpace(name))
            {
                dict["EMERGENCY_NAME"] = JsonSerializer.SerializeToElement(name);
                // India registration pack uses CONTACT_NAME on the Emergency Contact section.
                dict["CONTACT_NAME"] = JsonSerializer.SerializeToElement(name);
            }
            if (!string.IsNullOrWhiteSpace(rel))
            {
                dict["EMERGENCY_RELATIONSHIP"] = JsonSerializer.SerializeToElement(rel);
                dict["RELATIONSHIP"] = JsonSerializer.SerializeToElement(rel);
            }
            if (!string.IsNullOrWhiteSpace(phone))
            {
                dict["EMERGENCY_PHONE"] = JsonSerializer.SerializeToElement(phone);
                dict["CONTACT_PHONE"] = JsonSerializer.SerializeToElement(phone);
            }

            return JsonSerializer.Serialize(dict, JsonOpts);
        }
        catch (JsonException)
        {
            return formDataJson;
        }
    }

    /// <summary>
    /// Aggregates candidate-upload documents from applicable assignment stages for invitation emails.
    /// Mirrors portal filtering: Enabled + CandidateUpload; Mandatory → Required, else Optional.
    /// </summary>
    public static GobInviteDocumentChecklistDto BuildCandidateInviteDocumentChecklist(
        string countryCode,
        IEnumerable<GobCandidateAssignmentStage> stages)
    {
        var required = new List<GobInviteDocumentItemDto>();
        var optional = new List<GobInviteDocumentItemDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var stage in stages
                     .Where(s =>
                         s.IsApplicable
                         && s.CandidateVisible
                         && !s.StageStatus.Equals("NotApplicable", StringComparison.OrdinalIgnoreCase)
                         && !s.StageStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                         && !s.StageStatus.Equals("Skipped", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(s => s.StageOrder))
        {
            var cfg = ParseStageConfig(countryCode, stage);
            foreach (var doc in (cfg.Documents ?? [])
                         .Where(d => d.Enabled && d.CandidateUpload)
                         .OrderBy(d => d.SortOrder)
                         .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(doc.Code) || !seen.Add(doc.Code))
                    continue;

                var hint = BuildInviteDocumentConditionHint(doc);
                var item = new GobInviteDocumentItemDto(
                    doc.Code.Trim(),
                    string.IsNullOrWhiteSpace(doc.Name) ? doc.Code.Trim() : doc.Name.Trim(),
                    hint,
                    stage.StageNameSnapshot);

                if (doc.Mandatory)
                    required.Add(item);
                else
                    optional.Add(item);
            }
        }

        return new GobInviteDocumentChecklistDto(required, optional);
    }

    public static string BuildInviteJourneySummary(IEnumerable<GobCandidateAssignmentStage> stages)
    {
        var codes = stages
            .Where(s =>
                s.IsApplicable
                && s.CandidateVisible
                && !s.StageStatus.Equals("NotApplicable", StringComparison.OrdinalIgnoreCase)
                && !s.StageStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                && !s.StageStatus.Equals("Skipped", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.StageCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parts = new List<string>();
        if (codes.Contains("CANDIDATE_REGISTRATION"))
            parts.Add("complete your profile details");
        if (codes.Contains("IDENTITY_DOCUMENTS") || codes.Contains("PCC_CONDITIONAL") || codes.Contains("INDUCTION"))
            parts.Add("upload the documents listed below");
        if (codes.Contains("POLICIES") || codes.Contains("VIDEOS") || codes.Contains("VIDEO") || codes.Contains("QUIZ") || codes.Contains("INDUCTION"))
            parts.Add("review company policies and complete induction &amp; assessment");
        if (codes.Contains("PHOTO_CAPTURE"))
            parts.Add("capture your photo");
        if (codes.Contains("ESIGN"))
            parts.Add("complete eSign");
        if (codes.Contains("FINAL_CHECKLIST") || codes.Contains("ACKNOWLEDGEMENT"))
            parts.Add("submit your final acknowledgement");

        if (parts.Count == 0)
            return "Inside the portal you will complete your assigned onboarding steps.";

        if (parts.Count == 1)
            return $"Inside the portal you will {parts[0]}.";

        var head = string.Join(", ", parts.Take(parts.Count - 1));
        return $"Inside the portal you will {head}, and {parts[^1]}.";
    }

    public static string BuildInviteDocumentsHtml(GobInviteDocumentChecklistDto checklist)
    {
        if (checklist.Required.Count == 0 && checklist.Optional.Count == 0)
            return string.Empty;

        static string Encode(string? value) => System.Net.WebUtility.HtmlEncode(value ?? string.Empty);

        static string RenderList(IReadOnlyList<GobInviteDocumentItemDto> items, bool includeHints)
        {
            var sb = new StringBuilder();
            sb.Append("<ul style=\"margin:8px 0 0;padding-left:18px;color:#e5e7eb;\">");
            foreach (var item in items)
            {
                sb.Append("<li style=\"margin:4px 0;\">");
                sb.Append("<strong>").Append(Encode(item.Name)).Append("</strong>");
                if (includeHints && !string.IsNullOrWhiteSpace(item.ConditionHint))
                    sb.Append(" <span style=\"color:#9ca3af;\">(").Append(Encode(item.ConditionHint)).Append(")</span>");
                sb.Append("</li>");
            }
            sb.Append("</ul>");
            return sb.ToString();
        }

        var html = new StringBuilder();
        html.Append("<div style=\"background:#161a22;border:1px solid #2a303c;border-radius:8px;padding:14px 16px;margin:16px 0;font-size:13px;\">");
        html.Append("<div style=\"font-size:12px;letter-spacing:0.8px;text-transform:uppercase;color:#d4af37;font-weight:700;margin-bottom:8px;\">Documents to prepare</div>");

        if (checklist.Required.Count > 0)
        {
            html.Append("<div style=\"margin-top:4px;\"><strong style=\"color:#f3f4f6;\">Required</strong>");
            html.Append(RenderList(checklist.Required, includeHints: false));
            html.Append("</div>");
        }

        if (checklist.Optional.Count > 0)
        {
            html.Append("<div style=\"margin-top:12px;\"><strong style=\"color:#f3f4f6;\">Optional / may be required</strong>");
            html.Append(RenderList(checklist.Optional, includeHints: true));
            html.Append("</div>");
        }

        html.Append("<p style=\"margin:12px 0 0;font-size:12px;color:#9ca3af;\">Some items become mandatory after you enter related details in the portal (for example, Passport Number).</p>");
        html.Append("</div>");
        return html.ToString();
    }

    private static string? BuildInviteDocumentConditionHint(GobDocumentRequirementDto doc)
    {
        if (!string.IsNullOrWhiteSpace(doc.Condition)
            && !doc.Condition.Equals("Always", StringComparison.OrdinalIgnoreCase))
            return doc.Condition.Trim();

        if (!string.IsNullOrWhiteSpace(doc.ConditionalFieldCode))
            return $"Required when {doc.ConditionalFieldCode.Trim().Replace('_', ' ')} is provided";

        if (!string.IsNullOrWhiteSpace(doc.Instructions)
            && doc.Instructions.Length <= 120)
            return doc.Instructions.Trim();

        return null;
    }
}

public sealed record GobInviteDocumentItemDto(
    string Code,
    string Name,
    string? ConditionHint,
    string StageName);

public sealed record GobInviteDocumentChecklistDto(
    IReadOnlyList<GobInviteDocumentItemDto> Required,
    IReadOnlyList<GobInviteDocumentItemDto> Optional);
