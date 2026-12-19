#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExpenseCategory", Schema = "exp")]
[Index("PublicId", Name = "UX_exp_ExpenseCategory_PublicId", IsUnique = true)]
public partial class ExpenseCategory
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal MonthlyLimit { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal ReceiptThreshold { get; set; }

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
    [InverseProperty("ExpenseCategories")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ExpenseCategory")]
    public virtual ICollection<ExpenseCategoryDesignation> ExpenseCategoryDesignations { get; set; } = new List<ExpenseCategoryDesignation>();

    [InverseProperty("ExpenseCategory")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();
}
