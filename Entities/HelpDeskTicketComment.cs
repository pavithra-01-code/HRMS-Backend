#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HelpDeskTicketComment", Schema = "hlp")]
[Index("HelpDeskTicketId", Name = "IX_hlp_HelpDeskTicketComment_HelpDeskTicketId")]
[Index("PublicId", Name = "UX_hlp_HelpDeskTicketComment_PublicId", IsUnique = true)]
public partial class HelpDeskTicketComment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long HelpDeskTicketId { get; set; }

    public long? AuthorEmployeeId { get; set; }

    public long? AuthorUserId { get; set; }

    [StringLength(4000)]
    public string CommentText { get; set; } = null!;

    public bool IsInternal { get; set; }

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

    [ForeignKey("AuthorEmployeeId")]
    [InverseProperty("HelpDeskTicketComments")]
    public virtual Employee? AuthorEmployee { get; set; }

    [ForeignKey("AuthorUserId")]
    [InverseProperty("HelpDeskTicketComments")]
    public virtual User? AuthorUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("HelpDeskTicketComments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("HelpDeskTicketId")]
    [InverseProperty("HelpDeskTicketComments")]
    public virtual HelpDeskTicket HelpDeskTicket { get; set; } = null!;
}
