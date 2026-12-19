using Hrms.Access;
using Hrms.Services.Interface;

namespace Hrms.Services.Implementation;

public sealed class HttpCurrentUserService : ICurrentUserService
{
    readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> _roles = [];

    public bool IsAuthenticated => UserId.HasValue;
    public long? UserId { get; set; }
    public long? CompanyId { get; set; }
    public Guid? PublicUserId { get; set; }
    public Guid? PublicCompanyId { get; set; }
    public long? GlobalIdentityId { get; set; }
    public Guid? GlobalIdentityPublicId { get; set; }
    public long? LegalEntityId { get; set; }
    public Guid? LegalEntityPublicId { get; set; }
    public string? CountryCode { get; set; }
    public long? SessionId { get; set; }
    public bool IsSystemAdmin { get; set; }
    public bool IsSelfServiceOnly { get; set; }
    public bool IsLineManagerOnly { get; set; }
    public IReadOnlyList<string> Roles => _roles;
    public IReadOnlySet<string> Permissions => _permissions;

    public void Reset()
    {
        UserId = null;
        CompanyId = null;
        PublicUserId = null;
        PublicCompanyId = null;
        GlobalIdentityId = null;
        GlobalIdentityPublicId = null;
        LegalEntityId = null;
        LegalEntityPublicId = null;
        CountryCode = null;
        SessionId = null;
        IsSystemAdmin = false;
        IsSelfServiceOnly = false;
        IsLineManagerOnly = false;
        _roles.Clear();
        _permissions.Clear();
    }

    public void SetRoles(IEnumerable<string> names)
    {
        _roles.Clear();
        foreach (var name in names)
        {
            if (!string.IsNullOrWhiteSpace(name))
                _roles.Add(name);
        }
        IsSelfServiceOnly = AccessRules.IsSelfServiceOnly(IsSystemAdmin, _roles);
        IsLineManagerOnly = AccessRules.IsLineManagerOnly(IsSystemAdmin, _roles);
    }

    public void SetPermissions(IEnumerable<string> codes)
    {
        _permissions.Clear();
        foreach (var code in codes)
            _permissions.Add(code);
    }
}

public static class AuthClaimTypes
{
    public const string UserId = "uid";
    public const string CompanyId = "cid";
    public const string PublicCompanyId = "cpid";
    public const string IsSystemAdmin = "adm";
    public const string IsSelfService = "ess";
    public const string IsLineManager = "lm";
    public const string GlobalIdentityId = "gid";
    public const string GlobalIdentityPublicId = "gpid";
    public const string LegalEntityId = "leid";
    public const string LegalEntityPublicId = "lepid";
    public const string CountryCode = "cc";
    public const string SessionId = "sid";
}
