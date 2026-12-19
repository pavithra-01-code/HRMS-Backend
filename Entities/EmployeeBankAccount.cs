#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeBankAccount", Schema = "emp")]
[Index("CompanyId", "EmployeeId", "IsPrimary", Name = "IX_emp_EmployeeBankAccount_EmployeeId_IsPrimary")]
[Index("PublicId", Name = "UX_emp_EmployeeBankAccount_PublicId", IsUnique = true)]
public partial class EmployeeBankAccount
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string BankName { get; set; } = null!;

    [StringLength(200)]
    public string? BranchName { get; set; }

    [StringLength(20)]
    public string? IfscCode { get; set; }

    [StringLength(30)]
    public string? AccountType { get; set; }

    [StringLength(200)]
    public string? AccountHolderName { get; set; }

    [StringLength(500)]
    public string AccountNumberEncrypted { get; set; } = null!;

    [StringLength(4)]
    [Unicode(false)]
    public string? AccountLast4 { get; set; }

    public bool IsPrimary { get; set; }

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
    [InverseProperty("EmployeeBankAccounts")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeBankAccounts")]
    public virtual Employee Employee { get; set; } = null!;
}
