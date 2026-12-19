#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmergencyContact", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmergencyContact_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmergencyContact_PublicId", IsUnique = true)]
public partial class EmergencyContact
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string ContactName { get; set; } = null!;

    [StringLength(50)]
    public string Relationship { get; set; } = null!;

    [StringLength(30)]
    public string Phone { get; set; } = null!;

    [StringLength(30)]
    public string? AlternatePhone { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    public bool IsPrimary { get; set; }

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
    [InverseProperty("EmergencyContacts")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmergencyContacts")]
    public virtual Employee Employee { get; set; } = null!;
}
