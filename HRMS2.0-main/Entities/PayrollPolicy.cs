#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollPolicy", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayrollPolicy_PublicId", IsUnique = true)]
public partial class PayrollPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(20)]
    public string PayFrequency { get; set; } = null!;

    [StringLength(30)]
    public string PayrollDayMethod { get; set; } = null!;

    public byte? AttendanceCutoffDay { get; set; }

    public byte? PayDay { get; set; }

    [StringLength(20)]
    public string RoundingMode { get; set; } = null!;

    public byte RoundingPrecision { get; set; }

    /// <summary>ProratedEarnings (default) or SeparateLOPDeduction.</summary>
    [StringLength(30)]
    public string LopMode { get; set; } = "ProratedEarnings";

    /// <summary>Gross or Master — wage base for SeparateLOPDeduction.</summary>
    [StringLength(20)]
    public string LopWageBase { get; set; } = "Gross";

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? LopDenominatorDays { get; set; }

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollPolicies")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("PayrollPolicy")]
    public virtual ICollection<EmployeePayrollProfile> EmployeePayrollProfiles { get; set; } = new List<EmployeePayrollProfile>();

    [InverseProperty("PayrollPolicy")]
    public virtual ICollection<PayrollRun> PayrollRuns { get; set; } = new List<PayrollRun>();
}
