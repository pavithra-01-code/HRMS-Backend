using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
}
