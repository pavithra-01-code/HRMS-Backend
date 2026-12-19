#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PasswordResetToken", Schema = "sec")]
[Index("TokenHash", Name = "UX_sec_PasswordResetToken_TokenHash", IsUnique = true)]
[Index("CompanyId", "UserId", Name = "IX_sec_PasswordResetToken_UserId")]
public class PasswordResetToken
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    [StringLength(128)]
    public string TokenHash { get; set; } = null!;

    [Precision(3)]
    public DateTime ExpiresAt { get; set; }

    [Precision(3)]
    public DateTime? ConsumedAt { get; set; }

    [StringLength(64)]
    public string? RequestedByIp { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }
}
