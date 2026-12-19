#nullable enable
namespace Hrms.Services.Implementation.Payroll.CompanyLoan;

/// <summary>Company-scoped accessor for Company Loan APIs (loan-only; no Global Tax dependency).</summary>
public interface ICurrentUserCompanyScope
{
    long CompanyId { get; }
    long? UserId { get; }
    bool IsSystemAdmin { get; }
    IReadOnlyList<string> Roles { get; }
    IReadOnlySet<string> Permissions { get; }
}

public sealed class CurrentUserCompanyScope(Hrms.Services.Interface.ICurrentUserService currentUser) : ICurrentUserCompanyScope
{
    public long CompanyId => currentUser.CompanyId
        ?? throw new InvalidOperationException("Company context is required.");
    public long? UserId => currentUser.UserId;
    public bool IsSystemAdmin => currentUser.IsSystemAdmin;
    public IReadOnlyList<string> Roles => currentUser.Roles;
    public IReadOnlySet<string> Permissions => currentUser.Permissions;
}
