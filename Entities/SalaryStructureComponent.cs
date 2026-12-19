#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("SalaryStructureComponent", Schema = "pay")]
[Index("PayrollComponentId", Name = "IX_pay_SalaryStructureComponent_PayrollComponentId")]
[Index("PublicId", Name = "UX_pay_SalaryStructureComponent_PublicId", IsUnique = true)]
public partial class SalaryStructureComponent
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long SalaryStructureId { get; set; }

    public long PayrollComponentId { get; set; }

    [StringLength(30)]
    public string? OverrideFormulaType { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? OverrideAmount { get; set; }

    [Column(TypeName = "decimal(9, 4)")]
    public decimal? OverridePercentage { get; set; }

    [StringLength(50)]
    public string? OverridePercentageOf { get; set; }

    public int DisplayOrder { get; set; }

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
    [InverseProperty("SalaryStructureComponents")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("PayrollComponentId")]
    [InverseProperty("SalaryStructureComponents")]
    public virtual PayrollComponent PayrollComponent { get; set; } = null!;

    [ForeignKey("SalaryStructureId")]
    [InverseProperty("SalaryStructureComponents")]
    public virtual SalaryStructure SalaryStructure { get; set; } = null!;
}
