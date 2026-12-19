/* Ensure dharshan.c@aetraminfotech.com can sign in with atm@123 (Employee role). Idempotent. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @Email nvarchar(256) = N'dharshan.c@aetraminfotech.com';
-- BCrypt hash for atm@123 (BCrypt.Net-Next)
DECLARE @Hash nvarchar(500) = N'$2a$11$bu8Xiz4IILIi2DBS63nbYuQlQ5WuZ20xkIH86dZ9ifqwWPeYVxGme';
DECLARE @EmployeeId bigint;
DECLARE @CompanyId bigint;
DECLARE @UserId bigint;
DECLARE @First nvarchar(100);
DECLARE @Last nvarchar(100);
DECLARE @Phone nvarchar(50);
DECLARE @RoleId bigint;

SELECT TOP 1
    @EmployeeId = e.Id,
    @CompanyId = e.CompanyId,
    @First = e.FirstName,
    @Last = e.LastName,
    @Phone = e.Phone
FROM emp.Employee e
LEFT JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
WHERE e.IsDeleted = 0
  AND (u.Email = @Email OR e.WorkEmail = @Email OR e.PersonalEmail = @Email OR e.EmployeeCode = N'ATM_IT090')
ORDER BY CASE
    WHEN u.Email = @Email THEN 0
    WHEN e.WorkEmail = @Email THEN 1
    WHEN e.PersonalEmail = @Email THEN 2
    ELSE 3 END;

IF @EmployeeId IS NULL
BEGIN
    SELECT TOP 1 @CompanyId = Id FROM org.Company WHERE IsDeleted = 0 ORDER BY Id;
    IF @CompanyId IS NULL
        THROW 50001, 'No company found to attach Dharshan login.', 1;

    INSERT INTO emp.Employee (
        PublicId, CompanyId, EmployeeCode, FirstName, LastName, WorkEmail, JoinDate,
        EmploymentType, EmploymentStatus, IsActive, CreatedDate, IsDeleted)
    VALUES (
        NEWID(), @CompanyId, N'ATM_IT090', N'Dharshan', N'C', @Email, CAST(SYSUTCDATETIME() AS date),
        N'Full-time', N'Active', 1, SYSUTCDATETIME(), 0);
    SET @EmployeeId = SCOPE_IDENTITY();
    SET @First = N'Dharshan';
    SET @Last = N'C';
    PRINT 'CREATED_EMPLOYEE';
END
ELSE
    PRINT CONCAT('FOUND_EMPLOYEE=', @EmployeeId, ' COMPANY=', @CompanyId);

IF @CompanyId IS NULL
    THROW 50002, 'Employee company could not be resolved.', 1;

-- Keep work email aligned for portal login identity.
UPDATE emp.Employee
SET WorkEmail = @Email,
    ModifiedDate = SYSUTCDATETIME()
WHERE Id = @EmployeeId
  AND (WorkEmail IS NULL OR WorkEmail <> @Email);

SELECT TOP 1 @UserId = Id
FROM sec.[User]
WHERE NormalizedEmail = UPPER(@Email) AND IsDeleted = 0;

IF @UserId IS NULL
BEGIN
    INSERT INTO sec.[User] (
        PublicId, CompanyId, Email, NormalizedEmail, PasswordHash, FirstName, LastName, Phone,
        EmployeeId, EmailConfirmed, IsActive, IsSystemAdmin, CreatedDate, IsDeleted)
    VALUES (
        NEWID(), @CompanyId, @Email, UPPER(@Email), @Hash,
        ISNULL(@First, N'Dharshan'), ISNULL(@Last, N'C'), @Phone,
        @EmployeeId, 1, 1, 0, SYSUTCDATETIME(), 0);
    SET @UserId = SCOPE_IDENTITY();
    PRINT CONCAT('CREATED_USER=', @UserId);
END
ELSE
BEGIN
    UPDATE sec.[User]
    SET PasswordHash = @Hash,
        IsActive = 1,
        EmailConfirmed = 1,
        EmployeeId = ISNULL(EmployeeId, @EmployeeId),
        CompanyId = ISNULL(CompanyId, @CompanyId),
        FirstName = ISNULL(NULLIF(FirstName, N''), ISNULL(@First, N'Dharshan')),
        LastName = ISNULL(NULLIF(LastName, N''), ISNULL(@Last, N'C')),
        ModifiedDate = SYSUTCDATETIME()
    WHERE Id = @UserId;
    PRINT CONCAT('UPDATED_USER=', @UserId);
END

SELECT TOP 1 @RoleId = Id
FROM sec.[Role]
WHERE CompanyId = @CompanyId
  AND IsDeleted = 0
  AND (NormalizedName IN (N'EMPLOYEE', N'MEMBER') OR Name IN (N'Employee', N'Member'))
ORDER BY CASE WHEN NormalizedName = N'EMPLOYEE' THEN 0 ELSE 1 END;

IF @RoleId IS NULL
BEGIN
    INSERT INTO sec.[Role] (PublicId, CompanyId, Name, NormalizedName, IsActive, CreatedDate, IsDeleted)
    VALUES (NEWID(), @CompanyId, N'Employee', N'EMPLOYEE', 1, SYSUTCDATETIME(), 0);
    SET @RoleId = SCOPE_IDENTITY();
    PRINT CONCAT('CREATED_ROLE=', @RoleId);
END

IF NOT EXISTS (
    SELECT 1 FROM sec.UserRole
    WHERE UserId = @UserId AND RoleId = @RoleId AND IsDeleted = 0)
BEGIN
    INSERT INTO sec.UserRole (PublicId, CompanyId, UserId, RoleId, CreatedDate, IsDeleted)
    VALUES (NEWID(), @CompanyId, @UserId, @RoleId, SYSUTCDATETIME(), 0);
    PRINT 'LINKED_EMPLOYEE_ROLE';
END

SELECT
    u.Id AS UserId,
    u.Email,
    u.IsActive,
    u.EmployeeId,
    e.EmployeeCode,
    e.FirstName,
    e.LastName,
    r.Name AS RoleName
FROM sec.[User] u
LEFT JOIN emp.Employee e ON e.Id = u.EmployeeId
LEFT JOIN sec.UserRole ur ON ur.UserId = u.Id AND ur.IsDeleted = 0
LEFT JOIN sec.[Role] r ON r.Id = ur.RoleId AND r.IsDeleted = 0
WHERE u.Id = @UserId;
GO
