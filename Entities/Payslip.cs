#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Payslip", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_Payslip_PublicId", IsUnique = true)]
public partial class Payslip
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PayrollLineId { get; set; }

    [StringLength(50)]
    public string? PayslipNumber { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? FileStorageId { get; set; }

    [Precision(3)]
    public DateTime? FirstViewedDate { get; set; }

    public int RevisionNumber { get; set; } = 1;

    [StringLength(20)]
    public string PasswordType { get; set; } = "Pan";

    /// <summary>Snapshot of the template used when this payslip was published.</summary>
    public long? TemplateId { get; set; }

    [StringLength(50)]
    public string? TemplateCode { get; set; }

    [StringLength(40)]
    public string? LayoutStyle { get; set; }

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
    [InverseProperty("Payslips")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("Payslips")]
    public virtual FileStorage? FileStorage { get; set; }

    [ForeignKey("PayrollLineId")]
    [InverseProperty("Payslips")]
    public virtual PayrollLine PayrollLine { get; set; } = null!;
}
