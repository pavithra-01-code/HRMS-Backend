#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Promotion", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_Promotion_EmployeeId")]
[Index("ToDesignationId", Name = "IX_emp_Promotion_ToDesignationId")]
[Index("PublicId", Name = "UX_emp_Promotion_PublicId", IsUnique = true)]
public partial class Promotion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public long? FromDesignationId { get; set; }

    public long ToDesignationId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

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

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("Promotions")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("Promotions")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Promotions")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Promotions")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("FromDesignationId")]
    [InverseProperty("PromotionFromDesignations")]
    public virtual Designation? FromDesignation { get; set; }

    [ForeignKey("ToDesignationId")]
    [InverseProperty("PromotionToDesignations")]
    public virtual Designation ToDesignation { get; set; } = null!;
}
