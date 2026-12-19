#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Loan", Schema = "pay")]
[Index("CompanyId", "EmployeeId", "Status", Name = "IX_pay_Loan_EmployeeId_Status")]
[Index("PublicId", Name = "UX_pay_Loan_PublicId", IsUnique = true)]
public partial class Loan
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string LoanType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal PrincipalAmount { get; set; }

    [Column(TypeName = "decimal(7, 4)")]
    public decimal InterestRate { get; set; }

    public int TenureMonths { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal MonthlyInstallment { get; set; }

    public DateOnly StartDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal OutstandingBalance { get; set; }

    public long? LoanPolicyId { get; set; }

    [StringLength(50)]
    public string? RequestNumber { get; set; }

    [StringLength(255)]
    public string? Purpose { get; set; }

    [StringLength(1000)]
    public string? Reason { get; set; }

    public string? SupportingDocumentsJson { get; set; }

    [StringLength(500)]
    public string? EmployeeDeclaration { get; set; }

    [StringLength(1000)]
    public string? HRReviewComments { get; set; }

    public long? HRReviewedBy { get; set; }

    public DateTime? HRReviewedAt { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? HRApprovedAmount { get; set; }

    public int? HRApprovedTenureMonths { get; set; }

    [StringLength(1000)]
    public string? FinanceReviewComments { get; set; }

    public long? FinanceReviewedBy { get; set; }

    public DateTime? FinanceReviewedAt { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? FinanceApprovedAmount { get; set; }

    public DateOnly? DisbursementDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? DisbursedAmount { get; set; }

    [StringLength(40)]
    public string? ReconciliationStatus { get; set; }

    [StringLength(40)]
    public string? EarlySettlementStatus { get; set; }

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
    [InverseProperty("Loans")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Loans")]
    public virtual Employee Employee { get; set; } = null!;
}
