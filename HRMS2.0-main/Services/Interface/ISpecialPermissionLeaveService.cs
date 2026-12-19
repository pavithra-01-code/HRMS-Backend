#nullable enable
using Hrms.Models.Leave;
using Hrms.Services.Interface;

namespace Hrms.Services.Interface;

public interface ISpecialPermissionLeaveService
{
    Task<SplPolicyDto> GetPolicyAsync(short? leaveYear, CancellationToken cancellationToken);
    Task<SplPolicyDto> SavePolicyAsync(SaveSplPolicyDto dto, CancellationToken cancellationToken);
    Task<SplLookupsDto> GetLookupsAsync(short? leaveYear, CancellationToken cancellationToken);

    Task<IReadOnlyList<SplLeaderEligibilityDto>> GetEligibleLeadersAsync(short? leaveYear, CancellationToken cancellationToken);
    Task<SplLeaderEligibilityDto> AddOrUpdateEligibleLeaderAsync(SaveSplLeaderEligibilityDto dto, CancellationToken cancellationToken);
    Task RemoveEligibleLeaderAsync(Guid id, string? reason, CancellationToken cancellationToken);
    Task<SplSeedInitialLeadersResultDto> SeedInitialLeadersAsync(CancellationToken cancellationToken);

    Task<SplEntitlementGrantDto> GrantEntitlementAsync(GrantSplEntitlementDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<SplEntitlementGrantDto>> GetEntitlementGrantsAsync(short? leaveYear, CancellationToken cancellationToken);

    Task<SplLeadershipDashboardDto> GetLeadershipDashboardAsync(short? leaveYear, CancellationToken cancellationToken);
    Task<IReadOnlyList<SplEmployeeLookupDto>> SearchRecipientsAsync(string? search, short? leaveYear, CancellationToken cancellationToken);

    Task<SplTransferDto> CreateTransferAsync(CreateSplTransferDto dto, CancellationToken cancellationToken);
    Task<SplTransferDto> ApproveTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken);
    Task<SplTransferDto> RejectTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken);
    Task<SplTransferDto> CancelTransferAsync(Guid id, SplTransferDecisionDto dto, CancellationToken cancellationToken);
    Task<SplTransferDto> ReverseTransferAsync(Guid id, ReverseSplTransferDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<SplTransferDto>> GetTransferHistoryAsync(short? leaveYear, Guid? leaderId, Guid? recipientId, string? status, CancellationToken cancellationToken);

    Task<MySplSummaryDto> GetMySplSummaryAsync(short? leaveYear, CancellationToken cancellationToken);
    Task<IReadOnlyList<SplTransactionDto>> GetTransactionHistoryAsync(Guid? employeeId, short? leaveYear, CancellationToken cancellationToken);

    Task<SplReportDto> GetAdminReportAsync(SplReportFilterRequest filter, CancellationToken cancellationToken);
    Task<(byte[] Content, string ContentType, string FileName)> ExportAdminReportCsvAsync(SplReportFilterRequest filter, CancellationToken cancellationToken);

    // Leave application & approval lifecycle hooks (called by MyLeaveService and LeaveApprovalService)
    Task<bool> IsSplLeaveTypeAsync(long companyId, long leaveTypeId, CancellationToken cancellationToken);
    Task<decimal> GetAvailableUnexpiredSplAsync(long companyId, long employeeId, short leaveYear, DateOnly asOfDate, CancellationToken cancellationToken);
    Task ReserveForLeaveRequestAsync(long companyId, long employeeId, long leaveRequestId, short leaveYear, DateOnly startDate, DateOnly endDate, decimal days, CancellationToken cancellationToken);
    Task ConsumeForApprovedLeaveAsync(long companyId, long employeeId, long leaveRequestId, short leaveYear, decimal days, long? actorUserId, CancellationToken cancellationToken);
    Task ReleaseForRejectedOrCancelledLeaveAsync(long companyId, long employeeId, long leaveRequestId, short leaveYear, decimal days, bool wasApproved, long? actorUserId, CancellationToken cancellationToken);
}
