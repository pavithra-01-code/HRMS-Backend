/* Phase 6E: company leave-encashment settlement policy (salary basis + day divisor). */
IF OBJECT_ID(N'ofb.LeaveEncashmentSettlementPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[LeaveEncashmentSettlementPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeaveTypeId] bigint NULL,
        [MaxEncashableDays] decimal(10,2) NULL,
        [SalaryBasis] nvarchar(20) NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_SalaryBasis] DEFAULT (N'MASTER'),
        [DayDivisor] decimal(10,4) NOT NULL,
        [RoundDecimals] int NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_RoundDecimals] DEFAULT (2),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_IsActive] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_LeaveEncashmentSettlementPolicy_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [PK_ofb_LeaveEncashmentSettlementPolicy] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ofb_LeaveEncashmentSettlementPolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]),
        CONSTRAINT [FK_ofb_LeaveEncashmentSettlementPolicy_LeaveTypeId] FOREIGN KEY ([LeaveTypeId]) REFERENCES [lve].[LeaveType] ([Id])
    );

    CREATE UNIQUE INDEX [UX_ofb_LeaveEncashmentSettlementPolicy_PublicId]
        ON [ofb].[LeaveEncashmentSettlementPolicy] ([PublicId]);

    CREATE INDEX [IX_ofb_LeaveEncashmentSettlementPolicy_CompanyId]
        ON [ofb].[LeaveEncashmentSettlementPolicy] ([CompanyId], [IsActive])
        WHERE ([IsDeleted] = 0);
END
GO
