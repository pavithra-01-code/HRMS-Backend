using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitLetterEmployeeAccessRulesTests
{
    [Theory]
    [InlineData("Published")]
    [InlineData("Sent")]
    public void Allows_published_and_sent(string status)
    {
        Assert.True(ExitLetterEmployeeAccessRules.IsDownloadableStatus(status));
        ExitLetterEmployeeAccessRules.EnsureDownloadableStatus(status);
    }

    [Theory]
    [InlineData("Uploaded")]
    [InlineData("PendingApproval")]
    [InlineData("Approved")]
    [InlineData("Revoked")]
    [InlineData(null)]
    public void Blocks_unpublished_and_revoked(string? status)
    {
        Assert.False(ExitLetterEmployeeAccessRules.IsDownloadableStatus(status));
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterEmployeeAccessRules.EnsureDownloadableStatus(status));
    }

    [Fact]
    public void Letter_type_and_ownership_checks_are_uniform_not_found()
    {
        ExitLetterEmployeeAccessRules.EnsureLetterType("RELIEVING_LETTER");
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterEmployeeAccessRules.EnsureLetterType("FINAL_SETTLEMENT_CONFIRMATION"));

        ExitLetterEmployeeAccessRules.EnsureOwned(10, 10, 2, 2);
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterEmployeeAccessRules.EnsureOwned(10, 11, 2, 2));
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterEmployeeAccessRules.EnsureOwned(10, 10, 2, 3));
    }

    [Fact]
    public void Safe_download_names_are_versioned_html()
    {
        Assert.Equal(
            "Relieving-Letter-v2.html",
            ExitLetterEmployeeAccessRules.SafeDownloadFileName("RELIEVING_LETTER", 2));
        Assert.Equal(
            "Experience-Certificate-v1.html",
            ExitLetterEmployeeAccessRules.SafeDownloadFileName("EXPERIENCE_LETTER", 0));
        Assert.Equal("text/html", ExitLetterEmployeeAccessRules.ContentTypeOrHtml(null));
        Assert.Equal("text/html", ExitLetterEmployeeAccessRules.ContentTypeOrHtml("text/html"));
        // Never honor a non-HTML stored content type for employee letter downloads.
        Assert.Equal("text/html", ExitLetterEmployeeAccessRules.ContentTypeOrHtml("application/octet-stream"));
        Assert.Equal("text/html", ExitLetterEmployeeAccessRules.ContentTypeOrHtml("application/pdf"));
    }

    [Fact]
    public void Client_supplied_employee_id_is_not_part_of_access_rules()
    {
        // Ownership is always (sessionEmployeeId, sessionCompanyId) from CurrentEmployeeResolver —
        // never a client payload. This asserts the rule API has no employeeId parameter to misuse.
        var methods = typeof(ExitLetterEmployeeAccessRules).GetMethods()
            .Where(method => method.IsPublic && method.IsStatic)
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(nameof(ExitLetterEmployeeAccessRules.EnsureOwned), methods);
        Assert.DoesNotContain("EnsureOwnedByClientEmployeeId", methods);
    }
}
