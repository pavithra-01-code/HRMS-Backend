using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

public class GlobalTaxConfigurationTests
{
    [Fact]
    public void Bracket_integrity_rejects_overlap_and_bad_rates()
    {
        var errors = GlobalTaxBracketIntegrity.Validate(
        [
            new TaxBracketDraft(0, 100, 10, 1),
            new TaxBracketDraft(50, 200, 20, 2)
        ]);
        Assert.Contains(errors, row => row.Contains("overlaps", StringComparison.OrdinalIgnoreCase));

        var rateErrors = GlobalTaxBracketIntegrity.Validate([new TaxBracketDraft(0, 100, 150, 1)]);
        Assert.Contains(rateErrors, row => row.Contains("rate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Bracket_integrity_allows_contiguous_bands()
    {
        var errors = GlobalTaxBracketIntegrity.Validate(
        [
            new TaxBracketDraft(0, 250000, 0, 1),
            new TaxBracketDraft(250000, 500000, 5, 2),
            new TaxBracketDraft(500000, null, 10, 3)
        ]);
        Assert.Empty(errors);
    }

    [Fact]
    public void Sandbox_progressive_tax_uses_draft_brackets_only()
    {
        var result = GlobalTaxConfigSandbox.Calculate(
            [
                new SandboxComponentInput("BASIC", 400000m, "Taxable", null),
                new SandboxComponentInput("HRA", 100000m, "Exempt", null),
                new SandboxComponentInput("BONUS", 50000m, "Conditional", 50m)
            ],
            [
                new SandboxBracketInput(0, 250000, 0, 1),
                new SandboxBracketInput(250000, 500000, 10, 2),
                new SandboxBracketInput(500000, null, 20, 3)
            ],
            "INR");

        Assert.Empty(result.ValidationErrors);
        Assert.True(result.UsedDraftBracketsOnly);
        // Taxable = 400000 + 0 + 25000 = 425000
        Assert.Equal(425000m, result.TaxableBase);
        // 0-250000 @0 = 0; 250000-425000 @10% = 17500
        Assert.Equal(17500m, result.AnnualTax);
        Assert.Contains(result.Trace, line => line.Contains("does not affect live payroll", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Sandbox_fails_on_invalid_brackets_without_inventing_tax()
    {
        var result = GlobalTaxConfigSandbox.Calculate(
            [new SandboxComponentInput("BASIC", 1000m, "Taxable", null)],
            [
                new SandboxBracketInput(0, 100, 10, 1),
                new SandboxBracketInput(50, 200, 20, 2)
            ],
            "INR");
        Assert.NotEmpty(result.ValidationErrors);
        Assert.Equal(0m, result.AnnualTax);
    }

    [Fact]
    public void Workflow_submit_requires_source_and_valid_brackets()
    {
        var errors = GlobalTaxRuleSetWorkflow.CanSubmit(
            GlobalTaxRuleSetStatuses.Draft,
            sourceUrl: null,
            effectiveFrom: new DateOnly(2026, 4, 1),
            effectiveTo: null,
            bracketErrors: ["At least one bracket is required."]);
        Assert.Contains(errors, row => row.Contains("source URL", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, row => row.Contains("bracket", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Workflow_blocks_self_approval()
    {
        var errors = GlobalTaxRuleSetWorkflow.CanApprove(
            GlobalTaxRuleSetStatuses.Submitted,
            submittedBy: 42,
            actorUserId: 42,
            requireMakerCheckerSeparation: true);
        Assert.Contains(errors, row => row.Contains("Maker-checker", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Workflow_allows_other_user_approval()
    {
        var errors = GlobalTaxRuleSetWorkflow.CanApprove(
            GlobalTaxRuleSetStatuses.Submitted,
            submittedBy: 42,
            actorUserId: 99,
            requireMakerCheckerSeparation: true);
        Assert.Empty(errors);
    }

    [Fact]
    public void Workflow_activate_only_from_approved()
    {
        var errors = GlobalTaxRuleSetWorkflow.CanActivate(
            GlobalTaxRuleSetStatuses.Draft,
            "https://www.incometax.gov.in/",
            new DateOnly(2026, 4, 1),
            null);
        Assert.Contains(errors, row => row.Contains("Approved", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Editable_statuses_are_draft_and_rejected_only()
    {
        Assert.True(GlobalTaxRuleSetStatuses.IsEditable(GlobalTaxRuleSetStatuses.Draft));
        Assert.True(GlobalTaxRuleSetStatuses.IsEditable(GlobalTaxRuleSetStatuses.Rejected));
        Assert.False(GlobalTaxRuleSetStatuses.IsEditable(GlobalTaxRuleSetStatuses.Submitted));
        Assert.False(GlobalTaxRuleSetStatuses.IsEditable(GlobalTaxRuleSetStatuses.Approved));
        Assert.False(GlobalTaxRuleSetStatuses.IsEditable(GlobalTaxRuleSetStatuses.Active));
    }
}
