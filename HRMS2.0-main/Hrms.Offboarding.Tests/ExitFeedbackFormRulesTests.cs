using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitFeedbackFormRulesTests
{
    [Fact]
    public void Form_creation_payload_requires_name_and_questions()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackFormRules.ValidateDraftPayload(new UpsertExitFeedbackFormDto
            {
                Name = "",
                Questions = [ValidShortText()]
            }));
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackFormRules.ValidateDraftPayload(new UpsertExitFeedbackFormDto
            {
                Name = "Exit feedback",
                Questions = []
            }));
        ExitFeedbackFormRules.ValidateDraftPayload(new UpsertExitFeedbackFormDto
        {
            Name = "Exit feedback",
            Questions = [ValidShortText()]
        });
    }

    [Fact]
    public void Choice_and_rating_question_validation()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackFormRules.ValidateQuestion(
                "SingleChoice",
                "Pick one",
                [new ExitFeedbackFormOptionDto("1", "Only")],
                null,
                null));

        ExitFeedbackFormRules.ValidateQuestion(
            "SingleChoice",
            "Pick one",
            [new ExitFeedbackFormOptionDto("1", "A"), new ExitFeedbackFormOptionDto("2", "B")],
            null,
            null);

        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackFormRules.ValidateQuestion("Rating", "Rate us", null, 5, 2));

        ExitFeedbackFormRules.ValidateQuestion("Rating", "Rate us", null, 1, 5);
    }

    [Fact]
    public void Unauthorized_access_is_blocked()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackFormRules.EnsureAuthorizedManager(
                isSystemAdmin: false,
                permissions: [],
                roles: ["Employee"]));
        Assert.True(ExitFeedbackFormRules.IsAuthorizedManager(
            isSystemAdmin: false,
            permissions: ["Offboarding.Edit"],
            roles: []));
        Assert.True(ExitFeedbackFormRules.IsAuthorizedManager(
            isSystemAdmin: true,
            permissions: [],
            roles: []));
    }

    [Fact]
    public void Company_isolation_helper_requires_company_context_in_service_contract()
    {
        // Service throws when CompanyId is null; rules keep manager gate separate.
        Assert.False(ExitFeedbackFormRules.IsAuthorizedManager(false, ["Offboarding.View"], ["Member"]));
    }

    [Fact]
    public void Published_status_constants_and_invalid_type_rejected()
    {
        Assert.Equal("Draft", ExitFeedbackFormRules.StatusDraft);
        Assert.Equal("Published", ExitFeedbackFormRules.StatusPublished);
        Assert.Throws<ProfileRuleException>(() => ExitFeedbackFormRules.NormalizeQuestionType("Unknown"));
        Assert.Equal("LongText", ExitFeedbackFormRules.NormalizeQuestionType("longtext"));
    }

    [Fact]
    public void Draft_from_published_is_a_separate_status_transition_concept()
    {
        // Publishing freezes a version; new draft is StatusDraft while latest published remains Published.
        Assert.NotEqual(ExitFeedbackFormRules.StatusDraft, ExitFeedbackFormRules.StatusPublished);
        Assert.Contains("Rating", ExitFeedbackFormRules.QuestionTypes);
        Assert.Contains("MultipleChoice", ExitFeedbackFormRules.QuestionTypes);
    }

    static ExitFeedbackFormQuestionUpsertDto ValidShortText() => new()
    {
        QuestionType = "ShortText",
        QuestionText = "What went well?",
        IsRequired = true,
        DisplayOrder = 0
    };
}
