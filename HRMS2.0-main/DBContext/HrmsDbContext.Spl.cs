#nullable enable
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

/// <summary>
/// Configurable Special Permission Leave (SPL) DbSets under the existing [lve] schema.
/// </summary>
public partial class HrmsDbContext
{
    public virtual DbSet<SplPolicy> SplPolicies { get; set; } = null!;
    public virtual DbSet<SplPolicySalaryStructure> SplPolicySalaryStructures { get; set; } = null!;
    public virtual DbSet<SplLeadershipEligibility> SplLeadershipEligibilities { get; set; } = null!;
    public virtual DbSet<SplLeaderEntitlement> SplLeaderEntitlements { get; set; } = null!;
    public virtual DbSet<SplBalance> SplBalances { get; set; } = null!;
    public virtual DbSet<SplTransfer> SplTransfers { get; set; } = null!;
    public virtual DbSet<SplTransaction> SplTransactions { get; set; } = null!;
    public virtual DbSet<SplAuditLog> SplAuditLogs { get; set; } = null!;
}
