using Hrms.Services.Interface;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Validates that a requested gp.LegalEntity belongs to the active company session
/// and matches the authenticated LegalEntityId when the session is entity-bound.
/// Frontend headers (X-Legal-Entity-Id) are never authoritative — JWT/session only.
/// </summary>
public static class LegalEntityScope
{
    public static void EnsureAuthorized(ICurrentUserService currentUser, long companyId, long legalEntityId)
    {
        if (currentUser.IsSystemAdmin)
            return;

        if (currentUser.CompanyId is long activeCompany && activeCompany != companyId)
            throw new UnauthorizedAccessException("Legal entity is outside the active company.");

        if (currentUser.LegalEntityId is not long activeLe)
            throw new UnauthorizedAccessException("Active legal entity is required.");

        if (activeLe != legalEntityId)
            throw new UnauthorizedAccessException("Legal entity is outside the active entity session.");
    }

    public static void EnsureAuthorizedPublic(ICurrentUserService currentUser, Guid companyPublicId, Guid legalEntityPublicId, Guid activeCompanyPublicId)
    {
        if (currentUser.IsSystemAdmin)
            return;

        if (companyPublicId != activeCompanyPublicId)
            throw new UnauthorizedAccessException("Legal entity is outside the active company.");

        if (currentUser.LegalEntityPublicId is not Guid activeLe)
            throw new UnauthorizedAccessException("Active legal entity is required.");

        if (activeLe != legalEntityPublicId)
            throw new UnauthorizedAccessException("Legal entity is outside the active entity session.");
    }

    /// <summary>
    /// Non-admin callers must have a bound LegalEntityId. Does not open company-wide access.
    /// </summary>
    public static void EnsureSessionBound(ICurrentUserService currentUser)
    {
        if (currentUser.IsSystemAdmin)
            return;
        if (currentUser.LegalEntityId is null)
            throw new UnauthorizedAccessException("Active legal entity is required.");
    }

    /// <summary>
    /// Session legal entity filter: null means system-admin (no LE filter); otherwise the bound id.
    /// Never returns a sentinel that means "all company entities" for non-admins.
    /// </summary>
    public static long? SessionLegalEntityFilter(ICurrentUserService currentUser)
    {
        if (currentUser.IsSystemAdmin)
            return null;
        if (currentUser.LegalEntityId is long id)
            return id;
        throw new UnauthorizedAccessException("Active legal entity is required.");
    }

    /// <summary>
    /// Session country filter for Global Payroll catalogs.
    /// Null = system admin (all countries). Non-admins must have JWT CountryCode.
    /// Super Admin role without IsSystemAdmin is still country-bound when LE session is set —
    /// only <see cref="ICurrentUserService.IsSystemAdmin"/> sees every country.
    /// </summary>
    public static string? SessionCountryFilter(ICurrentUserService currentUser)
    {
        if (currentUser.IsSystemAdmin)
            return null;
        if (string.IsNullOrWhiteSpace(currentUser.CountryCode))
            throw new UnauthorizedAccessException("Active legal entity country is required.");
        return currentUser.CountryCode.Trim().ToUpperInvariant();
    }

    /// <summary>
    /// For list APIs: non-admins always get session country (client "all"/other country ignored).
    /// System admins keep the requested filter (null/all = no filter).
    /// </summary>
    public static string? ResolveListCountryCode(ICurrentUserService currentUser, string? requestedCountryCode)
    {
        var session = SessionCountryFilter(currentUser);
        if (session is not null)
            return session;

        if (string.IsNullOrWhiteSpace(requestedCountryCode)
            || string.Equals(requestedCountryCode, "all", StringComparison.OrdinalIgnoreCase))
            return null;

        return requestedCountryCode.Trim().ToUpperInvariant();
    }

    public static void EnsureCountryInSession(ICurrentUserService currentUser, string? resourceCountryCode)
    {
        var session = SessionCountryFilter(currentUser);
        if (session is null)
            return;
        if (string.IsNullOrWhiteSpace(resourceCountryCode)
            || !resourceCountryCode.Trim().Equals(session, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Resource is outside the active legal entity country.");
    }

    /// <summary>
    /// Components may apply to multiple countries via JSON list — session country must be included.
    /// </summary>
    public static void EnsureCountryApplicabilityInSession(
        ICurrentUserService currentUser,
        IEnumerable<string>? countryCodes)
    {
        var session = SessionCountryFilter(currentUser);
        if (session is null)
            return;
        if (countryCodes is null
            || !countryCodes.Any(c => c.Equals(session, StringComparison.OrdinalIgnoreCase)))
            throw new UnauthorizedAccessException("Resource is outside the active legal entity country.");
    }
}
