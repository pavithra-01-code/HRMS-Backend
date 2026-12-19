using Hrms.Services.Implementation.Recruitment;
using Xunit;

namespace Hrms.Leave.Tests;

public class AtsWorkflowTests
{
    [Fact]
    public void Move_allows_only_the_next_stage()
    {
        Assert.True(AtsWorkflow.CanMove("Applied", "Screening", AtsWorkflow.DefaultStages));
        Assert.False(AtsWorkflow.CanMove("Applied", "L1 Interview", AtsWorkflow.DefaultStages));
        Assert.False(AtsWorkflow.CanMove("Hired", "Offer", AtsWorkflow.DefaultStages));
    }

    [Fact]
    public void Reject_and_hold_are_side_exits()
    {
        Assert.True(AtsWorkflow.CanMove("L1 Interview", "Rejected", AtsWorkflow.DefaultStages));
        Assert.True(AtsWorkflow.CanMove("Screening", "On Hold", AtsWorkflow.DefaultStages));
        Assert.False(AtsWorkflow.CanMove("Hired", "Rejected", AtsWorkflow.DefaultStages));
        Assert.True(AtsWorkflow.CanMove("On Hold", "Screening", AtsWorkflow.DefaultStages));
        Assert.False(AtsWorkflow.CanMove("Rejected", "Applied", AtsWorkflow.DefaultStages));
    }

    [Fact]
    public void Job_code_is_unique_per_sequence()
    {
        Assert.Equal("JOB-2026-001", AtsWorkflow.NextJobCode("job", 2026, 1, 3));
        Assert.Equal("TECH-2026-012", AtsWorkflow.NextJobCode("TECH", 2026, 12, 3));
    }

    [Fact]
    public void Duplicate_matches_email_or_phone()
    {
        Assert.True(AtsWorkflow.IsDuplicateContact("a@x.com", null, "A@x.com", null));
        Assert.True(AtsWorkflow.IsDuplicateContact(null, "+91 98765 43210", null, "919876543210"));
        Assert.False(AtsWorkflow.IsDuplicateContact("a@x.com", "111", "b@x.com", "222"));
    }

    [Fact]
    public void Duplicate_ignores_short_phone_noise()
    {
        Assert.False(AtsWorkflow.IsDuplicateContact(null, "123", null, "123"));
        Assert.True(AtsWorkflow.IsDuplicateContact(null, "+91-98765-43210", null, "919876543210"));
    }
}
