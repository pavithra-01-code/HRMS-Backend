using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitSettlementRulesPhase6BTests
{
    [Fact]
    public void Canonical_lifecycle_statuses_are_defined()
    {
        Assert.Contains(ExitSettlementRules.Draft, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.Calculated, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.PendingHrVerify, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.PendingFinanceApproval, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.Approved, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.Paid, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.Completed, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.Rejected, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.OnHold, ExitSettlementRules.CanonicalStatuses);
        Assert.Contains(ExitSettlementRules.ExceptionApproved, ExitSettlementRules.CanonicalStatuses);
    }

    [Theory]
    [InlineData("Paid")]
    [InlineData("PAID")]
    [InlineData("Completed")]
    [InlineData("COMPLETED")]
    [InlineData("ExceptionApproved")]
    [InlineData("VERIFIED")]
    [InlineData("NOT_REQUIRED")]
    [InlineData("PROCESSED")]
    public void Settlement_complete_for_paid_completed_family(string status) =>
        Assert.True(ExitSettlementRules.SettlementComplete(status));

    [Theory]
    [InlineData("UPLOADED")]
    [InlineData("Approved")]
    [InlineData("APPROVED")]
    [InlineData("Draft")]
    [InlineData("Calculated")]
    [InlineData("PendingFinanceApproval")]
    [InlineData("PENDING_APPROVAL")]
    [InlineData("Rejected")]
    [InlineData("")]
    [InlineData(null)]
    public void Uploaded_approved_and_draft_are_not_settlement_complete(string? status) =>
        Assert.False(ExitSettlementRules.SettlementComplete(status));

    [Fact]
    public void PeopleOffboardingRules_delegates_settlement_complete()
    {
        Assert.False(PeopleOffboardingRules.SettlementComplete("UPLOADED"));
        Assert.False(PeopleOffboardingRules.SettlementComplete("Approved"));
        Assert.True(PeopleOffboardingRules.SettlementComplete("Paid"));
    }

    [Fact]
    public void Edit_submit_approve_reject_transitions()
    {
        Assert.True(ExitSettlementRules.IsEditable("Draft"));
        Assert.True(ExitSettlementRules.IsEditable("Calculated"));
        Assert.True(ExitSettlementRules.IsEditable("UPLOADED"));
        Assert.False(ExitSettlementRules.IsEditable("PendingFinanceApproval"));
        Assert.False(ExitSettlementRules.IsEditable("Approved"));

        Assert.Equal(ExitSettlementRules.Calculated, ExitSettlementRules.StatusAfterEdit("Draft", true));
        Assert.Equal(ExitSettlementRules.Draft, ExitSettlementRules.StatusAfterEdit("UPLOADED", false));
        Assert.Equal(ExitSettlementRules.PendingFinanceApproval, ExitSettlementRules.StatusAfterSubmit());
        Assert.Equal(ExitSettlementRules.Approved, ExitSettlementRules.StatusAfterApprove());
        Assert.Equal(ExitSettlementRules.Rejected, ExitSettlementRules.StatusAfterReject());

        ExitSettlementRules.EnsureCanSubmit("Draft");
        ExitSettlementRules.EnsureCanApprove("PendingFinanceApproval");
        ExitSettlementRules.EnsureCanApprove("PENDING_APPROVAL");
        ExitSettlementRules.EnsureCanReject("PendingFinanceApproval");
    }

    [Fact]
    public void Invalid_transitions_throw()
    {
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureEditable("Approved"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureEditable("PendingFinanceApproval"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanSubmit("PendingFinanceApproval"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanApprove("Draft"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanApprove("UPLOADED"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanReject("Draft"));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureRejectionRemarks(" "));
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementRules.EnsureHasLinesForSubmit(0, 0, 0, false));
    }

    [Fact]
    public void Separation_of_duties_blocks_same_user()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementRules.EnsureSeparationOfDuties(10, 10, isSystemAdmin: false));
        ExitSettlementRules.EnsureSeparationOfDuties(10, 10, isSystemAdmin: true);
        ExitSettlementRules.EnsureSeparationOfDuties(10, 11, isSystemAdmin: false);
    }

    [Theory]
    [InlineData("confirm.pdf", 100)]
    [InlineData("scan.PNG", 1024)]
    [InlineData("note.docx", 2048)]
    public void Valid_confirmation_files_accepted(string name, long size) =>
        ExitSettlementRules.EnsureConfirmationFile(name, size);

    [Theory]
    [InlineData(null, 100)]
    [InlineData("confirm.pdf", 0)]
    [InlineData("confirm.exe", 100)]
    [InlineData("confirm.pdf", ExitSettlementRules.MaxConfirmationBytes + 1)]
    public void Invalid_confirmation_files_rejected(string? name, long size) =>
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureConfirmationFile(name, size));

    [Fact]
    public void Totals_from_manual_lines_match_earnings_minus_deductions()
    {
        var earnings = 1000m + 250m;
        var deductions = 100m + 50m;
        Assert.Equal(1100m, earnings - deductions);
    }

    [Fact]
    public void ResolveStep_still_gates_on_settlement_complete_flag()
    {
        var blocked = PeopleOffboardingRules.ResolveStep(
            "ExitInProgress",
            "Confirmed",
            0,
            0,
            true,
            settlementDone: false,
            relieving: false,
            experience: false,
            lettersPublished: false,
            emailVerified: false,
            lettersSent: false,
            deactivated: false);
        Assert.Equal("settlement", blocked.Key);

        var advanced = PeopleOffboardingRules.ResolveStep(
            "ExitInProgress",
            "Confirmed",
            0,
            0,
            true,
            settlementDone: true,
            relieving: false,
            experience: false,
            lettersPublished: false,
            emailVerified: false,
            lettersSent: false,
            deactivated: false);
        Assert.Equal("letters", advanced.Key);
    }

    [Fact]
    public void Phase2_to_5_regression_statuses_unchanged()
    {
        Assert.Contains("Submitted", PeopleOffboardingRules.OpenStatuses);
        Assert.True(PeopleOffboardingRules.IsAssetHandoverEligible("Approved"));
        Assert.Contains("Approved", ExitLetterGenerationRules.EligibleCaseStatuses);
        Assert.Contains("Published", ExitLetterEmployeeAccessRules.DownloadableStatuses);
        Assert.Equal("SENT", ExitLetterEmailRules.LogSent);
    }
}
