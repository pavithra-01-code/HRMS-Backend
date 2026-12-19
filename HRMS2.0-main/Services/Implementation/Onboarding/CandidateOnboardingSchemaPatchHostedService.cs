using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.CandidateOnboarding;

/// <summary>Additive columns linking onboard invitations to ATS offers.</summary>
public sealed class CandidateOnboardingSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<CandidateOnboardingSchemaPatchHostedService> logger) : IHostedService
{
    static readonly string[] Statements =
    [
        """
        IF COL_LENGTH(N'onb.CandidateOnboardingInvitation', N'OfferLetterId') IS NULL
            ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD [OfferLetterId] bigint NULL;
        """,
        """
        IF COL_LENGTH(N'onb.CandidateOnboardingInvitation', N'JobApplicationId') IS NULL
            ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD [JobApplicationId] bigint NULL;
        """,
        """
        IF COL_LENGTH(N'onb.CandidateOnboardingInvitation', N'OfferLetterId') IS NOT NULL
        BEGIN
            IF NOT EXISTS (
                SELECT 1 FROM sys.indexes
                WHERE name = N'IX_onb_CandidateOnboardingInvitation_OfferLetterId'
                  AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
            BEGIN
                CREATE INDEX [IX_onb_CandidateOnboardingInvitation_OfferLetterId]
                ON [onb].[CandidateOnboardingInvitation]([OfferLetterId])
                WHERE [OfferLetterId] IS NOT NULL;
            END
        END
        """
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            foreach (var sql in Statements)
            {
                try
                {
                    await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Candidate onboarding schema statement failed.");
                }
            }
            logger.LogInformation("Candidate onboarding schema patch applied (OfferLetterId / JobApplicationId).");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Candidate onboarding schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
