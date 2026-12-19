#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkHandoverItem", Schema = "ofb")]
[Index("CurrentOwnerEmployeeId", Name = "IX_ofb_WorkHandoverItem_CurrentOwnerEmployeeId")]
[Index("CompanyId", "ReceivingEmployeeId", Name = "IX_ofb_WorkHandoverItem_ReceivingEmployeeId")]
[Index("CompanyId", "WorkHandoverId", "SortOrder", Name = "IX_ofb_WorkHandoverItem_WorkHandoverId_SortOrder")]
[Index("PublicId", Name = "UX_ofb_WorkHandoverItem_PublicId", IsUnique = true)]
public partial class WorkHandoverItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long WorkHandoverId { get; set; }

    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(80)]
    public string WorkType { get; set; } = null!;

    public Guid? WorkReferencePublicId { get; set; }

    public long CurrentOwnerEmployeeId { get; set; }

    public long ReceivingEmployeeId { get; set; }

    [StringLength(20)]
    public string Priority { get; set; } = null!;

    public DateOnly? DueDate { get; set; }

    public bool IsMandatory { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    public string? EmployeeNotes { get; set; }

    [StringLength(2000)]
    public string? ReceiverRemarks { get; set; }

    [StringLength(2000)]
    public string? ManagerRemarks { get; set; }

    public int SortOrder { get; set; }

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
    [InverseProperty("WorkHandoverItems")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("CurrentOwnerEmployeeId")]
    [InverseProperty("WorkHandoverItemCurrentOwnerEmployees")]
    public virtual Employee CurrentOwnerEmployee { get; set; } = null!;

    [ForeignKey("ReceivingEmployeeId")]
    [InverseProperty("WorkHandoverItemReceivingEmployees")]
    public virtual Employee ReceivingEmployee { get; set; } = null!;

    [ForeignKey("WorkHandoverId")]
    [InverseProperty("WorkHandoverItems")]
    public virtual WorkHandover WorkHandover { get; set; } = null!;

    [InverseProperty("WorkHandoverItem")]
    public virtual ICollection<WorkHandoverRequirement> WorkHandoverRequirements { get; set; } = new List<WorkHandoverRequirement>();
}
