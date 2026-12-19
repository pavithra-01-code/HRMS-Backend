using System.Text.Json;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Xunit;

namespace Hrms.Leave.Tests;

public class GobUaeDocumentConditionTests
{
    private static JsonElement Form(object anon) =>
        JsonSerializer.SerializeToElement(anon, GlobalOnboardingRuntimeHelpers.JsonOpts);

    private static GobDocumentRequirementDto VisaCopy() =>
        new("doc-ae-visa", "VISA_COPY", "UAE Visa Copy", Condition: "If Visa Type != None",
            Mandatory: false, ConditionalFieldCode: "VISA_TYPE_NOT_NONE");

    private static GobDocumentRequirementDto MofaPcc() =>
        new("doc-ae-pcc", "MOFA_PCC", "MOFA-attested PCC",
            Condition: "If Visa Type = Tourist/Visit OR Candidate Location = OutsideUae OR PccRequired",
            Mandatory: false, ConditionalFieldCode: "UAE_PCC_RULE");

    [Theory]
    [InlineData("Employment", true)]
    [InlineData("Tourist", true)]
    [InlineData("Visit", true)]
    [InlineData("Cancelled", true)]
    [InlineData("None", false)]
    [InlineData("", false)]
    public void Visa_copy_required_unless_visa_type_none(string visaType, bool expected)
    {
        var form = Form(new { VISA_TYPE = visaType });
        Assert.Equal(expected, GlobalOnboardingRuntimeHelpers.IsDocumentConditionallyRequired(VisaCopy(), form));
    }

    [Theory]
    [InlineData("Tourist", "InsideUae", null, true)]
    [InlineData("Visit", "InsideUae", null, true)]
    [InlineData("Employment", "OutsideUae", null, true)]
    [InlineData("Employment", "InsideUae", "true", true)]
    [InlineData("Employment", "InsideUae", null, false)]
    [InlineData("None", "InsideUae", null, false)]
    public void Pcc_required_for_tourist_visit_outside_or_flag(
        string visaType, string location, string? pccRequired, bool expected)
    {
        var form = Form(new
        {
            VISA_TYPE = visaType,
            CANDIDATE_LOCATION = location,
            PCC_REQUIRED = pccRequired,
        });
        Assert.Equal(expected, GlobalOnboardingRuntimeHelpers.IsDocumentConditionallyRequired(MofaPcc(), form));
    }

    [Fact]
    public void India_style_conditional_field_still_works()
    {
        var doc = new GobDocumentRequirementDto(
            "doc-in-passport", "PASSPORT_COPY", "Passport Copy",
            Mandatory: false, ConditionalFieldCode: "PASSPORT_NUMBER");
        Assert.True(GlobalOnboardingRuntimeHelpers.IsDocumentConditionallyRequired(
            doc, Form(new { PASSPORT_NUMBER = "A1234567" })));
        Assert.False(GlobalOnboardingRuntimeHelpers.IsDocumentConditionallyRequired(
            doc, Form(new { PASSPORT_NUMBER = "" })));
    }
}
