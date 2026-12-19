#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Holiday", Schema = "att")]
[Index("CompanyId", "HolidayDate", Name = "IX_att_Holiday_HolidayDate")]
[Index("PublicId", Name = "UX_att_Holiday_PublicId", IsUnique = true)]
public partial class Holiday
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public DateOnly HolidayDate { get; set; }

    public DateOnly? HolidayEndDate { get; set; }

    public bool IsOptional { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public bool AppliesToAllDepartments { get; set; }

    public long? BranchId { get; set; }

    public long? ShiftId { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("BranchId")]
    [InverseProperty("Holidays")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Holidays")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Holiday")]
    public virtual ICollection<HolidayDepartment> HolidayDepartments { get; set; } = new List<HolidayDepartment>();

    [ForeignKey("ShiftId")]
    [InverseProperty("Holidays")]
    public virtual Shift? Shift { get; set; }
}
