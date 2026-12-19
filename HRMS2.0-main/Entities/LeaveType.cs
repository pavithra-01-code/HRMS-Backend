#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveType", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_LeaveType_PublicId", IsUnique = true)]
public partial class LeaveType
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [Column(TypeName = "decimal(10, 2)")]
    public decimal MaxDaysPerYear { get; set; }

    public bool IsPaid { get; set; }

    public bool IsCarryForward { get; set; }

    public bool RequiresApproval { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string AccrualFrequency { get; set; } = null!;

    [Column(TypeName = "decimal(4, 2)")]
    public decimal HoursPerDay { get; set; }

    public bool IsEncashable { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxCarryForwardDays { get; set; }

    [StringLength(60)]
    public string? Category { get; set; }

    public bool RequiresMedicalCertificate { get; set; }

    public bool MedicalCertAdjacentToHoliday { get; set; }

    public bool MedicalCertSandwich { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MedicalCertMinDays { get; set; }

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

    public bool IsDescriptionMandatory { get; set; } = true;

    public int? AdvanceNoticeValue { get; set; }

    [StringLength(10)]
    public string? AdvanceNoticeUnit { get; set; }

    public int? LateSubmissionGraceDays { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("LeaveTypes")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("LeaveType")]
    public virtual ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();

    [InverseProperty("LeaveType")]
    public virtual ICollection<LeaveEncashment> LeaveEncashments { get; set; } = new List<LeaveEncashment>();

    [InverseProperty("LeaveType")]
    public virtual ICollection<LeavePolicyItem> LeavePolicyItems { get; set; } = new List<LeavePolicyItem>();

    [InverseProperty("LeaveType")]
    public virtual ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
}
