#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("UserSession", Schema = "sec")]
[Index("CompanyId", "UserId", "StartedAt", Name = "IX_sec_UserSession_UserId_StartedAt")]
public partial class UserSession
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    public long? GlobalIdentityId { get; set; }

    public long? LegalEntityId { get; set; }

    public Guid? LegalEntityPublicId { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime StartedAt { get; set; }

    [Precision(3)]
    public DateTime? LastSeenAt { get; set; }

    [Precision(3)]
    public DateTime? EndedAt { get; set; }

    [StringLength(50)]
    public string? EndReason { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("UserSessions")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Session")]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    [ForeignKey("UserId")]
    [InverseProperty("UserSessions")]
    public virtual User User { get; set; } = null!;
}
