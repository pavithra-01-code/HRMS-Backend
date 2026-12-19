#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeSalary", Schema = "pay")]
[Index("CompanyId", "EmployeeId", "EffectiveFrom", Name = "IX_pay_EmployeeSalary_EmployeeId_EffectiveFrom")]
[Index("PublicId", Name = "UX_pay_EmployeeSalary_PublicId", IsUnique = true)]
public partial class EmployeeSalary
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? SalaryStructureId { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string SalaryStatus { get; set; } = null!;

    [StringLength(500)]
    public string? EncryptedGrossSalary { get; set; }

    [StringLength(500)]
    public string? EncryptedTotalDeduction { get; set; }

    [StringLength(500)]
    public string? EncryptedNetSalary { get; set; }

    [StringLength(500)]
    public string? EncryptedAnnualCtc { get; set; }

    [StringLength(1000)]
    public string? RevisionNotes { get; set; }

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
    [InverseProperty("EmployeeSalaries")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeSalaries")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("EmployeeSalary")]
    public virtual ICollection<EmployeeSalaryComponent> EmployeeSalaryComponents { get; set; } = new List<EmployeeSalaryComponent>();

    [ForeignKey("SalaryStructureId")]
    [InverseProperty("EmployeeSalaries")]
    public virtual SalaryStructure? SalaryStructure { get; set; }
}
