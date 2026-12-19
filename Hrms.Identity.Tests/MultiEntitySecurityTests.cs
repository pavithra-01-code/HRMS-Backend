using Hrms.Services.Implementation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Xunit;

namespace Hrms.Identity.Tests;

public sealed class LegalEntityScopeTests
{
    [Fact]
    public void Rejects_legal_entity_outside_active_company()
    {
        var user = new FakeCurrentUser { CompanyId = 10, LegalEntityId = 100 };
        Assert.Throws<UnauthorizedAccessException>(() =>
            LegalEntityScope.EnsureAuthorized(user, companyId: 11, legalEntityId: 100));
    }

    [Fact]
    public void Rejects_legal_entity_outside_active_entity_session()
    {
        var user = new FakeCurrentUser { CompanyId = 10, LegalEntityId = 100 };
        Assert.Throws<UnauthorizedAccessException>(() =>
            LegalEntityScope.EnsureAuthorized(user, companyId: 10, legalEntityId: 200));
    }

    [Fact]
    public void Allows_matching_company_and_legal_entity()
    {
        var user = new FakeCurrentUser { CompanyId = 10, LegalEntityId = 100 };
        LegalEntityScope.EnsureAuthorized(user, companyId: 10, legalEntityId: 100);
    }

    [Fact]
    public void Rejects_non_admin_without_active_legal_entity()
    {
        var user = new FakeCurrentUser { CompanyId = 10, LegalEntityId = null };
        Assert.Throws<UnauthorizedAccessException>(() =>
            LegalEntityScope.EnsureAuthorized(user, companyId: 10, legalEntityId: 100));
    }

    [Fact]
    public void System_admin_bypasses_entity_checks()
    {
        var user = new FakeCurrentUser { IsSystemAdmin = true, CompanyId = 10, LegalEntityId = 100 };
        LegalEntityScope.EnsureAuthorized(user, companyId: 99, legalEntityId: 999);
    }

    [Fact]
    public void Manipulated_legal_entity_public_id_is_rejected()
    {
        // X-Legal-Entity-Id is frontend-only; server uses JWT LegalEntityPublicId.
        var company = Guid.NewGuid();
        var activeLe = Guid.NewGuid();
        var user = new FakeCurrentUser { LegalEntityPublicId = activeLe };
        Assert.Throws<UnauthorizedAccessException>(() =>
            LegalEntityScope.EnsureAuthorizedPublic(
                user,
                companyPublicId: company,
                legalEntityPublicId: Guid.NewGuid(),
                activeCompanyPublicId: company));
    }

    [Fact]
    public void Rejects_mismatched_public_legal_entity()
    {
        var activeCompany = Guid.NewGuid();
        var activeLe = Guid.NewGuid();
        var user = new FakeCurrentUser { LegalEntityPublicId = activeLe };
        Assert.Throws<UnauthorizedAccessException>(() =>
            LegalEntityScope.EnsureAuthorizedPublic(
                user,
                companyPublicId: activeCompany,
                legalEntityPublicId: Guid.NewGuid(),
                activeCompanyPublicId: activeCompany));
    }
}

public sealed class AuthClaimTypesTests
{
    [Fact]
    public void Entity_claim_types_are_stable()
    {
        Assert.Equal("gid", AuthClaimTypes.GlobalIdentityId);
        Assert.Equal("leid", AuthClaimTypes.LegalEntityId);
        Assert.Equal("cc", AuthClaimTypes.CountryCode);
        Assert.Equal("sid", AuthClaimTypes.SessionId);
    }
}

public sealed class MeDtoEntityContextTests
{
    [Fact]
    public void MeDto_preserves_entity_context_fields()
    {
        var companyId = Guid.NewGuid();
        var globalId = Guid.NewGuid();
        var legalId = Guid.NewGuid();
        var entities = new[]
        {
            new AuthorizedEntityDto(companyId, "ABS", legalId, "India LE", "IN", Guid.NewGuid()),
            new AuthorizedEntityDto(companyId, "ABS", Guid.NewGuid(), "UAE LE", "AE", Guid.NewGuid()),
        };

        var me = new MeDto(
            Guid.NewGuid(),
            "person@example.com",
            "A",
            "B",
            companyId,
            "ABS",
            false,
            ["dashboard.view"],
            ["Member"],
            true,
            false,
            globalId,
            legalId,
            "India LE",
            "IN",
            entities);

        Assert.Equal(globalId, me.GlobalIdentityId);
        Assert.Equal(legalId, me.LegalEntityId);
        Assert.Equal("IN", me.CountryCode);
        Assert.Equal(2, me.AvailableEntities!.Count);
        Assert.Contains(me.AvailableEntities, e => e.CountryCode == "AE");
    }
}

file sealed class FakeCurrentUser : ICurrentUserService
{
    public bool IsAuthenticated => UserId.HasValue;
    public long? UserId { get; set; } = 1;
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
    public IReadOnlyList<string> Roles { get; set; } = [];
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
}
