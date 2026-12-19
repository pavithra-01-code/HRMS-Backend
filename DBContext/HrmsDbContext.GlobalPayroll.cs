using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<RefCountry> RefCountries { get; set; }
    public virtual DbSet<RefCurrency> RefCurrencies { get; set; }
    public virtual DbSet<PayrollLegalEntity> PayrollLegalEntities { get; set; }
    public virtual DbSet<EmployeeEmploymentAssignment> EmployeeEmploymentAssignments { get; set; }
    public virtual DbSet<PayrollCountryPack> PayrollCountryPacks { get; set; }
    public virtual DbSet<PayrollReportingFxRate> PayrollReportingFxRates { get; set; }
}
