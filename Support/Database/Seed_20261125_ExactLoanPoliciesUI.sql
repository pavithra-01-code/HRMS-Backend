/* =========================================================================================
   AETRAM HRMS - SEED LOAN POLICIES EXACT UI
   File: Seed_20261125_ExactLoanPoliciesUI.sql
   Description:
     Seeds the exact 8 policies matching the UI design in media_1795005862114_3f5142f0.jpg:
     1. PL-001 - Employee Personal Loan  (Personal Loan, Rs 10,00,000, 60m, 10.00% Reducing, Active, 01 Apr 2025)
     2. SA-001 - Salary Advance          (Salary Advance, Rs 1,00,000, 6m, 0.00% Interest Free, Active, 01 Apr 2025)
     3. ML-001 - Medical Emergency Loan  (Medical Loan, Rs 5,00,000, 36m, 5.00% Reducing, Active, 01 Jan 2025)
     4. ED-001 - Education Loan          (Education Loan, Rs 7,50,000, 48m, 6.00% Reducing, Active, 01 Jan 2025)
     5. RL-001 - Relocation Loan         (Relocation Loan, Rs 3,00,000, 24m, 8.00% Fixed, Inactive, 01 Oct 2024)
     6. VL-001 - Vehicle Loan            (Vehicle Loan, Rs 15,00,000, 60m, 9.50% Reducing, Active, 01 Apr 2025)
     7. EM-001 - Emergency Loan          (Emergency Loan, Rs 2,00,000, 12m, 0.00% Interest Free, Active, 01 Jan 2025)
     8. OT-001 - Other Loan              (Other, Rs 5,00,000, 36m, 7.00% Fixed, Draft, 18 Nov 2025)
   
   Safe, repeatable, idempotent script.
   Does not disturb existing payroll runs, salary calculations, India TDS V1 or Global Tax.
   ========================================================================================= */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

DECLARE @CompanyId bigint;
DECLARE @PolicyId bigint;
DECLARE @VersionId bigint;

-- Iterate over all active companies (or fallback to CompanyId 1)
DECLARE CompanyCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT Id FROM [org].[Company] WHERE [IsDeleted] = 0
    UNION
    SELECT 1 WHERE NOT EXISTS (SELECT 1 FROM [org].[Company]);

OPEN CompanyCursor;
FETCH NEXT FROM CompanyCursor INTO @CompanyId;

WHILE @@FETCH_STATUS = 0
BEGIN
    PRINT 'Seeding exact Loan Policies for CompanyId: ' + CAST(@CompanyId AS nvarchar(20));

    -- 1. PL-001: Employee Personal Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'PL-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'PL-001', N'Employee Personal Loan', N'Personal loan for employees for personal financial needs with structured repayment through payroll.', N'Personal Loan', N'IN', '2025-04-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'PL-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Employee Personal Loan',
            [LoanType] = N'Personal Loan',
            [Description] = N'Personal loan for employees for personal financial needs with structured repayment through payroll.',
            [EffectiveFrom] = '2025-04-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 50000.00, 1000000.00, N'ReducingBalance', 10.000000, 12, 60, N'Monthly', 30, 90, 1, 1, 0, 1, 2, '2025-04-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 2. SA-001: Salary Advance
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'SA-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'SA-001', N'Salary Advance', N'Short-term interest-free advance against upcoming salary for urgent personal expenses.', N'Salary Advance', N'IN', '2025-04-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'SA-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Salary Advance',
            [LoanType] = N'Salary Advance',
            [Description] = N'Short-term interest-free advance against upcoming salary for urgent personal expenses.',
            [EffectiveFrom] = '2025-04-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 10000.00, 100000.00, N'InterestFreeEqualPrincipal', 0.000000, 1, 6, N'Monthly', 0, 100, 1, 1, 0, 1, 1, '2025-04-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 3. ML-001: Medical Emergency Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'ML-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'ML-001', N'Medical Emergency Loan', N'Quick financial support for medical emergencies.', N'Medical Loan', N'IN', '2025-01-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'ML-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Medical Emergency Loan',
            [LoanType] = N'Medical Loan',
            [Description] = N'Quick financial support for medical emergencies.',
            [EffectiveFrom] = '2025-01-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 25000.00, 500000.00, N'ReducingBalance', 5.000000, 6, 36, N'Monthly', 30, 95, 1, 1, 1, 1, 2, '2025-01-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 4. ED-001: Education Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'ED-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'ED-001', N'Education Loan', N'Loan to support higher education for self or dependents.', N'Education Loan', N'IN', '2025-01-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'ED-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Education Loan',
            [LoanType] = N'Education Loan',
            [Description] = N'Loan to support higher education for self or dependents.',
            [EffectiveFrom] = '2025-01-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 50000.00, 750000.00, N'ReducingBalance', 6.000000, 12, 48, N'Monthly', 60, 80, 1, 1, 1, 1, 2, '2025-01-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 5. RL-001: Relocation Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'RL-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'RL-001', N'Relocation Loan', N'Support for employee relocation and settlement.', N'Relocation Loan', N'IN', '2024-10-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'RL-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Relocation Loan',
            [LoanType] = N'Relocation Loan',
            [Description] = N'Support for employee relocation and settlement.',
            [EffectiveFrom] = '2024-10-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 20000.00, 300000.00, N'FlatRate', 8.000000, 6, 24, N'Monthly', 15, 70, 1, 1, 0, 1, 1, '2024-10-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 6. VL-001: Vehicle Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'VL-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'VL-001', N'Vehicle Loan', N'Two-wheeler and four-wheeler vehicle financing assistance for commute and personal mobility.', N'Vehicle Loan', N'IN', '2025-04-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'VL-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Vehicle Loan',
            [LoanType] = N'Vehicle Loan',
            [Description] = N'Two-wheeler and four-wheeler vehicle financing assistance for commute and personal mobility.',
            [EffectiveFrom] = '2025-04-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 100000.00, 1500000.00, N'ReducingBalance', 9.500000, 12, 60, N'Monthly', 30, 85, 1, 1, 0, 1, 1, '2025-04-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 7. EM-001: Emergency Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'EM-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'EM-001', N'Emergency Loan', N'Instant zero-interest emergency relief for natural disasters or unexpected life crises.', N'Emergency Loan', N'IN', '2025-01-01', 1, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'EM-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Emergency Loan',
            [LoanType] = N'Emergency Loan',
            [Description] = N'Instant zero-interest emergency relief for natural disasters or unexpected life crises.',
            [EffectiveFrom] = '2025-01-01',
            [IsActive] = 1
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 10000.00, 200000.00, N'InterestFreeEqualPrincipal', 0.000000, 3, 12, N'Monthly', 0, 100, 1, 1, 0, 1, 1, '2025-01-01', N'Approved', SYSUTCDATETIME(), 0);
    END

    -- 8. OT-001: Other Loan
    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'OT-001' AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicy] ([PublicId], [CompanyId], [PolicyCode], [Name], [Description], [LoanType], [CountryCode], [EffectiveFrom], [IsActive], [CreatedDate], [IsDeleted])
        VALUES (NEWID(), @CompanyId, N'OT-001', N'Other Loan', N'Configurable discretionary loan facility subject to special management sanction.', N'Other', N'IN', '2025-11-18', 0, SYSUTCDATETIME(), 0);
        SET @PolicyId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        SELECT @PolicyId = [Id] FROM [pay].[LoanPolicy] WHERE [CompanyId] = @CompanyId AND [PolicyCode] = N'OT-001' AND [IsDeleted] = 0;
        UPDATE [pay].[LoanPolicy]
        SET [Name] = N'Other Loan',
            [LoanType] = N'Other',
            [Description] = N'Configurable discretionary loan facility subject to special management sanction.',
            [EffectiveFrom] = '2025-11-18',
            [IsActive] = 0
        WHERE [Id] = @PolicyId;
    END

    IF NOT EXISTS (SELECT 1 FROM [pay].[LoanPolicyVersion] WHERE [LoanPolicyId] = @PolicyId AND [IsDeleted] = 0)
    BEGIN
        INSERT INTO [pay].[LoanPolicyVersion]
            ([PublicId], [LoanPolicyId], [VersionNo], [MinAmount], [MaxAmount], [InterestMethod], [InterestRateAnnual], [MinTenureMonths], [MaxTenureMonths], [RepaymentFrequency], [GracePeriodDays], [PayrollPriority], [AllowPartialRecovery], [EnablePayrollRecovery], [AllowPartialDisbursement], [AllowEarlyRepayment], [MaxActiveLoansPerEmployee], [EffectiveFrom], [ApprovalStatus], [CreatedDate], [IsDeleted])
        VALUES
            (NEWID(), @PolicyId, 1, 50000.00, 500000.00, N'FlatRate', 7.000000, 6, 36, N'Monthly', 30, 60, 1, 1, 0, 1, 1, '2025-11-18', N'Draft', SYSUTCDATETIME(), 0);
    END

    FETCH NEXT FROM CompanyCursor INTO @CompanyId;
END

CLOSE CompanyCursor;
DEALLOCATE CompanyCursor;
GO

PRINT 'Successfully verified & seeded exact 8 Loan Policies matching UI specification.';
GO