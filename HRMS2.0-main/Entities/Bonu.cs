#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Bonus", Schema = "pay")]
[Index("CompanyId", "EmployeeId", Name = "IX_pay_Bonus_EmployeeId")]
[Index("PublicId", Name = "UX_pay_Bonus_PublicId", IsUnique = true)]
public partial class Bonu
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string BonusType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Amount { get; set; }

    public DateOnly? BonusDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApplyPayrollRunId { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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

    [ForeignKey("ApplyPayrollRunId")]
    [InverseProperty("Bonus")]
    public virtual PayrollRun? ApplyPayrollRun { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Bonus")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Bonus")]
    public virtual Employee Employee { get; set; } = null!;
}
