#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExpenseClaim", Schema = "exp")]
[Index("CompanyId", "EmployeeId", "ExpenseDate", Name = "IX_exp_ExpenseClaim_EmployeeId_ExpenseDate")]
[Index("ExpenseCategoryId", Name = "IX_exp_ExpenseClaim_ExpenseCategoryId")]
[Index("CompanyId", "Status", Name = "IX_exp_ExpenseClaim_Status")]
[Index("PublicId", Name = "UX_exp_ExpenseClaim_PublicId", IsUnique = true)]
public partial class ExpenseClaim
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(40)]
    public string ClaimNumber { get; set; } = null!;

    public DateOnly ExpenseDate { get; set; }

    public long ExpenseCategoryId { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Amount { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    public long? ReceiptFileId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? ApprovedAmount { get; set; }

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(1000)]
    public string? RejectionReason { get; set; }

    [Precision(3)]
    public DateTime? ReimbursedDate { get; set; }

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

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("ExpenseClaims")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("ExpenseClaims")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ExpenseClaims")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("ExpenseClaims")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ExpenseCategoryId")]
    [InverseProperty("ExpenseClaims")]
    public virtual ExpenseCategory ExpenseCategory { get; set; } = null!;

    [ForeignKey("ReceiptFileId")]
    [InverseProperty("ExpenseClaims")]
    public virtual FileStorage? ReceiptFile { get; set; }
}
