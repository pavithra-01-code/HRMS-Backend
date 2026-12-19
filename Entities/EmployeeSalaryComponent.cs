#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeSalaryComponent", Schema = "pay")]
[Index("PayrollComponentId", Name = "IX_pay_EmployeeSalaryComponent_PayrollComponentId")]
[Index("PublicId", Name = "UX_pay_EmployeeSalaryComponent_PublicId", IsUnique = true)]
public partial class EmployeeSalaryComponent
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeSalaryId { get; set; }

    public long PayrollComponentId { get; set; }

    [StringLength(500)]
    public string EncryptedAmount { get; set; } = null!;

    public bool? IsManualOverride { get; set; }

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
    [InverseProperty("EmployeeSalaryComponents")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeSalaryId")]
    [InverseProperty("EmployeeSalaryComponents")]
    public virtual EmployeeSalary EmployeeSalary { get; set; } = null!;

    [ForeignKey("PayrollComponentId")]
    [InverseProperty("EmployeeSalaryComponents")]
    public virtual PayrollComponent PayrollComponent { get; set; } = null!;
}
