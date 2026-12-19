/*
  HRMS full mock data seed
  ------------------------
  Target : SQL Server database uathrms (or any DB with the HRMS schema applied)
  Safe   : idempotent for the DEMO company. Do NOT run against production/UAT.

  Sample logins
    1. Super Admin     admin@gmail.com       Admin@123
    2. HR Admin        hr@gmail.com          HrAdmin@123
    3. Department Head manager@gmail.com     Manager@123
    4. Payroll Admin   payroll@gmail.com     Payroll@123
    5. Employee        employee@gmail.com    Employee@123
    6. IT Admin        it@gmail.com          ItAdmin@123

  Usage (example):
    sqlcmd -S "(localdb)\MSSQLLocalDB" -d uathrms -E -C -I -i Seed_FullMockData.sql
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/* ---------- permissions (idempotent) ---------- */
;WITH m(Module) AS (
    SELECT v FROM (VALUES (N'Organization'),(N'Security'),(N'Employee'),(N'Attendance'),(N'Leave'),(N'Payroll'),(N'Expense'),
                          (N'Performance'),(N'Training'),(N'HelpDesk'),(N'Survey'),(N'Recruitment'),(N'Onboarding'),
                          (N'Offboarding'),(N'Asset'),(N'Workflow'),(N'Report'),(N'Settings')) x(v)),
     a(Action) AS (
    SELECT v FROM (VALUES (N'View'),(N'Create'),(N'Edit'),(N'Delete'),(N'Approve'),(N'Export')) x(v))
INSERT INTO [sec].[Permission] ([Code], [Name], [Module], [Description])
SELECT CONCAT(m.Module, N'.', a.Action), CONCAT(a.Action, N' ', m.Module), m.Module, NULL
FROM   m CROSS JOIN a
WHERE  NOT EXISTS (SELECT 1 FROM [sec].[Permission] p WHERE p.[Code] = CONCAT(m.Module, N'.', a.Action));
GO

IF OBJECT_ID(N'dbo.uspMockFillEmptyTables', N'P') IS NOT NULL
    DROP PROCEDURE dbo.uspMockFillEmptyTables;
GO

CREATE PROCEDURE dbo.uspMockFillEmptyTables
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @pass int = 1;
    DECLARE @schema sysname, @table sysname, @obj int;
    DECLARE @cnt int, @sql nvarchar(max), @cols nvarchar(max), @vals nvarchar(max);
    DECLARE @row int;
    DECLARE @col sysname, @type sysname, @maxlen int, @prec int, @scale int, @colid int;
    DECLARE @isFk bit, @fkSchema sysname, @fkTable sysname, @fkCol sysname;
    DECLARE @checkDef nvarchar(max), @lit nvarchar(400), @p int, @q int;
    DECLARE @expr nvarchar(max);
    DECLARE @failed TABLE (FullName nvarchar(300) NOT NULL, Err nvarchar(4000) NULL);

    WHILE @pass <= 15
    BEGIN
        DECLARE tcur CURSOR LOCAL FAST_FORWARD FOR
            SELECT s.name, t.name, t.object_id
            FROM sys.tables t
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE t.is_ms_shipped = 0
              AND s.name NOT IN (N'dbo', N'sys')
            ORDER BY s.name, t.name;

        OPEN tcur;
        FETCH NEXT FROM tcur INTO @schema, @table, @obj;
        WHILE @@FETCH_STATUS = 0
        BEGIN
            SET @sql = N'SELECT @cnt = COUNT_BIG(*) FROM ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + N';';
            EXEC sys.sp_executesql @sql, N'@cnt int OUTPUT', @cnt OUTPUT;

            IF @cnt = 0
            BEGIN
                SET @row = 1;
                WHILE @row <= 2
                BEGIN
                    SET @cols = N'';
                    SET @vals = N'';

                    DECLARE ccur CURSOR LOCAL FAST_FORWARD FOR
                        SELECT c.name, ty.name, c.max_length, c.precision, c.scale, c.column_id
                        FROM sys.columns c
                        JOIN sys.types ty ON ty.user_type_id = c.user_type_id
                        WHERE c.object_id = @obj
                          AND c.is_identity = 0
                          AND c.is_computed = 0
                          AND c.system_type_id <> 189 -- timestamp/rowversion
                          AND c.is_nullable = 0
                          AND c.default_object_id = 0
                        ORDER BY c.column_id;

                    OPEN ccur;
                    FETCH NEXT FROM ccur INTO @col, @type, @maxlen, @prec, @scale, @colid;
                    WHILE @@FETCH_STATUS = 0
                    BEGIN
                        SET @expr = NULL;
                        SET @isFk = 0;
                        SET @fkSchema = NULL; SET @fkTable = NULL; SET @fkCol = NULL;

                        SELECT TOP 1
                            @isFk = 1,
                            @fkSchema = rs.name,
                            @fkTable = rt.name,
                            @fkCol = rc.name
                        FROM sys.foreign_key_columns fkc
                        JOIN sys.tables rt ON rt.object_id = fkc.referenced_object_id
                        JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
                        JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
                        WHERE fkc.parent_object_id = @obj
                          AND fkc.parent_column_id = @colid;

                        IF @isFk = 1
                        BEGIN
                            SET @expr = N'(SELECT ' + QUOTENAME(@fkCol) + N' FROM ' + QUOTENAME(@fkSchema) + N'.' + QUOTENAME(@fkTable)
                                      + N' ORDER BY ' + QUOTENAME(@fkCol)
                                      + N' OFFSET ' + CAST(@row - 1 AS nvarchar(10)) + N' ROWS FETCH NEXT 1 ROW ONLY)';
                        END
                        ELSE
                        BEGIN
                            SET @checkDef = NULL;
                            SELECT TOP 1 @checkDef = cc.definition
                            FROM sys.check_constraints cc
                            WHERE cc.parent_object_id = @obj
                              AND cc.definition LIKE N'%' + QUOTENAME(@col) + N'%'
                              AND (cc.definition LIKE N'% IN %' OR cc.definition LIKE N'%=N''%' OR cc.definition LIKE N'%]=N''%');

                            SET @lit = NULL;
                            IF @checkDef IS NOT NULL
                            BEGIN
                                SET @p = CHARINDEX(N'N''', @checkDef);
                                IF @p > 0
                                BEGIN
                                    SET @q = CHARINDEX(N'''', @checkDef, @p + 2);
                                    IF @q > @p
                                        SET @lit = SUBSTRING(@checkDef, @p + 2, @q - (@p + 2));
                                END
                            END

                            IF @col IN (N'CountryCode') SET @expr = N'N''IN''';
                            ELSE IF @col IN (N'CurrencyCode') SET @expr = N'N''INR''';
                            ELSE IF @col LIKE N'%Json%' OR @col LIKE N'%JSON%' SET @expr = N'N''{}''';
                            ELSE IF @lit IS NOT NULL SET @expr = N'N''' + REPLACE(@lit, N'''', N'''''') + N'''';
                            ELSE IF @type IN (N'bit') SET @expr = CASE WHEN @col IN (N'IsDeleted') THEN N'0' ELSE N'1' END;
                            ELSE IF @type IN (N'tinyint', N'smallint', N'int', N'bigint')
                                SET @expr = CASE
                                    WHEN @col LIKE N'%Year%' THEN N'2026'
                                    WHEN @col LIKE N'%Month%' THEN N'12'
                                    WHEN @col LIKE N'%Day%' THEN N'1'
                                    ELSE CAST(@row AS nvarchar(10))
                                END;
                            ELSE IF @type IN (N'decimal', N'numeric', N'money', N'smallmoney', N'float', N'real')
                                SET @expr = CASE WHEN @col LIKE N'%Amount%' OR @col LIKE N'%Salary%' OR @col LIKE N'%Cost%' THEN N'1000.00' ELSE N'1.00' END;
                            ELSE IF @type = N'date' SET @expr = CASE WHEN @col LIKE N'%End%' OR @col LIKE N'%To' THEN N'''2026-12-31''' ELSE N'''2026-12-01''' END;
                            ELSE IF @type IN (N'datetime', N'datetime2', N'smalldatetime', N'datetimeoffset')
                                SET @expr = CASE WHEN @col LIKE N'%End%' OR @col LIKE N'Out%' THEN N'''2026-12-01T18:00:00''' ELSE N'''2026-12-01T09:00:00''' END;
                            ELSE IF @type = N'time' SET @expr = CASE WHEN @col LIKE N'%End%' OR @col LIKE N'Out%' THEN N'''18:00:00''' ELSE N'''09:00:00''' END;
                            ELSE IF @type = N'uniqueidentifier' SET @expr = N'NEWID()';
                            ELSE IF @type IN (N'binary', N'varbinary', N'image') SET @expr = N'0x00';
                            ELSE IF @col LIKE N'%Email%' SET @expr = N'N''mock' + CAST(@row AS nvarchar(10)) + N'@demo.local''';
                            ELSE IF @type IN (N'char', N'nchar')
                            BEGIN
                                DECLARE @clen int = CASE WHEN @type IN (N'nchar') THEN @maxlen / 2 ELSE @maxlen END;
                                IF @clen = 2 SET @expr = N'''IN''';
                                ELSE IF @clen = 3 SET @expr = N'''INR''';
                                ELSE SET @expr = N'''' + LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N'') + REPLICATE(N'X', @clen), @clen) + N'''';
                            END
                            ELSE
                            BEGIN
                                DECLARE @nlen int = CASE WHEN @maxlen < 0 THEN 80 WHEN @type IN (N'nvarchar', N'nchar') THEN @maxlen / 2 ELSE @maxlen END;
                                DECLARE @base nvarchar(200) =
                                    CASE
                                        WHEN @col LIKE N'%Code%' THEN N'MOCK' + CAST(@row AS nvarchar(10))
                                        WHEN @col LIKE N'%Name%' OR @col LIKE N'%Title%' THEN N'Mock ' + @table + N' ' + CAST(@row AS nvarchar(10))
                                        WHEN @col LIKE N'%Status%' THEN N'Active'
                                        WHEN @col LIKE N'%Type%' THEN N'Standard'
                                        ELSE N'Mock' + CAST(@row AS nvarchar(10))
                                    END;
                                IF @nlen < 1 SET @nlen = 20;
                                SET @expr = N'N''' + REPLACE(LEFT(@base, @nlen), N'''', N'''''') + N'''';
                            END
                        END

                        IF @cols <> N'' BEGIN SET @cols += N', '; SET @vals += N', '; END
                        SET @cols += QUOTENAME(@col);
                        SET @vals += @expr;

                        FETCH NEXT FROM ccur INTO @col, @type, @maxlen, @prec, @scale, @colid;
                    END
                    CLOSE ccur; DEALLOCATE ccur;

                    BEGIN TRY
                        IF @cols = N''
                            SET @sql = N'INSERT INTO ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + N' DEFAULT VALUES;';
                        ELSE
                            SET @sql = N'INSERT INTO ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + N' (' + @cols + N') SELECT ' + @vals + N';';
                        EXEC sys.sp_executesql @sql;
                    END TRY
                    BEGIN CATCH
                        IF @row = 1 AND NOT EXISTS (SELECT 1 FROM @failed WHERE FullName = @schema + N'.' + @table)
                            INSERT INTO @failed(FullName, Err) VALUES (@schema + N'.' + @table, ERROR_MESSAGE());
                    END CATCH

                    SET @row += 1;
                END
            END

            FETCH NEXT FROM tcur INTO @schema, @table, @obj;
        END
        CLOSE tcur; DEALLOCATE tcur;
        SET @pass += 1;
    END

    SELECT FullName AS FailedTable, Err AS ErrorMessage FROM @failed ORDER BY FullName;
END
GO

BEGIN TRANSACTION;

DECLARE @CompanyId bigint;
DECLARE @BranchId bigint;
DECLARE @DeptHr bigint, @DeptEng bigint, @DeptFin bigint, @DeptSales bigint;
DECLARE @DesigAdmin bigint, @DesigHr bigint, @DesigMgr bigint, @DesigEng bigint, @DesigPay bigint, @DesigEmp bigint, @DesigIt bigint;
DECLARE @ShiftId bigint;
DECLARE @EmpAdmin bigint, @EmpHr bigint, @EmpMgr bigint, @EmpPay bigint, @EmpStaff bigint, @EmpIt bigint;
DECLARE @UserAdmin bigint, @UserHr bigint, @UserMgr bigint, @UserPay bigint, @UserStaff bigint, @UserIt bigint;
DECLARE @RoleSuper bigint, @RoleHr bigint, @RoleHead bigint, @RolePay bigint, @RoleEmp bigint, @RoleIt bigint;
DECLARE @LeaveCl bigint, @LeaveSl bigint, @LeaveEl bigint;
DECLARE @PolicyId bigint, @StructId bigint, @CompBasic bigint, @CompHra bigint, @CompPf bigint;
DECLARE @RunId bigint, @LineId bigint;
DECLARE @OrgGroupId bigint, @RegionId bigint, @GpOrgId bigint, @LegalEntityId bigint;
DECLARE @HashAdmin nvarchar(200) = N'$2b$11$cp91ivsEE0ws7mJNsRlmNOfjwecdvj5d.uvfz7mHRLrAO5aPqovIi';
DECLARE @HashHr nvarchar(200) = N'$2b$11$cCza/cWTXLv2UehA.RJxI.5qdw3bmTC7AHwyuDxWK91JpeNNjXDRm';
DECLARE @HashMgr nvarchar(200) = N'$2b$11$H0wPgh5uuihgMrx1WP23VeURtjwhC3bNmPJq8i7Yu2vdY/a4e1Db2';
DECLARE @HashPay nvarchar(200) = N'$2b$11$fGfBGPylKd.Dw/lu9XJO5u5s1Hx0IiHiU5i40SvQLcOl/pVqE3RHq';
DECLARE @HashEmp nvarchar(200) = N'$2b$11$AaQI6xjNRgZgRywSU1lJlu.DbPaqJUkxqJCsOP2yIYZgGF/5GcNo6';
DECLARE @HashIt nvarchar(200) = N'$2b$11$hkkPTCFUi2plfP2ACK5hMehXoMjm4W6IZ47eEMG0N8s1yUmLoyIM.';

IF NOT EXISTS (SELECT 1 FROM [org].[Company] WHERE [Code] = N'DEMO' AND [IsDeleted] = 0)
BEGIN
    INSERT INTO [org].[Company]
        ([Code], [Name], [LegalName], [RegistrationNo], [TaxNo], [Email], [Phone], [Website],
         [AddressLine1], [City], [State], [PostalCode], [Country], [TimeZoneId], [CurrencyCode], [FiscalYearStartMonth])
    VALUES
        (N'DEMO', N'Pavithra Demo Pvt Ltd', N'Pavithra Demo Private Limited', N'U72900TN2020PTC000001', N'33AAAAA0000A1Z5',
         N'admin@gmail.com', N'04440000000', N'https://demo.local',
         N'12 Demo Street', N'Chennai', N'Tamil Nadu', N'600001', N'India', N'India Standard Time', N'INR', 4);

    SET @CompanyId = SCOPE_IDENTITY();

    IF COL_LENGTH(N'org.Company', N'CountryCode') IS NOT NULL
        EXEC sys.sp_executesql N'UPDATE [org].[Company] SET [CountryCode] = N''IN'' WHERE [Id] = @id', N'@id bigint', @id = @CompanyId;

    IF OBJECT_ID(N'org.OrganizationGroup', N'U') IS NOT NULL
    BEGIN
        INSERT INTO [org].[OrganizationGroup] ([OrganizationCode], [OrganizationName], [Description])
        VALUES (N'DEMOGRP', N'Pavithra Group', N'Demo organization group');
        SET @OrgGroupId = SCOPE_IDENTITY();

        IF OBJECT_ID(N'org.CountryRegion', N'U') IS NOT NULL
        BEGIN
            INSERT INTO [org].[CountryRegion] ([OrganizationGroupId], [RegionCode], [CountryName], [CountryCode])
            VALUES (@OrgGroupId, N'IN', N'India', 'IN');
            SET @RegionId = SCOPE_IDENTITY();
        END

        IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NOT NULL
            EXEC sys.sp_executesql N'UPDATE [org].[Company] SET [OrganizationGroupId] = @g WHERE [Id] = @id',
                N'@g bigint, @id bigint', @g = @OrgGroupId, @id = @CompanyId;
    END

    INSERT INTO [org].[Branch]
        ([CompanyId], [Code], [Name], [AddressLine1], [City], [State], [PostalCode], [Country], [Phone], [Email],
         [TimeZoneId], [Latitude], [Longitude], [GeoFenceRadiusMeters], [IsHeadOffice])
    VALUES
        (@CompanyId, N'CHN', N'Chennai Head Office', N'12 Demo Street', N'Chennai', N'Tamil Nadu', N'600001', N'India',
         N'04440000000', N'hr@gmail.com', N'India Standard Time', 13.082700, 80.270700, 250, 1);
    SET @BranchId = SCOPE_IDENTITY();

    INSERT INTO [org].[Department] ([CompanyId], [Code], [Name]) VALUES
        (@CompanyId, N'HR', N'Human Resources'),
        (@CompanyId, N'ENG', N'Engineering'),
        (@CompanyId, N'FIN', N'Finance'),
        (@CompanyId, N'SAL', N'Sales');
    SELECT @DeptHr = [Id] FROM [org].[Department] WHERE [CompanyId] = @CompanyId AND [Code] = N'HR';
    SELECT @DeptEng = [Id] FROM [org].[Department] WHERE [CompanyId] = @CompanyId AND [Code] = N'ENG';
    SELECT @DeptFin = [Id] FROM [org].[Department] WHERE [CompanyId] = @CompanyId AND [Code] = N'FIN';
    SELECT @DeptSales = [Id] FROM [org].[Department] WHERE [CompanyId] = @CompanyId AND [Code] = N'SAL';

    INSERT INTO [org].[Designation] ([CompanyId], [Code], [Name], [Level], [IsLead]) VALUES
        (@CompanyId, N'ADM', N'System Administrator', 1, 1),
        (@CompanyId, N'HRM', N'HR Manager', 2, 1),
        (@CompanyId, N'EMG', N'Engineering Manager', 2, 1),
        (@CompanyId, N'SWE', N'Software Engineer', 4, 0),
        (@CompanyId, N'PAY', N'Payroll Specialist', 3, 0),
        (@CompanyId, N'EMP', N'Associate', 5, 0),
        (@CompanyId, N'ITA', N'IT Administrator', 3, 0);
    SELECT @DesigAdmin = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'ADM';
    SELECT @DesigHr = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'HRM';
    SELECT @DesigMgr = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'EMG';
    SELECT @DesigEng = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'SWE';
    SELECT @DesigPay = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'PAY';
    SELECT @DesigEmp = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'EMP';
    SELECT @DesigIt = [Id] FROM [org].[Designation] WHERE [CompanyId] = @CompanyId AND [Code] = N'ITA';

    INSERT INTO [att].[Shift] ([CompanyId], [Code], [Name], [StartTime], [EndTime], [GraceMinutes], [BreakMinutes], [WeekOffDays])
    VALUES (@CompanyId, N'GEN', N'General', '09:15', '18:15', 10, 60, N'Sat,Sun');
    SET @ShiftId = SCOPE_IDENTITY();

    INSERT INTO [emp].[Employee]
        ([CompanyId], [EmployeeCode], [FirstName], [LastName], [WorkEmail], [Phone], [DateOfBirth], [Gender], [MaritalStatus],
         [Nationality], [BloodGroup], [BranchId], [DepartmentId], [DesignationId], [ShiftId], [WorkLocation],
         [JoinDate], [EmploymentType], [EmploymentStatus], [IsTeamLead])
    VALUES
        (@CompanyId, N'EMP001', N'Aarav',  N'Admin',   N'admin@gmail.com',    N'9000000001', '1990-01-15', N'Male',   N'Married', N'Indian', N'B+', @BranchId, @DeptFin,   @DesigAdmin, @ShiftId, N'Chennai', '2021-04-12', N'FullTime', N'Active', 1),
        (@CompanyId, N'EMP002', N'Priya',  N'Shah',    N'hr@gmail.com',       N'9000000002', '1992-03-20', N'Female', N'Single',  N'Indian', N'O+', @BranchId, @DeptHr,    @DesigHr,    @ShiftId, N'Chennai', '2022-06-01', N'FullTime', N'Active', 1),
        (@CompanyId, N'EMP003', N'Rohan',  N'Menon',   N'manager@gmail.com',  N'9000000003', '1988-07-11', N'Male',   N'Married', N'Indian', N'A+', @BranchId, @DeptEng,   @DesigMgr,   @ShiftId, N'Chennai', '2020-11-18', N'FullTime', N'Active', 1),
        (@CompanyId, N'EMP004', N'Meera',  N'Nair',    N'payroll@gmail.com',  N'9000000004', '1991-09-09', N'Female', N'Married', N'Indian', N'AB+',@BranchId, @DeptFin,   @DesigPay,   @ShiftId, N'Chennai', '2023-09-09', N'FullTime', N'Active', 0),
        (@CompanyId, N'EMP005', N'Neha',   N'Iyer',    N'employee@gmail.com', N'9000000005', '1996-05-04', N'Female', N'Single',  N'Indian', N'B+', @BranchId, @DeptEng,   @DesigEng,   @ShiftId, N'Chennai', '2024-07-22', N'FullTime', N'Active', 0),
        (@CompanyId, N'EMP006', N'Karthik',N'Rao',     N'it@gmail.com',       N'9000000006', '1993-02-14', N'Male',   N'Single',  N'Indian', N'O+', @BranchId, @DeptEng,   @DesigIt,    @ShiftId, N'Chennai', '2023-02-14', N'FullTime', N'Active', 0),
        (@CompanyId, N'EMP007', N'Divya',  N'Krishnan',N'divya.k@demo.local', N'9000000007', '1998-08-01', N'Female', N'Single',  N'Indian', N'A+', @BranchId, @DeptSales, @DesigEmp,   @ShiftId, N'Chennai', '2025-12-01', N'FullTime', N'Probation', 0),
        (@CompanyId, N'EMP008', N'Arun',   N'Das',     N'arun.das@demo.local',N'9000000008', '1994-12-12', N'Male',   N'Married', N'Indian', N'B+', @BranchId, @DeptSales, @DesigEmp,   @ShiftId, N'Chennai', '2025-05-16', N'FullTime', N'Active', 0);

    SELECT @EmpAdmin = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP001';
    SELECT @EmpHr    = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP002';
    SELECT @EmpMgr   = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP003';
    SELECT @EmpPay   = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP004';
    SELECT @EmpStaff = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP005';
    SELECT @EmpIt    = [Id] FROM [emp].[Employee] WHERE [CompanyId] = @CompanyId AND [EmployeeCode] = N'EMP006';

    UPDATE [emp].[Employee] SET [ReportingManagerId] = @EmpAdmin WHERE [CompanyId] = @CompanyId AND [EmployeeCode] IN (N'EMP002', N'EMP003', N'EMP004', N'EMP006');
    UPDATE [emp].[Employee] SET [ReportingManagerId] = @EmpMgr   WHERE [CompanyId] = @CompanyId AND [EmployeeCode] IN (N'EMP005', N'EMP007', N'EMP008');
    UPDATE [org].[Department] SET [HeadEmployeeId] = @EmpHr  WHERE [Id] = @DeptHr;
    UPDATE [org].[Department] SET [HeadEmployeeId] = @EmpMgr WHERE [Id] = @DeptEng;
    UPDATE [org].[Department] SET [HeadEmployeeId] = @EmpPay WHERE [Id] = @DeptFin;

    INSERT INTO [emp].[EmployeeAddress] ([CompanyId], [EmployeeId], [AddressType], [AddressLine1], [City], [State], [PostalCode], [Country])
    SELECT @CompanyId, e.[Id], N'Present', N'12 Demo Street', N'Chennai', N'Tamil Nadu', N'600001', N'India'
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [emp].[EmployeeBankAccount] ([CompanyId], [EmployeeId], [BankName], [AccountHolderName], [AccountNumberEncrypted], [AccountLast4], [IfscCode], [AccountType], [IsPrimary])
    SELECT @CompanyId, e.[Id], N'Demo Bank', e.[FirstName] + N' ' + e.[LastName], N'ENC-1000000000' + RIGHT(e.[EmployeeCode], 2), RIGHT(e.[EmployeeCode], 4), N'DEMO0001234', N'Salary', 1
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [emp].[EmergencyContact] ([CompanyId], [EmployeeId], [ContactName], [Relationship], [Phone], [IsPrimary])
    SELECT @CompanyId, e.[Id], N'Family Contact', N'Spouse', N'9888800000', 1
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    IF OBJECT_ID(N'[plt].[uspSeedCompanyDefaults]', N'P') IS NOT NULL
        EXEC [plt].[uspSeedCompanyDefaults] @CompanyId = @CompanyId;
    ELSE
    BEGIN
        INSERT INTO [sec].[Role] ([CompanyId], [Name], [NormalizedName], [Description], [IsSystem], [DisplayOrder])
        SELECT @CompanyId, r.Name, UPPER(r.Name), r.Description, 1, r.Ord
        FROM (VALUES (N'Super Admin', N'Full access to every module', 1),
                     (N'HR Admin', N'Manage all HR processes', 2),
                     (N'HR Executive', N'Day-to-day HR operations', 3),
                     (N'Payroll Admin', N'Payroll and compensation', 4),
                     (N'Finance', N'Expense and reimbursement approvals', 5),
                     (N'IT Admin', N'Assets and help desk fulfilment', 6),
                     (N'Department Head', N'Approvals for the department', 7),
                     (N'Team Lead', N'First-level approvals', 8),
                     (N'Employee', N'Self service', 9)) r(Name, Description, Ord);
    END

    SELECT @RoleSuper = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'SUPER ADMIN';
    SELECT @RoleHr    = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'HR ADMIN';
    SELECT @RoleHead  = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'DEPARTMENT HEAD';
    SELECT @RolePay   = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'PAYROLL ADMIN';
    SELECT @RoleEmp   = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'EMPLOYEE';
    SELECT @RoleIt    = [Id] FROM [sec].[Role] WHERE [CompanyId] = @CompanyId AND [NormalizedName] = N'IT ADMIN';

    INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
    SELECT @CompanyId, r.[Id], p.[Id]
    FROM [sec].[Role] r
    CROSS JOIN [sec].[Permission] p
    WHERE r.[CompanyId] = @CompanyId AND r.[IsDeleted] = 0 AND p.[IsDeleted] = 0
      AND (
            r.[NormalizedName] = N'SUPER ADMIN'
         OR (r.[NormalizedName] = N'HR ADMIN' AND p.[Module] IN (N'Employee', N'Attendance', N'Leave', N'Organization', N'Onboarding', N'Offboarding', N'Asset', N'Settings'))
         OR (r.[NormalizedName] = N'PAYROLL ADMIN' AND p.[Module] = N'Payroll')
         OR (r.[NormalizedName] = N'IT ADMIN' AND p.[Module] IN (N'Asset', N'HelpDesk'))
         OR (r.[NormalizedName] = N'DEPARTMENT HEAD' AND p.[Module] IN (N'Employee', N'Attendance', N'Leave') AND (p.[Code] LIKE N'%.View' OR p.[Code] LIKE N'%.Approve'))
         OR (r.[NormalizedName] = N'EMPLOYEE' AND p.[Code] IN (N'Employee.View', N'Attendance.View', N'Leave.View', N'Leave.Create'))
      )
      AND NOT EXISTS (
            SELECT 1 FROM [sec].[RolePermission] rp
            WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);

    INSERT INTO [sec].[User]
        ([CompanyId], [Email], [NormalizedEmail], [PasswordHash], [FirstName], [LastName], [Phone], [TimeZoneId],
         [EmployeeId], [IsSystemAdmin], [EmailConfirmed], [MustChangePassword], [IsActive])
    VALUES
        (@CompanyId, N'admin@gmail.com',    N'ADMIN@GMAIL.COM',    @HashAdmin, N'Aarav',  N'Admin', N'9000000001', N'India Standard Time', @EmpAdmin, 1, 1, 0, 1),
        (@CompanyId, N'hr@gmail.com',       N'HR@GMAIL.COM',       @HashHr,    N'Priya',  N'Shah',  N'9000000002', N'India Standard Time', @EmpHr,    0, 1, 0, 1),
        (@CompanyId, N'manager@gmail.com',  N'MANAGER@GMAIL.COM',  @HashMgr,   N'Rohan',  N'Menon', N'9000000003', N'India Standard Time', @EmpMgr,   0, 1, 0, 1),
        (@CompanyId, N'payroll@gmail.com',  N'PAYROLL@GMAIL.COM',  @HashPay,   N'Meera',  N'Nair',  N'9000000004', N'India Standard Time', @EmpPay,   0, 1, 0, 1),
        (@CompanyId, N'employee@gmail.com', N'EMPLOYEE@GMAIL.COM', @HashEmp,   N'Neha',   N'Iyer',  N'9000000005', N'India Standard Time', @EmpStaff, 0, 1, 0, 1),
        (@CompanyId, N'it@gmail.com',       N'IT@GMAIL.COM',       @HashIt,    N'Karthik',N'Rao',   N'9000000006', N'India Standard Time', @EmpIt,    0, 1, 0, 1);

    SELECT @UserAdmin = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'ADMIN@GMAIL.COM';
    SELECT @UserHr    = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'HR@GMAIL.COM';
    SELECT @UserMgr   = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'MANAGER@GMAIL.COM';
    SELECT @UserPay   = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'PAYROLL@GMAIL.COM';
    SELECT @UserStaff = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'EMPLOYEE@GMAIL.COM';
    SELECT @UserIt    = [Id] FROM [sec].[User] WHERE [NormalizedEmail] = N'IT@GMAIL.COM';

    INSERT INTO [sec].[UserRole] ([CompanyId], [UserId], [RoleId]) VALUES
        (@CompanyId, @UserAdmin, @RoleSuper),
        (@CompanyId, @UserHr,    @RoleHr),
        (@CompanyId, @UserMgr,   @RoleHead),
        (@CompanyId, @UserPay,   @RolePay),
        (@CompanyId, @UserStaff, @RoleEmp),
        (@CompanyId, @UserIt,    @RoleIt);

    INSERT INTO [sec].[PasswordHistory] ([CompanyId], [UserId], [PasswordHash])
    SELECT [CompanyId], [Id], [PasswordHash] FROM [sec].[User] WHERE [CompanyId] = @CompanyId;

    INSERT INTO [sec].[LoginHistory] ([CompanyId], [UserId], [Email], [IsSuccess], [IpAddress], [UserAgent])
    SELECT [CompanyId], [Id], [Email], 1, N'127.0.0.1', N'MockSeed'
    FROM [sec].[User] WHERE [CompanyId] = @CompanyId;

    IF OBJECT_ID(N'sec.GlobalIdentity', N'U') IS NOT NULL
    BEGIN
        INSERT INTO [sec].[GlobalIdentity] ([Email], [NormalizedEmail], [PasswordHash], [EmailVerified], [IsActive])
        SELECT u.[Email], u.[NormalizedEmail], u.[PasswordHash], 1, 1
        FROM [sec].[User] u
        WHERE u.[CompanyId] = @CompanyId
          AND NOT EXISTS (SELECT 1 FROM [sec].[GlobalIdentity] g WHERE g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0);

        INSERT INTO [sec].[GlobalIdentityUser] ([GlobalIdentityId], [UserId], [CompanyId], [LinkStatus], [LinkReason])
        SELECT g.[Id], u.[Id], u.[CompanyId], N'Verified', N'Mock seed'
        FROM [sec].[User] u
        JOIN [sec].[GlobalIdentity] g ON g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0
        WHERE u.[CompanyId] = @CompanyId
          AND NOT EXISTS (SELECT 1 FROM [sec].[GlobalIdentityUser] x WHERE x.[UserId] = u.[Id] AND x.[IsDeleted] = 0);

        INSERT INTO [sec].[GlobalIdentityEmployee] ([GlobalIdentityId], [EmployeeId], [CompanyId], [LinkStatus])
        SELECT g.[Id], u.[EmployeeId], u.[CompanyId], N'Verified'
        FROM [sec].[User] u
        JOIN [sec].[GlobalIdentity] g ON g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0
        WHERE u.[CompanyId] = @CompanyId AND u.[EmployeeId] IS NOT NULL
          AND NOT EXISTS (
                SELECT 1 FROM [sec].[GlobalIdentityEmployee] x
                WHERE x.[GlobalIdentityId] = g.[Id] AND x.[EmployeeId] = u.[EmployeeId] AND x.[IsDeleted] = 0);
    END

    IF OBJECT_ID(N'gp.Organization', N'U') IS NOT NULL
    BEGIN
        INSERT INTO [gp].[Organization] ([CompanyId], [Code], [Name], [Description], [Status])
        VALUES (@CompanyId, N'DEMOORG', N'Pavithra Demo Org', N'Mock global payroll organization', N'Active');
        SET @GpOrgId = SCOPE_IDENTITY();

        IF OBJECT_ID(N'gp.LegalEntity', N'U') IS NOT NULL
        BEGIN
            INSERT INTO [gp].[LegalEntity]
                ([CompanyId], [OrganizationId], [Code], [Name], [CountryCode], [CurrencyCode], [TimeZoneId], [Status], [ConfigurationStatus], [CountryRegionId])
            VALUES
                (@CompanyId, @GpOrgId, N'DEMO-IN', N'Pavithra Demo India', N'IN', N'INR', N'India Standard Time', N'Active', N'NotConfigured', @RegionId);
            SET @LegalEntityId = SCOPE_IDENTITY();

            IF OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NOT NULL
            BEGIN
                INSERT INTO [sec].[UserEntityAccess]
                    ([GlobalIdentityId], [UserId], [CompanyId], [LegalEntityId], [IsActive], [LinkStatus], [GrantReason])
                SELECT giu.[GlobalIdentityId], giu.[UserId], giu.[CompanyId], @LegalEntityId, 1, N'Verified', N'Mock seed'
                FROM [sec].[GlobalIdentityUser] giu
                WHERE giu.[CompanyId] = @CompanyId AND giu.[IsDeleted] = 0;
            END
        END
    END

    INSERT INTO [lve].[LeaveType] ([CompanyId], [Code], [Name], [MaxDaysPerYear], [IsPaid], [IsCarryForward], [RequiresApproval], [AccrualFrequency])
    VALUES
        (@CompanyId, N'CL', N'Casual Leave', 12, 1, 0, 1, N'Monthly'),
        (@CompanyId, N'SL', N'Sick Leave', 12, 1, 0, 1, N'Monthly'),
        (@CompanyId, N'EL', N'Earned Leave', 18, 1, 1, 1, N'Monthly');
    SELECT @LeaveCl = [Id] FROM [lve].[LeaveType] WHERE [CompanyId] = @CompanyId AND [Code] = N'CL';
    SELECT @LeaveSl = [Id] FROM [lve].[LeaveType] WHERE [CompanyId] = @CompanyId AND [Code] = N'SL';
    SELECT @LeaveEl = [Id] FROM [lve].[LeaveType] WHERE [CompanyId] = @CompanyId AND [Code] = N'EL';

    INSERT INTO [lve].[LeaveBalance] ([CompanyId], [EmployeeId], [LeaveTypeId], [BalanceYear], [EntitledDays], [UsedDays], [CarriedForwardDays])
    SELECT @CompanyId, e.[Id], lt.[Id], 2026, lt.[MaxDaysPerYear], 1, 0
    FROM [emp].[Employee] e
    CROSS JOIN [lve].[LeaveType] lt
    WHERE e.[CompanyId] = @CompanyId AND lt.[CompanyId] = @CompanyId;

    INSERT INTO [lve].[LeaveRequest]
        ([CompanyId], [EmployeeId], [LeaveTypeId], [StartDate], [EndDate], [TotalDays], [IsHalfDay], [Reason], [Status])
    VALUES
        (@CompanyId, @EmpStaff, @LeaveCl, '2026-12-22', '2026-12-22', 1, 0, N'Personal work', N'Pending'),
        (@CompanyId, @EmpIt,    @LeaveSl, '2026-12-10', '2026-12-11', 2, 0, N'Fever', N'Approved');

    INSERT INTO [att].[Holiday] ([CompanyId], [Name], [HolidayDate], [HolidayEndDate], [IsOptional], [AppliesToAllDepartments])
    VALUES
        (@CompanyId, N'Christmas', '2026-12-25', '2026-12-25', 0, 1),
        (@CompanyId, N'New Year',  '2027-01-01', '2027-01-01', 0, 1);

    INSERT INTO [att].[Attendance]
        ([CompanyId], [EmployeeId], [AttendanceDate], [ShiftId], [FirstCheckIn], [LastCheckOut], [Status], [WorkHours], [Source])
    SELECT @CompanyId, e.[Id], d.[AttendanceDate], @ShiftId,
           DATEADD(MINUTE, 15, CAST(d.[AttendanceDate] AS datetime2)),
           DATEADD(HOUR, 18, CAST(d.[AttendanceDate] AS datetime2)),
           N'Present', 8.50, N'Manual'
    FROM [emp].[Employee] e
    CROSS JOIN (VALUES ('2026-12-15'), ('2026-12-16'), ('2026-12-17'), ('2026-12-18'), ('2026-12-19')) d([AttendanceDate])
    WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [pay].[PayrollPolicy]
        ([CompanyId], [Code], [Name], [CurrencyCode], [PayFrequency], [PayrollDayMethod], [PayDay], [EffectiveFrom])
    VALUES
        (@CompanyId, N'DEFAULT', N'Default Monthly Policy', N'INR', N'Monthly', N'WorkingDays', 28, '2026-04-01');
    SET @PolicyId = SCOPE_IDENTITY();

    INSERT INTO [pay].[PayrollComponent] ([CompanyId], [Code], [Name], [ComponentType], [FormulaType], [DefaultAmount], [Percentage], [EffectiveFrom])
    VALUES
        (@CompanyId, N'BASIC', N'Basic Salary', N'Earning', N'FixedAmount', 40000, NULL, '2026-04-01'),
        (@CompanyId, N'HRA',   N'House Rent Allowance', N'Earning', N'Percentage', NULL, 40, '2026-04-01'),
        (@CompanyId, N'PF',    N'Provident Fund', N'Deduction', N'Percentage', NULL, 12, '2026-04-01');
    SELECT @CompBasic = [Id] FROM [pay].[PayrollComponent] WHERE [CompanyId] = @CompanyId AND [Code] = N'BASIC';
    SELECT @CompHra   = [Id] FROM [pay].[PayrollComponent] WHERE [CompanyId] = @CompanyId AND [Code] = N'HRA';
    SELECT @CompPf    = [Id] FROM [pay].[PayrollComponent] WHERE [CompanyId] = @CompanyId AND [Code] = N'PF';

    INSERT INTO [pay].[SalaryStructure] ([CompanyId], [Code], [Name], [CurrencyCode], [ScopeType], [EffectiveFrom], [GrossSalary])
    VALUES (@CompanyId, N'STD', N'Standard Structure', N'INR', N'Company', '2026-04-01', 70000);
    SET @StructId = SCOPE_IDENTITY();

    INSERT INTO [pay].[SalaryStructureComponent] ([CompanyId], [SalaryStructureId], [PayrollComponentId], [OverrideAmount], [OverridePercentage])
    VALUES
        (@CompanyId, @StructId, @CompBasic, 40000, NULL),
        (@CompanyId, @StructId, @CompHra, NULL, 40),
        (@CompanyId, @StructId, @CompPf, NULL, 12);

    INSERT INTO [pay].[EmployeePayrollProfile] ([CompanyId], [EmployeeId], [PayrollPolicyId], [CurrencyCode], [ReadinessStatus])
    SELECT @CompanyId, e.[Id], @PolicyId, N'INR', N'Ready'
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [pay].[EmployeeSalary] ([CompanyId], [EmployeeId], [SalaryStructureId], [CurrencyCode], [EffectiveFrom], [SalaryStatus], [RevisionNotes])
    SELECT @CompanyId, e.[Id], @StructId, N'INR', e.[JoinDate], N'Active', N'Mock salary revision'
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [pay].[PayrollRun]
        ([CompanyId], [RunCode], [PeriodStart], [PeriodEnd], [PayDate], [CurrencyCode], [Status], [TotalGross], [TotalDeductions], [TotalNet])
    VALUES
        (@CompanyId, N'PR-2026-11', '2026-11-01', '2026-11-30', '2026-11-28', N'INR', N'Released', 560000, 67200, 492800);
    SET @RunId = SCOPE_IDENTITY();

    INSERT INTO [pay].[PayrollLine] ([CompanyId], [PayrollRunId], [EmployeeId], [GrossAmount], [TotalDeductions], [NetAmount], [Status])
    SELECT @CompanyId, @RunId, e.[Id], 70000, 8400, 61600, N'Processed'
    FROM [emp].[Employee] e WHERE e.[CompanyId] = @CompanyId;

    INSERT INTO [pay].[Payslip] ([CompanyId], [PayrollLineId], [PayslipNumber], [Status], [PublishedDate], [PasswordType])
    SELECT @CompanyId, pl.[Id], N'PS-2026-11-' + e.[EmployeeCode], N'Published', '2026-11-28', N'Pan'
    FROM [pay].[PayrollLine] pl
    JOIN [emp].[Employee] e ON e.[Id] = pl.[EmployeeId]
    WHERE pl.[PayrollRunId] = @RunId;

    INSERT INTO [rec].[JobPosting]
        ([CompanyId], [JobCode], [Title], [DepartmentId], [DesignationId], [BranchId], [EmploymentType], [Openings],
         [MinExperienceYears], [MaxExperienceYears], [SalaryMin], [SalaryMax], [Description], [PostedDate], [ClosingDate], [Status])
    VALUES
        (@CompanyId, N'JOB001', N'Software Engineer', @DeptEng, @DesigEng, @BranchId, N'FullTime', 2, 1, 4, 600000, 1200000,
         N'Develop and maintain HRMS modules.', '2026-12-01', '2026-12-31', N'Open');

    INSERT INTO [rec].[Candidate] ([CompanyId], [FirstName], [LastName], [Email], [Phone], [Source], [Status])
    VALUES
        (@CompanyId, N'Ananya', N'Verma', N'ananya.verma@demo.local', N'9111100001', N'LinkedIn', N'Applied'),
        (@CompanyId, N'Rahul',  N'Kapoor', N'rahul.kapoor@demo.local', N'9111100002', N'Referral', N'Interview');

    INSERT INTO [ast].[AssetCategory] ([CompanyId], [CategoryCode], [CategoryName], [ItemType], [ResponsibleDepartmentId])
    VALUES (@CompanyId, N'LAP', N'Laptop', N'Asset', @DeptEng);
    INSERT INTO [ast].[Asset] ([CompanyId], [AssetCategoryId], [ItemType], [AssetCode], [AssetName], [SerialNumber], [Brand], [AssetStatus], [AssetCondition], [BranchId], [PurchaseDate], [PurchaseCost], [CurrencyCode])
    VALUES
        (@CompanyId, SCOPE_IDENTITY(), N'Asset', N'LAP-001', N'Dell Latitude 5440', N'SN-LAP-001', N'Dell', N'Allocated', N'Good', @BranchId, '2025-01-10', 85000, N'INR'),
        (@CompanyId, (SELECT TOP 1 [Id] FROM [ast].[AssetCategory] WHERE [CompanyId] = @CompanyId AND [CategoryCode] = N'LAP'), N'Asset', N'LAP-002', N'HP EliteBook 840', N'SN-LAP-002', N'HP', N'Available', N'New', @BranchId, '2026-03-01', 92000, N'INR');

    INSERT INTO [hlp].[HelpDeskTicket] ([CompanyId], [TicketNumber], [EmployeeId], [Category], [Subject], [Description], [Priority], [Status], [AssignedToUserId])
    VALUES
        (@CompanyId, N'HD-1001', @EmpStaff, N'IT access', N'Laptop VPN issue', N'Cannot connect to office VPN.', N'Medium', N'Open', @UserIt),
        (@CompanyId, N'HD-1002', @EmpHr,    N'HR', N'Leave balance query', N'Please confirm earned leave balance.', N'Low', N'Open', @UserHr);

    INSERT INTO [svy].[Announcement] ([CompanyId], [Title], [Body], [PublishFrom], [IsPinned], [AudienceType], [PublishedByUserId])
    VALUES (@CompanyId, N'Year-end holiday calendar', N'Office will remain closed on 25 Dec 2026 and 1 Jan 2027.', SYSUTCDATETIME(), 1, N'All', @UserAdmin);

    INSERT INTO [trn].[TrainingProgram]
        ([CompanyId], [Code], [Title], [Description], [TrainingType], [TrainingMode], [StartDate], [EndDate], [DurationHours], [TrainerEmployeeId], [Status], [IsMandatory])
    VALUES
        (@CompanyId, N'TRN001', N'Workplace Safety', N'Mandatory annual safety training.', N'Internal', N'Classroom', '2026-12-20', '2026-12-20', 4, @EmpHr, N'Planned', 1);

    INSERT INTO [exp].[ExpenseCategory] ([CompanyId], [Code], [Name])
    SELECT @CompanyId, N'TRAVEL', N'Travel'
    WHERE OBJECT_ID(N'exp.ExpenseCategory', N'U') IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM [exp].[ExpenseCategory] WHERE [CompanyId] = @CompanyId AND [Code] = N'TRAVEL');

    PRINT N'DEMO company mock rows inserted.';
END
ELSE
BEGIN
    PRINT N'DEMO company already exists. Existing curated rows were left unchanged.';
END

COMMIT TRANSACTION;

PRINT N'Filling remaining empty tables...';
EXEC dbo.uspMockFillEmptyTables;

/* Deterministic rows for tables whose check constraints need specific values. */
DECLARE @FixCompanyId bigint = (SELECT TOP 1 Id FROM org.Company WHERE Code = N'DEMO' AND IsDeleted = 0);
IF @FixCompanyId IS NOT NULL
BEGIN
    DECLARE @FixEmpId bigint = (SELECT TOP 1 Id FROM emp.Employee WHERE CompanyId = @FixCompanyId ORDER BY Id);
    DECLARE @FixUserId bigint = (SELECT TOP 1 Id FROM sec.[User] WHERE CompanyId = @FixCompanyId ORDER BY Id);
    DECLARE @FixCalId bigint = (SELECT TOP 1 Id FROM att.WorkCalendar WHERE CompanyId = @FixCompanyId ORDER BY Id);
    DECLARE @FixPolicyId bigint = (SELECT TOP 1 Id FROM lve.LeavePolicy WHERE CompanyId = @FixCompanyId ORDER BY Id);
    DECLARE @FixWfId bigint = (SELECT TOP 1 Id FROM wf.ApprovalWorkflow WHERE CompanyId = @FixCompanyId ORDER BY Id);
    DECLARE @FixReqId bigint;
    DECLARE @FixEntityPublicId uniqueidentifier = NEWID();

    IF @FixCalId IS NULL
    BEGIN
        INSERT INTO att.WorkCalendar (CompanyId, Name, EffectiveFrom, EffectiveTo)
        VALUES (@FixCompanyId, N'Demo Calendar', '2026-01-01', '2026-12-31');
        SET @FixCalId = SCOPE_IDENTITY();
    END

    IF NOT EXISTS (SELECT 1 FROM att.AttendanceRawPunch WHERE CompanyId = @FixCompanyId)
        INSERT INTO att.AttendanceRawPunch (CompanyId, EmployeeId, AttendanceDate, PunchTime, PunchType, Source, ProcessStatus)
        VALUES
            (@FixCompanyId, @FixEmpId, '2026-12-19', '2026-12-19T09:16:00', N'IN', N'Web', N'Processed'),
            (@FixCompanyId, @FixEmpId, '2026-12-19', '2026-12-19T18:05:00', N'OUT', N'Web', N'Processed');

    IF NOT EXISTS (SELECT 1 FROM att.WorkCalendarDay WHERE CompanyId = @FixCompanyId)
        INSERT INTO att.WorkCalendarDay (CompanyId, WorkCalendarId, Weekday, DayType)
        VALUES (@FixCompanyId, @FixCalId, 1, N'Working'), (@FixCompanyId, @FixCalId, 6, N'WeekOff');

    IF NOT EXISTS (SELECT 1 FROM att.WorkCalendarWeek WHERE CompanyId = @FixCompanyId)
        INSERT INTO att.WorkCalendarWeek (CompanyId, WorkCalendarId, WeekNumber, Weekday, DayType)
        VALUES (@FixCompanyId, @FixCalId, 1, 1, N'Working'), (@FixCompanyId, @FixCalId, 1, 6, N'WeekOff');

    IF NOT EXISTS (SELECT 1 FROM att.WorkCalendarAssignment WHERE CompanyId = @FixCompanyId)
        INSERT INTO att.WorkCalendarAssignment (CompanyId, WorkCalendarId, AssignmentType)
        VALUES (@FixCompanyId, @FixCalId, N'Company');

    IF @FixPolicyId IS NULL
    BEGIN
        INSERT INTO lve.LeavePolicy (CompanyId, Code, Name, PolicyYear)
        VALUES (@FixCompanyId, N'DEFAULT', N'Default Leave Policy', 2026);
        SET @FixPolicyId = SCOPE_IDENTITY();
    END

    IF NOT EXISTS (SELECT 1 FROM lve.LeavePolicyAssignment WHERE CompanyId = @FixCompanyId)
        INSERT INTO lve.LeavePolicyAssignment (CompanyId, LeavePolicyId, TargetType)
        VALUES (@FixCompanyId, @FixPolicyId, N'Company');

    IF NOT EXISTS (SELECT 1 FROM hlp.HelpDeskSlaPolicy WHERE CompanyId = @FixCompanyId)
        INSERT INTO hlp.HelpDeskSlaPolicy (CompanyId, Category, Priority, FirstResponseMinutes, ResolutionMinutes)
        VALUES (@FixCompanyId, N'IT access', N'Medium', 60, 480), (@FixCompanyId, N'HR', N'Low', 240, 1440);

    IF NOT EXISTS (SELECT 1 FROM pay.TaxSlab WHERE CompanyId = @FixCompanyId)
        INSERT INTO pay.TaxSlab (CompanyId, FinancialYear, RegimeType, SlabFrom, SlabTo, TaxRate)
        VALUES (@FixCompanyId, N'2026-27', N'New', 0, 400000, 0), (@FixCompanyId, N'2026-27', N'New', 400000, 800000, 5);

    IF NOT EXISTS (SELECT 1 FROM pay.PayrollStatutoryRule WHERE CompanyId = @FixCompanyId)
        INSERT INTO pay.PayrollStatutoryRule (CompanyId, RuleCode, Name, RuleType, EffectiveFrom)
        VALUES (@FixCompanyId, N'PF', N'Provident Fund', N'PF', '2026-04-01'), (@FixCompanyId, N'ESI', N'ESI', N'ESI', '2026-04-01');

    IF @FixWfId IS NULL
    BEGIN
        INSERT INTO wf.ApprovalWorkflow (CompanyId, Name, EntityType)
        VALUES (@FixCompanyId, N'Leave Approval', N'LeaveRequest');
        SET @FixWfId = SCOPE_IDENTITY();
    END

    IF NOT EXISTS (SELECT 1 FROM wf.ApprovalStep WHERE CompanyId = @FixCompanyId)
        INSERT INTO wf.ApprovalStep (CompanyId, ApprovalWorkflowId, StepOrder, Name, ApproverType)
        VALUES (@FixCompanyId, @FixWfId, 1, N'Manager approval', N'Manager'), (@FixCompanyId, @FixWfId, 2, N'HR approval', N'HR');

    IF NOT EXISTS (SELECT 1 FROM wf.ApprovalRequest WHERE CompanyId = @FixCompanyId)
    BEGIN
        INSERT INTO wf.ApprovalRequest (CompanyId, ApprovalWorkflowId, EntityType, EntityPublicId, RequestedByUserId, Status)
        VALUES (@FixCompanyId, @FixWfId, N'LeaveRequest', @FixEntityPublicId, @FixUserId, N'Pending');
        SET @FixReqId = SCOPE_IDENTITY();
    END
    ELSE
        SET @FixReqId = (SELECT TOP 1 Id FROM wf.ApprovalRequest WHERE CompanyId = @FixCompanyId ORDER BY Id);

    IF NOT EXISTS (SELECT 1 FROM wf.ApprovalAction WHERE CompanyId = @FixCompanyId)
        INSERT INTO wf.ApprovalAction (CompanyId, ApprovalRequestId, StepOrder, ApproverUserId, Decision, Remarks)
        VALUES (@FixCompanyId, @FixReqId, 1, @FixUserId, N'Approved', N'Mock approval');
END


DECLARE @EmptyLeft int = 0;
DECLARE @schema sysname, @table sysname, @cnt int, @sql nvarchar(max);
DECLARE ecur CURSOR LOCAL FAST_FORWARD FOR
    SELECT s.name, t.name
    FROM sys.tables t
    JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE t.is_ms_shipped = 0 AND s.name NOT IN (N'dbo', N'sys');
OPEN ecur;
FETCH NEXT FROM ecur INTO @schema, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'SELECT @cnt = COUNT_BIG(*) FROM ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table);
    EXEC sys.sp_executesql @sql, N'@cnt int OUTPUT', @cnt OUTPUT;
    IF @cnt = 0
    BEGIN
        SET @EmptyLeft += 1;
        PRINT N'EMPTY: ' + @schema + N'.' + @table;
    END
    FETCH NEXT FROM ecur INTO @schema, @table;
END
CLOSE ecur; DEALLOCATE ecur;

PRINT N'Empty tables remaining: ' + CAST(@EmptyLeft AS nvarchar(10));
PRINT N'Sample login: admin@gmail.com / Admin@123';
GO
