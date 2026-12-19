using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 1 exit initiation columns on ofb.Offboarding for older UAT databases.
/// </summary>
public sealed class OffboardingSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<OffboardingSchemaPatchHostedService> logger) : IHostedService
{
    const string Patch = """
        IF COL_LENGTH(N'ofb.Offboarding', N'InitiationType') IS NULL
            ALTER TABLE [ofb].[Offboarding] ADD [InitiationType] nvarchar(40) NULL;
        IF COL_LENGTH(N'ofb.Offboarding', N'PersonalMobile') IS NULL
            ALTER TABLE [ofb].[Offboarding] ADD [PersonalMobile] nvarchar(40) NULL;
        IF COL_LENGTH(N'ofb.Offboarding', N'NoticePeriodStatus') IS NULL
            ALTER TABLE [ofb].[Offboarding] ADD [NoticePeriodStatus] nvarchar(40) NULL;
        IF COL_LENGTH(N'ofb.Offboarding', N'DeclarationAcceptedAt') IS NULL
            ALTER TABLE [ofb].[Offboarding] ADD [DeclarationAcceptedAt] datetime2(3) NULL;

        IF OBJECT_ID(N'ofb.OffboardingParallelApproval', N'U') IS NULL
        BEGIN
            CREATE TABLE [ofb].[OffboardingParallelApproval] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [OffboardingId] bigint NOT NULL,
                [ApproverRole] nvarchar(40) NOT NULL,
                [ApproverEmployeeId] bigint NULL,
                [ApprovalStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ParallelApproval_Status] DEFAULT N'Pending',
                [Decision] nvarchar(40) NULL,
                [Remarks] nvarchar(1000) NULL,
                [AssignedAt] datetime2(3) NOT NULL,
                [ViewedAt] datetime2(3) NULL,
                [DecisionAt] datetime2(3) NULL,
                [AssignedByUserId] bigint NULL,
                [DecisionByUserId] bigint NULL,
                [ReassignedFromEmployeeId] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ParallelApproval_IsDeleted] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_ofb_OffboardingParallelApproval_Case_Role]
                ON [ofb].[OffboardingParallelApproval]([CompanyId], [OffboardingId], [ApproverRole])
                WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_ofb_OffboardingParallelApproval_Approver]
                ON [ofb].[OffboardingParallelApproval]([CompanyId], [ApproverEmployeeId], [ApprovalStatus]);
        END

        INSERT INTO [ofb].[OffboardingNoticePolicy]
            ([CompanyId], [SeparationType], [NoticeDays], [RequiresManagerReview])
        SELECT c.[Id], N'Redundancy', 0, 1
        FROM [org].[Company] c
        WHERE c.[IsDeleted] = 0
          AND NOT EXISTS (
              SELECT 1 FROM [ofb].[OffboardingNoticePolicy] p
              WHERE p.[CompanyId] = c.[Id] AND p.[SeparationType] = N'Redundancy' AND p.[IsDeleted] = 0);
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            await db.Database.ExecuteSqlRawAsync(Patch, cancellationToken);
            logger.LogInformation("Offboarding schema patch applied (exit initiation + declaration/notice status).");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Offboarding schema patch failed. Apply Support/Database columns manually if needed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
