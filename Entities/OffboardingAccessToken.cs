#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OffboardingAccessToken", Schema = "ofb")]
[Index("OffboardingId", Name = "IX_ofb_OffboardingAccessToken_OffboardingId")]
[Index("TokenHash", Name = "UX_ofb_OffboardingAccessToken_TokenHash", IsUnique = true)]
public partial class OffboardingAccessToken
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(128)]
    public string TokenHash { get; set; } = null!;

    [Precision(3)]
    public DateTime ExpiresAt { get; set; }

    [Precision(3)]
    public DateTime? UsedAt { get; set; }

    [Precision(3)]
    public DateTime? RevokedAt { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OffboardingAccessTokens")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingAccessTokens")]
    public virtual Offboarding Offboarding { get; set; } = null!;
}
