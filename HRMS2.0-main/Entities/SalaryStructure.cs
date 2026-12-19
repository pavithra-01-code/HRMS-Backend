#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("SalaryStructure", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_SalaryStructure_PublicId", IsUnique = true)]
public partial class SalaryStructure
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

    [StringLength(30)]
    public string ScopeType { get; set; } = null!;

    public long? BranchId { get; set; }

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? GrossSalary { get; set; }

    /// <summary>User-facing pay style label (editable in UI; stored in DB — not inferred from code).</summary>
    [StringLength(80)]
    public string? PayStyle { get; set; }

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

    [ForeignKey("BranchId")]
    [InverseProperty("SalaryStructures")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("SalaryStructures")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("SalaryStructures")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("SalaryStructures")]
    public virtual Designation? Designation { get; set; }

    [InverseProperty("SalaryStructure")]
    public virtual ICollection<EmployeeSalary> EmployeeSalaries { get; set; } = new List<EmployeeSalary>();

    [InverseProperty("SalaryStructure")]
    public virtual ICollection<SalaryStructureComponent> SalaryStructureComponents { get; set; } = new List<SalaryStructureComponent>();
}
