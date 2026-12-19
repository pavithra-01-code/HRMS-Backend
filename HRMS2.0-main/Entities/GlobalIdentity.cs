#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>One verified person identity used for login across company-scoped User rows.</summary>
[Table("GlobalIdentity", Schema = "sec")]
[Index(nameof(PublicId), Name = "UX_sec_GlobalIdentity_PublicId", IsUnique = true)]
[Index(nameof(NormalizedEmail), Name = "UX_sec_GlobalIdentity_NormalizedEmail", IsUnique = true)]
public class GlobalIdentity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    [StringLength(256)]
    public string Email { get; set; } = null!;

    [StringLength(256)]
    public string NormalizedEmail { get; set; } = null!;

    /// <summary>Canonical password for multi-membership login. Copied from User on 1:1 backfill.</summary>
    [StringLength(500)]
    public string? PasswordHash { get; set; }

    public bool EmailVerified { get; set; }

    public bool IsActive { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [InverseProperty(nameof(GlobalIdentityUser.GlobalIdentity))]
    public virtual ICollection<GlobalIdentityUser> Users { get; set; } = new List<GlobalIdentityUser>();

    [InverseProperty(nameof(GlobalIdentityEmployee.GlobalIdentity))]
    public virtual ICollection<GlobalIdentityEmployee> Employees { get; set; } = new List<GlobalIdentityEmployee>();
}

/// <summary>Verified mapping from a global identity to a company-scoped User. Never auto-merged by email alone.</summary>
[Table("GlobalIdentityUser", Schema = "sec")]
[Index(nameof(GlobalIdentityId), nameof(UserId), Name = "UX_sec_GlobalIdentityUser_Identity_User", IsUnique = true)]
[Index(nameof(UserId), Name = "UX_sec_GlobalIdentityUser_UserId", IsUnique = true)]
public class GlobalIdentityUser
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long GlobalIdentityId { get; set; }

    public long UserId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Pending | Verified | Rejected</summary>
    [StringLength(20)]
    public string LinkStatus { get; set; } = "Verified";

    [Precision(3)]
    public DateTime LinkedAt { get; set; }

    public long? LinkedBy { get; set; }

    [StringLength(200)]
    public string? LinkReason { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(GlobalIdentityId))]
    [InverseProperty(nameof(GlobalIdentity.Users))]
    public virtual GlobalIdentity GlobalIdentity { get; set; } = null!;

    [ForeignKey(nameof(UserId))]
    public virtual User User { get; set; } = null!;
}

/// <summary>Maps one global person to entity-specific employee records (India vs UAE employment).</summary>
[Table("GlobalIdentityEmployee", Schema = "sec")]
[Index(nameof(GlobalIdentityId), nameof(EmployeeId), Name = "UX_sec_GlobalIdentityEmployee_Identity_Emp", IsUnique = true)]
[Index(nameof(EmployeeId), Name = "IX_sec_GlobalIdentityEmployee_EmployeeId")]
public class GlobalIdentityEmployee
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long GlobalIdentityId { get; set; }

    public long EmployeeId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Canonical gp.LegalEntity.Id when known.</summary>
    public long? LegalEntityId { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    /// <summary>Pending | Verified | Rejected</summary>
    [StringLength(20)]
    public string LinkStatus { get; set; } = "Verified";

    [Precision(3)]
    public DateTime LinkedAt { get; set; }

    public long? LinkedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(GlobalIdentityId))]
    [InverseProperty(nameof(GlobalIdentity.Employees))]
    public virtual GlobalIdentity GlobalIdentity { get; set; } = null!;

    [ForeignKey(nameof(EmployeeId))]
    public virtual Employee Employee { get; set; } = null!;
}

/// <summary>
/// Explicit user ↔ legal-entity membership. Company membership alone never grants entity access.
/// Complements <see cref="GlobalIdentityEmployee"/> when LegalEntityId is set on the employee link.
/// </summary>
[Table("UserEntityAccess", Schema = "sec")]
[Index(nameof(UserId), nameof(LegalEntityId), Name = "UX_sec_UserEntityAccess_User_LE", IsUnique = true)]
[Index(nameof(GlobalIdentityId), nameof(LegalEntityId), Name = "IX_sec_UserEntityAccess_Identity_LE")]
public class UserEntityAccess
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long GlobalIdentityId { get; set; }

    public long UserId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Canonical gp.LegalEntity.Id.</summary>
    public long LegalEntityId { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Verified | Pending | Revoked</summary>
    [StringLength(20)]
    public string LinkStatus { get; set; } = "Verified";

    [Precision(3)]
    public DateTime GrantedAt { get; set; }

    public long? GrantedBy { get; set; }

    [Precision(3)]
    public DateTime? RevokedAt { get; set; }

    [StringLength(200)]
    public string? GrantReason { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(GlobalIdentityId))]
    public virtual GlobalIdentity GlobalIdentity { get; set; } = null!;

    [ForeignKey(nameof(UserId))]
    public virtual User User { get; set; } = null!;
}
