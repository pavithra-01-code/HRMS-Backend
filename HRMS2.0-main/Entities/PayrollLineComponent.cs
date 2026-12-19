#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollLineComponent", Schema = "pay")]
[Index("PayrollComponentId", Name = "IX_pay_PayrollLineComponent_PayrollComponentId")]
[Index("PublicId", Name = "UX_pay_PayrollLineComponent_PublicId", IsUnique = true)]
public partial class PayrollLineComponent
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PayrollLineId { get; set; }

    public long PayrollComponentId { get; set; }

    [StringLength(20)]
    public string ComponentType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Amount { get; set; }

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
    [InverseProperty("PayrollLineComponents")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("PayrollComponentId")]
    [InverseProperty("PayrollLineComponents")]
    public virtual PayrollComponent PayrollComponent { get; set; } = null!;

    [ForeignKey("PayrollLineId")]
    [InverseProperty("PayrollLineComponents")]
    public virtual PayrollLine PayrollLine { get; set; } = null!;
}
