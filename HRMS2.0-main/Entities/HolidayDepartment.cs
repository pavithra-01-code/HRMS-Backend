#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HolidayDepartment", Schema = "att")]
[Index("DepartmentId", Name = "IX_att_HolidayDepartment_DepartmentId")]
[Index("PublicId", Name = "UX_att_HolidayDepartment_PublicId", IsUnique = true)]
public partial class HolidayDepartment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long HolidayId { get; set; }

    public long DepartmentId { get; set; }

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
    [InverseProperty("HolidayDepartments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("HolidayDepartments")]
    public virtual Department Department { get; set; } = null!;

    [ForeignKey("HolidayId")]
    [InverseProperty("HolidayDepartments")]
    public virtual Holiday Holiday { get; set; } = null!;
}
