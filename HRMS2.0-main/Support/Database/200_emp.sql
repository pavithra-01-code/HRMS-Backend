SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Employee (schema [emp])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- emp.Employee: Employment core only. Address, bank, identity numbers and languages live in child tables (SRP).
IF OBJECT_ID(N'emp.Employee', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[Employee] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_Employee] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_Employee_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeCode] nvarchar(30) NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [MiddleName] nvarchar(100) NULL,
        [LastName] nvarchar(100) NOT NULL,
        [WorkEmail] nvarchar(256) NULL,
        [PersonalEmail] nvarchar(256) NULL,
        [Phone] nvarchar(30) NULL,
        [WorkPhone] nvarchar(30) NULL,
        [WorkExtension] nvarchar(10) NULL,
        [DateOfBirth] date NULL,
        [Gender] nvarchar(20) NULL,
        [MaritalStatus] nvarchar(20) NULL,
        [Nationality] nvarchar(60) NULL,
        [BloodGroup] nvarchar(5) NULL,
        [WeddingAnniversary] date NULL,
        [FatherOrSpouseName] nvarchar(200) NULL,
        [PhotoUrl] nvarchar(500) NULL,
        [BranchId] bigint NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [ReportingManagerId] bigint NULL,
        [SecondaryManagerId] bigint NULL,
        [ShiftId] bigint NULL,
        [WorkLocation] nvarchar(200) NULL,
        [JoinDate] date NOT NULL,
        [ProbationEndDate] date NULL,
        [ConfirmationDate] date NULL,
        [TerminationDate] date NULL,
        [EmploymentType] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_Employee_EmploymentType] DEFAULT (N'FullTime'),
        [EmploymentStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_Employee_EmploymentStatus] DEFAULT (N'Active'),
        [IsTeamLead] bit NOT NULL CONSTRAINT [DF_emp_Employee_IsTeamLead] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_Employee_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_Employee_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_emp_Employee_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_emp_Employee_NotOwnManager] CHECK ([ReportingManagerId] IS NULL OR [ReportingManagerId] <> [Id])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_Employee_EmployeeCode' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_Employee_EmployeeCode] ON [emp].[Employee] ([CompanyId], [EmployeeCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_DepartmentId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_DepartmentId] ON [emp].[Employee] ([CompanyId], [DepartmentId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_EmploymentStatus' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_EmploymentStatus] ON [emp].[Employee] ([CompanyId], [EmploymentStatus]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_LastName_FirstName' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_LastName_FirstName] ON [emp].[Employee] ([CompanyId], [LastName], [FirstName]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_BranchId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_BranchId] ON [emp].[Employee] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_DesignationId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_DesignationId] ON [emp].[Employee] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_ReportingManagerId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_ReportingManagerId] ON [emp].[Employee] ([ReportingManagerId]) WHERE [ReportingManagerId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_SecondaryManagerId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_SecondaryManagerId] ON [emp].[Employee] ([SecondaryManagerId]) WHERE [SecondaryManagerId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Employee_ShiftId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE NONCLUSTERED INDEX [IX_emp_Employee_ShiftId] ON [emp].[Employee] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_Employee_PublicId' AND object_id = OBJECT_ID(N'emp.Employee'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_Employee_PublicId] ON [emp].[Employee] ([PublicId]);
GO

-- emp.EmployeeAddress: Present / permanent address (replaces 12 columns + SameAsPresentAddress flag).
IF OBJECT_ID(N'emp.EmployeeAddress', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeAddress] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeAddress] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeAddress_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AddressType] nvarchar(20) NOT NULL CONSTRAINT [CK_emp_EmployeeAddress_AddressType] CHECK ([AddressType] IN (N'Present', N'Permanent')),
        [AddressLine1] nvarchar(200) NULL,
        [AddressLine2] nvarchar(200) NULL,
        [City] nvarchar(100) NULL,
        [State] nvarchar(100) NULL,
        [PostalCode] nvarchar(20) NULL,
        [Country] nvarchar(100) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeAddress_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeAddress_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeAddress_EmployeeId_AddressType' AND object_id = OBJECT_ID(N'emp.EmployeeAddress'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeAddress_EmployeeId_AddressType] ON [emp].[EmployeeAddress] ([CompanyId], [EmployeeId], [AddressType]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeAddress_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeAddress'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeAddress_PublicId] ON [emp].[EmployeeAddress] ([PublicId]);
GO

-- emp.EmployeeBankAccount: Bank accounts. Number encrypted at application level; last 4 digits kept for display.
IF OBJECT_ID(N'emp.EmployeeBankAccount', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeBankAccount] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeBankAccount] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeBankAccount_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [BankName] nvarchar(200) NOT NULL,
        [BranchName] nvarchar(200) NULL,
        [IfscCode] nvarchar(20) NULL,
        [AccountType] nvarchar(30) NULL,
        [AccountHolderName] nvarchar(200) NULL,
        [AccountNumberEncrypted] nvarchar(500) NOT NULL,
        [AccountLast4] char(4) NULL,
        [IsPrimary] bit NOT NULL CONSTRAINT [DF_emp_EmployeeBankAccount_IsPrimary] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeBankAccount_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeBankAccount_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeBankAccount_EmployeeId_IsPrimary' AND object_id = OBJECT_ID(N'emp.EmployeeBankAccount'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeBankAccount_EmployeeId_IsPrimary] ON [emp].[EmployeeBankAccount] ([CompanyId], [EmployeeId], [IsPrimary]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeBankAccount_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeBankAccount'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeBankAccount_PublicId] ON [emp].[EmployeeBankAccount] ([PublicId]);
GO

-- emp.EmployeeIdentity: Government identifiers. Encrypted value + salted SHA-256 hash for duplicate detection.
IF OBJECT_ID(N'emp.EmployeeIdentity', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeIdentity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeIdentity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeIdentity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [IdentityType] nvarchar(30) NOT NULL CONSTRAINT [CK_emp_EmployeeIdentity_IdentityType] CHECK ([IdentityType] IN (N'Aadhaar', N'PAN', N'UAN', N'Passport', N'Visa', N'TaxId', N'Other')),
        [NumberEncrypted] nvarchar(500) NOT NULL,
        [NumberMasked] nvarchar(40) NULL,
        [NumberHash] char(64) NULL,
        [IssuingCountry] nvarchar(60) NULL,
        [IssueDate] date NULL,
        [ExpiryDate] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeIdentity_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeIdentity_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeIdentity_EmployeeId_IdentityType' AND object_id = OBJECT_ID(N'emp.EmployeeIdentity'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeIdentity_EmployeeId_IdentityType] ON [emp].[EmployeeIdentity] ([CompanyId], [EmployeeId], [IdentityType]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeIdentity_IdentityType_NumberHash' AND object_id = OBJECT_ID(N'emp.EmployeeIdentity'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeIdentity_IdentityType_NumberHash] ON [emp].[EmployeeIdentity] ([CompanyId], [IdentityType], [NumberHash]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeIdentity_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeIdentity'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeIdentity_PublicId] ON [emp].[EmployeeIdentity] ([PublicId]);
GO

-- emp.EmployeeLanguage: Languages spoken (replaces comma separated column).
IF OBJECT_ID(N'emp.EmployeeLanguage', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeLanguage] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeLanguage] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeLanguage_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [Language] nvarchar(60) NOT NULL,
        [ProficiencyLevel] nvarchar(20) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeLanguage_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeLanguage_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeLanguage_EmployeeId_Language' AND object_id = OBJECT_ID(N'emp.EmployeeLanguage'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeLanguage_EmployeeId_Language] ON [emp].[EmployeeLanguage] ([CompanyId], [EmployeeId], [Language]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeLanguage_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeLanguage'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeLanguage_PublicId] ON [emp].[EmployeeLanguage] ([PublicId]);
GO

-- emp.EmergencyContact: Emergency contacts.
IF OBJECT_ID(N'emp.EmergencyContact', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmergencyContact] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmergencyContact] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmergencyContact_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ContactName] nvarchar(200) NOT NULL,
        [Relationship] nvarchar(50) NOT NULL,
        [Phone] nvarchar(30) NOT NULL,
        [AlternatePhone] nvarchar(30) NULL,
        [Email] nvarchar(256) NULL,
        [Address] nvarchar(500) NULL,
        [IsPrimary] bit NOT NULL CONSTRAINT [DF_emp_EmergencyContact_IsPrimary] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmergencyContact_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmergencyContact_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmergencyContact_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmergencyContact'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmergencyContact_EmployeeId] ON [emp].[EmergencyContact] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmergencyContact_PublicId' AND object_id = OBJECT_ID(N'emp.EmergencyContact'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmergencyContact_PublicId] ON [emp].[EmergencyContact] ([PublicId]);
GO

-- emp.EmployeeDependent: Dependents / nominees.
IF OBJECT_ID(N'emp.EmployeeDependent', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeDependent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeDependent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeDependent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [DependentName] nvarchar(200) NOT NULL,
        [Relationship] nvarchar(50) NOT NULL,
        [DateOfBirth] date NULL,
        [Gender] nvarchar(20) NULL,
        [ContactPhone] nvarchar(30) NULL,
        [IsNominee] bit NOT NULL CONSTRAINT [DF_emp_EmployeeDependent_IsNominee] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeDependent_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeDependent_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeDependent_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeDependent'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeDependent_EmployeeId] ON [emp].[EmployeeDependent] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeDependent_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeDependent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeDependent_PublicId] ON [emp].[EmployeeDependent] ([PublicId]);
GO

-- emp.EmployeeEducation: Education history.
IF OBJECT_ID(N'emp.EmployeeEducation', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeEducation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeEducation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeEducation_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [Qualification] nvarchar(200) NOT NULL,
        [Institution] nvarchar(200) NOT NULL,
        [FieldOfStudy] nvarchar(200) NULL,
        [StartYear] smallint NULL,
        [EndYear] smallint NULL,
        [GradeOrScore] nvarchar(50) NULL,
        [IsVerified] bit NOT NULL CONSTRAINT [DF_emp_EmployeeEducation_IsVerified] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeEducation_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeEducation_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_emp_EmployeeEducation_Years] CHECK ([StartYear] IS NULL OR [EndYear] IS NULL OR [EndYear] >= [StartYear])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeEducation_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeEducation'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeEducation_EmployeeId] ON [emp].[EmployeeEducation] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeEducation_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeEducation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeEducation_PublicId] ON [emp].[EmployeeEducation] ([PublicId]);
GO

-- emp.EmployeeExperience: Previous employment.
IF OBJECT_ID(N'emp.EmployeeExperience', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeExperience] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeExperience] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeExperience_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [CompanyName] nvarchar(200) NOT NULL,
        [JobTitle] nvarchar(200) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NULL,
        [IsCurrent] bit NOT NULL CONSTRAINT [DF_emp_EmployeeExperience_IsCurrent] DEFAULT (0),
        [Responsibilities] nvarchar(2000) NULL,
        [LastCtc] decimal(18,2) NULL,
        [ReasonForLeaving] nvarchar(500) NULL,
        [DocumentFileId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeExperience_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeExperience_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_emp_EmployeeExperience_Dates] CHECK ([EndDate] IS NULL OR [EndDate] >= [StartDate])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeExperience_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeExperience'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeExperience_EmployeeId] ON [emp].[EmployeeExperience] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeExperience_DocumentFileId' AND object_id = OBJECT_ID(N'emp.EmployeeExperience'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeExperience_DocumentFileId] ON [emp].[EmployeeExperience] ([DocumentFileId]) WHERE [DocumentFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeExperience_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeExperience'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeExperience_PublicId] ON [emp].[EmployeeExperience] ([PublicId]);
GO

-- emp.EmployeeCertification: Professional certifications.
IF OBJECT_ID(N'emp.EmployeeCertification', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeCertification] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeCertification] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeCertification_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [CertificationName] nvarchar(200) NOT NULL,
        [IssuingBody] nvarchar(200) NULL,
        [CertificateNumber] nvarchar(100) NULL,
        [IssueDate] date NOT NULL,
        [ExpiryDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeCertification_Status] DEFAULT (N'Active'),
        [DocumentFileId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeCertification_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeCertification_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeCertification_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeCertification'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeCertification_EmployeeId] ON [emp].[EmployeeCertification] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeCertification_DocumentFileId' AND object_id = OBJECT_ID(N'emp.EmployeeCertification'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeCertification_DocumentFileId] ON [emp].[EmployeeCertification] ([DocumentFileId]) WHERE [DocumentFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeCertification_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeCertification'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeCertification_PublicId] ON [emp].[EmployeeCertification] ([PublicId]);
GO

-- emp.EmployeeSkill: Skills matrix.
IF OBJECT_ID(N'emp.EmployeeSkill', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeSkill] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeSkill] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeSkill_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [SkillName] nvarchar(100) NOT NULL,
        [SkillCategory] nvarchar(60) NOT NULL CONSTRAINT [DF_emp_EmployeeSkill_SkillCategory] DEFAULT (N'General'),
        [ProficiencyLevel] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeSkill_ProficiencyLevel] DEFAULT (N'Beginner'),
        [YearsOfExperience] decimal(5,1) NULL,
        [LastAssessedDate] date NULL,
        [AssessedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeSkill_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeSkill_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeSkill_EmployeeId_SkillName' AND object_id = OBJECT_ID(N'emp.EmployeeSkill'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeSkill_EmployeeId_SkillName] ON [emp].[EmployeeSkill] ([CompanyId], [EmployeeId], [SkillName]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeSkill_AssessedByUserId' AND object_id = OBJECT_ID(N'emp.EmployeeSkill'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeSkill_AssessedByUserId] ON [emp].[EmployeeSkill] ([AssessedByUserId]) WHERE [AssessedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeSkill_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeSkill'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeSkill_PublicId] ON [emp].[EmployeeSkill] ([PublicId]);
GO

-- emp.EmployeeDocument: Uploaded employee documents.
IF OBJECT_ID(N'emp.EmployeeDocument', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeDocument] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeDocument] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeDocument_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [DocumentType] nvarchar(60) NOT NULL,
        [DocumentName] nvarchar(260) NOT NULL,
        [FileStorageId] bigint NOT NULL,
        [ExpiryDate] date NULL,
        [Notes] nvarchar(1000) NULL,
        [VerificationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeDocument_VerificationStatus] DEFAULT (N'Pending'),
        [VerifiedByUserId] bigint NULL,
        [VerifiedDate] datetime2(3) NULL,
        [VerificationRemarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeDocument_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeDocument_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeDocument_EmployeeId_DocumentType' AND object_id = OBJECT_ID(N'emp.EmployeeDocument'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeDocument_EmployeeId_DocumentType] ON [emp].[EmployeeDocument] ([CompanyId], [EmployeeId], [DocumentType]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeDocument_FileStorageId' AND object_id = OBJECT_ID(N'emp.EmployeeDocument'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeDocument_FileStorageId] ON [emp].[EmployeeDocument] ([FileStorageId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeDocument_VerifiedByUserId' AND object_id = OBJECT_ID(N'emp.EmployeeDocument'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeDocument_VerifiedByUserId] ON [emp].[EmployeeDocument] ([VerifiedByUserId]) WHERE [VerifiedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeDocument_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeDocument_PublicId] ON [emp].[EmployeeDocument] ([PublicId]);
GO

-- emp.EmployeeProfileReference: Personal / professional references.
IF OBJECT_ID(N'emp.EmployeeProfileReference', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeProfileReference] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeProfileReference] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeProfileReference_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ReferenceType] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeProfileReference_ReferenceType] DEFAULT (N'Professional'),
        [ReferenceName] nvarchar(200) NOT NULL,
        [Organization] nvarchar(200) NULL,
        [Designation] nvarchar(200) NULL,
        [Phone] nvarchar(30) NULL,
        [Email] nvarchar(256) NULL,
        [YearsKnown] int NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeProfileReference_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeProfileReference_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeProfileReference_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeProfileReference'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeProfileReference_EmployeeId] ON [emp].[EmployeeProfileReference] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeProfileReference_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeProfileReference'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeProfileReference_PublicId] ON [emp].[EmployeeProfileReference] ([PublicId]);
GO

-- emp.EmployeeBackgroundVerification: Background verification cases.
IF OBJECT_ID(N'emp.EmployeeBackgroundVerification', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeBackgroundVerification] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeBackgroundVerification] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeBackgroundVerification_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [VerificationType] nvarchar(60) NOT NULL,
        [VendorName] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeBackgroundVerification_Status] DEFAULT (N'Pending'),
        [InitiatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeBackgroundVerification_InitiatedDate] DEFAULT (SYSUTCDATETIME()),
        [CompletedDate] datetime2(3) NULL,
        [ResultSummary] nvarchar(1000) NULL,
        [ReportFileId] bigint NULL,
        [VerifiedByUserId] bigint NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeBackgroundVerification_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeBackgroundVerification_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeBackgroundVerification_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeBackgroundVerification'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeBackgroundVerification_EmployeeId] ON [emp].[EmployeeBackgroundVerification] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeBackgroundVerification_ReportFileId' AND object_id = OBJECT_ID(N'emp.EmployeeBackgroundVerification'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeBackgroundVerification_ReportFileId] ON [emp].[EmployeeBackgroundVerification] ([ReportFileId]) WHERE [ReportFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeBackgroundVerification_VerifiedByUserId' AND object_id = OBJECT_ID(N'emp.EmployeeBackgroundVerification'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeBackgroundVerification_VerifiedByUserId] ON [emp].[EmployeeBackgroundVerification] ([VerifiedByUserId]) WHERE [VerifiedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeBackgroundVerification_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeBackgroundVerification'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeBackgroundVerification_PublicId] ON [emp].[EmployeeBackgroundVerification] ([PublicId]);
GO

-- emp.EmployeeIdCard: ID cards.
IF OBJECT_ID(N'emp.EmployeeIdCard', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeIdCard] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeIdCard] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeIdCard_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [CardNumber] nvarchar(50) NOT NULL,
        [IssueDate] date NOT NULL,
        [ExpiryDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeIdCard_Status] DEFAULT (N'Active'),
        [QrCodeData] nvarchar(1000) NULL,
        [PhotoUrl] nvarchar(500) NULL,
        [PrintedDate] datetime2(3) NULL,
        [PrintedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeIdCard_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeIdCard_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeIdCard_CardNumber' AND object_id = OBJECT_ID(N'emp.EmployeeIdCard'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeIdCard_CardNumber] ON [emp].[EmployeeIdCard] ([CompanyId], [CardNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeIdCard_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeIdCard'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeIdCard_EmployeeId] ON [emp].[EmployeeIdCard] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeIdCard_PrintedByUserId' AND object_id = OBJECT_ID(N'emp.EmployeeIdCard'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeIdCard_PrintedByUserId] ON [emp].[EmployeeIdCard] ([PrintedByUserId]) WHERE [PrintedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeIdCard_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeIdCard'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeIdCard_PublicId] ON [emp].[EmployeeIdCard] ([PublicId]);
GO

-- emp.EmployeeHistory: Job history timeline (designation, department, manager ...).
IF OBJECT_ID(N'emp.EmployeeHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ChangeType] nvarchar(60) NOT NULL,
        [EffectiveDate] date NOT NULL,
        [OldValue] nvarchar(1000) NULL,
        [NewValue] nvarchar(1000) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeHistory_EmployeeId_EffectiveDate' AND object_id = OBJECT_ID(N'emp.EmployeeHistory'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeHistory_EmployeeId_EffectiveDate] ON [emp].[EmployeeHistory] ([CompanyId], [EmployeeId], [EffectiveDate]);
GO

-- emp.EmployeeReferral: Employee referrals.
IF OBJECT_ID(N'emp.EmployeeReferral', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeReferral] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeReferral] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeReferral_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ReferrerEmployeeId] bigint NOT NULL,
        [CandidateName] nvarchar(200) NOT NULL,
        [CandidateEmail] nvarchar(256) NOT NULL,
        [CandidatePhone] nvarchar(30) NULL,
        [JobPostingId] bigint NULL,
        [CandidateId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeReferral_Status] DEFAULT (N'Submitted'),
        [ReferralDate] date NOT NULL,
        [RewardAmount] decimal(18,2) NULL,
        [RewardStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeReferral_RewardStatus] DEFAULT (N'Pending'),
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeReferral_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeReferral_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeReferral_ReferrerEmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeReferral'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeReferral_ReferrerEmployeeId] ON [emp].[EmployeeReferral] ([ReferrerEmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeReferral_JobPostingId' AND object_id = OBJECT_ID(N'emp.EmployeeReferral'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeReferral_JobPostingId] ON [emp].[EmployeeReferral] ([JobPostingId]) WHERE [JobPostingId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeReferral_CandidateId' AND object_id = OBJECT_ID(N'emp.EmployeeReferral'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeReferral_CandidateId] ON [emp].[EmployeeReferral] ([CandidateId]) WHERE [CandidateId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeReferral_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeReferral'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeReferral_PublicId] ON [emp].[EmployeeReferral] ([PublicId]);
GO

-- emp.EmployeeSuggestion: Suggestion box.
IF OBJECT_ID(N'emp.EmployeeSuggestion', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[EmployeeSuggestion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_EmployeeSuggestion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_EmployeeSuggestion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(4000) NOT NULL,
        [Category] nvarchar(60) NOT NULL CONSTRAINT [DF_emp_EmployeeSuggestion_Category] DEFAULT (N'General'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_EmployeeSuggestion_Status] DEFAULT (N'Submitted'),
        [ReviewedByUserId] bigint NULL,
        [ReviewedDate] datetime2(3) NULL,
        [ReviewRemarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_EmployeeSuggestion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_EmployeeSuggestion_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeSuggestion_EmployeeId' AND object_id = OBJECT_ID(N'emp.EmployeeSuggestion'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeSuggestion_EmployeeId] ON [emp].[EmployeeSuggestion] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_EmployeeSuggestion_ReviewedByUserId' AND object_id = OBJECT_ID(N'emp.EmployeeSuggestion'))
    CREATE NONCLUSTERED INDEX [IX_emp_EmployeeSuggestion_ReviewedByUserId] ON [emp].[EmployeeSuggestion] ([ReviewedByUserId]) WHERE [ReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_EmployeeSuggestion_PublicId' AND object_id = OBJECT_ID(N'emp.EmployeeSuggestion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_EmployeeSuggestion_PublicId] ON [emp].[EmployeeSuggestion] ([PublicId]);
GO

-- emp.Promotion: Promotions.
IF OBJECT_ID(N'emp.Promotion', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[Promotion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_Promotion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_Promotion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EffectiveDate] date NOT NULL,
        [FromDesignationId] bigint NULL,
        [ToDesignationId] bigint NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_Promotion_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_Promotion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_Promotion_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Promotion_EmployeeId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE NONCLUSTERED INDEX [IX_emp_Promotion_EmployeeId] ON [emp].[Promotion] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Promotion_FromDesignationId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE NONCLUSTERED INDEX [IX_emp_Promotion_FromDesignationId] ON [emp].[Promotion] ([FromDesignationId]) WHERE [FromDesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Promotion_ToDesignationId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE NONCLUSTERED INDEX [IX_emp_Promotion_ToDesignationId] ON [emp].[Promotion] ([ToDesignationId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Promotion_ApprovalRequestId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE NONCLUSTERED INDEX [IX_emp_Promotion_ApprovalRequestId] ON [emp].[Promotion] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Promotion_ApprovedByUserId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE NONCLUSTERED INDEX [IX_emp_Promotion_ApprovedByUserId] ON [emp].[Promotion] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_Promotion_PublicId' AND object_id = OBJECT_ID(N'emp.Promotion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_Promotion_PublicId] ON [emp].[Promotion] ([PublicId]);
GO

-- emp.Transfer: Transfers.
IF OBJECT_ID(N'emp.Transfer', N'U') IS NULL
BEGIN
    CREATE TABLE [emp].[Transfer] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_emp_Transfer] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_Transfer_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EffectiveDate] date NOT NULL,
        [FromBranchId] bigint NULL,
        [ToBranchId] bigint NULL,
        [FromDepartmentId] bigint NULL,
        [ToDepartmentId] bigint NULL,
        [Reason] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_emp_Transfer_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_Transfer_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_emp_Transfer_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_EmployeeId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_EmployeeId] ON [emp].[Transfer] ([EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_FromBranchId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_FromBranchId] ON [emp].[Transfer] ([FromBranchId]) WHERE [FromBranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_ToBranchId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_ToBranchId] ON [emp].[Transfer] ([ToBranchId]) WHERE [ToBranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_FromDepartmentId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_FromDepartmentId] ON [emp].[Transfer] ([FromDepartmentId]) WHERE [FromDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_ToDepartmentId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_ToDepartmentId] ON [emp].[Transfer] ([ToDepartmentId]) WHERE [ToDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_ApprovalRequestId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_ApprovalRequestId] ON [emp].[Transfer] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_emp_Transfer_ApprovedByUserId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE NONCLUSTERED INDEX [IX_emp_Transfer_ApprovedByUserId] ON [emp].[Transfer] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_emp_Transfer_PublicId' AND object_id = OBJECT_ID(N'emp.Transfer'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_emp_Transfer_PublicId] ON [emp].[Transfer] ([PublicId]);
GO

