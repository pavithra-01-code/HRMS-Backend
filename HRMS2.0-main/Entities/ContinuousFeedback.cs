#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ContinuousFeedback", Schema = "prf")]
[Index("CompanyId", "ReceiverEmployeeId", Name = "IX_prf_ContinuousFeedback_ReceiverEmployeeId")]
[Index("PublicId", Name = "UX_prf_ContinuousFeedback_PublicId", IsUnique = true)]
public partial class ContinuousFeedback
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? SenderEmployeeId { get; set; }

    public long ReceiverEmployeeId { get; set; }

    [StringLength(60)]
    public string Category { get; set; } = null!;

    [StringLength(2000)]
    public string Message { get; set; } = null!;

    public bool IsAnonymous { get; set; }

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
    [InverseProperty("ContinuousFeedbacks")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ReceiverEmployeeId")]
    [InverseProperty("ContinuousFeedbackReceiverEmployees")]
    public virtual Employee ReceiverEmployee { get; set; } = null!;

    [ForeignKey("SenderEmployeeId")]
    [InverseProperty("ContinuousFeedbackSenderEmployees")]
    public virtual Employee? SenderEmployee { get; set; }
}
