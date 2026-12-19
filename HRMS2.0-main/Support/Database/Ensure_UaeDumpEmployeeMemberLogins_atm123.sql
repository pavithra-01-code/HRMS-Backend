/* Ensure UAE dump payroll employees can sign in (Member) with atm@123 and open My Payslips.
   Targets: AETRAM20-DEPTFINA-0002 (naveen), AETRAM20-DEPTITSU-0001 (Praveen). Idempotent. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- BCrypt hash for atm@123 (BCrypt.Net-Next)
DECLARE @Hash nvarchar(500) = N'$2a$11$bu8Xiz4IILIi2DBS63nbYuQlQ5WuZ20xkIH86dZ9ifqwWPeYVxGme';
DECLARE @Now datetime2 = SYSUTCDATETIME();

DECLARE @Targets TABLE (
    EmployeeCode nvarchar(50) NOT NULL,
    Email nvarchar(256) NOT NULL,
    FirstName nvarchar(100) NOT NULL,
    LastName nvarchar(100) NOT NULL
);

INSERT INTO @Targets (EmployeeCode, Email, FirstName, LastName) VALUES
(N'AETRAM20-DEPTFINA-0002', N'naveen.finserv@aetram.test', N'naveen', N'naveen'),
(N'AETRAM20-DEPTITSU-0001', N'praveen.finserv@aetram.test', N'Praveen', N'Praveen');

DECLARE @EmployeeCode nvarchar(50), @Email nvarchar(256), @First nvarchar(100), @Last nvarchar(100);
DECLARE @EmployeeId bigint, @CompanyId bigint, @UserId bigint, @RoleId bigint;
DECLARE @LegalEntityId bigint, @GlobalIdentityId bigint;

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
SELECT EmployeeCode, Email, FirstName, LastName FROM @Targets;

OPEN cur;
FETCH NEXT FROM cur INTO @EmployeeCode, @Email, @First, @Last;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @EmployeeId = NULL;
    SET @CompanyId = NULL;
    SET @UserId = NULL;
    SET @RoleId = NULL;
    SET @LegalEntityId = NULL;
    SET @GlobalIdentityId = NULL;

    SELECT TOP 1
        @EmployeeId = e.Id,
        @CompanyId = e.CompanyId
    FROM emp.Employee e
    WHERE e.IsDeleted = 0
      AND e.EmployeeCode = @EmployeeCode
    ORDER BY e.Id;

    IF @EmployeeId IS NULL
    BEGIN
        PRINT CONCAT('SKIP_MISSING_EMPLOYEE=', @EmployeeCode);
        FETCH NEXT FROM cur INTO @EmployeeCode, @Email, @First, @Last;
        CONTINUE;
    END

    UPDATE emp.Employee
    SET WorkEmail = @Email,
        FirstName = ISNULL(NULLIF(FirstName, N''), @First),
        LastName = ISNULL(NULLIF(LastName, N''), @Last),
        IsActive = 1,
        ModifiedDate = @Now
    WHERE Id = @EmployeeId;

    SELECT TOP 1 @LegalEntityId = gie.LegalEntityId
    FROM sec.GlobalIdentityEmployee gie
    WHERE gie.EmployeeId = @EmployeeId AND gie.IsDeleted = 0 AND gie.LegalEntityId IS NOT NULL
    ORDER BY gie.Id DESC;

    IF @LegalEntityId IS NULL
    BEGIN
        SELECT TOP 1 @LegalEntityId = p.LegalEntityId
        FROM gp.EmployeePayrollProfile p
        WHERE p.EmployeeId = @EmployeeId AND p.IsDeleted = 0
          AND p.Status NOT IN (N'Superseded', N'Inactive')
        ORDER BY p.Id DESC;
    END

    IF @LegalEntityId IS NULL
    BEGIN
        SELECT TOP 1 @LegalEntityId = le.Id
        FROM gp.LegalEntity le
        WHERE le.CompanyId = @CompanyId
          AND le.IsDeleted = 0
          AND le.IsActive = 1
          AND le.CountryCode = N'AE'
        ORDER BY le.Id;
    END

    SELECT TOP 1 @UserId = u.Id
    FROM sec.[User] u
    WHERE u.IsDeleted = 0
      AND (u.NormalizedEmail = UPPER(@Email) OR u.EmployeeId = @EmployeeId)
    ORDER BY CASE WHEN u.NormalizedEmail = UPPER(@Email) THEN 0 ELSE 1 END, u.Id;

    IF @UserId IS NULL
    BEGIN
        INSERT INTO sec.[User] (
            PublicId, CompanyId, Email, NormalizedEmail, PasswordHash, FirstName, LastName,
            EmployeeId, EmailConfirmed, IsActive, IsSystemAdmin, CreatedDate, IsDeleted)
        VALUES (
            NEWID(), @CompanyId, @Email, UPPER(@Email), @Hash, @First, @Last,
            @EmployeeId, 1, 1, 0, @Now, 0);
        SET @UserId = SCOPE_IDENTITY();
        PRINT CONCAT('CREATED_USER=', @Email);
    END
    ELSE
    BEGIN
        UPDATE sec.[User]
        SET Email = @Email,
            NormalizedEmail = UPPER(@Email),
            PasswordHash = @Hash,
            FirstName = @First,
            LastName = @Last,
            EmployeeId = @EmployeeId,
            CompanyId = @CompanyId,
            EmailConfirmed = 1,
            IsActive = 1,
            IsDeleted = 0,
            DeletedDate = NULL,
            ModifiedDate = @Now
        WHERE Id = @UserId;
        PRINT CONCAT('UPDATED_USER=', @Email);
    END

    SELECT TOP 1 @RoleId = r.Id
    FROM sec.[Role] r
    WHERE r.CompanyId = @CompanyId
      AND r.IsDeleted = 0
      AND r.NormalizedName IN (N'MEMBER', N'EMPLOYEE')
    ORDER BY CASE WHEN r.NormalizedName = N'MEMBER' THEN 0 ELSE 1 END;

    IF @RoleId IS NULL
    BEGIN
        INSERT INTO sec.[Role] (PublicId, CompanyId, Name, NormalizedName, Description, IsActive, CreatedDate, IsDeleted)
        VALUES (NEWID(), @CompanyId, N'Member', N'MEMBER', N'Employee self-service', 1, @Now, 0);
        SET @RoleId = SCOPE_IDENTITY();
    END

    IF NOT EXISTS (
        SELECT 1 FROM sec.UserRole
        WHERE UserId = @UserId AND RoleId = @RoleId AND IsDeleted = 0)
    BEGIN
        INSERT INTO sec.UserRole (PublicId, CompanyId, UserId, RoleId, CreatedDate, IsDeleted)
        VALUES (NEWID(), @CompanyId, @UserId, @RoleId, @Now, 0);
    END

    IF NOT EXISTS (
        SELECT 1 FROM sec.GlobalIdentity
        WHERE NormalizedEmail = UPPER(@Email) AND IsDeleted = 0)
    BEGIN
        INSERT INTO sec.GlobalIdentity (PublicId, Email, NormalizedEmail, PasswordHash, EmailVerified, IsActive, CreatedDate, IsDeleted)
        VALUES (NEWID(), @Email, UPPER(@Email), @Hash, 1, 1, @Now, 0);
    END
    ELSE
    BEGIN
        UPDATE sec.GlobalIdentity
        SET PasswordHash = @Hash,
            Email = @Email,
            EmailVerified = 1,
            IsActive = 1,
            IsDeleted = 0,
            ModifiedDate = @Now
        WHERE NormalizedEmail = UPPER(@Email);
    END

    SELECT TOP 1 @GlobalIdentityId = Id
    FROM sec.GlobalIdentity
    WHERE NormalizedEmail = UPPER(@Email) AND IsDeleted = 0;

    IF @GlobalIdentityId IS NOT NULL
       AND NOT EXISTS (
           SELECT 1 FROM sec.GlobalIdentityUser
           WHERE GlobalIdentityId = @GlobalIdentityId AND UserId = @UserId AND IsDeleted = 0)
    BEGIN
        INSERT INTO sec.GlobalIdentityUser (
            PublicId, GlobalIdentityId, UserId, CompanyId, LinkStatus, LinkedAt, LinkReason, IsDeleted)
        VALUES (
            NEWID(), @GlobalIdentityId, @UserId, @CompanyId, N'Verified', @Now, N'UAE dump employee member login', 0);
    END

    IF @GlobalIdentityId IS NOT NULL
       AND NOT EXISTS (
           SELECT 1 FROM sec.GlobalIdentityEmployee
           WHERE GlobalIdentityId = @GlobalIdentityId AND EmployeeId = @EmployeeId AND IsDeleted = 0)
    BEGIN
        INSERT INTO sec.GlobalIdentityEmployee (
            PublicId, GlobalIdentityId, EmployeeId, CompanyId, LegalEntityId, CountryCode,
            LinkStatus, LinkedAt, IsDeleted)
        VALUES (
            NEWID(), @GlobalIdentityId, @EmployeeId, @CompanyId, @LegalEntityId, N'AE',
            N'Verified', @Now, 0);
    END
    ELSE IF @GlobalIdentityId IS NOT NULL
    BEGIN
        UPDATE sec.GlobalIdentityEmployee
        SET LegalEntityId = ISNULL(@LegalEntityId, LegalEntityId),
            CountryCode = N'AE',
            LinkStatus = N'Verified',
            IsDeleted = 0,
            CompanyId = @CompanyId
        WHERE GlobalIdentityId = @GlobalIdentityId
          AND EmployeeId = @EmployeeId;
    END

    IF @GlobalIdentityId IS NOT NULL AND @LegalEntityId IS NOT NULL
    BEGIN
        IF NOT EXISTS (
            SELECT 1 FROM sec.UserEntityAccess
            WHERE UserId = @UserId AND LegalEntityId = @LegalEntityId AND IsDeleted = 0)
        BEGIN
            INSERT INTO sec.UserEntityAccess (
                PublicId, GlobalIdentityId, UserId, CompanyId, LegalEntityId,
                IsActive, LinkStatus, GrantedAt, GrantReason, IsDeleted)
            VALUES (
                NEWID(), @GlobalIdentityId, @UserId, @CompanyId, @LegalEntityId,
                1, N'Verified', @Now, N'UAE dump employee member login', 0);
        END
        ELSE
        BEGIN
            UPDATE sec.UserEntityAccess
            SET IsActive = 1,
                LinkStatus = N'Verified',
                RevokedAt = NULL,
                GlobalIdentityId = @GlobalIdentityId,
                CompanyId = @CompanyId,
                IsDeleted = 0
            WHERE UserId = @UserId AND LegalEntityId = @LegalEntityId;
        END
    END

    PRINT CONCAT('READY=', @Email, ' CODE=', @EmployeeCode, ' LE=', ISNULL(CONVERT(nvarchar(30), @LegalEntityId), N'NULL'));
    FETCH NEXT FROM cur INTO @EmployeeCode, @Email, @First, @Last;
END

CLOSE cur;
DEALLOCATE cur;

SELECT
    e.EmployeeCode,
    e.WorkEmail,
    u.Email AS LoginEmail,
    u.IsActive,
    r.Name AS RoleName,
    le.Name AS LegalEntityName,
    le.CountryCode
FROM @Targets t
INNER JOIN emp.Employee e ON e.EmployeeCode = t.EmployeeCode AND e.IsDeleted = 0
LEFT JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
LEFT JOIN sec.UserRole ur ON ur.UserId = u.Id AND ur.IsDeleted = 0
LEFT JOIN sec.[Role] r ON r.Id = ur.RoleId AND r.IsDeleted = 0
LEFT JOIN sec.UserEntityAccess uea ON uea.UserId = u.Id AND uea.IsDeleted = 0 AND uea.IsActive = 1
LEFT JOIN gp.LegalEntity le ON le.Id = uea.LegalEntityId AND le.IsDeleted = 0
ORDER BY e.EmployeeCode, r.Name;
GO
