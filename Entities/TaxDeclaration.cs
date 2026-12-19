#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("TaxDeclaration", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_TaxDeclaration_PublicId", IsUnique = true)]
public partial class TaxDeclaration
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(9)]
    public string FinancialYear { get; set; } = null!;

    [StringLength(10)]
    public string RegimeType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal DeclaredAmount { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? ApprovedAmount { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? SubmittedDate { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    public long? ApprovedByUserId { get; set; }

    public bool ProofSubmitted { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? AnnualSalary { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? PreviousEmployerIncome { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? TaxAlreadyDeducted { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? Exemptions { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? Chapter6aDeductions { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("TaxDeclarations")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("TaxDeclarations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("TaxDeclarations")]
    public virtual Employee Employee { get; set; } = null!;
}
