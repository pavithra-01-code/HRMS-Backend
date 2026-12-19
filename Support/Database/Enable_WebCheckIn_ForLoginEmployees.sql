-- Old HRMS: office web punch is allowed when emp.Employee.IsWebCheckIn = 1
-- (or on an approved WFH day). The new column defaulted to 0.
UPDATE e
SET e.IsWebCheckIn = 1
FROM [emp].[Employee] e
WHERE e.IsDeleted = 0
  AND e.IsActive = 1
  AND e.IsWebCheckIn = 0
  AND (
        EXISTS (
            SELECT 1
            FROM [sec].[User] u
            WHERE u.IsDeleted = 0
              AND (u.EmployeeId = e.Id
                OR (u.Email IS NOT NULL AND e.WorkEmail IS NOT NULL AND LOWER(u.Email) = LOWER(e.WorkEmail)))
        )
     );
