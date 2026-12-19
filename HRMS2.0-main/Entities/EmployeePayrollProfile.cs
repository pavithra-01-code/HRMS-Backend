#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeePayrollProfile", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeePayrollProfile_PublicId", IsUnique = true)]
public partial class EmployeePayrollProfile
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? PayrollPolicyId { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(40)]
    public string ReadinessStatus { get; set; } = null!;

    [StringLength(1000)]
    public string? MissingRequirements { get; set; }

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

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("EmployeePayrollProfiles")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeePayrollProfiles")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("PayrollPolicyId")]
    [InverseProperty("EmployeePayrollProfiles")]
    public virtual PayrollPolicy? PayrollPolicy { get; set; }
}
