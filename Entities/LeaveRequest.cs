#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveRequest", Schema = "lve")]
[Index("CompanyId", "EmployeeId", "StartDate", Name = "IX_lve_LeaveRequest_EmployeeId_StartDate")]
[Index("LeaveTypeId", Name = "IX_lve_LeaveRequest_LeaveTypeId")]
[Index("CompanyId", "Status", "StartDate", Name = "IX_lve_LeaveRequest_Status_StartDate")]
[Index("PublicId", Name = "UX_lve_LeaveRequest_PublicId", IsUnique = true)]
public partial class LeaveRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long LeaveTypeId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal TotalDays { get; set; }

    public bool IsHalfDay { get; set; }

    [StringLength(20)]
    public string? HalfDaySession { get; set; }

    public bool IsHourly { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? TotalHours { get; set; }

    [Precision(0)]
    public TimeOnly? StartTime { get; set; }

    [Precision(0)]
    public TimeOnly? EndTime { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? LopDays { get; set; }

    [StringLength(1000)]
    public string? Reason { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(1000)]
    public string? RejectionReason { get; set; }

    public bool HrOverride24HourRule { get; set; }

    [StringLength(1000)]
    public string? HrOverrideReason { get; set; }

    public long? HrOverrideByUserId { get; set; }

    [Precision(3)]
    public DateTime? HrOverrideDate { get; set; }

    public bool IsBalanceReserved { get; set; }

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
    [InverseProperty("LeaveRequests")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("LeaveRequestApprovedByUsers")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("LeaveRequests")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("LeaveRequests")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("HrOverrideByUserId")]
    [InverseProperty("LeaveRequestHrOverrideByUsers")]
    public virtual User? HrOverrideByUser { get; set; }

    [InverseProperty("LeaveRequest")]
    public virtual ICollection<LeaveHandover> LeaveHandovers { get; set; } = new List<LeaveHandover>();

    [InverseProperty("LeaveRequest")]
    public virtual ICollection<LeaveRequestAttachment> LeaveRequestAttachments { get; set; } = new List<LeaveRequestAttachment>();

    [InverseProperty("LeaveRequest")]
    public virtual ICollection<LeaveRequestDay> LeaveRequestDays { get; set; } = new List<LeaveRequestDay>();

    [ForeignKey("LeaveTypeId")]
    [InverseProperty("LeaveRequests")]
    public virtual LeaveType LeaveType { get; set; } = null!;
}
