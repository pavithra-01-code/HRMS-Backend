SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Unlock accounts left locked by failed sign-in attempts (does not change passwords).
UPDATE sec.[User]
SET FailedAccessCount = 0, LockoutEndDate = NULL
WHERE IsDeleted = 0 AND (FailedAccessCount > 0 OR LockoutEndDate IS NOT NULL);

DECLARE @AsOf date = CONVERT(date, SYSUTCDATETIME());
DECLARE @LastMonthStart date = DATEFROMPARTS(YEAR(@AsOf), MONTH(@AsOf), 1);
DECLARE @FirstMonthStart date = DATEADD(month, -11, @LastMonthStart);

-- Copy the live catalog into any company that has salaried logins but no formulas.
INSERT INTO pay.PayrollComponent (
    PublicId, CompanyId, Code, Name, ComponentType, FormulaType, Percentage, PercentageOf, DefaultAmount,
    CapAmount, IsTaxable, IsPfEligible, IsEsiEligible, IsProratable, DisplayOrder, EffectiveFrom,
    CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), c.CompanyId, src.Code, src.Name, src.ComponentType, src.FormulaType, src.Percentage, src.PercentageOf,
       src.DefaultAmount, src.CapAmount, src.IsTaxable, src.IsPfEligible, src.IsEsiEligible, src.IsProratable,
       src.DisplayOrder, src.EffectiveFrom, SYSUTCDATETIME(), 0, src.IsActive
FROM (
    SELECT DISTINCT e.CompanyId
    FROM emp.Employee e
    JOIN pay.EmployeeSalary s ON s.EmployeeId = e.Id AND s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
    JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0 AND u.IsActive = 1
    WHERE e.IsDeleted = 0
      AND NOT EXISTS (
          SELECT 1 FROM pay.PayrollComponent p
          WHERE p.CompanyId = e.CompanyId AND p.IsDeleted = 0 AND p.IsActive = 1)
) c
CROSS JOIN pay.PayrollComponent src
WHERE src.IsDeleted = 0 AND src.IsActive = 1
  AND src.CompanyId = (
      SELECT TOP 1 CompanyId FROM pay.PayrollComponent
      WHERE IsDeleted = 0 AND IsActive = 1
      GROUP BY CompanyId
      ORDER BY COUNT(*) DESC);

INSERT INTO pay.PayrollStatutoryRule (
    PublicId, CompanyId, RuleCode, Name, RuleType, State, EmployeeRate, MaxSalary, FixedAmount,
    EffectiveFrom, CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), c.CompanyId, src.RuleCode, src.Name, src.RuleType, src.State, src.EmployeeRate, src.MaxSalary,
       src.FixedAmount, src.EffectiveFrom, SYSUTCDATETIME(), 0, 1
FROM (
    SELECT DISTINCT e.CompanyId
    FROM emp.Employee e
    JOIN pay.EmployeeSalary s ON s.EmployeeId = e.Id AND s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
    JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0 AND u.IsActive = 1
    WHERE e.IsDeleted = 0
      AND NOT EXISTS (
          SELECT 1 FROM pay.PayrollStatutoryRule r
          WHERE r.CompanyId = e.CompanyId AND r.IsDeleted = 0 AND r.IsActive = 1)
) c
CROSS JOIN pay.PayrollStatutoryRule src
WHERE src.IsDeleted = 0 AND src.IsActive = 1
  AND src.CompanyId = (
      SELECT TOP 1 CompanyId FROM pay.PayrollStatutoryRule
      WHERE IsDeleted = 0 AND IsActive = 1
      GROUP BY CompanyId
      ORDER BY COUNT(*) DESC);

-- Default payslip look from each company's own address.
INSERT INTO pay.PayslipTemplate (
    PublicId, CompanyId, Code, Name, PasswordType, HeaderJson, IsDefault, EffectiveFrom, IsActive, CreatedDate, IsDeleted)
SELECT NEWID(), c.Id, N'DEFAULT', N'Default payslip', N'Pan',
       CONCAT(N'{"brand":"', REPLACE(ISNULL(c.LegalName, c.Name), N'"', N''),
              N'","address":"', REPLACE(CONCAT_WS(N', ', NULLIF(c.AddressLine1, N''), NULLIF(c.AddressLine2, N''), NULLIF(c.City, N''), NULLIF(c.State, N''), NULLIF(c.PostalCode, N'')), N'"', N''),
              N'","phone":"', REPLACE(ISNULL(c.Phone, N''), N'"', N''),
              N'","footer":"This is an auto generated Payslip, No Signature is required"}'),
       1, '2025-04-01', 1, SYSUTCDATETIME(), 0
FROM org.Company c
WHERE c.IsDeleted = 0
  AND EXISTS (
      SELECT 1 FROM emp.Employee e
      JOIN pay.EmployeeSalary s ON s.EmployeeId = e.Id AND s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
      JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
      WHERE e.CompanyId = c.Id AND e.IsDeleted = 0)
  AND NOT EXISTS (SELECT 1 FROM pay.PayslipTemplate t WHERE t.CompanyId = c.Id AND t.IsDeleted = 0);

UPDATE e
SET e.WorkLocation = c.City
FROM emp.Employee e
JOIN org.Company c ON c.Id = e.CompanyId
JOIN pay.EmployeeSalary s ON s.EmployeeId = e.Id AND s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
WHERE e.IsDeleted = 0
  AND (e.WorkLocation IS NULL OR LTRIM(RTRIM(e.WorkLocation)) = N'');

DECLARE @EmployeeId bigint, @CompanyId bigint, @Code nvarchar(50), @Master decimal(18,2), @StructureId bigint, @SalaryId bigint;
DECLARE empCur CURSOR LOCAL FAST_FORWARD FOR
SELECT e.Id, e.CompanyId, e.EmployeeCode,
       TRY_CONVERT(decimal(18,2), s.EncryptedGrossSalary),
       s.SalaryStructureId, s.Id
FROM emp.Employee e
JOIN pay.EmployeeSalary s ON s.EmployeeId = e.Id AND s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0 AND u.IsActive = 1
WHERE e.IsDeleted = 0 AND TRY_CONVERT(decimal(18,2), s.EncryptedGrossSalary) > 0;

OPEN empCur;
FETCH NEXT FROM empCur INTO @EmployeeId, @CompanyId, @Code, @Master, @StructureId, @SalaryId;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF @StructureId IS NULL
        SET @StructureId = (
            SELECT TOP 1 Id FROM pay.SalaryStructure
            WHERE CompanyId = @CompanyId AND IsDeleted = 0 AND IsActive = 1
            ORDER BY Id);

    DECLARE @MonthStart date = @FirstMonthStart;
    WHILE @MonthStart <= @LastMonthStart
    BEGIN
        DECLARE @PeriodStart date = @MonthStart;
        DECLARE @PeriodEnd date = EOMONTH(@MonthStart);
        DECLARE @Year int = YEAR(@PeriodEnd);
        DECLARE @Month int = MONTH(@PeriodEnd);

        IF NOT EXISTS (
            SELECT 1
            FROM pay.Payslip p
            JOIN pay.PayrollLine l ON l.Id = p.PayrollLineId
            JOIN pay.PayrollRun r ON r.Id = l.PayrollRunId
            WHERE p.IsDeleted = 0 AND l.IsDeleted = 0 AND r.IsDeleted = 0
              AND l.EmployeeId = @EmployeeId AND r.PayrollYear = @Year AND r.PayrollMonth = @Month)
        BEGIN
            DECLARE @RunCode nvarchar(50) = N'PAY-' + CONVERT(char(7), @PeriodStart, 126);
            IF NOT EXISTS (SELECT 1 FROM pay.PayrollRun WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0)
                INSERT INTO pay.PayrollRun (
                    PublicId, CompanyId, RunCode, PeriodStart, PeriodEnd, PayDate, CurrencyCode, Status,
                    TotalGross, TotalDeductions, TotalNet, ProcessedDate, ReleasedDate, CreatedDate, IsDeleted)
                VALUES (
                    NEWID(), @CompanyId, @RunCode, @PeriodStart, @PeriodEnd, @PeriodEnd, N'INR', N'Released',
                    0, 0, 0, SYSUTCDATETIME(), SYSUTCDATETIME(), SYSUTCDATETIME(), 0);

            DECLARE @RunId bigint = (
                SELECT TOP 1 Id FROM pay.PayrollRun
                WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0);

            DECLARE @Working decimal(6,2) = 0, @Worked decimal(6,2) = 0, @Leave decimal(6,2) = 0,
                    @Late decimal(6,2) = 0, @PaidLeave decimal(6,2) = 0, @Night decimal(6,2) = 0, @Off decimal(6,2) = 0, @Rows int = 0;

            SELECT
                @Rows += 1,
                @Off += CASE WHEN a.Status LIKE N'%Week%' OR a.Status LIKE N'%Holiday%' OR a.Status = N'WO' THEN 1 ELSE 0 END,
                @Leave += CASE WHEN a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%' THEN 1 ELSE 0 END,
                @PaidLeave += CASE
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

            IF @Rows = 0
            BEGIN
                SET @Working = 30; SET @Worked = 30;
            END
            ELSE
            BEGIN
                SET @Working = @Rows - @Off;
                IF @Working <= 0 SET @Working = 30;
                IF @Worked < 0 SET @Worked = 0;
                IF @Worked > @Working SET @Worked = @Working;
            END

            DECLARE @Factor decimal(18,8) = CASE WHEN @Working = 0 THEN 1 ELSE @Worked / @Working END;

            IF OBJECT_ID('tempdb..#Pay') IS NOT NULL DROP TABLE #Pay;
            CREATE TABLE #Pay (
                ComponentId bigint NOT NULL, Code nvarchar(50) NOT NULL, ComponentType nvarchar(30) NOT NULL,
                FormulaType nvarchar(30) NOT NULL, Amount decimal(18,2) NOT NULL, DisplayOrder int NOT NULL);

            DECLARE @CompId bigint, @CompCode nvarchar(50), @CompType nvarchar(30), @Formula nvarchar(30),
                    @Pct decimal(18,6), @PctOf nvarchar(50), @Fixed decimal(18,2), @Cap decimal(18,2),
                    @Prorate bit, @Order int, @PaidAmt decimal(18,2), @Unprorated decimal(18,2), @Override decimal(18,2);

            DECLARE earn CURSOR LOCAL FAST_FORWARD FOR
            SELECT c.Id, c.Code, c.ComponentType,
                   ISNULL(link.OverrideFormulaType, c.FormulaType),
                   ISNULL(link.OverridePercentage, c.Percentage),
                   ISNULL(link.OverridePercentageOf, c.PercentageOf),
                   ISNULL(link.OverrideAmount, c.DefaultAmount),
                   c.CapAmount, c.IsProratable, ISNULL(link.DisplayOrder, c.DisplayOrder)
            FROM pay.PayrollComponent c
            LEFT JOIN pay.SalaryStructureComponent link
                ON link.PayrollComponentId = c.Id AND link.SalaryStructureId = @StructureId
               AND link.IsDeleted = 0 AND link.IsActive = 1
            WHERE c.CompanyId = @CompanyId AND c.IsDeleted = 0 AND c.IsActive = 1
              AND c.ComponentType IN (N'Earning', N'Reimbursement') AND c.Code <> N'MASTER'
              AND ISNULL(link.OverrideFormulaType, c.FormulaType) <> N'Balance'
              AND (@StructureId IS NULL OR link.Id IS NOT NULL
                   OR NOT EXISTS (
                       SELECT 1 FROM pay.SalaryStructureComponent anyLink
                       WHERE anyLink.SalaryStructureId = @StructureId AND anyLink.IsDeleted = 0));

            OPEN earn;
            FETCH NEXT FROM earn INTO @CompId, @CompCode, @CompType, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
            WHILE @@FETCH_STATUS = 0
            BEGIN
                SET @Override = (
                    SELECT TOP 1 TRY_CONVERT(decimal(18,2), esc.EncryptedAmount)
                    FROM pay.EmployeeSalaryComponent esc
                    WHERE esc.EmployeeSalaryId = @SalaryId AND esc.PayrollComponentId = @CompId AND esc.IsDeleted = 0);
                IF @Override IS NOT NULL
                    SET @PaidAmt = ROUND(CASE WHEN @Prorate = 1 THEN @Override * @Factor ELSE @Override END, 2);
                ELSE
                BEGIN
                    SET @Unprorated = CASE
                        WHEN @Formula = N'PercentOf' AND ISNULL(NULLIF(@PctOf, N''), N'MASTER') = N'MASTER'
                            THEN @Master * ISNULL(@Pct, 0) / 100.0
                        ELSE ISNULL(@Fixed, 0) END;
                    SET @PaidAmt = ROUND(CASE WHEN @Prorate = 1 THEN @Unprorated * @Factor ELSE @Unprorated END, 2);
                END
                IF @Cap IS NOT NULL AND @PaidAmt > @Cap SET @PaidAmt = @Cap;
                INSERT INTO #Pay VALUES (@CompId, @CompCode, N'Earning', @Formula, @PaidAmt, @Order);
                FETCH NEXT FROM earn INTO @CompId, @CompCode, @CompType, @Formula, @Pct, @PctOf, @Fixed, @Cap, @Prorate, @Order;
            END
            CLOSE earn; DEALLOCATE earn;

            DECLARE @UsedMaster decimal(18,2) = (
                SELECT ISNULL(SUM(CASE WHEN Amount = 0 OR @Factor = 0 THEN 0 ELSE ROUND(Amount / @Factor, 2) END), 0) FROM #Pay);
            DECLARE @Leftover decimal(18,2) = CASE WHEN @Master - @UsedMaster < 0 THEN 0 ELSE @Master - @UsedMaster END;

            INSERT INTO #Pay (ComponentId, Code, ComponentType, FormulaType, Amount, DisplayOrder)
            SELECT c.Id, c.Code, N'Earning', N'Balance',
                   ROUND(CASE WHEN c.IsProratable = 1 THEN @Leftover * @Factor ELSE @Leftover END, 2),
                   ISNULL(link.DisplayOrder, c.DisplayOrder)
            FROM pay.PayrollComponent c
            LEFT JOIN pay.SalaryStructureComponent link
                ON link.PayrollComponentId = c.Id AND link.SalaryStructureId = @StructureId
               AND link.IsDeleted = 0 AND link.IsActive = 1
            WHERE c.CompanyId = @CompanyId AND c.IsDeleted = 0 AND c.IsActive = 1
              AND ISNULL(link.OverrideFormulaType, c.FormulaType) = N'Balance'
              AND (@StructureId IS NULL OR link.Id IS NOT NULL
                   OR NOT EXISTS (
                       SELECT 1 FROM pay.SalaryStructureComponent anyLink
                       WHERE anyLink.SalaryStructureId = @StructureId AND anyLink.IsDeleted = 0));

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
                    WHEN N'PT' THEN CASE WHEN @Month IN (3, 9) THEN @PtFixed ELSE 0 END
                    ELSE ROUND(ISNULL(c.DefaultAmount, 0), 2)
                END,
                ISNULL(link.DisplayOrder, c.DisplayOrder)
            FROM pay.PayrollComponent c
            LEFT JOIN pay.SalaryStructureComponent link
                ON link.PayrollComponentId = c.Id AND link.SalaryStructureId = @StructureId
               AND link.IsDeleted = 0 AND link.IsActive = 1
            WHERE c.CompanyId = @CompanyId AND c.IsDeleted = 0 AND c.IsActive = 1
              AND c.ComponentType = N'Deduction'
              AND (@StructureId IS NULL OR link.Id IS NOT NULL
                   OR NOT EXISTS (
                       SELECT 1 FROM pay.SalaryStructureComponent anyLink
                       WHERE anyLink.SalaryStructureId = @StructureId AND anyLink.IsDeleted = 0));

            DECLARE @Deduct decimal(18,2) = (SELECT ISNULL(SUM(Amount), 0) FROM #Pay WHERE ComponentType = N'Deduction');
            DECLARE @Net decimal(18,2) = @Gross - @Deduct;

            INSERT INTO pay.PayrollLine (
                PublicId, CompanyId, PayrollRunId, EmployeeId, PayableDays, WorkingDays, DaysWorked,
                LeaveDays, LateDays, PaidLeaveDays, NightShiftDays, LopDays, MasterSalary,
                GrossAmount, TotalDeductions, NetAmount, Status, CreatedDate, IsDeleted)
            VALUES (
                NEWID(), @CompanyId, @RunId, @EmployeeId, @Worked, @Working, @Worked,
                @Leave, @Late, @PaidLeave, @Night, CASE WHEN @Working > @Worked THEN @Working - @Worked ELSE 0 END,
                @Master, @Gross, @Deduct, @Net, N'Released', SYSUTCDATETIME(), 0);

            DECLARE @LineId bigint = SCOPE_IDENTITY();

            INSERT INTO pay.PayrollLineComponent (
                PublicId, CompanyId, PayrollLineId, PayrollComponentId, ComponentType, Amount, CreatedDate, IsDeleted)
            SELECT NEWID(), @CompanyId, @LineId, ComponentId, ComponentType, Amount, SYSUTCDATETIME(), 0 FROM #Pay;

            INSERT INTO pay.Payslip (
                PublicId, CompanyId, PayrollLineId, PayslipNumber, Status, PublishedDate, RevisionNumber, PasswordType, CreatedDate, IsDeleted)
            VALUES (
                NEWID(), @CompanyId, @LineId,
                N'PS-' + CONVERT(char(7), @PeriodStart, 126) + N'-' + @Code,
                N'Published', SYSUTCDATETIME(), 1, N'Pan', SYSUTCDATETIME(), 0);
        END

        SET @MonthStart = DATEADD(month, 1, @MonthStart);
    END

    FETCH NEXT FROM empCur INTO @EmployeeId, @CompanyId, @Code, @Master, @StructureId, @SalaryId;
END
CLOSE empCur; DEALLOCATE empCur;

UPDATE r
SET r.TotalGross = x.Gross, r.TotalDeductions = x.Deduct, r.TotalNet = x.Net
FROM pay.PayrollRun r
JOIN (
    SELECT PayrollRunId, SUM(GrossAmount) Gross, SUM(TotalDeductions) Deduct, SUM(NetAmount) Net
    FROM pay.PayrollLine
    WHERE IsDeleted = 0
    GROUP BY PayrollRunId
) x ON x.PayrollRunId = r.Id
WHERE r.IsDeleted = 0 AND r.RunCode LIKE N'PAY-____-__';

SELECT e.EmployeeCode, e.FirstName, e.LastName, c.LegalName, COUNT(*) Slips
FROM pay.Payslip p
JOIN pay.PayrollLine l ON l.Id = p.PayrollLineId
JOIN emp.Employee e ON e.Id = l.EmployeeId
JOIN org.Company c ON c.Id = e.CompanyId
JOIN pay.PayrollRun r ON r.Id = l.PayrollRunId
WHERE p.IsDeleted = 0 AND r.PeriodEnd >= DATEADD(month, -11, DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1))
  AND EXISTS (SELECT 1 FROM sec.[User] u WHERE u.EmployeeId = e.Id AND u.IsDeleted = 0)
GROUP BY e.EmployeeCode, e.FirstName, e.LastName, c.LegalName
ORDER BY e.EmployeeCode;
GO
