using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

/// <summary>Employee Request Exit validation / display rules.</summary>
public class MyExitRulesEmployeeExitTests
{
    [Fact]
    public void Employee_exit_reasons_include_approved_choices()
    {
        Assert.Contains("Better Opportunity", MyExitRules.EmployeeExitReasons);
        Assert.Contains("Relocation", MyExitRules.EmployeeExitReasons);
        Assert.Contains("Personal Reasons", MyExitRules.EmployeeExitReasons);
        Assert.Contains("Performance / Other", MyExitRules.EmployeeExitReasons);
        Assert.Contains("Other", MyExitRules.EmployeeExitReasons);
    }

    [Theory]
    [InlineData("user@gmail.com", true)]
    [InlineData("not-an-email", false)]
    [InlineData("", false)]
    public void Personal_email_format_validation(string email, bool expected) =>
        Assert.Equal(expected, MyExitRules.IsValidEmail(email));

    [Theory]
    [InlineData("+971587654210", true)]
    [InlineData("+91 98765 43210", true)]
    [InlineData("123", false)]
    [InlineData("", false)]
    public void Personal_mobile_international_validation(string mobile, bool expected) =>
        Assert.Equal(expected, MyExitRules.IsValidPersonalMobile(mobile));

    [Theory]
    [InlineData("Acme DIFC Branch", null, null, null, "DIFC")]
    [InlineData("ADGM Hub", null, null, null, "ADGM")]
    [InlineData("JAFZA Free Zone Co", null, null, null, "Other Free Zone")]
    [InlineData("Aetram Mainland", null, "Dubai", "AE", "Mainland")]
    public void Employment_entity_classification(
        string company,
        string? legal,
        string? city,
        string? country,
        string expected) =>
        Assert.Equal(expected, MyExitRules.ClassifyEmploymentEntity(company, legal, city, country));

    [Fact]
    public void Notice_period_status_normalization()
    {
        Assert.Equal("ServedFull", MyExitRules.NormalizeNoticePeriodStatus("servedfull"));
        Assert.Equal("Waived", MyExitRules.NormalizeNoticePeriodStatus("Waived"));
        Assert.Equal("BuyoutRequired", MyExitRules.NormalizeNoticePeriodStatus("BuyoutRequired"));
        Assert.Equal("ServedFull", MyExitRules.NormalizeNoticePeriodStatus("unknown"));
    }

    [Fact]
    public void Next_action_messages_cover_key_statuses()
    {
        Assert.Contains("Reporting Manager", MyExitRules.EmployeeNextAction("PendingManagerReview"));
        Assert.Contains("HR", MyExitRules.EmployeeNextAction("PendingHrApproval"));
        Assert.Contains("completed", MyExitRules.EmployeeNextAction("Completed"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Confirmed_lwd_only_after_hr_approval()
    {
        var lwd = new DateOnly(2026, 12, 21);
        Assert.Null(MyExitRules.ConfirmedLwd("PendingManagerReview", lwd));
        Assert.Equal(lwd, MyExitRules.ConfirmedLwd("Approved", lwd));
        Assert.Equal(lwd, MyExitRules.ConfirmedLwd("Completed", lwd));
    }
}
