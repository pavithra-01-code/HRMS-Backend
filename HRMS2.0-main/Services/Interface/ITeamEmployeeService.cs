#nullable enable
using Hrms.Models.Team;

namespace Hrms.Services.Interface;

public interface ITeamEmployeeService
{
    Task<IReadOnlyList<TeamEmployeeRowDto>> ListAsync(TeamEmployeeListFilter filter, CancellationToken cancellationToken);
}
