using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitLetterPublicationRulesTests
{
    [Fact]
    public void Submit_only_from_uploaded()
    {
        ExitLetterPublicationRules.EnsureCanSubmitForApproval(ExitLetterPublicationRules.StatusUploaded);
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanSubmitForApproval(ExitLetterPublicationRules.StatusPendingApproval));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanSubmitForApproval(ExitLetterPublicationRules.StatusApproved));
    }

    [Fact]
    public void Approve_from_uploaded_or_pending()
    {
        ExitLetterPublicationRules.EnsureCanApprove(ExitLetterPublicationRules.StatusUploaded);
        ExitLetterPublicationRules.EnsureCanApprove(ExitLetterPublicationRules.StatusPendingApproval);
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanApprove(ExitLetterPublicationRules.StatusApproved));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanApprove(ExitLetterPublicationRules.StatusPublished));
    }

    [Fact]
    public void Publish_only_from_approved()
    {
        ExitLetterPublicationRules.EnsureCanPublish(ExitLetterPublicationRules.StatusApproved);
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanPublish(ExitLetterPublicationRules.StatusUploaded));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanPublish(ExitLetterPublicationRules.StatusPendingApproval));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureCanPublish(ExitLetterPublicationRules.StatusPublished));
    }

    [Fact]
    public void Missing_artifact_rejected()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureArtifactReadable(null));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureArtifactReadable("   "));
        ExitLetterPublicationRules.EnsureArtifactReadable("<html>ok</html>");
    }

    [Fact]
    public void Next_version_is_monotonic()
    {
        Assert.Equal(1, ExitLetterPublicationRules.NextVersion(null));
        Assert.Equal(1, ExitLetterPublicationRules.NextVersion(0));
        Assert.Equal(3, ExitLetterPublicationRules.NextVersion(2));
    }

    [Fact]
    public void Revoked_and_non_letter_types_blocked()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureNotRevoked(ExitLetterPublicationRules.StatusRevoked));
        ExitLetterPublicationRules.EnsureNotRevoked(ExitLetterPublicationRules.StatusApproved);

        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterPublicationRules.EnsureLetterDocumentType("FINAL_SETTLEMENT_CONFIRMATION"));
        ExitLetterPublicationRules.EnsureLetterDocumentType("RELIEVING_LETTER");
    }

    [Fact]
    public void Audit_remark_includes_type_version_and_optional_reason()
    {
        Assert.Equal("RELIEVING_LETTER v2", ExitLetterPublicationRules.FormatAuditRemark("RELIEVING_LETTER", 2));
        Assert.Contains("cleared", ExitLetterPublicationRules.FormatAuditRemark("EXPERIENCE_LETTER", 1, "cleared"));
    }

    [Fact]
    public void Immutable_statuses_cover_published_and_sent()
    {
        Assert.Contains(ExitLetterPublicationRules.StatusPublished, ExitLetterPublicationRules.ImmutableStatuses);
        Assert.Contains(ExitLetterPublicationRules.StatusSent, ExitLetterPublicationRules.ImmutableStatuses);
        Assert.DoesNotContain(ExitLetterPublicationRules.StatusApproved, ExitLetterPublicationRules.ImmutableStatuses);
    }
}
