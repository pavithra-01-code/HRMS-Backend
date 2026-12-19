#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeGroupMember", Schema = "pay")]
public class EmployeeGroupMember
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeGroupId { get; set; }

    public long EmployeeId { get; set; }

    public bool IsDeleted { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }
}
