#nullable enable
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

/// <summary>Company module on/off switches under [sec].</summary>
public partial class HrmsDbContext
{
    public virtual DbSet<CompanyModuleSetting> CompanyModuleSettings { get; set; } = null!;
}
