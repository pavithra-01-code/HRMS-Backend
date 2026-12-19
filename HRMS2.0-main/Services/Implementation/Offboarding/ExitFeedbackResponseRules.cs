using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

public static class ExitFeedbackResponseRules
{
    public const string StatusAssigned = ExitFeedbackAssignmentRules.StatusAssigned;
    public const string StatusDraft = "Draft";
    public const string StatusSubmitted = "Submitted";
    public const string StatusReviewed = "Reviewed";
    public const string StatusFinalized = "Finalized";

    public const string HistoryDraftSaved = "FeedbackDraftSaved";
    public const string HistorySubmitted = "FeedbackSubmitted";
    public const string HistoryReviewed = "FeedbackReviewed";
    public const string HistoryFinalized = "FeedbackFinalized";

    public static readonly string[] EmployeeEditableStatuses =
    [
        StatusAssigned,
        StatusDraft
    ];

    public static readonly string[] LockedStatuses =
    [
        StatusSubmitted,
        StatusReviewed,
        StatusFinalized
    ];

    public static bool IsLocked(string? status) =>
        status is not null && LockedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase);

    public static bool CanEmployeeEdit(string? status) =>
        status is null
        || EmployeeEditableStatuses.Contains(status, StringComparer.OrdinalIgnoreCase);

    public static void EnsureEmployeeCanEdit(string? status)
    {
        if (!CanEmployeeEdit(status))
            throw new ProfileRuleException("Submitted feedback cannot be edited.");
    }

    public static void EnsureNotAlreadySubmitted(DateTime? submittedAt)
    {
        if (submittedAt is not null)
            throw new ProfileRuleException("Feedback has already been submitted.");
    }

    public static void EnsureCanReview(string? status)
    {
        if (!string.Equals(status, StatusSubmitted, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(status, StatusReviewed, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Only submitted feedback can be reviewed.");
    }

    public static void EnsureCanFinalize(string? status)
    {
        if (!string.Equals(status, StatusSubmitted, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(status, StatusReviewed, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Only submitted or reviewed feedback can be finalized.");
        if (string.Equals(status, StatusFinalized, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Feedback is already finalized.");
    }

    public static void EnsureAuthorizedManager(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles) =>
        ExitFeedbackFormRules.EnsureAuthorizedManager(isSystemAdmin, permissions, roles);

    /// <summary>
    /// Validates answers against the assigned published version questions.
    /// When <paramref name="requireComplete"/> is true, every required question must be answered.
    /// </summary>
    public static IReadOnlyList<ExitFeedbackAnswerDto> ValidateAndNormalize(
        IReadOnlyList<ExitFeedbackFormQuestion> questions,
        IReadOnlyList<ExitFeedbackAnswerDto>? answers,
        bool requireComplete)
    {
        var byId = questions.ToDictionary(item => item.PublicId);
        var input = answers ?? [];
        var seen = new HashSet<Guid>();
        var normalized = new List<ExitFeedbackAnswerDto>();

        foreach (var answer in input)
        {
            if (!byId.TryGetValue(answer.QuestionId, out var question))
                throw new ProfileRuleException($"Unknown question id '{answer.QuestionId}' for this form version.");
            if (!seen.Add(answer.QuestionId))
                throw new ProfileRuleException($"Duplicate answer for question '{answer.QuestionId}'.");
            normalized.Add(NormalizeAnswer(question, answer));
        }

        if (requireComplete)
        {
            foreach (var question in questions.Where(item => item.IsRequired))
            {
                if (!seen.Contains(question.PublicId))
                    throw new ProfileRuleException($"Required question is missing: {question.QuestionText}");
            }
        }

        return normalized;
    }

    public static string SerializeAnswers(IReadOnlyList<ExitFeedbackAnswerDto> answers) =>
        JsonSerializer.Serialize(new ExitFeedbackResponsesDocument { Answers = answers.ToList() });

    public static IReadOnlyList<ExitFeedbackAnswerDto> DeserializeAnswers(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            var doc = JsonSerializer.Deserialize<ExitFeedbackResponsesDocument>(json);
            return doc?.Answers ?? [];
        }
        catch (JsonException)
        {
            throw new ProfileRuleException("Stored feedback responses are malformed.");
        }
    }

    static ExitFeedbackAnswerDto NormalizeAnswer(ExitFeedbackFormQuestion question, ExitFeedbackAnswerDto answer)
    {
        var type = ExitFeedbackFormRules.NormalizeQuestionType(question.QuestionType);
        var value = answer.Value;
        if (value is null || value.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            if (question.IsRequired)
                throw new ProfileRuleException($"Answer required for: {question.QuestionText}");
            return new ExitFeedbackAnswerDto { QuestionId = question.PublicId, Value = null };
        }

        return type switch
        {
            "Rating" => NormalizeRating(question, value.Value),
            "SingleChoice" => NormalizeSingleChoice(question, value.Value),
            "MultipleChoice" => NormalizeMultipleChoice(question, value.Value),
            "ShortText" => NormalizeText(question, value.Value, 500),
            "LongText" => NormalizeText(question, value.Value, 4000),
            _ => throw new ProfileRuleException($"Unsupported question type '{type}'.")
        };
    }

    static ExitFeedbackAnswerDto NormalizeRating(ExitFeedbackFormQuestion question, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var rating))
            throw new ProfileRuleException($"Rating answer must be a number for: {question.QuestionText}");
        var min = question.RatingMin ?? 1;
        var max = question.RatingMax ?? 5;
        if (rating < min || rating > max)
            throw new ProfileRuleException($"Rating must be between {min} and {max} for: {question.QuestionText}");
        return new ExitFeedbackAnswerDto
        {
            QuestionId = question.PublicId,
            Value = JsonSerializer.SerializeToElement(rating)
        };
    }

    static ExitFeedbackAnswerDto NormalizeSingleChoice(ExitFeedbackFormQuestion question, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
            throw new ProfileRuleException($"Single choice answer must be an option id for: {question.QuestionText}");
        var optionId = value.GetString()?.Trim() ?? "";
        var options = ExitFeedbackFormRules.DeserializeOptions(question.OptionsJson);
        if (!options.Any(item => item.Id == optionId))
            throw new ProfileRuleException($"Invalid option for: {question.QuestionText}");
        return new ExitFeedbackAnswerDto
        {
            QuestionId = question.PublicId,
            Value = JsonSerializer.SerializeToElement(optionId)
        };
    }

    static ExitFeedbackAnswerDto NormalizeMultipleChoice(ExitFeedbackFormQuestion question, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
            throw new ProfileRuleException($"Multiple choice answer must be an array of option ids for: {question.QuestionText}");
        var selected = value.EnumerateArray()
            .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()?.Trim() ?? "" : null)
            .ToList();
        if (selected.Any(item => item is null))
            throw new ProfileRuleException($"Multiple choice options must be strings for: {question.QuestionText}");
        var ids = selected.Cast<string>().Where(item => item.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0 && question.IsRequired)
            throw new ProfileRuleException($"Select at least one option for: {question.QuestionText}");
        var options = ExitFeedbackFormRules.DeserializeOptions(question.OptionsJson);
        var allowed = options.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Any(id => !allowed.Contains(id)))
            throw new ProfileRuleException($"Invalid option for: {question.QuestionText}");
        return new ExitFeedbackAnswerDto
        {
            QuestionId = question.PublicId,
            Value = JsonSerializer.SerializeToElement(ids)
        };
    }

    static ExitFeedbackAnswerDto NormalizeText(ExitFeedbackFormQuestion question, JsonElement value, int max)
    {
        if (value.ValueKind != JsonValueKind.String)
            throw new ProfileRuleException($"Text answer must be a string for: {question.QuestionText}");
        var text = value.GetString()?.Trim() ?? "";
        if (question.IsRequired && text.Length == 0)
            throw new ProfileRuleException($"Answer required for: {question.QuestionText}");
        if (text.Length > max)
            throw new ProfileRuleException($"Answer exceeds {max} characters for: {question.QuestionText}");
        return new ExitFeedbackAnswerDto
        {
            QuestionId = question.PublicId,
            Value = string.IsNullOrEmpty(text) ? null : JsonSerializer.SerializeToElement(text)
        };
    }
}
