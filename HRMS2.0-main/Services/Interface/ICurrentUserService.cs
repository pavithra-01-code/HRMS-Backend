using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace Hrms.Services.Interface;

public interface ICurrentUserService
{
    bool IsAuthenticated { get; }
    long? UserId { get; }
    long? CompanyId { get; }
    Guid? PublicUserId { get; }
    Guid? PublicCompanyId { get; }
    long? GlobalIdentityId { get; }
    Guid? GlobalIdentityPublicId { get; }
    long? LegalEntityId { get; }
    Guid? LegalEntityPublicId { get; }
    string? CountryCode { get; }
    long? SessionId { get; }
    bool IsSystemAdmin { get; }
    bool IsSelfServiceOnly { get; }
    bool IsLineManagerOnly { get; }
    IReadOnlyList<string> Roles { get; }
    IReadOnlySet<string> Permissions { get; }
}

public interface IAuthService
{
    Task<AuthResult> LoginAsync(string email, string password, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<AuthResult> RefreshAsync(string refreshToken, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);
    Task<MeDto> GetMeAsync(CancellationToken cancellationToken);
    Task RequestPasswordResetAsync(string email, string? ip, CancellationToken cancellationToken);
    Task ResetPasswordAsync(string token, string newPassword, string confirmPassword, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuthorizedEntityDto>> ListAuthorizedEntitiesAsync(CancellationToken cancellationToken);
    Task<AuthResult> SwitchEntityAsync(Guid companyId, Guid? legalEntityId, string? refreshToken, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<AuthResult> SelectEntityAsync(string selectionToken, Guid companyId, Guid? legalEntityId, string? ip, string? userAgent, CancellationToken cancellationToken);
}

public sealed record AuthResult(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresUtc,
    MeDto User,
    bool RequiresEntitySelection = false,
    string? SelectionToken = null,
    IReadOnlyList<AuthorizedEntityDto>? AvailableEntities = null);

public sealed record AuthorizedEntityDto(
    Guid CompanyId,
    string CompanyName,
    Guid? LegalEntityId,
    string? LegalEntityName,
    string? CountryCode,
    Guid UserId);

public sealed record MeDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    Guid CompanyId,
    string CompanyName,
    bool IsSystemAdmin,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Roles,
    bool IsSelfServiceOnly,
    bool IsLineManagerOnly,
    Guid? GlobalIdentityId = null,
    Guid? LegalEntityId = null,
    string? LegalEntityName = null,
    string? CountryCode = null,
    IReadOnlyList<AuthorizedEntityDto>? AvailableEntities = null);

public interface ICrudService<TDto, TListDto, TCreateDto, TUpdateDto>
{
    Task<TDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Hrms.Models.Common.PagedResult<TListDto>> GetPagedAsync(Hrms.Models.Common.PagedRequest request, CancellationToken cancellationToken);
    Task<TDto> CreateAsync(TCreateDto dto, CancellationToken cancellationToken);
    Task<TDto> UpdateAsync(Guid id, TUpdateDto dto, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task RestoreAsync(Guid id, CancellationToken cancellationToken);
    Task<Hrms.Models.Common.PagedResult<TListDto>> SearchAsync(Hrms.Models.Common.PagedRequest request, CancellationToken cancellationToken);
}

public interface IEmployeeContextResolver
{
    Task<Hrms.Entities.Employee?> TryAsync(CancellationToken cancellationToken);
    Task<Hrms.Entities.Employee> RequireAsync(CancellationToken cancellationToken);
}
