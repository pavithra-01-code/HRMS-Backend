namespace Hrms.Models.Identity;

public sealed record AdminLegalEntityDto(
    Guid LegalEntityId,
    string Code,
    string Name,
    string CountryCode,
    string CurrencyCode,
    string Status);

public sealed record UserEntityAccessRowDto(
    Guid LegalEntityId,
    string Code,
    string Name,
    string CountryCode,
    bool HasExplicitGrant,
    bool IsEffective,
    bool IsActive,
    string? LinkStatus,
    DateTime? GrantedAt,
    DateTime? RevokedAt,
    string? GrantReason,
    bool ViaEmployeeLink);

public sealed record UserEntityAccessMatrixDto(
    Guid UserId,
    string Email,
    string FullName,
    bool IsSystemAdmin,
    IReadOnlyList<UserEntityAccessRowDto> Rows);

public sealed record GrantUserEntityAccessRequest(
    Guid UserId,
    Guid LegalEntityId,
    string? GrantReason = null);

public sealed record RevokeUserEntityAccessRequest(
    Guid UserId,
    Guid LegalEntityId);