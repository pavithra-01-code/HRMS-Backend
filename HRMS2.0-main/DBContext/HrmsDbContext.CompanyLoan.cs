#nullable enable
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

/// <summary>
/// Stage 6 — Company Loan / Salary Advance DbSets (additive; does not replace pay.Loan).
/// Split from GlobalTaxLoan partial so loan can ship independently.
/// </summary>
public partial class HrmsDbContext
{
    public virtual DbSet<LoanPolicy> LoanPolicies { get; set; } = null!;
    public virtual DbSet<LoanPolicyVersion> LoanPolicyVersions { get; set; } = null!;
    public virtual DbSet<LoanDisbursement> LoanDisbursements { get; set; } = null!;
    public virtual DbSet<LoanRepaymentPlan> LoanRepaymentPlans { get; set; } = null!;
    public virtual DbSet<LoanRepaymentSchedule> LoanRepaymentSchedules { get; set; } = null!;
    public virtual DbSet<LoanRepaymentTransaction> LoanRepaymentTransactions { get; set; } = null!;
    public virtual DbSet<LoanBalanceLedger> LoanBalanceLedgers { get; set; } = null!;
    public virtual DbSet<LoanPayrollAllocation> LoanPayrollAllocations { get; set; } = null!;
    public virtual DbSet<LoanApprovalHistory> LoanApprovalHistories { get; set; } = null!;
    public virtual DbSet<CompanyLoanFeatureActivation> CompanyLoanFeatureActivations { get; set; } = null!;
    public virtual DbSet<LoanRestructureHistory> LoanRestructureHistories { get; set; } = null!;
}
