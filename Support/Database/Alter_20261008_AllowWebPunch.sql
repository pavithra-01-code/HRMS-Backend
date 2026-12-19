-- Manager-approved WFH may optionally allow web check-in/out for the request date range.
IF COL_LENGTH(N'att.AttendanceRegularization', N'AllowWebPunch') IS NULL
    ALTER TABLE [att].[AttendanceRegularization] ADD [AllowWebPunch] bit NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_AllowWebPunch] DEFAULT (0);
GO
