/* Relink released Global Payroll payslips / run lines to Member login employees
   by EmployeeCode (AETRAM20-DEPTFINA-0002, AETRAM20-DEPTITSU-0001). Idempotent. */
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

DECLARE @Now datetime2 = SYSUTCDATETIME();

;WITH MemberEmp AS (
    SELECT e.Id AS EmployeeId, e.PublicId AS EmployeePublicId, e.EmployeeCode, e.CompanyId
    FROM emp.Employee e
    WHERE e.IsDeleted = 0
      AND e.EmployeeCode IN (N'AETRAM20-DEPTFINA-0002', N'AETRAM20-DEPTITSU-0001')
),
LinesToFix AS (
    SELECT l.Id AS LineId, m.EmployeeId, m.EmployeePublicId, l.EmployeeId AS OldEmployeeId
    FROM gp.PayrollRunLine l
    INNER JOIN MemberEmp m ON m.EmployeeCode = l.EmployeeCode AND m.CompanyId = l.CompanyId
    WHERE l.IsDeleted = 0
      AND (l.EmployeeId <> m.EmployeeId OR l.EmployeePublicId <> m.EmployeePublicId)
)
UPDATE l
SET l.EmployeeId = f.EmployeeId,
    l.EmployeePublicId = f.EmployeePublicId,
    l.ModifiedDate = @Now
FROM gp.PayrollRunLine l
INNER JOIN LinesToFix f ON f.LineId = l.Id;

PRINT CONCAT('UPDATED_RUN_LINES=', @@ROWCOUNT);

;WITH MemberEmp AS (
    SELECT e.Id AS EmployeeId, e.PublicId AS EmployeePublicId, e.EmployeeCode, e.CompanyId
    FROM emp.Employee e
    WHERE e.IsDeleted = 0
      AND e.EmployeeCode IN (N'AETRAM20-DEPTFINA-0002', N'AETRAM20-DEPTITSU-0001')
),
PayslipsToFix AS (
    SELECT p.Id AS PayslipId, m.EmployeeId, m.EmployeePublicId, p.EmployeeId AS OldEmployeeId
    FROM gp.Payslip p
    INNER JOIN gp.PayrollRunLine l ON l.Id = p.RunLineId
    INNER JOIN MemberEmp m ON m.EmployeeCode = l.EmployeeCode AND m.CompanyId = p.CompanyId
    WHERE p.IsDeleted = 0
      AND (p.EmployeeId <> m.EmployeeId OR p.EmployeePublicId <> m.EmployeePublicId)
)
UPDATE p
SET p.EmployeeId = f.EmployeeId,
    p.EmployeePublicId = f.EmployeePublicId,
    p.ModifiedDate = @Now
FROM gp.Payslip p
INNER JOIN PayslipsToFix f ON f.PayslipId = p.Id;

PRINT CONCAT('UPDATED_PAYSLIPS=', @@ROWCOUNT);

-- Ensure Released status if run is Released and payslip exists as Generated
UPDATE p
SET p.Status = N'Released',
    p.ReleasedAt = ISNULL(p.ReleasedAt, @Now),
    p.ModifiedDate = @Now
FROM gp.Payslip p
INNER JOIN gp.PayrollRun r ON r.Id = p.RunId
INNER JOIN gp.PayrollRunLine l ON l.Id = p.RunLineId
WHERE p.IsDeleted = 0
  AND l.IsDeleted = 0
  AND l.EmployeeCode IN (N'AETRAM20-DEPTFINA-0002', N'AETRAM20-DEPTITSU-0001')
  AND r.Status IN (N'Released', N'Locked')
  AND p.Status <> N'Released';

PRINT CONCAT('MARKED_RELEASED=', @@ROWCOUNT);

SELECT
    e.EmployeeCode,
    e.Id AS EmployeeId,
    u.Email,
    p.Id AS PayslipId,
    p.PublicId,
    p.Status,
    p.ReleasedAt,
    p.PeriodStart,
    p.EmployeeId AS PayslipEmployeeId,
    l.EmployeeId AS LineEmployeeId,
    r.Name AS RunName,
    r.Status AS RunStatus
FROM emp.Employee e
LEFT JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
LEFT JOIN gp.PayrollRunLine l
    ON l.EmployeeCode = e.EmployeeCode AND l.CompanyId = e.CompanyId AND l.IsDeleted = 0
LEFT JOIN gp.Payslip p ON p.RunLineId = l.Id AND p.IsDeleted = 0
LEFT JOIN gp.PayrollRun r ON r.Id = ISNULL(p.RunId, l.RunId)
WHERE e.IsDeleted = 0
  AND e.EmployeeCode IN (N'AETRAM20-DEPTFINA-0002', N'AETRAM20-DEPTITSU-0001')
ORDER BY e.EmployeeCode, p.Id DESC;
GO
