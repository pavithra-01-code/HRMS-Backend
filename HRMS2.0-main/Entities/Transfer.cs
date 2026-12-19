#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Transfer", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_Transfer_EmployeeId")]
[Index("PublicId", Name = "UX_emp_Transfer_PublicId", IsUnique = true)]
public partial class Transfer
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public long? FromBranchId { get; set; }

    public long? ToBranchId { get; set; }

    public long? FromDepartmentId { get; set; }

    public long? ToDepartmentId { get; set; }

    [StringLength(1000)]
    public string? Reason { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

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
    [InverseProperty("Transfers")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("Transfers")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Transfers")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Transfers")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("FromBranchId")]
    [InverseProperty("TransferFromBranches")]
    public virtual Branch? FromBranch { get; set; }

    [ForeignKey("FromDepartmentId")]
    [InverseProperty("TransferFromDepartments")]
    public virtual Department? FromDepartment { get; set; }

    [ForeignKey("ToBranchId")]
    [InverseProperty("TransferToBranches")]
    public virtual Branch? ToBranch { get; set; }

    [ForeignKey("ToDepartmentId")]
    [InverseProperty("TransferToDepartments")]
    public virtual Department? ToDepartment { get; set; }
}
