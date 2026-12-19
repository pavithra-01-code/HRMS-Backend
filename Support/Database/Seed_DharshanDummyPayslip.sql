SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @Email nvarchar(256) = N'dharshan.c@aetraminfotech.com';
DECLARE @PeriodStart date = '2026-09-01';
DECLARE @PeriodEnd date = '2026-09-30';

DECLARE @UserId bigint, @EmployeeId bigint, @CompanyId bigint;
SELECT @UserId = u.Id, @EmployeeId = u.EmployeeId, @CompanyId = u.CompanyId
FROM sec.[User] u
WHERE u.Email = @Email AND u.IsDeleted = 0;

IF @EmployeeId IS NULL OR @CompanyId IS NULL
    THROW 50001, 'Member was not found in the database.', 1;

-- Location on the slip comes from the employee row, else the company city.
UPDATE e
SET e.WorkLocation = c.City
FROM emp.Employee e
JOIN org.Company c ON c.Id = e.CompanyId
WHERE e.Id = @EmployeeId
  AND (e.WorkLocation IS NULL OR LTRIM(RTRIM(e.WorkLocation)) = N'');

-- Copy the live component catalog (formulas already in the database) to this company.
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

-- Master salary: this employee's active row, else any active salary already stored (do not invent a number in SQL).
DECLARE @Master nvarchar(50) = (
    SELECT TOP 1 s.EncryptedGrossSalary
    FROM pay.EmployeeSalary s
    WHERE s.IsDeleted = 0 AND s.SalaryStatus = N'Active'
      AND TRY_CONVERT(decimal(18,2), s.EncryptedGrossSalary) > 0
    ORDER BY CASE WHEN s.EmployeeId = @EmployeeId THEN 0 WHEN s.CompanyId = @CompanyId THEN 1 ELSE 2 END,
             s.EffectiveFrom DESC);

IF @Master IS NULL
    THROW 50002, 'No active salary exists in the database to use as master for this dummy slip.', 1;

IF NOT EXISTS (
    SELECT 1 FROM pay.EmployeeSalary
    WHERE EmployeeId = @EmployeeId AND IsDeleted = 0 AND SalaryStatus = N'Active')
BEGIN
    INSERT INTO pay.EmployeeSalary (
        PublicId, CompanyId, EmployeeId, CurrencyCode, EffectiveFrom, SalaryStatus,
        EncryptedGrossSalary, EncryptedAnnualCtc, RevisionNotes, CreatedDate, IsDeleted)
    VALUES (
        NEWID(), @CompanyId, @EmployeeId, N'INR',
        (SELECT JoinDate FROM emp.Employee WHERE Id = @EmployeeId),
        N'Active', @Master, CONVERT(nvarchar(50), TRY_CONVERT(decimal(18,2), @Master) * 12),
        N'Dummy opening salary copied from an existing active salary row so payslip can calculate.',
        SYSUTCDATETIME(), 0);
END

DECLARE @Working decimal(6,2) = 0, @Worked decimal(6,2) = 0, @Leave decimal(6,2) = 0,
        @Late decimal(6,2) = 0, @Paid decimal(6,2) = 0, @Night decimal(6,2) = 0, @Off decimal(6,2) = 0;

SELECT
    @Off += CASE WHEN a.Status LIKE N'%Week%' OR a.Status LIKE N'%Holiday%' OR a.Status = N'WO' THEN 1 ELSE 0 END,
    @Leave += CASE
        WHEN a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%' THEN 1 ELSE 0 END,
    @Paid += CASE
        WHEN (a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%')
         AND a.Status NOT LIKE N'%LOP%' AND a.Status NOT LIKE N'%Absent%' THEN 1 ELSE 0 END,
    @Worked += CASE
        WHEN a.Status LIKE N'%Week%' OR a.Status LIKE N'%Holiday%' OR a.Status = N'WO' THEN 0
        WHEN a.Status LIKE N'%Leave%' OR a.Status LIKE N'%Absent%' OR a.Status LIKE N'%LOP%' THEN 0
        WHEN a.Status LIKE N'%Half%' THEN 0.5
        ELSE 1 END,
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

DECLARE @RunCode nvarchar(50) = N'PAY-' + CONVERT(char(7), @PeriodStart, 126) + N'-' + (
    SELECT EmployeeCode FROM emp.Employee WHERE Id = @EmployeeId);

IF NOT EXISTS (SELECT 1 FROM pay.PayrollRun WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0)
INSERT INTO pay.PayrollRun (
    PublicId, CompanyId, RunCode, PeriodStart, PeriodEnd, PayDate, CurrencyCode, Status,
    TotalGross, TotalDeductions, TotalNet, ProcessedDate, ReleasedDate, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @RunCode, @PeriodStart, @PeriodEnd, @PeriodEnd, N'INR', N'Released',
    0, 0, 0, SYSUTCDATETIME(), SYSUTCDATETIME(), SYSUTCDATETIME(), 0);

DECLARE @RunId bigint = (SELECT TOP 1 Id FROM pay.PayrollRun WHERE CompanyId = @CompanyId AND RunCode = @RunCode AND IsDeleted = 0);

IF NOT EXISTS (SELECT 1 FROM pay.PayrollLine WHERE PayrollRunId = @RunId AND EmployeeId = @EmployeeId AND IsDeleted = 0)
INSERT INTO pay.PayrollLine (
    PublicId, CompanyId, PayrollRunId, EmployeeId, PayableDays, WorkingDays, DaysWorked,
    LeaveDays, LateDays, PaidLeaveDays, NightShiftDays, LopDays, MasterSalary,
    GrossAmount, TotalDeductions, NetAmount, Status, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @RunId, @EmployeeId, @Worked, @Working, @Worked,
    @Leave, @Late, @Paid, @Night, CASE WHEN @Working > @Worked THEN @Working - @Worked ELSE 0 END,
    TRY_CONVERT(decimal(18,2), @Master),
    0, 0, 0, N'Released', SYSUTCDATETIME(), 0);

DECLARE @LineId bigint = (SELECT TOP 1 Id FROM pay.PayrollLine WHERE PayrollRunId = @RunId AND EmployeeId = @EmployeeId AND IsDeleted = 0);

IF NOT EXISTS (SELECT 1 FROM pay.Payslip WHERE PayrollLineId = @LineId AND IsDeleted = 0)
INSERT INTO pay.Payslip (
    PublicId, CompanyId, PayrollLineId, PayslipNumber, Status, PublishedDate, RevisionNumber, PasswordType, CreatedDate, IsDeleted)
VALUES (
    NEWID(), @CompanyId, @LineId,
    N'PS-' + CONVERT(char(7), @PeriodStart, 126) + N'-' + (SELECT EmployeeCode FROM emp.Employee WHERE Id = @EmployeeId),
    N'Published', SYSUTCDATETIME(), 1, N'Pan', SYSUTCDATETIME(), 0);

SELECT e.EmployeeCode, e.FirstName, e.LastName, d.Name Designation, e.WorkLocation, e.JoinDate,
       c.LegalName, c.City, @Master MasterFromDb, @Working WorkingDays, @Worked DaysWorked, @Leave LeaveDays,
       p.PublicId PayslipId
FROM emp.Employee e
JOIN org.Company c ON c.Id = e.CompanyId
LEFT JOIN org.Designation d ON d.Id = e.DesignationId
JOIN pay.Payslip p ON p.PayrollLineId = @LineId
WHERE e.Id = @EmployeeId;
GO
