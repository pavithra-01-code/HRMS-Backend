-- Idempotent: Leave Policy approval flags (also applied by AttendanceSchemaPatchHostedService).
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'lve.LeavePolicy', N'ApprovalJson') IS NULL
BEGIN
    ALTER TABLE [lve].[LeavePolicy] ADD [ApprovalJson] nvarchar(max) NOT NULL
        CONSTRAINT [DF_lve_LeavePolicy_ApprovalJson]
        DEFAULT (N'{"required":true,"managerApproval":true,"hrApproval":false}');
END
GO
