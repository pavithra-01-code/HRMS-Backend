-- Extend break policy + daily summary for max duration, daily grace mode, department scope, beyond-grace metrics.
-- Idempotent. Also applied by AttendanceSchemaPatchHostedService.

IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'MaximumMinutes') IS NULL
    ALTER TABLE [att].[ShiftBreakConfiguration] ADD [MaximumMinutes] int NOT NULL
        CONSTRAINT [DF_att_ShiftBreakConfiguration_MaximumMinutes] DEFAULT (0);
GO

IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'DailyGraceMinutes') IS NULL
    ALTER TABLE [att].[ShiftBreakConfiguration] ADD [DailyGraceMinutes] int NOT NULL
        CONSTRAINT [DF_att_ShiftBreakConfiguration_DailyGraceMinutes] DEFAULT (0);
GO

IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'GraceMode') IS NULL
    ALTER TABLE [att].[ShiftBreakConfiguration] ADD [GraceMode] nvarchar(20) NOT NULL
        CONSTRAINT [DF_att_ShiftBreakConfiguration_GraceMode] DEFAULT (N'DailyTotal');
GO

IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'ApplicableDepartmentIds') IS NULL
    ALTER TABLE [att].[ShiftBreakConfiguration] ADD [ApplicableDepartmentIds] nvarchar(2000) NULL;
GO

IF COL_LENGTH(N'att.EmployeeBreakDailySummary', N'TotalGraceMinutes') IS NULL
    ALTER TABLE [att].[EmployeeBreakDailySummary] ADD [TotalGraceMinutes] int NOT NULL
        CONSTRAINT [DF_att_EmployeeBreakDailySummary_TotalGrace] DEFAULT (0);
GO

IF COL_LENGTH(N'att.EmployeeBreakDailySummary', N'BeyondGraceMinutes') IS NULL
    ALTER TABLE [att].[EmployeeBreakDailySummary] ADD [BeyondGraceMinutes] int NOT NULL
        CONSTRAINT [DF_att_EmployeeBreakDailySummary_BeyondGrace] DEFAULT (0);
GO

-- Backfill maximum minutes where unset.
UPDATE [att].[ShiftBreakConfiguration]
SET [MaximumMinutes] = [AllowedMinutes] + [GraceMinutes]
WHERE [MaximumMinutes] = 0 AND ([AllowedMinutes] + [GraceMinutes]) > 0;
GO
