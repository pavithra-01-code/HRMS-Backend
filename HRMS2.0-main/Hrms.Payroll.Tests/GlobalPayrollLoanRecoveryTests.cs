#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollLoanRecoveryTests
{
    sealed class FakeCurrentUser(long userId = 101) : ICurrentUserService
    {
        public long? UserId => userId;
        public Guid? PublicUserId => Guid.Empty;
        public Guid? PublicCompanyId => null;
        public long? GlobalIdentityId => null;
        public Guid? GlobalIdentityPublicId => null;
        public long? LegalEntityId => null;
        public Guid? LegalEntityPublicId => null;
        public string? CountryCode => null;
        public long? SessionId => null;
        public string? Email => "admin@aetram.test";
        public string? Role => "SuperAdmin";
        public long? CompanyId => 26;
        public bool IsSystemAdmin => true;
        public bool IsSelfServiceOnly => false;
        public bool IsLineManagerOnly => false;
        public IReadOnlyList<string> Roles => ["SuperAdmin"];
        public IReadOnlySet<string> Permissions => new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool IsAuthenticated => true;
    }

    static HrmsDbContext CreateDb(string name)
    {
        var opts = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(name, o => o.EnableNullChecks(false))
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new HrmsDbContext(opts);
    }

    static async Task<(Loan Loan, LoanRepaymentSchedule Schedule)> SeedActiveLoanAsync(
        HrmsDbContext db,
        long companyId,
        long employeeId,
        string countryCode,
        decimal principal,
        int tenureMonths,
        DateOnly firstDueDate,
        decimal? netPayFloorAmount = null,
        bool allowPartialRecovery = true)
    {
        if (!await db.CompanyLoanFeatureActivations.AnyAsync(a => a.CompanyId == companyId))
        {
            db.CompanyLoanFeatureActivations.Add(new CompanyLoanFeatureActivation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                FeatureEnabled = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        var policy = new LoanPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            PolicyCode = $"POL-{countryCode}-{Guid.NewGuid():N}"[..16],
            Name = $"{countryCode} Company Loan Policy",
            LoanType = "CompanyLoan",
            CountryCode = countryCode,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        db.LoanPolicies.Add(policy);
        await db.SaveChangesAsync();

        var pv = new LoanPolicyVersion
        {
            PublicId = Guid.NewGuid(),
            LoanPolicyId = policy.Id,
            VersionNo = 1,
            MinAmount = 1000m,
            MaxAmount = 1_000_000m,
            InterestMethod = LoanScheduleCalculator.InterestFreeEqualPrincipal,
            InterestRateAnnual = 0m,
            MinTenureMonths = 1,
            MaxTenureMonths = 60,
            PayrollPriority = 100,
            NetPayFloorAmount = netPayFloorAmount,
            AllowPartialRecovery = allowPartialRecovery,
            EnablePayrollRecovery = true,
            ApprovalStatus = "Approved",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow
        };
        db.LoanPolicyVersions.Add(pv);
        await db.SaveChangesAsync();

        var loan = new Loan
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            LoanType = "CompanyLoan",
            PrincipalAmount = principal,
            OutstandingBalance = principal,
            Status = "Disbursed",
            CreatedDate = DateTime.UtcNow
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();

        var plan = new LoanRepaymentPlan
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            LoanId = loan.Id,
            LoanPolicyVersionId = pv.Id,
            Principal = principal,
            InterestMethod = LoanScheduleCalculator.InterestFreeEqualPrincipal,
            InterestRateAnnual = 0m,
            TenureMonths = tenureMonths,
            FirstDeductionDate = firstDueDate,
            Status = "Active",
            CreatedDate = DateTime.UtcNow
        };
        db.LoanRepaymentPlans.Add(plan);
        await db.SaveChangesAsync();

        var scheduleLines = LoanScheduleCalculator.BuildInterestFreeEqualPrincipal(principal, tenureMonths, firstDueDate);
        LoanRepaymentSchedule? firstSchedule = null;
        foreach (var sl in scheduleLines)
        {
            var row = new LoanRepaymentSchedule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LoanRepaymentPlanId = plan.Id,
                InstallmentNumber = sl.InstallmentNumber,
                DueDate = sl.DueDate,
                PrincipalDue = sl.PrincipalDue,
                InterestDue = sl.InterestDue,
                TotalDue = sl.TotalDue,
                ClosingPrincipal = sl.ClosingPrincipal,
                Status = "Scheduled",
                CreatedDate = DateTime.UtcNow
            };
            db.LoanRepaymentSchedules.Add(row);
            firstSchedule ??= row;
        }
        await db.SaveChangesAsync();
        return (loan, firstSchedule!);
    }

    [Fact]
    public async Task India_And_Uae_GlobalPayroll_LoanRecovery_Preview_Commit_Idempotency_And_Reversal()
    {
        await using var db = CreateDb(nameof(India_And_Uae_GlobalPayroll_LoanRecovery_Preview_Commit_Idempotency_And_Reversal));
        var svc = new GlobalPayrollLoanRecoveryService(db, new FakeCurrentUser());

        // Seed IN loan (INR 100,000 / 10 months = 10,000 EMI) and AE loan (AED 24,000 / 12 months = 2,000 EMI)
        var (inLoan, inSched) = await SeedActiveLoanAsync(db, 26, 501, "IN", 100_000m, 10, new DateOnly(2026, 11, 1));
        var (aeLoan, aeSched) = await SeedActiveLoanAsync(db, 26, 502, "AE", 24_000m, 12, new DateOnly(2026, 11, 1));

        var inLe = new GpLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            Code = "AETRAM-IN",
            Name = "AETRAM Technologies India",
            CountryCode = "IN",
            CurrencyCode = "INR",
            Status = "Active",
            CreatedDate = DateTime.UtcNow
        };
        var aeLe = new GpLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            Code = "AETRAM-AE",
            Name = "AETRAM Technologies UAE LLC",
            CountryCode = "AE",
            CurrencyCode = "AED",
            Status = "Active",
            CreatedDate = DateTime.UtcNow
        };
        db.GpLegalEntities.AddRange(inLe, aeLe);
        await db.SaveChangesAsync();

        // 1. India Global Payroll Run (IN / INR)
        var inRun = new GpPayrollRun
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            LegalEntityId = inLe.Id,
            Name = "GP-IN-2026-11",
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            Status = "Processing",
            CreatedDate = DateTime.UtcNow
        };
        db.GpPayrollRuns.Add(inRun);
        await db.SaveChangesAsync();

        var inLine = new GpPayrollRunLine
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            RunId = inRun.Id,
            EmployeeId = 501,
            Gross = 170_000m,
            Deductions = 5_547.99m,
            Net = 164_452.01m,
            EmployerCost = 170_000m,
            Status = "Calculated",
            CreatedDate = DateTime.UtcNow
        };
        db.GpPayrollRunLines.Add(inLine);
        await db.SaveChangesAsync();

        var inPreview = await svc.ApplyRecoveriesAsync(26, inRun, inLine, null, CancellationToken.None);
        await db.SaveChangesAsync();

        Assert.Equal(10_000m, inPreview.RecoveredAmount);
        Assert.Equal(15_547.99m, inLine.Deductions);
        Assert.Equal(154_452.01m, inLine.Net);
        Assert.Contains(inPreview.UpdatedComponents, c => c.Code == "LOAN_EMI" && c.Amount == 10_000m && c.Category == "Deduction");

        // Preview MUST NOT mutate loan balance!
        Assert.Equal(100_000m, (await db.Loans.IgnoreQueryFilters().FirstAsync(l => l.Id == inLoan.Id)).OutstandingBalance);

        // Commit at Lock (and verify idempotency on second call!)
        await svc.CommitRunRecoveriesAsync(26, inRun.Id, CancellationToken.None);
        await svc.CommitRunRecoveriesAsync(26, inRun.Id, CancellationToken.None);

        Assert.Equal(90_000m, (await db.Loans.IgnoreQueryFilters().FirstAsync(l => l.Id == inLoan.Id)).OutstandingBalance);
        Assert.Equal("Paid", (await db.LoanRepaymentSchedules.IgnoreQueryFilters().FirstAsync(s => s.Id == inSched.Id)).Status);
        Assert.Equal(1, await db.LoanRepaymentTransactions.IgnoreQueryFilters().CountAsync(t => t.LoanId == inLoan.Id && t.TransactionType == "Recovery"));

        // Controlled adjustment reversal restores balance & schedule!
        await svc.ReverseRunRecoveriesAsync(26, inRun.Id, "TestReprocess", CancellationToken.None);
        Assert.Equal(100_000m, (await db.Loans.IgnoreQueryFilters().FirstAsync(l => l.Id == inLoan.Id)).OutstandingBalance);
        Assert.Equal("Scheduled", (await db.LoanRepaymentSchedules.IgnoreQueryFilters().FirstAsync(s => s.Id == inSched.Id)).Status);

        // 2. UAE Global Payroll Run (AE / AED) — deducts AE loan (2,000 AED) and NEVER deducts IN loan!
        var aeRun = new GpPayrollRun
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            LegalEntityId = aeLe.Id,
            Name = "GP-AE-2026-11",
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            Status = "Processing",
            CreatedDate = DateTime.UtcNow
        };
        db.GpPayrollRuns.Add(aeRun);
        await db.SaveChangesAsync();

        var aeLine = new GpPayrollRunLine
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            RunId = aeRun.Id,
            EmployeeId = 502,
            Gross = 80_000m,
            Deductions = 0m,
            Net = 80_000m,
            EmployerCost = 82_333.33m,
            Status = "Calculated",
            CreatedDate = DateTime.UtcNow
        };
        db.GpPayrollRunLines.Add(aeLine);
        await db.SaveChangesAsync();

        var aePreview = await svc.ApplyRecoveriesAsync(26, aeRun, aeLine, null, CancellationToken.None);
        await db.SaveChangesAsync();

        Assert.Equal(2_000m, aePreview.RecoveredAmount);
        Assert.Equal(2_000m, aeLine.Deductions);
        Assert.Equal(78_000m, aeLine.Net);

        await svc.CommitRunRecoveriesAsync(26, aeRun.Id, CancellationToken.None);
        Assert.Equal(22_000m, (await db.Loans.IgnoreQueryFilters().FirstAsync(l => l.Id == aeLoan.Id)).OutstandingBalance);
        Assert.Equal("Paid", (await db.LoanRepaymentSchedules.IgnoreQueryFilters().FirstAsync(s => s.Id == aeSched.Id)).Status);

        // Country isolation: Employee 501 (IN loan) in an AE run MUST have 0 recovery!
        var crossLine = new GpPayrollRunLine
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            RunId = aeRun.Id,
            EmployeeId = 501,
            Gross = 50_000m,
            Deductions = 0m,
            Net = 50_000m,
            EmployerCost = 50_000m,
            Status = "Calculated",
            CreatedDate = DateTime.UtcNow
        };
        db.GpPayrollRunLines.Add(crossLine);
        await db.SaveChangesAsync();

        var crossPreview = await svc.ApplyRecoveriesAsync(26, aeRun, crossLine, null, CancellationToken.None);
        Assert.Equal(0m, crossPreview.RecoveredAmount);
    }
}
