using Hrms.Models.Offboarding;

namespace Hrms.Services.Interface;

public interface IFinalSettlementService
{
    /// <summary>
    /// Calculates eligible salary using the existing payroll calculation coordinator for the
    /// confirmed LWD period and maps GrossEarnings into the pending_salary settlement line.
    /// </summary>
    Task<PeopleSettlementDto> CalculateFromPayrollAsync(Guid offboardingId, CancellationToken cancellationToken);
}
