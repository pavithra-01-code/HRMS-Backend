#nullable enable
using Hrms.Models.Common;
using Hrms.Models.Time;

namespace Hrms.Services.Interface;

public interface IAttendanceRequestPolicyService
{
    Task EnsureSchemaSeededAsync(CancellationToken cancellationToken);
    Task<PagedResult<AttendanceRequestPolicyRowDto>> SearchAsync(AttendanceRequestPolicyListFilter filter, CancellationToken cancellationToken);
    Task<AttendanceRequestPolicyDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<AttendanceRequestPolicyDetailDto> SaveAsync(Guid? id, SaveAttendanceRequestPolicyDto dto, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<AttendanceRequestPolicyDetailDto> DuplicateAsync(Guid id, CancellationToken cancellationToken);
    Task<AttendanceRequestPolicyAssignmentDto> AddAssignmentAsync(Guid policyId, SaveAttendanceRequestPolicyAssignmentDto dto, CancellationToken cancellationToken);
    Task DeleteAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<EffectiveAttendanceRequestPolicyDto?> ResolveEffectiveAsync(long companyId, long employeeId, string requestType, DateOnly asOf, CancellationToken cancellationToken);
    Task ValidateSubmissionAsync(long companyId, long employeeId, string requestType, DateOnly attendanceDate, DateOnly? endDate, string? reason, int windowMinutes, CancellationToken cancellationToken);
}
