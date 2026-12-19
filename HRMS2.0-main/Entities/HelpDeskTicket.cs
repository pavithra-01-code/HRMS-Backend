#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HelpDeskTicket", Schema = "hlp")]
[Index("CompanyId", "AssignedToUserId", "Status", Name = "IX_hlp_HelpDeskTicket_AssignedToUserId_Status")]
[Index("CompanyId", "EmployeeId", Name = "IX_hlp_HelpDeskTicket_EmployeeId")]
[Index("CompanyId", "Status", "Priority", Name = "IX_hlp_HelpDeskTicket_Status_Priority")]
[Index("PublicId", Name = "UX_hlp_HelpDeskTicket_PublicId", IsUnique = true)]
public partial class HelpDeskTicket
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(40)]
    public string TicketNumber { get; set; } = null!;

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string Category { get; set; } = null!;

    [StringLength(300)]
    public string Subject { get; set; } = null!;

    public string Description { get; set; } = null!;

    [StringLength(20)]
    public string Priority { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? AssignedToUserId { get; set; }

    [StringLength(100)]
    public string? AssignedTeam { get; set; }

    [Precision(3)]
    public DateTime? FirstResponseDueDate { get; set; }

    [Precision(3)]
    public DateTime? ResolutionDueDate { get; set; }

    [Precision(3)]
    public DateTime? FirstResponseDate { get; set; }

    [Precision(3)]
    public DateTime? ResolvedDate { get; set; }

    [Precision(3)]
    public DateTime? ClosedDate { get; set; }

    [Precision(3)]
    public DateTime? ReopenedDate { get; set; }

    [Precision(3)]
    public DateTime? EscalatedDate { get; set; }

    public bool? IsEscalated { get; set; }

    public bool IsSlaBreached { get; set; }

    public bool EmployeeConfirmed { get; set; }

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

    [ForeignKey("AssignedToUserId")]
    [InverseProperty("HelpDeskTickets")]
    public virtual User? AssignedToUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("HelpDeskTickets")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("HelpDeskTickets")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("HelpDeskTicket")]
    public virtual ICollection<HelpDeskTicketComment> HelpDeskTicketComments { get; set; } = new List<HelpDeskTicketComment>();
}
