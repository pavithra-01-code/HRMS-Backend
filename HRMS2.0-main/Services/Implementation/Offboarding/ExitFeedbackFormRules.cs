using System.Text.Json;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

public static class ExitFeedbackFormRules
{
    public const string StatusDraft = "Draft";
    public const string StatusPublished = "Published";

    public static readonly string[] QuestionTypes =
    [
        "Rating",
        "SingleChoice",
        "MultipleChoice",
        "ShortText",
        "LongText"
    ];

    public static bool IsChoiceType(string? type) =>
        type is "SingleChoice" or "MultipleChoice";

    public static bool IsRatingType(string? type) =>
        string.Equals(type, "Rating", StringComparison.OrdinalIgnoreCase);

    public static bool IsAuthorizedManager(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles)
    {
        if (isSystemAdmin) return true;
        if (permissions.Contains("Offboarding.ManageFeedback")
            || permissions.Contains("Offboarding.Edit")
            || permissions.Contains("Offboarding.Create")
            || permissions.Contains("Offboarding.Approve"))
            return true;
        foreach (var role in roles)
        {
            if (role.Contains("HR", StringComparison.OrdinalIgnoreCase)
                || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static void EnsureAuthorizedManager(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles)
    {
        if (!IsAuthorizedManager(isSystemAdmin, permissions, roles))
            throw new ProfileRuleException("You are not authorized to manage exit feedback forms.");
    }

    public static string NormalizeQuestionType(string? type)
    {
        var value = (type ?? string.Empty).Trim();
        var match = QuestionTypes.FirstOrDefault(item =>
            string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new ProfileRuleException(
                $"Question type must be one of: {string.Join(", ", QuestionTypes)}.");
        return match;
    }

    public static void ValidateQuestion(
        string questionType,
        string? questionText,
        IReadOnlyList<ExitFeedbackFormOptionDto>? options,
        int? ratingMin,
        int? ratingMax)
    {
        if (string.IsNullOrWhiteSpace(questionText))
            throw new ProfileRuleException("Question text is required.");
        if (questionText.Trim().Length > 500)
            throw new ProfileRuleException("Question text must be 500 characters or fewer.");

        var type = NormalizeQuestionType(questionType);
        if (IsChoiceType(type))
        {
            var opts = options ?? [];
            if (opts.Count < 2)
                throw new ProfileRuleException("Choice questions require at least two options.");
            if (opts.Any(item => string.IsNullOrWhiteSpace(item.Label)))
                throw new ProfileRuleException("Each choice option must have a label.");
            if (opts.Select(item => item.Label.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != opts.Count)
                throw new ProfileRuleException("Choice option labels must be unique.");
        }

        if (IsRatingType(type))
        {
            var min = ratingMin ?? 1;
            var max = ratingMax ?? 5;
            if (min < 0 || max > 10 || min >= max)
                throw new ProfileRuleException("Rating scale must have min < max within 0–10.");
        }
    }

    public static void ValidateDraftPayload(UpsertExitFeedbackFormDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ProfileRuleException("Form name is required.");
        if (dto.Name.Trim().Length > 200)
            throw new ProfileRuleException("Form name must be 200 characters or fewer.");
        if (dto.Description is { Length: > 1000 })
            throw new ProfileRuleException("Description must be 1000 characters or fewer.");
        if (dto.Questions.Count == 0)
            throw new ProfileRuleException("Add at least one question before saving.");

        var order = 0;
        foreach (var question in dto.Questions.OrderBy(item => item.DisplayOrder))
        {
            ValidateQuestion(
                question.QuestionType,
                question.QuestionText,
                question.Options,
                question.RatingMin,
                question.RatingMax);
            question.DisplayOrder = order++;
            question.QuestionType = NormalizeQuestionType(question.QuestionType);
        }
    }

    public static string SerializeOptions(IReadOnlyList<ExitFeedbackFormOptionDto>? options)
    {
        var list = (options ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.Label))
            .Select(item => new ExitFeedbackFormOptionDto(
                string.IsNullOrWhiteSpace(item.Id) ? Guid.NewGuid().ToString("N") : item.Id.Trim(),
                item.Label.Trim()))
            .ToList();
        return JsonSerializer.Serialize(list);
    }

    public static IReadOnlyList<ExitFeedbackFormOptionDto> DeserializeOptions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<ExitFeedbackFormOptionDto>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
