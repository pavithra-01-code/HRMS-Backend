#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollComponent", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayrollComponent_PublicId", IsUnique = true)]
public partial class PayrollComponent
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(20)]
    public string ComponentType { get; set; } = null!;

    [StringLength(30)]
    public string FormulaType { get; set; } = null!;

    [StringLength(1000)]
    public string? FormulaExpression { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? DefaultAmount { get; set; }

    [Column(TypeName = "decimal(9, 4)")]
    public decimal? Percentage { get; set; }

    [StringLength(50)]
    public string? PercentageOf { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? CapAmount { get; set; }

    public bool IsTaxable { get; set; }

    public bool IsPfEligible { get; set; }

    public bool IsEsiEligible { get; set; }

    public bool IsPtEligible { get; set; }

    public bool IsLwfEligible { get; set; }

    public bool IsProratable { get; set; }

    public bool IncludeInGross { get; set; } = true;

    [StringLength(20)]
    public string Applicability { get; set; } = "All";

    public int DisplayOrder { get; set; }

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
    [InverseProperty("PayrollComponents")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("PayrollComponent")]
    public virtual ICollection<EmployeeSalaryComponent> EmployeeSalaryComponents { get; set; } = new List<EmployeeSalaryComponent>();

    [InverseProperty("PayrollComponent")]
    public virtual ICollection<PayrollLineComponent> PayrollLineComponents { get; set; } = new List<PayrollLineComponent>();

    [InverseProperty("PayrollComponent")]
    public virtual ICollection<SalaryStructureComponent> SalaryStructureComponents { get; set; } = new List<SalaryStructureComponent>();
}
