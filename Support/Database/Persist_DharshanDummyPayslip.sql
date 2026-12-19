SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @Email nvarchar(256) = N'dharshan.c@aetraminfotech.com';
DECLARE @EmployeeId bigint, @CompanyId bigint;
SELECT @EmployeeId = u.EmployeeId, @CompanyId = u.CompanyId
FROM sec.[User] u
WHERE u.Email = @Email AND u.IsDeleted = 0;

IF @EmployeeId IS NULL THROW 50001, 'Member was not found.', 1;

-- Prefer this employee's own experience CTC when HRMS has no salary history of theirs.
DECLARE @OwnCtc decimal(18,2) = (
    SELECT TOP 1 LastCtc
    FROM emp.EmployeeExperience
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND LastCtc > 0
    ORDER BY EndDate DESC, Id DESC);

IF @OwnCtc IS NOT NULL
BEGIN
    UPDATE pay.EmployeeSalary
    SET EncryptedGrossSalary = CONVERT(nvarchar(50), @OwnCtc),
        EncryptedAnnualCtc = CONVERT(nvarchar(50), @OwnCtc * 12)
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND SalaryStatus = N'Active';
    UPDATE pay.PayrollLine
    SET MasterSalary = @OwnCtc
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND MasterSalary IS NOT NULL;
END

DECLARE @LineId bigint, @RunId bigint, @Master decimal(18,2), @Working decimal(18,2), @Worked decimal(18,2);
SELECT TOP 1
    @LineId = l.Id, @RunId = l.PayrollRunId,
    @Master = l.MasterSalary, @Working = l.WorkingDays, @Worked = l.DaysWorked
FROM pay.PayrollLine l
JOIN pay.Payslip p ON p.PayrollLineId = l.Id AND p.IsDeleted = 0
WHERE l.EmployeeId = @EmployeeId AND l.IsDeleted = 0
ORDER BY l.Id DESC;

IF @LineId IS NULL THROW 50003, 'Dummy payroll line was not found.', 1;
IF @Working IS NULL OR @Working <= 0 SET @Working = 30;
IF @Worked IS NULL OR @Worked < 0 SET @Worked = 0;
IF @Worked > @Working SET @Worked = @Working;
DECLARE @Factor decimal(18,8) = CASE WHEN @Working = 0 THEN 1 ELSE @Worked / @Working END;

IF OBJECT_ID('tempdb..#Pay') IS NOT NULL DROP TABLE #Pay;
CREATE TABLE #Pay (
    ComponentId bigint NOT NULL,
    Code nvarchar(50) NOT NULL,
    ComponentType nvarchar(30) NOT NULL,
    FormulaType nvarchar(30) NOT NULL,
    Amount decimal(18,2) NOT NULL,
    DisplayOrder int NOT NULL
);

DECLARE @Code nvarchar(50), @Type nvarchar(30), @Formula nvarchar(30), @Pct decimal(18,6),
        @PctOf nvarchar(50), @Fixed decimal(18,2), @Cap decimal(18,2), @Prorate bit,
        @Order int, @ComponentId bigint, @Paid decimal(18,2), @Unprorated decimal(18,2);

DECLARE earn CURSOR LOCAL FAST_FORWARD FOR
SELECT Id, Code, ComponentType, FormulaType, Percentage, PercentageOf, DefaultAmount, CapAmount, IsProratable, DisplayOrder
FROM pay.PayrollComponent
WHERE CompanyId = @CompanyId AND IsDeleted = 0 AND IsActive = 1
  AND ComponentType IN (N'Earning', N'Reimbursement')
  AND Code <> N'MASTER'
  AND FormulaType <> N'Balance'
ORDER BY DisplayOrder, Code;

OPEN earn;
FETCH NEXT FROM earn INTO @ComponentId, @Code, @Type, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @Unprorated = CASE
        WHEN @Formula = N'PercentOf' AND ISNULL(NULLIF(@PctOf, N''), N'MASTER') = N'MASTER'
            THEN @Master * ISNULL(@Pct, 0) / 100.0
        WHEN @Formula = N'PercentOf' THEN 0
        ELSE ISNULL(@Fixed, 0)
    END;
    SET @Paid = CASE WHEN @Prorate = 1 THEN @Unprorated * @Factor ELSE @Unprorated END;
    SET @Paid = ROUND(@Paid, 2);
    IF @Cap IS NOT NULL AND @Paid > @Cap SET @Paid = @Cap;
    INSERT INTO #Pay VALUES (@ComponentId, @Code, N'Earning', @Formula, @Paid, @Order);
    FETCH NEXT FROM earn INTO @ComponentId, @Code, @Type, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
END
CLOSE earn; DEALLOCATE earn;

DECLARE @UsedMaster decimal(18,2) = (
    SELECT ISNULL(SUM(CASE WHEN FormulaType = N'Balance' THEN 0
        WHEN Amount = 0 THEN 0
        ELSE ROUND(Amount / NULLIF(@Factor, 0), 2) END), 0)
    FROM #Pay);
DECLARE @Leftover decimal(18,2) = CASE WHEN @Master - @UsedMaster < 0 THEN 0 ELSE @Master - @UsedMaster END;

INSERT INTO #Pay (ComponentId, Code, ComponentType, FormulaType, Amount, DisplayOrder)
SELECT Id, Code, N'Earning', FormulaType,
       ROUND(CASE WHEN IsProratable = 1 THEN @Leftover * @Factor ELSE @Leftover END, 2),
       DisplayOrder
FROM pay.PayrollComponent
WHERE CompanyId = @CompanyId AND IsDeleted = 0 AND IsActive = 1 AND FormulaType = N'Balance';

DECLARE @Gross decimal(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM #Pay);
DECLARE @Basic decimal(18,2) = ISNULL((SELECT Amount FROM #Pay WHERE Code = N'BASIC'), 0);

DECLARE @PfRate decimal(18,6) = ISNULL((SELECT TOP 1 EmployeeRate FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PF' AND IsDeleted = 0), 0.12);
DECLARE @PfCap decimal(18,2) = ISNULL((SELECT TOP 1 MaxSalary FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PF' AND IsDeleted = 0), 15000);
DECLARE @EsiRate decimal(18,6) = ISNULL((SELECT TOP 1 EmployeeRate FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'ESI' AND IsDeleted = 0), 0.0075);
DECLARE @EsiCap decimal(18,2) = ISNULL((SELECT TOP 1 MaxSalary FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'ESI' AND IsDeleted = 0), 21000);
DECLARE @PtFixed decimal(18,2) = ISNULL((SELECT TOP 1 FixedAmount FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PT' AND IsDeleted = 0), 1250);

INSERT INTO #Pay (ComponentId, Code, ComponentType, FormulaType, Amount, DisplayOrder)
SELECT Id, Code, N'Deduction', FormulaType,
    CASE Code
        WHEN N'PF' THEN ROUND(CASE WHEN @Basic < @PfCap THEN @Basic ELSE @PfCap END * @PfRate, 2)
        WHEN N'ESI' THEN CASE WHEN @Gross > @EsiCap THEN 0 ELSE ROUND(@Gross * @EsiRate, 2) END
        WHEN N'PT' THEN CASE WHEN MONTH((SELECT PeriodStart FROM pay.PayrollRun WHERE Id = @RunId)) IN (3, 9) THEN @PtFixed ELSE 0 END
        ELSE ROUND(ISNULL(DefaultAmount, 0), 2)
    END,
    DisplayOrder
FROM pay.PayrollComponent
WHERE CompanyId = @CompanyId AND IsDeleted = 0 AND IsActive = 1
  AND ComponentType = N'Deduction';

DECLARE @Deduct decimal(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM #Pay WHERE ComponentType = N'Deduction');
DECLARE @Net decimal(18,2) = @Gross - @Deduct;

UPDATE pay.PayrollLineComponent SET IsDeleted = 1 WHERE PayrollLineId = @LineId AND IsDeleted = 0;

INSERT INTO pay.PayrollLineComponent (
    PublicId, CompanyId, PayrollLineId, PayrollComponentId, ComponentType, Amount, CreatedDate, IsDeleted)
SELECT NEWID(), @CompanyId, @LineId, ComponentId, ComponentType, Amount, SYSUTCDATETIME(), 0
FROM #Pay;

UPDATE pay.PayrollLine
SET GrossAmount = @Gross, TotalDeductions = @Deduct, NetAmount = @Net, PayableDays = @Worked
WHERE Id = @LineId;

UPDATE pay.PayrollRun
SET TotalGross = @Gross, TotalDeductions = @Deduct, TotalNet = @Net
WHERE Id = @RunId;

IF NOT EXISTS (SELECT 1 FROM pay.PayslipTemplate WHERE CompanyId = @CompanyId AND IsDeleted = 0)
BEGIN
    DECLARE @Legal nvarchar(200), @Phone nvarchar(50), @Addr nvarchar(500);
    SELECT
        @Legal = LegalName,
        @Phone = Phone,
        @Addr = CONCAT_WS(N', ', NULLIF(AddressLine1, N''), NULLIF(AddressLine2, N''), NULLIF(City, N''), NULLIF(State, N''), NULLIF(PostalCode, N''))
    FROM org.Company WHERE Id = @CompanyId;

    INSERT INTO pay.PayslipTemplate (
        PublicId, CompanyId, Code, Name, PasswordType, HeaderJson, IsDefault, EffectiveFrom, IsActive, CreatedDate, IsDeleted)
    VALUES (
        NEWID(), @CompanyId, N'DEFAULT', N'Default payslip', N'Pan',
        CONCAT(N'{"brand":"', @Legal, N'","address":"', @Addr, N'","phone":"', ISNULL(@Phone, N''), N'","footer":"This is an auto generated Payslip, No Signature is required"}'),
        1, '2025-04-01', 1, SYSUTCDATETIME(), 0);
END

SELECT e.EmployeeCode, e.FirstName, e.LastName, @Master MasterSalary, @Working WorkingDays, @Worked DaysWorked,
       @Gross GrossAmount, @Deduct TotalDeductions, @Net NetAmount, @OwnCtc OwnExperienceCtc
FROM emp.Employee e WHERE e.Id = @EmployeeId;

SELECT Code, ComponentType, Amount FROM #Pay ORDER BY DisplayOrder, Code;
GO
