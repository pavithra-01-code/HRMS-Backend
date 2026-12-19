#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExpenseCategoryDesignation", Schema = "exp")]
[Index("DesignationId", Name = "IX_exp_ExpenseCategoryDesignation_DesignationId")]
[Index("PublicId", Name = "UX_exp_ExpenseCategoryDesignation_PublicId", IsUnique = true)]
public partial class ExpenseCategoryDesignation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ExpenseCategoryId { get; set; }

    public long DesignationId { get; set; }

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
    [InverseProperty("ExpenseCategoryDesignations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DesignationId")]
    [InverseProperty("ExpenseCategoryDesignations")]
    public virtual Designation Designation { get; set; } = null!;

    [ForeignKey("ExpenseCategoryId")]
    [InverseProperty("ExpenseCategoryDesignations")]
    public virtual ExpenseCategory ExpenseCategory { get; set; } = null!;
}
