namespace Hrms.Services.Implementation.Identity;

/// <summary>Active legal-entity context bound to a session / JWT / refresh token.</summary>
public sealed record EntitySessionContext(
    long? GlobalIdentityId,
    Guid? GlobalIdentityPublicId,
    long? LegalEntityId,
    Guid? LegalEntityPublicId,
    string? LegalEntityName,
    string? CountryCode);
