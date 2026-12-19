using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitFeedbackResponseRulesTests
{
    [Fact]
    public void Draft_allows_partial_answers_and_submit_requires_required()
    {
        var questions = new[]
        {
            Q("ShortText", "Why?", required: true),
            Q("Rating", "Rate", required: false, ratingMin: 1, ratingMax: 5)
        };

        var draft = ExitFeedbackResponseRules.ValidateAndNormalize(
            questions,
            [Answer(questions[1].PublicId, 4)],
            requireComplete: false);
        Assert.Single(draft);

        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.ValidateAndNormalize(
                questions,
                [Answer(questions[1].PublicId, 4)],
                requireComplete: true));

        var submitted = ExitFeedbackResponseRules.ValidateAndNormalize(
            questions,
            [Answer(questions[0].PublicId, "Moving on"), Answer(questions[1].PublicId, 4)],
            requireComplete: true);
        Assert.Equal(2, submitted.Count);
    }

    [Fact]
    public void Rejects_unknown_question_ids_and_invalid_values()
    {
        var questions = new[]
        {
            Q("SingleChoice", "Pick", required: true, options: [("a", "A"), ("b", "B")]),
            Q("MultipleChoice", "Pick many", required: true, options: [("a", "A"), ("b", "B")]),
            Q("Rating", "Rate", required: true, ratingMin: 1, ratingMax: 3),
            Q("LongText", "Notes", required: false)
        };

        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.ValidateAndNormalize(
                questions,
                [Answer(Guid.NewGuid(), "x")],
                requireComplete: false));

        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.ValidateAndNormalize(
                questions,
                [Answer(questions[0].PublicId, "missing")],
                requireComplete: false));

        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.ValidateAndNormalize(
                questions,
                [Answer(questions[2].PublicId, 9)],
                requireComplete: false));

        var ok = ExitFeedbackResponseRules.ValidateAndNormalize(
            questions,
            [
                Answer(questions[0].PublicId, "a"),
                Answer(questions[1].PublicId, new[] { "a", "b" }),
                Answer(questions[2].PublicId, 2),
                Answer(questions[3].PublicId, "hello")
            ],
            requireComplete: true);
        Assert.Equal(4, ok.Count);
    }

    [Fact]
    public void Lock_and_lifecycle_guards()
    {
        ExitFeedbackResponseRules.EnsureEmployeeCanEdit(ExitFeedbackResponseRules.StatusAssigned);
        ExitFeedbackResponseRules.EnsureEmployeeCanEdit(ExitFeedbackResponseRules.StatusDraft);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.EnsureEmployeeCanEdit(ExitFeedbackResponseRules.StatusSubmitted));
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.EnsureNotAlreadySubmitted(DateTime.UtcNow));
        ExitFeedbackResponseRules.EnsureCanReview(ExitFeedbackResponseRules.StatusSubmitted);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.EnsureCanReview(ExitFeedbackResponseRules.StatusDraft));
        ExitFeedbackResponseRules.EnsureCanFinalize(ExitFeedbackResponseRules.StatusReviewed);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackResponseRules.EnsureCanFinalize(ExitFeedbackResponseRules.StatusFinalized));
    }

    [Fact]
    public void Serialize_roundtrip_preserves_answers()
    {
        var qid = Guid.NewGuid();
        var payload = ExitFeedbackResponseRules.SerializeAnswers(
        [
            new ExitFeedbackAnswerDto { QuestionId = qid, Value = JsonSerializer.SerializeToElement("ok") }
        ]);
        var back = ExitFeedbackResponseRules.DeserializeAnswers(payload);
        Assert.Single(back);
        Assert.Equal(qid, back[0].QuestionId);
        Assert.Equal("ok", back[0].Value!.Value.GetString());
    }

    static ExitFeedbackFormQuestion Q(
        string type,
        string text,
        bool required,
        int? ratingMin = null,
        int? ratingMax = null,
        (string Id, string Label)[]? options = null) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            QuestionKey = Guid.NewGuid(),
            QuestionType = type,
            QuestionText = text,
            IsRequired = required,
            RatingMin = ratingMin,
            RatingMax = ratingMax,
            OptionsJson = options is null
                ? null
                : ExitFeedbackFormRules.SerializeOptions(
                    options.Select(item => new ExitFeedbackFormOptionDto(item.Id, item.Label)).ToList())
        };

    static ExitFeedbackAnswerDto Answer(Guid questionId, object value) =>
        new()
        {
            QuestionId = questionId,
            Value = JsonSerializer.SerializeToElement(value)
        };
}
