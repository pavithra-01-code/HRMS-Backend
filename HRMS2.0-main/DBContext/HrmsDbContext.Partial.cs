using System.Linq.Expressions;
using Hrms.Entities;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    private readonly ICurrentUserService? _currentUser;

    public HrmsDbContext(DbContextOptions<HrmsDbContext> options, ICurrentUserService currentUser)
        : this(options)
    {
        _currentUser = currentUser;
    }

    public long FilterCompanyId => _currentUser?.CompanyId ?? 0;
    public bool FilterIsSystemAdmin => _currentUser?.IsSystemAdmin ?? false;

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var version = entityType.FindProperty("VersionNo");
            if (version?.ClrType == typeof(byte[]))
            {
                version.ValueGenerated = ValueGenerated.OnAddOrUpdate;
                version.IsConcurrencyToken = true;
            }

            var clr = entityType.ClrType;
            if (entityType.FindProperty("IsDeleted") is not null)
                modelBuilder.Entity(clr).HasQueryFilter("SoftDelete", SoftDeleteFilter(clr));

            if (entityType.FindProperty("CompanyId") is not null)
                modelBuilder.Entity(clr).HasQueryFilter("Tenant", TenantFilter(clr));
        }

        modelBuilder.Entity<AttendanceRequestSetting>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.IsEnabled).HasDefaultValue(true);
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
        });
        modelBuilder.Entity<AttendanceRequestPolicy>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.IsActive).HasDefaultValue(true);
            entity.Property(row => row.RulesJson).HasDefaultValue("{}");
            entity.Property(row => row.ReminderJson).HasDefaultValue("{}");
            entity.Property(row => row.ApprovalJson).HasDefaultValue("{}");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.RequestType, row.Code }).IsUnique();
            entity.HasMany(row => row.Assignments)
                .WithOne(row => row.AttendanceRequestPolicy)
                .HasForeignKey(row => row.AttendanceRequestPolicyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<AttendanceRequestPolicyAssignment>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.IsActive).HasDefaultValue(true);
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => row.AttendanceRequestPolicyId);
        });
        modelBuilder.Entity<AttendanceRequestReminderLog>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.EmployeeId, row.RequestType, row.SourceKey, row.ReminderKey }).IsUnique();
        });
        modelBuilder.Entity<VendorPunchQueueItem>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.Status).HasDefaultValue("Queued");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
        });
        modelBuilder.Entity<CandidateScreening>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
        });
        modelBuilder.Entity<WorkforceOperation>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
        });
        modelBuilder.Entity<ShiftBreakConfiguration>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.ConfigurationName).HasDefaultValue("Default");
            entity.Property(row => row.GraceMinutes).HasDefaultValue(0);
            entity.Property(row => row.IsActive).HasDefaultValue(true);
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.ShiftId, row.IsActive });
        });
        modelBuilder.Entity<EmployeeBreakLog>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.Status).HasDefaultValue("Active");
            entity.Property(row => row.BreakSessionNumber).HasDefaultValue(1);
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.EmployeeId, row.AttendanceDate });
        });
        modelBuilder.Entity<EmployeeBreakDailySummary>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.Status).HasDefaultValue("NotRecorded");
            entity.Property(row => row.ReviewStatus).HasDefaultValue("Open");
            entity.Property(row => row.CalculatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.EmployeeId, row.AttendanceDate }).IsUnique();
        });
        modelBuilder.Entity<AttendanceEventNote>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newid())");
            entity.Property(row => row.Label).HasDefaultValue("Note");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => new { row.CompanyId, row.EmployeeId, row.AttendanceDate });
        });
        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.Property(row => row.PublicId).HasDefaultValueSql("(newsequentialid())");
            entity.Property(row => row.CreatedDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.HasIndex(row => row.TokenHash).IsUnique();
        });
    }

    LambdaExpression SoftDeleteFilter(Type type)
    {
        var parameter = Expression.Parameter(type, "e");
        var body = Expression.Equal(Expression.Property(parameter, "IsDeleted"), Expression.Constant(false));
        return Expression.Lambda(body, parameter);
    }

    LambdaExpression TenantFilter(Type type)
    {
        var method = typeof(HrmsDbContext).GetMethod(nameof(TenantFilterOf), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .MakeGenericMethod(type);
        return (LambdaExpression)method.Invoke(this, null)!;
    }

    Expression<Func<T, bool>> TenantFilterOf<T>() where T : class =>
        e => FilterIsSystemAdmin || EF.Property<long>(e, "CompanyId") == FilterCompanyId;
}
