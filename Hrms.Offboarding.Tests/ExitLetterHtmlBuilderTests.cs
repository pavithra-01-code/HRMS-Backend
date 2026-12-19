using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitLetterHtmlBuilderTests
{
    [Fact]
    public void Relieving_letter_contains_employee_company_and_lwd()
    {
        var html = ExitLetterHtmlBuilder.Build(
            ExitLetterGenerationRules.RelievingLetter,
            "OFB-100",
            "Ada Lovelace",
            "E001",
            "Aetram Systems",
            "Engineer",
            "R&D",
            "01 Jan 2020",
            "30 Nov 2026",
            "Resignation",
            "29 Oct 2026");

        Assert.Contains("Relieving Letter", html);
        Assert.Contains("Ada Lovelace", html);
        Assert.Contains("E001", html);
        Assert.Contains("Aetram Systems", html);
        Assert.Contains("30 Nov 2026", html);
        Assert.Contains("Resignation", html);
        Assert.Contains("OFB-100", html);
        Assert.DoesNotContain("InternalHrNotes", html);
        Assert.DoesNotContain("was employed with", html);
        Assert.Contains("has been relieved", html);
    }

    [Fact]
    public void Experience_letter_contains_tenure_and_role_fields()
    {
        var html = ExitLetterHtmlBuilder.Build(
            ExitLetterGenerationRules.ExperienceLetter,
            "OFB-100",
            "Ada Lovelace",
            "E001",
            "Aetram Systems",
            "Engineer",
            "R&D",
            "01 Jan 2020",
            "30 Nov 2026",
            "Resignation",
            "29 Oct 2026",
            "Priya HR",
            "HR Manager");

        Assert.Contains("Experience Certificate", html);
        Assert.Contains("01 Jan 2020", html);
        Assert.Contains("30 Nov 2026", html);
        Assert.Contains("Engineer", html);
        Assert.Contains("R&amp;D", html);
        Assert.Contains("Priya HR", html);
        Assert.Contains("HR Manager", html);
    }

    [Fact]
    public void Escapes_html_from_employee_or_database_text()
    {
        var html = ExitLetterHtmlBuilder.Build(
            ExitLetterGenerationRules.RelievingLetter,
            "OFB<script>",
            "Eve <b>Evil</b>",
            "E<script>",
            "Co & Sons",
            null,
            null,
            "01 Jan 2020",
            "30 Nov 2026",
            "Resignation",
            "29 Oct 2026");

        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<b>Evil</b>", html);
        Assert.Contains("Eve &lt;b&gt;Evil&lt;/b&gt;", html);
        Assert.Contains("Co &amp; Sons", html);
        Assert.Contains("OFB&lt;script&gt;", html);
    }

    [Fact]
    public void Preview_title_helpers_match_document_types()
    {
        Assert.Equal("Relieving Letter", ExitLetterGenerationRules.DocumentTitle("RELIEVING_LETTER"));
        Assert.Equal("Experience Certificate", ExitLetterGenerationRules.DocumentTitle("EXPERIENCE_LETTER"));
    }
}
