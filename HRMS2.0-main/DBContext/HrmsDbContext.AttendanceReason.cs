using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<AttendanceReason> AttendanceReasons { get; set; }
}
