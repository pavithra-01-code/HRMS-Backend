using Hrms.Models.Identity;

namespace Hrms.Services.Interface;

public interface IUserEntityAccessAdminService
{
    Task<IReadOnlyList<AdminLegalEntityDto>> ListCompanyLegalEntitiesAsync(CancellationToken cancellationToken);

    Task<UserEntityAccessMatrixDto> GetUserEntityAccessAsync(Guid userPublicId, CancellationToken cancellationToken);

    Task<UserEntityAccessRowDto> GrantAsync(GrantUserEntityAccessRequest request, CancellationToken cancellationToken);

    Task<UserEntityAccessRowDto> RevokeAsync(RevokeUserEntityAccessRequest request, CancellationToken cancellationToken);
}