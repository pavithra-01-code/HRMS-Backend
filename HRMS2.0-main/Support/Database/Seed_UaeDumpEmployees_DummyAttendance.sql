/*
  Seed dummy Time Masters attendance for UAE dump/demo employees.

  Use when Global Payroll Run Desk shows:
    "No approved Time Masters attendance or leave found for this employee in the payroll period."

  Defaults: December 2026 (override @PeriodStart / @PeriodEnd as needed).
  Idempotent: skips employee/date pairs that already exist (IsDeleted = 0).

  Weekdays  -> Present (8h)
  Sat/Sun   -> WeeklyOff
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @PeriodStart date = '2026-12-01';
DECLARE @PeriodEnd   date = '2026-12-31';

DECLARE @Employees TABLE (
    EmployeeId bigint NOT NULL,
    CompanyId  bigint NOT NULL,
    EmployeeCode nvarchar(64) NOT NULL
);

INSERT INTO @Employees (EmployeeId, CompanyId, EmployeeCode)
SELECT e.Id, e.CompanyId, e.EmployeeCode
FROM emp.Employee e
WHERE e.IsDeleted = 0
  AND e.IsActive = 1
  AND (
        e.EmployeeCode LIKE N'ATM-FIN%'
     OR e.EmployeeCode LIKE N'ATM-BLN%'
     OR e.EmployeeCode LIKE N'ATM-TRD%'
     OR e.EmployeeCode LIKE N'ATM-ABS%'
     OR e.EmployeeCode LIKE N'AETRAM20-%'
     OR e.EmployeeCode LIKE N'AETR-%'
     OR e.EmployeeCode LIKE N'UAE-DEMO%'
  );

IF NOT EXISTS (SELECT 1 FROM @Employees)
BEGIN
    PRINT 'No dump/demo employees found — nothing to seed.';
    RETURN;
END

;WITH Digits AS (
    SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
    UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9
),
Nums AS (
    SELECT (a.n + 10 * b.n + 100 * c.n) AS n
    FROM Digits a CROSS JOIN Digits b CROSS JOIN Digits c
),
Dates AS (
    SELECT DATEADD(day, n, @PeriodStart) AS AttendanceDate
    FROM Nums
    WHERE DATEADD(day, n, @PeriodStart) <= @PeriodEnd
)
INSERT INTO att.Attendance (
    PublicId, CompanyId, EmployeeId, AttendanceDate,
    Status, WorkHours, OvertimeHours, LateMinutes, Source, Remarks,
    CreatedDate, IsDeleted
)
SELECT
    NEWID(),
    e.CompanyId,
    e.EmployeeId,
    d.AttendanceDate,
    CASE WHEN DATEPART(weekday, d.AttendanceDate) IN (1, 7) THEN N'WeeklyOff' ELSE N'Present' END,
    CASE WHEN DATEPART(weekday, d.AttendanceDate) IN (1, 7) THEN CAST(0 AS decimal(5,2)) ELSE CAST(8 AS decimal(5,2)) END,
    CAST(0 AS decimal(5,2)),
    0,
    N'DemoSeed',
    N'Dummy attendance for UAE dump/demo payroll testing',
    SYSUTCDATETIME(),
    0
FROM @Employees e
CROSS JOIN Dates d
WHERE NOT EXISTS (
    SELECT 1
    FROM att.Attendance a
    WHERE a.CompanyId = e.CompanyId
      AND a.EmployeeId = e.EmployeeId
      AND a.AttendanceDate = d.AttendanceDate
      AND a.IsDeleted = 0
);

DECLARE @Inserted int = @@ROWCOUNT;
DECLARE @EmpCount int = (SELECT COUNT(*) FROM @Employees);

PRINT CONCAT('Seeded ', @Inserted, ' attendance row(s) for ', @EmpCount, ' dump/demo employee(s) in ', CONVERT(varchar(10), @PeriodStart, 23), ' .. ', CONVERT(varchar(10), @PeriodEnd, 23), '.');
PRINT 'Next: Global Payroll Run Desk → Re-fetch Attendance → Approve all → Calculate Salary.';
GO
