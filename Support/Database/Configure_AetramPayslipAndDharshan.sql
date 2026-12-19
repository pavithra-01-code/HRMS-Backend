SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Look up the attached-slip employee from HRMS. Email and code are search keys only.
DECLARE @Email nvarchar(256) = N'pavithra.c@aetraminfotech.com';
DECLARE @EmployeeCode nvarchar(50) = N'ATM_IT090';

DECLARE @EmployeeId bigint, @CompanyId bigint, @JoinDate date, @ResolvedCode nvarchar(50);
SELECT TOP 1
    @EmployeeId = e.Id,
    @CompanyId = e.CompanyId,
    @JoinDate = e.JoinDate,
    @ResolvedCode = e.EmployeeCode
FROM emp.Employee e
LEFT JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
WHERE e.IsDeleted = 0
  AND (u.Email = @Email OR e.EmployeeCode = @EmployeeCode OR e.WorkEmail = @Email)
ORDER BY CASE WHEN u.Email = @Email THEN 0 WHEN e.WorkEmail = @Email THEN 1 ELSE 2 END;

IF @EmployeeId IS NULL THROW 50001, 'Attached-slip employee was not found in the database.', 1;

UPDATE e
SET e.WorkLocation = c.City
FROM emp.Employee e
JOIN org.Company c ON c.Id = e.CompanyId
WHERE e.Id = @EmployeeId
  AND (e.WorkLocation IS NULL OR LTRIM(RTRIM(e.WorkLocation)) = N'');

-- Company catalog: copy live formulas if this Aetram company has none yet.
INSERT INTO pay.PayrollComponent (
    PublicId, CompanyId, Code, Name, ComponentType, FormulaType, Percentage, PercentageOf, DefaultAmount,
    CapAmount, IsTaxable, IsPfEligible, IsEsiEligible, IsProratable, DisplayOrder, EffectiveFrom,
    CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), @CompanyId, src.Code, src.Name, src.ComponentType, src.FormulaType, src.Percentage, src.PercentageOf,
       src.DefaultAmount, src.CapAmount, src.IsTaxable, src.IsPfEligible, src.IsEsiEligible, src.IsProratable,
       src.DisplayOrder, src.EffectiveFrom, SYSUTCDATETIME(), 0, src.IsActive
FROM pay.PayrollComponent src
WHERE src.IsDeleted = 0 AND src.IsActive = 1
  AND NOT EXISTS (
      SELECT 1 FROM pay.PayrollComponent mine
      WHERE mine.CompanyId = @CompanyId AND mine.Code = src.Code AND mine.IsDeleted = 0)
  AND src.CompanyId = (
      SELECT TOP 1 CompanyId FROM pay.PayrollComponent
      WHERE IsDeleted = 0 AND IsActive = 1
      GROUP BY CompanyId
      ORDER BY COUNT(*) DESC);

INSERT INTO pay.PayrollStatutoryRule (
    PublicId, CompanyId, RuleCode, Name, RuleType, State, EmployeeRate, MaxSalary, FixedAmount,
    EffectiveFrom, CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), @CompanyId, src.RuleCode, src.Name, src.RuleType, src.State, src.EmployeeRate, src.MaxSalary,
       src.FixedAmount, src.EffectiveFrom, SYSUTCDATETIME(), 0, 1
FROM pay.PayrollStatutoryRule src
WHERE src.IsDeleted = 0 AND src.IsActive = 1
  AND NOT EXISTS (
      SELECT 1 FROM pay.PayrollStatutoryRule mine
      WHERE mine.CompanyId = @CompanyId AND mine.RuleType = src.RuleType AND mine.IsDeleted = 0)
  AND src.CompanyId = (
      SELECT TOP 1 CompanyId FROM pay.PayrollStatutoryRule
      WHERE IsDeleted = 0 AND IsActive = 1
      GROUP BY CompanyId
      ORDER BY COUNT(*) DESC);

-- Admin salary structure for this Aetram company (formulas live on components, structure binds them).
DECLARE @Master decimal(18,2) = (
    SELECT TOP 1 TRY_CONVERT(decimal(18,2), s.EncryptedGrossSalary)
    FROM pay.EmployeeSalary s
    WHERE s.IsDeleted = 0 AND s.SalaryStatus = N'Active' AND TRY_CONVERT(decimal(18,2), s.EncryptedGrossSalary) > 0
    ORDER BY CASE WHEN s.EmployeeId = @EmployeeId THEN 0 WHEN s.CompanyId = @CompanyId THEN 1 ELSE 2 END,
             s.EffectiveFrom DESC);

IF @Master IS NULL THROW 50002, 'No active salary exists in the database to attach to this structure.', 1;

IF NOT EXISTS (
    SELECT 1 FROM pay.SalaryStructure
    WHERE CompanyId = @CompanyId AND Code = N'AETRAM-STD' AND IsDeleted = 0)
INSERT INTO pay.SalaryStructure (
    PublicId, CompanyId, Code, Name, CurrencyCode, ScopeType, GrossSalary, EffectiveFrom,
    CreatedDate, IsDeleted, IsActive)
VALUES (
    NEWID(), @CompanyId, N'AETRAM-STD', N'Aetram standard', N'INR', N'Company', @Master,
    ISNULL(@JoinDate, '2025-04-01'), SYSUTCDATETIME(), 0, 1);

DECLARE @StructureId bigint = (
    SELECT TOP 1 Id FROM pay.SalaryStructure
    WHERE CompanyId = @CompanyId AND Code = N'AETRAM-STD' AND IsDeleted = 0);

INSERT INTO pay.SalaryStructureComponent (
    PublicId, CompanyId, SalaryStructureId, PayrollComponentId, DisplayOrder, CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), @CompanyId, @StructureId, c.Id, c.DisplayOrder, SYSUTCDATETIME(), 0, 1
FROM pay.PayrollComponent c
WHERE c.CompanyId = @CompanyId AND c.IsDeleted = 0 AND c.IsActive = 1
  AND NOT EXISTS (
      SELECT 1 FROM pay.SalaryStructureComponent link
      WHERE link.SalaryStructureId = @StructureId AND link.PayrollComponentId = c.Id AND link.IsDeleted = 0);

IF NOT EXISTS (
    SELECT 1 FROM pay.EmployeeSalary
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND SalaryStatus = N'Active')
INSERT INTO pay.EmployeeSalary (
    PublicId, CompanyId, EmployeeId, SalaryStructureId, CurrencyCode, EffectiveFrom, SalaryStatus,
    EncryptedGrossSalary, EncryptedAnnualCtc, RevisionNotes, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @EmployeeId, @StructureId, N'INR', ISNULL(@JoinDate, CONVERT(date, SYSUTCDATETIME())),
    N'Active', CONVERT(nvarchar(50), @Master), CONVERT(nvarchar(50), @Master * 12),
    N'Admin mapping to Aetram standard structure from existing active salary.', SYSUTCDATETIME(), 0);
ELSE
    UPDATE pay.EmployeeSalary
    SET SalaryStructureId = @StructureId, ModifiedDate = SYSUTCDATETIME()
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND SalaryStatus = N'Active';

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
        CONCAT(N'{"brand":"', REPLACE(ISNULL(@Legal, N'Company'), N'"', N''),
               N'","address":"', REPLACE(ISNULL(@Addr, N''), N'"', N''),
               N'","phone":"', REPLACE(ISNULL(@Phone, N''), N'"', N''),
               N'","footer":"This is an auto generated Payslip, No Signature is required"}'),
        1, '2025-04-01', 1, SYSUTCDATETIME(), 0);
END

DECLARE @PeriodStart date = '2026-09-01', @PeriodEnd date = '2026-09-30';
DECLARE @Working decimal(6,2) = 0, @Worked decimal(6,2) = 0, @Leave decimal(6,2) = 0,
        @Late decimal(6,2) = 0, @Paid decimal(6,2) = 0, @Night decimal(6,2) = 0, @Off decimal(6,2) = 0;

SELECT
    @Off += CASE WHEN a.Status LIKE N'%Week%' OR a.Status LIKE N'%Holiday%' OR a.Status = N'WO' THEN 1 ELSE 0 END,
    @Leave += CASE WHEN a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%' THEN 1 ELSE 0 END,
    @Paid += CASE
        WHEN (a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%')
         AND a.Status NOT LIKE N'%LOP%' AND a.Status NOT LIKE N'%Absent%' THEN 1 ELSE 0 END,
    @Worked += CASE
        WHEN a.Status LIKE N'%Week%' OR a.Status LIKE N'%Holiday%' OR a.Status = N'WO' THEN 0
        WHEN a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%' THEN 0
        WHEN a.Status LIKE N'%Half%' THEN 0.5 ELSE 1 END,
    @Late += CASE WHEN a.LateMinutes > 0 THEN 1 ELSE 0 END,
    @Night += CASE WHEN a.Remarks LIKE N'%Night%' OR a.Status LIKE N'%Night%' THEN 1 ELSE 0 END
FROM att.Attendance a
WHERE a.CompanyId = @CompanyId AND a.EmployeeId = @EmployeeId AND a.IsDeleted = 0
  AND a.AttendanceDate >= @PeriodStart AND a.AttendanceDate <= @PeriodEnd;

SET @Working = (SELECT COUNT(*) FROM att.Attendance a
    WHERE a.CompanyId = @CompanyId AND a.EmployeeId = @EmployeeId AND a.IsDeleted = 0
      AND a.AttendanceDate >= @PeriodStart AND a.AttendanceDate <= @PeriodEnd) - @Off;
IF @Working <= 0 SET @Working = 30;
IF @Worked < 0 SET @Worked = 0;
IF @Worked > @Working SET @Worked = @Working;

DECLARE @RunCode nvarchar(50) = N'PAY-' + CONVERT(char(7), @PeriodStart, 126) + N'-' + @ResolvedCode;
IF NOT EXISTS (SELECT 1 FROM pay.PayrollRun WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0)
INSERT INTO pay.PayrollRun (
    PublicId, CompanyId, RunCode, PeriodStart, PeriodEnd, PayDate, CurrencyCode, Status,
    TotalGross, TotalDeductions, TotalNet, ProcessedDate, ReleasedDate, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @RunCode, @PeriodStart, @PeriodEnd, @PeriodEnd, N'INR', N'Released',
    0, 0, 0, SYSUTCDATETIME(), SYSUTCDATETIME(), SYSUTCDATETIME(), 0);

DECLARE @RunId bigint = (SELECT TOP 1 Id FROM pay.PayrollRun WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0);

UPDATE pay.PayrollLine
SET WorkingDays = @Working, DaysWorked = @Worked, LeaveDays = @Leave, LateDays = @Late,
    PaidLeaveDays = @Paid, NightShiftDays = @Night, MasterSalary = @Master,
    PayableDays = @Worked, LopDays = CASE WHEN @Working > @Worked THEN @Working - @Worked ELSE 0 END,
    Status = N'Released', IsDeleted = 0
WHERE PayrollRunId = @RunId AND EmployeeId = @EmployeeId;

IF NOT EXISTS (SELECT 1 FROM pay.PayrollLine WHERE PayrollRunId = @RunId AND EmployeeId = @EmployeeId AND IsDeleted = 0)
INSERT INTO pay.PayrollLine (
    PublicId, CompanyId, PayrollRunId, EmployeeId, PayableDays, WorkingDays, DaysWorked,
    LeaveDays, LateDays, PaidLeaveDays, NightShiftDays, LopDays, MasterSalary,
    GrossAmount, TotalDeductions, NetAmount, Status, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @RunId, @EmployeeId, @Worked, @Working, @Worked,
    @Leave, @Late, @Paid, @Night, CASE WHEN @Working > @Worked THEN @Working - @Worked ELSE 0 END,
    @Master, 0, 0, 0, N'Released', SYSUTCDATETIME(), 0);

DECLARE @LineId bigint = (SELECT TOP 1 Id FROM pay.PayrollLine WHERE PayrollRunId = @RunId AND EmployeeId = @EmployeeId AND IsDeleted = 0);

IF NOT EXISTS (SELECT 1 FROM pay.Payslip WHERE PayrollLineId = @LineId AND IsDeleted = 0)
INSERT INTO pay.Payslip (
    PublicId, CompanyId, PayrollLineId, PayslipNumber, Status, PublishedDate, RevisionNumber, PasswordType, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @LineId,
    N'PS-' + CONVERT(char(7), @PeriodStart, 126) + N'-' + @ResolvedCode,
    N'Published', SYSUTCDATETIME(), 1, N'Pan', SYSUTCDATETIME(), 0);

DECLARE @Factor decimal(18,8) = CASE WHEN @Working = 0 THEN 1 ELSE @Worked / @Working END;
IF OBJECT_ID('tempdb..#Pay') IS NOT NULL DROP TABLE #Pay;
CREATE TABLE #Pay (
    ComponentId bigint NOT NULL, Code nvarchar(50) NOT NULL, ComponentType nvarchar(30) NOT NULL,
    FormulaType nvarchar(30) NOT NULL, Amount decimal(18,2) NOT NULL, DisplayOrder int NOT NULL);

DECLARE @Code nvarchar(50), @Type nvarchar(30), @Formula nvarchar(30), @Pct decimal(18,6),
        @PctOf nvarchar(50), @Fixed decimal(18,2), @Cap decimal(18,2), @Prorate bit,
        @Order int, @ComponentId bigint, @PaidAmt decimal(18,2), @Unprorated decimal(18,2);

DECLARE earn CURSOR LOCAL FAST_FORWARD FOR
SELECT c.Id, c.Code, c.ComponentType, ISNULL(link.OverrideFormulaType, c.FormulaType),
       ISNULL(link.OverridePercentage, c.Percentage), ISNULL(link.OverridePercentageOf, c.PercentageOf),
       ISNULL(link.OverrideAmount, c.DefaultAmount), c.CapAmount, c.IsProratable,
       ISNULL(link.DisplayOrder, c.DisplayOrder)
FROM pay.SalaryStructureComponent link
JOIN pay.PayrollComponent c ON c.Id = link.PayrollComponentId
WHERE link.SalaryStructureId = @StructureId AND link.IsDeleted = 0 AND link.IsActive = 1
  AND c.IsDeleted = 0 AND c.IsActive = 1
  AND c.ComponentType IN (N'Earning', N'Reimbursement')
  AND c.Code <> N'MASTER'
  AND ISNULL(link.OverrideFormulaType, c.FormulaType) <> N'Balance'
ORDER BY ISNULL(link.DisplayOrder, c.DisplayOrder), c.Code;

OPEN earn;
FETCH NEXT FROM earn INTO @ComponentId, @Code, @Type, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @Unprorated = CASE
        WHEN @Formula = N'PercentOf' AND ISNULL(NULLIF(@PctOf, N''), N'MASTER') = N'MASTER'
            THEN @Master * ISNULL(@Pct, 0) / 100.0
        ELSE ISNULL(@Fixed, 0) END;
    SET @PaidAmt = ROUND(CASE WHEN @Prorate = 1 THEN @Unprorated * @Factor ELSE @Unprorated END, 2);
    IF @Cap IS NOT NULL AND @PaidAmt > @Cap SET @PaidAmt = @Cap;
    INSERT INTO #Pay VALUES (@ComponentId, @Code, N'Earning', @Formula, @PaidAmt, @Order);
    FETCH NEXT FROM earn INTO @ComponentId, @Code, @Type, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
END
CLOSE earn; DEALLOCATE earn;

DECLARE @UsedMaster decimal(18,2) = (
    SELECT ISNULL(SUM(CASE WHEN Amount = 0 OR @Factor = 0 THEN 0 ELSE ROUND(Amount / @Factor, 2) END), 0) FROM #Pay);
DECLARE @Leftover decimal(18,2) = CASE WHEN @Master - @UsedMaster < 0 THEN 0 ELSE @Master - @UsedMaster END;

INSERT INTO #Pay (ComponentId, Code, ComponentType, FormulaType, Amount, DisplayOrder)
SELECT c.Id, c.Code, N'Earning', N'Balance',
       ROUND(CASE WHEN c.IsProratable = 1 THEN @Leftover * @Factor ELSE @Leftover END, 2),
       ISNULL(link.DisplayOrder, c.DisplayOrder)
FROM pay.SalaryStructureComponent link
JOIN pay.PayrollComponent c ON c.Id = link.PayrollComponentId
WHERE link.SalaryStructureId = @StructureId AND link.IsDeleted = 0 AND link.IsActive = 1
  AND ISNULL(link.OverrideFormulaType, c.FormulaType) = N'Balance';

DECLARE @Gross decimal(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM #Pay);
DECLARE @Basic decimal(18,2) = ISNULL((SELECT Amount FROM #Pay WHERE Code = N'BASIC'), 0);
DECLARE @PfRate decimal(18,6) = ISNULL((SELECT TOP 1 EmployeeRate FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PF' AND IsDeleted = 0), 0.12);
DECLARE @PfCap decimal(18,2) = ISNULL((SELECT TOP 1 MaxSalary FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PF' AND IsDeleted = 0), 15000);
DECLARE @EsiRate decimal(18,6) = ISNULL((SELECT TOP 1 EmployeeRate FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'ESI' AND IsDeleted = 0), 0.0075);
DECLARE @EsiCap decimal(18,2) = ISNULL((SELECT TOP 1 MaxSalary FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'ESI' AND IsDeleted = 0), 21000);
DECLARE @PtFixed decimal(18,2) = ISNULL((SELECT TOP 1 FixedAmount FROM pay.PayrollStatutoryRule WHERE CompanyId = @CompanyId AND RuleType = N'PT' AND IsDeleted = 0), 1250);

INSERT INTO #Pay (ComponentId, Code, ComponentType, FormulaType, Amount, DisplayOrder)
SELECT c.Id, c.Code, N'Deduction', ISNULL(link.OverrideFormulaType, c.FormulaType),
    CASE c.Code
        WHEN N'PF' THEN ROUND(CASE WHEN @Basic < @PfCap THEN @Basic ELSE @PfCap END * @PfRate, 2)
        WHEN N'ESI' THEN CASE WHEN @Gross > @EsiCap THEN 0 ELSE ROUND(@Gross * @EsiRate, 2) END
        WHEN N'PT' THEN CASE WHEN MONTH(@PeriodStart) IN (3, 9) THEN @PtFixed ELSE 0 END
        ELSE ROUND(ISNULL(c.DefaultAmount, 0), 2)
    END,
    ISNULL(link.DisplayOrder, c.DisplayOrder)
FROM pay.SalaryStructureComponent link
JOIN pay.PayrollComponent c ON c.Id = link.PayrollComponentId
WHERE link.SalaryStructureId = @StructureId AND link.IsDeleted = 0 AND link.IsActive = 1
  AND c.ComponentType = N'Deduction';

DECLARE @Deduct decimal(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM #Pay WHERE ComponentType = N'Deduction');
DECLARE @Net decimal(18,2) = @Gross - @Deduct;

UPDATE pay.PayrollLineComponent SET IsDeleted = 1 WHERE PayrollLineId = @LineId AND IsDeleted = 0;
INSERT INTO pay.PayrollLineComponent (
    PublicId, CompanyId, PayrollLineId, PayrollComponentId, ComponentType, Amount, CreatedDate, IsDeleted)
SELECT NEWID(), @CompanyId, @LineId, ComponentId, ComponentType, Amount, SYSUTCDATETIME(), 0 FROM #Pay;

UPDATE pay.PayrollLine SET GrossAmount = @Gross, TotalDeductions = @Deduct, NetAmount = @Net WHERE Id = @LineId;
UPDATE pay.PayrollRun SET TotalGross = @Gross, TotalDeductions = @Deduct, TotalNet = @Net WHERE Id = @RunId;

SELECT e.EmployeeCode, e.FirstName, e.LastName, c.LegalName, @Master MasterFromDb,
       @Working WorkingDays, @Worked DaysWorked, @Gross GrossAmount, @Deduct TotalDeductions, @Net NetAmount,
       st.Code StructureCode
FROM emp.Employee e
JOIN org.Company c ON c.Id = e.CompanyId
JOIN pay.SalaryStructure st ON st.Id = @StructureId
WHERE e.Id = @EmployeeId;

SELECT Code, ComponentType, Amount FROM #Pay ORDER BY DisplayOrder, Code;
GO
