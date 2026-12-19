#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("RefreshToken", Schema = "sec")]
[Index("UserId", Name = "IX_sec_RefreshToken_UserId")]
[Index("TokenHash", Name = "UX_sec_RefreshToken_TokenHash", IsUnique = true)]
public partial class RefreshToken
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    public long? SessionId { get; set; }

    public long? GlobalIdentityId { get; set; }

    public long? LegalEntityId { get; set; }

    public Guid? LegalEntityPublicId { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    [StringLength(128)]
    public string TokenHash { get; set; } = null!;

    [Precision(3)]
    public DateTime ExpiresAt { get; set; }

    [Precision(3)]
    public DateTime? RevokedAt { get; set; }

    public long? ReplacedByTokenId { get; set; }

    [StringLength(64)]
    public string? CreatedByIp { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("RefreshTokens")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ReplacedByToken")]
    public virtual ICollection<RefreshToken> InverseReplacedByToken { get; set; } = new List<RefreshToken>();

    [ForeignKey("ReplacedByTokenId")]
    [InverseProperty("InverseReplacedByToken")]
    public virtual RefreshToken? ReplacedByToken { get; set; }

    [ForeignKey("SessionId")]
    [InverseProperty("RefreshTokens")]
    public virtual UserSession? Session { get; set; }

    [ForeignKey("UserId")]
    [InverseProperty("RefreshTokens")]
    public virtual User User { get; set; } = null!;
}
