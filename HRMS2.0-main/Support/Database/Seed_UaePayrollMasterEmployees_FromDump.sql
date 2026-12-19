-- Seed UAE employees from Payroll Master dump (Nov 2026).
-- Tenant: ABS CompanyId=26 / AETRAM Global Group; LE codes FINSERV-AE, BULLION-AE, TRADES-AE, AETRAM-AE.
-- Idempotent by Employee.PublicId (EmployeeGuid) and EmployeeCode.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRAN;

DECLARE @CompanyId bigint = (SELECT TOP 1 CompanyId FROM gp.Organization WHERE Code=N'AETRAM-GLOBAL' AND IsDeleted=0 ORDER BY Id);
IF @CompanyId IS NULL BEGIN RAISERROR('AETRAM-GLOBAL tenant company was not found.', 16, 1); ROLLBACK TRAN; RETURN; END;
DECLARE @OrgId bigint = (SELECT TOP 1 Id FROM gp.Organization WHERE CompanyId=@CompanyId AND Code=N'AETRAM-GLOBAL' AND IsDeleted=0);
IF @OrgId IS NULL BEGIN RAISERROR('AETRAM-GLOBAL organization was not found.', 16, 1); ROLLBACK TRAN; RETURN; END;

DECLARE @LeFinserv bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'FINSERV-AE' AND IsDeleted=0);
DECLARE @LeBullion bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'BULLION-AE' AND IsDeleted=0);
DECLARE @LeTrades bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'TRADES-AE' AND IsDeleted=0);
DECLARE @LeAbsAe bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'AETRAM-AE' AND IsDeleted=0);
IF @LeFinserv IS NULL OR @LeBullion IS NULL OR @LeTrades IS NULL OR @LeAbsAe IS NULL
BEGIN RAISERROR('Missing UAE legal entities (FINSERV-AE/BULLION-AE/TRADES-AE/AETRAM-AE).', 16, 1); ROLLBACK TRAN; RETURN; END;

IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Compliance' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'COMPLIANCE', N'Compliance', 1, SYSUTCDATETIME(), 0);
IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Engineering' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'ENGINEERING', N'Engineering', 1, SYSUTCDATETIME(), 0);
IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Finance' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'FINANCE', N'Finance', 1, SYSUTCDATETIME(), 0);
IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'HR' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'HR', N'HR', 1, SYSUTCDATETIME(), 0);
IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Operations' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'OPERATIONS', N'Operations', 1, SYSUTCDATETIME(), 0);
IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Sales' AND IsDeleted=0)
    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'SALES', N'Sales', 1, SYSUTCDATETIME(), 0);

IF NOT EXISTS (SELECT 1 FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Associate' AND IsDeleted=0)
    INSERT INTO org.Designation (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted) VALUES (NEWID(), @CompanyId, N'ASSOCIATE', N'Associate', 1, SYSUTCDATETIME(), 0);

DECLARE @Emp TABLE (
  PublicId uniqueidentifier NOT NULL,
  EmployeeCode nvarchar(30) NOT NULL,
  FirstName nvarchar(100) NOT NULL,
  LastName nvarchar(100) NOT NULL,
  Nationality nvarchar(60) NULL,
  DeptName nvarchar(200) NOT NULL,
  DesigName nvarchar(200) NOT NULL,
  JoinDate date NOT NULL,
  LeCode nvarchar(40) NOT NULL
);

INSERT INTO @Emp (PublicId, EmployeeCode, FirstName, LastName, Nationality, DeptName, DesigName, JoinDate, LeCode) VALUES
('de90ec34-c401-430f-b11d-29069180546e', N'AETR-0001', N'test', N'Manager', NULL, N'Sales', N'Sales Manager', '2026-11-13', N'BULLION-AE'),
('dfaf17ba-4ef0-49bb-8a35-e5d9bbbfaefc', N'AETR-0002', N'Test', N'HR', NULL, N'HR', N'HR Group Manager', '2026-11-13', N'FINSERV-AE'),
('2b501ddc-d4a0-4665-a2b6-48819f521d52', N'AETRAM20-DEPTFINA-0001', N'testemployee', N'offboarding', NULL, N'Finance', N'Accountant', '2026-11-16', N'BULLION-AE'),
('eb1989a1-4ce2-4772-b91b-7b5af44000a9', N'AETRAM20-DEPTFINA-0002', N'testemployee', N'naveen', NULL, N'Finance', N'Financial analyst', '2026-11-21', N'FINSERV-AE'),
('010654eb-c910-4efe-93b5-8d218a03aab4', N'AETRAM20-DEPTITSU-0001', N'testemployee', N'offboardingExit', NULL, N'Engineering', N'Senior Financial Analyst', '2026-11-16', N'FINSERV-AE'),
('1213881c-2394-4e14-b4b0-66dc8be8915c', N'AETRAM20-DEPTSALE-0001', N'Employee', N'Test', NULL, N'Sales', N'Sales Trainer', '2026-11-13', N'FINSERV-AE'),
('938e2036-3cd4-4613-9e70-184f183d094e', N'AETRAM20-DEPTSALE-0002', N'Alex', N'lee', NULL, N'Sales', N'Accountant', '2026-11-13', N'BULLION-AE'),
('354ed1cd-342b-46ec-a217-f1b9baa4074f', N'ATM-BULT002', N'Jeyamani', N'Jeyamani', N'Indian', N'Sales', N'Business Development Executive', '2025-11-13', N'BULLION-AE'),
('a40aea11-61f2-4364-9918-549a3b2e8281', N'ATM-BULT003', N'Anwar', N'Alam', N'Indian', N'Sales', N'Business Development Executive', '2026-02-02', N'BULLION-AE'),
('4b668953-9691-4682-bbee-c704a182b28f', N'ATM-BULT004', N'BALAMURUGAN', N'SANKARAN', N'Indian', N'Finance', N'Accountant', '2026-02-16', N'BULLION-AE'),
('e9309200-0be0-44e9-9307-724dd02601c8', N'ATM-CSP004', N'Hamza', N'Riasat', N'Pakistani', N'HR', N'Driver', '2023-03-06', N'AETRAM-AE'),
('7f61aaf1-8690-4c4d-a292-e519630c7bbd', N'ATM-CSP005', N'Sujith', N'Mandu', N'Indian', N'HR', N'Cleaner', '2023-12-11', N'AETRAM-AE'),
('41964ec5-4721-4cd0-a255-96be657f7873', N'ATM-FIN001', N'Dineshkumr', N'Gurusamy', N'Indian', N'HR', N'Managing Director', '2026-11-03', N'FINSERV-AE'),
('638b5b98-eff3-4987-8358-07e7b0c4b6fa', N'ATM-FIN0014', N'Karthik', N'Raja Kannan', N'Indian', N'Finance', N'Promotion Manager', '2025-03-24', N'FINSERV-AE'),
('871b9c59-35c3-4461-bd80-ba93fcf7c75c', N'ATM-FIN0016', N'Lorin', N'Marita Nazareth', N'Indian', N'Finance', N'Financial analyst', '2025-04-01', N'FINSERV-AE'),
('4728b5b1-6ad5-4bec-9367-86c07f1efc07', N'ATM-FIN0018', N'Sruthi', N'Krishna', N'Indian', N'HR', N'Administrative Officer', '2025-08-01', N'FINSERV-AE'),
('64bad6b8-e3f0-4b71-8e58-19cdcccff55f', N'ATM-FIN0019', N'syed', N'jamal', N'Pakistani', N'Sales', N'Business Development Executive', '2025-09-01', N'FINSERV-AE'),
('b86804ad-0f36-4f8e-990d-2df022b319fd', N'ATM-FIN0020', N'Palak', N'Patel', N'Indian', N'Sales', N'Senior Business Development Manager', '2025-08-21', N'FINSERV-AE'),
('9a0271d9-bfbc-4140-8011-49032aa4cfec', N'ATM-FIN0027', N'Shafeek', N'Shamsudheen', N'Indian', N'HR', N'Public Relations Officer/HR Assistant', '2025-10-22', N'FINSERV-AE'),
('838d7751-f07b-41c2-b973-146a3ca5ddcf', N'ATM-FIN0028', N'Markesh', N'Packiaraj', N'Indian', N'Engineering', N'System Administrator', '2025-11-13', N'FINSERV-AE'),
('852ae7bb-007c-4407-baaa-3327c37fd2b2', N'ATM-FIN0029', N'Sophie', N'Taku', N'Indian', N'Sales', N'Sales Trainer', '2025-12-01', N'FINSERV-AE'),
('90774809-d217-446d-ad77-f08ddb0aeca8', N'ATM-FIN0030', N'AJIN', N'SHAJI', N'Indian', N'Operations', N'Marketing Executive', '2025-12-15', N'FINSERV-AE'),
('a62c6ca1-5ddc-4bde-b011-fbb74c76dc6b', N'ATM-FIN0038', N'FARZANA', N'BEGUM', N'Indian', N'Compliance', N'Head of Section (Compliance and Risk Management)', '2026-02-02', N'FINSERV-AE'),
('ad317116-2a79-4d56-ace7-3c962563900f', N'ATM-FIN004', N'Sasikumar', N'Samathuvam Samathuvam', N'Indian', N'Finance', N'Operation Manager', '2024-03-01', N'FINSERV-AE'),
('95e9ca6f-fcd2-4bd7-8d2c-c4c8625bba56', N'ATM-FIN0040', N'SANDEEP', N'PASI', N'Indian', N'Sales', N'Business Development Executive', '2026-02-09', N'FINSERV-AE'),
('86085b08-76f3-4566-b303-c1bff1e9427a', N'ATM-FIN0041', N'SYED', N'SAMEER ULLA', N'Indian', N'Sales', N'Business Development Executive', '2026-02-09', N'FINSERV-AE'),
('12ee7b9e-ff35-4be3-b62a-b4d14b4ddd45', N'ATM-FIN0042', N'SUBHAM', N'SINGH', N'Indian', N'Sales', N'Business Development Executive', '2026-02-09', N'FINSERV-AE'),
('9cead227-1288-4310-b260-a63f0d0e6745', N'ATM-FIN0043', N'Donabel', N'Legaspi', N'Filipino', N'HR', N'Receptionist', '2026-02-23', N'FINSERV-AE'),
('fa68223b-f2df-471f-81dd-76b0bb5a5310', N'ATM-FIN0044', N'SANDESH', N'NANDODE', N'Indian', N'Sales', N'Head of Category', '2026-03-02', N'FINSERV-AE'),
('2c51269d-df05-4758-bc16-dce13e4a73ac', N'ATM-FIN0045', N'ANISHA', N'UPRETY', N'Nepali', N'Sales', N'Business Development Executive', '2026-03-09', N'FINSERV-AE'),
('1da7e25c-3c6f-41f8-a962-11abf9093131', N'ATM-FIN0046', N'AASIM', N'ZAHIR SAYED', N'Indian', N'Sales', N'Business Development Executive', '2026-03-09', N'FINSERV-AE'),
('ec6286f1-2660-434d-a48a-e9064b1828ad', N'ATM-FIN0047', N'SARFARAZ', N'AHMAD MD ABDULLA', N'Indian', N'Sales', N'Business Development Manager', '2026-05-04', N'FINSERV-AE'),
('a17b4b84-4f13-4466-8a53-abca82556435', N'ATM-FIN0048', N'PRAVIN', N'KILLIKULANGARA PRAHALADHAN', N'Indian', N'Sales', N'Business Development Manager', '2026-05-04', N'FINSERV-AE'),
('e83c0e57-6637-4b15-9999-91966d06d1da', N'ATM-FIN0049', N'TRISHA', N'SUBIRAJ BARDAY', N'Indian', N'Sales', N'Relationship Manager', '2026-05-04', N'FINSERV-AE'),
('c979fe0e-9145-45ff-925a-4f4a1fd2bae9', N'ATM-FIN0050', N'Oussama', N'Redjil', N'Algerian', N'Sales', N'Business Development Executive', '2026-05-18', N'FINSERV-AE'),
('1c4022a3-2b21-4d27-aa3f-80aba09af900', N'ATM-FIN0054', N'Mariam', N'Alhalwachi', N'Bahraini', N'Sales', N'Business Development Manager', '2026-05-18', N'FINSERV-AE'),
('9a2bdcd6-df72-4e22-954a-218cecc47f99', N'ATM-FIN0055', N'Megha', N'Kankriya', N'Indian', N'HR', N'HR Group Manager', '2026-07-02', N'FINSERV-AE'),
('4d7d0702-89b6-4b0d-a18a-f0f4e0260292', N'ATM-FIN0056', N'Shouq', N'Salem Aldahmani', N'Emirati', N'Sales', N'Marketing Executive', '2026-06-29', N'FINSERV-AE'),
('e781533a-b8b0-4bb0-81a1-9313ed0af7f4', N'ATM-FIN0057', N'PURNIMA', N'BARKUR', N'Indian', N'HR', N'Deputy HR Manager', '2026-08-03', N'FINSERV-AE'),
('438c497b-b5db-4782-bfe5-f0c150d2b585', N'ATM-FIN0058', N'AVIRA', N'EDISON CHANIYIL AVIRA EDISON CHANIYIL', N'Indian', N'Sales', N'Business Development Executive', '2026-07-07', N'FINSERV-AE'),
('37d938fc-8934-42fe-9a74-dd36deb9f2bc', N'ATM-FIN0059', N'HASHIA', N'MAHAMOOD HASHIA MAHAMOOD', N'Indian', N'Sales', N'Business Development Executive', '2026-07-07', N'FINSERV-AE'),
('c2b1ab63-7c17-4762-b3e1-b73f455d9c5b', N'ATM-FIN006', N'Hammad', N'Siddiqui', N'Indian', N'Sales', N'Senior Business Development Manager', '2024-06-06', N'FINSERV-AE'),
('c472ad4c-6a84-4645-aaee-b587fa53706c', N'ATM-FIN0060', N'Sumanto', N'Chatterjee', N'Indian', N'Sales', N'Head of Category', '2026-08-03', N'FINSERV-AE'),
('e74eeb85-af4a-4cf7-b36f-dce2aec053c8', N'ATM-FIN0061', N'Sureshkumar', N'Paramamurty', N'Indian', N'Sales', N'Head of Category', '2026-09-01', N'FINSERV-AE'),
('65dfd89c-d14a-49af-9cd7-2489f14088ca', N'ATM-FIN0062', N'Shanti', N'Tamang', N'Indian', N'HR', N'Cleaner', '2026-09-01', N'FINSERV-AE'),
('6bf08084-6e12-4ae7-ae67-44b203c088eb', N'ATM-FIN0063', N'SHAHNAWAZ', N'MOHAMED', N'Indian', N'Sales', N'AVP- Sales', '2026-09-01', N'FINSERV-AE'),
('ba6cf518-377a-4fe6-9c6c-f24399d1470e', N'ATM-FIN0064', N'AL', N'JALEEL ABDUL JABBAR', N'Indian', N'Sales', N'Relationship Manager', '2026-09-03', N'FINSERV-AE'),
('cbd46238-ac29-4bbf-ad28-e008e0dfc1fb', N'ATM-FIN0065', N'RAISH', N'AHMAD', N'Indian', N'Sales', N'Relationship Manager', '2026-09-02', N'FINSERV-AE'),
('30af6740-8b22-4788-aa9d-5d1ff7975f7a', N'ATM-FIN0066', N'SHWETA', N'BHALERAO', N'Indian', N'Sales', N'Relationship Manager', '2026-09-01', N'FINSERV-AE'),
('47408ff2-a6a5-4d5d-9e23-11e36d12aed0', N'ATM-FIN0067', N'ZOBIR', N'EMAD ALDWEIL', N'Syrian', N'Sales', N'Relationship Manager', '2026-09-03', N'FINSERV-AE'),
('23fa3603-957f-44ee-8d5e-71b6b6a17694', N'ATM-FIN0070', N'HIMANSHU', N'JETWANI', N'Indian', N'Sales', N'Senior Relationship Manager', '2026-10-01', N'FINSERV-AE'),
('e2eb89ff-7297-4df7-9453-d0f6f152ea31', N'ATM-FIN0072', N'YASH', N'SABNANI', N'Indian', N'Sales', N'Relationship Manager', '2026-10-01', N'FINSERV-AE'),
('1f53a9ee-248a-4cea-9131-19a85d2233f8', N'ATM-GRP001', N'Dineshkumar', N'Gurusamy', N'Indian', N'Operations', N'Managing Director', '2025-03-26', N'AETRAM-AE'),
('0c2bffc9-c659-4a95-9bdb-fd125f8cfec0', N'ATM-TRD001', N'Rajadurai', N'Noel Wijendran', N'Sri Lankan', N'Sales', N'General Manager', '2022-06-28', N'TRADES-AE'),
('5d388b03-cdc7-4c4c-beef-f763a0a58894', N'ATM-TRD002', N'Ashish', N'Sheik', N'Indian', N'Compliance', N'Compliance & Risk Manager Officer', '2023-01-01', N'TRADES-AE'),
('00ec1b12-45d0-4d7a-997c-59fe4ebdece2', N'ATM-TRD003', N'Harish', N'Kumar Gurusamy', N'Indian', N'Operations', N'Operation Manager', '2026-09-01', N'TRADES-AE'),
('0f033dab-1a6a-4ad7-a63c-8b58c8892cec', N'ATM-TRD005', N'Noman', N'Ashraf', N'Indian', N'HR', N'Office Clerk', '2026-09-01', N'TRADES-AE'),
('88cc0f1b-d56b-4050-b867-9cbd729750ab', N'ATM-TRD006', N'Ramaswamy', N'Annamalai', N'Indian', N'Operations', N'Head of Category', '2026-09-01', N'TRADES-AE'),
('3a367e56-2306-4eff-b72f-f58b30bfcfc4', N'Permanent', N'testemployee', N'james', NULL, N'Finance', N'Financial analyst', '2026-11-17', N'FINSERV-AE');

INSERT INTO org.Designation (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted)
SELECT NEWID(), @CompanyId,
  LEFT(UPPER(REPLACE(REPLACE(REPLACE(x.DesigName, ' ', ''), '/', ''), '-', '')), 20),
  x.DesigName, 1, SYSUTCDATETIME(), 0
FROM (SELECT DISTINCT DesigName FROM @Emp) x
WHERE NOT EXISTS (
  SELECT 1 FROM org.Designation d WHERE d.CompanyId=@CompanyId AND d.Name=x.DesigName AND d.IsDeleted=0);

MERGE emp.Employee AS t
USING (
  SELECT e.*, d.Id AS DepartmentId, des.Id AS DesignationId,
    CASE e.LeCode
      WHEN N'FINSERV-AE' THEN @LeFinserv
      WHEN N'BULLION-AE' THEN @LeBullion
      WHEN N'TRADES-AE' THEN @LeTrades
      ELSE @LeAbsAe END AS LegalEntityId
  FROM @Emp e
  INNER JOIN org.Department d ON d.CompanyId=@CompanyId AND d.Name=e.DeptName AND d.IsDeleted=0
  INNER JOIN org.Designation des ON des.CompanyId=@CompanyId AND des.Name=e.DesigName AND des.IsDeleted=0
) s
ON t.PublicId = s.PublicId OR (t.CompanyId=@CompanyId AND t.EmployeeCode=s.EmployeeCode AND t.IsDeleted=0)
WHEN MATCHED THEN UPDATE SET
  t.FirstName=s.FirstName, t.LastName=s.LastName, t.Nationality=s.Nationality,
  t.DepartmentId=s.DepartmentId, t.DesignationId=s.DesignationId, t.JoinDate=s.JoinDate,
  t.IsDeleted=0, t.IsActive=1, t.EmploymentStatus=N'Active', t.ModifiedDate=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (
  PublicId, CompanyId, EmployeeCode, FirstName, LastName, Nationality, DepartmentId, DesignationId,
  JoinDate, EmploymentType, EmploymentStatus, IsActive, CreatedDate, IsDeleted
) VALUES (
  s.PublicId, @CompanyId, s.EmployeeCode, s.FirstName, s.LastName, s.Nationality, s.DepartmentId, s.DesignationId,
  s.JoinDate, N'FullTime', N'Active', 1, SYSUTCDATETIME(), 0
);

;WITH Src AS (
  SELECT emp.Id AS EmployeeId,
    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion
      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId,
    LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail
  FROM @Emp e
  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0
)
INSERT INTO sec.GlobalIdentity (PublicId, Email, NormalizedEmail, PasswordHash, EmailVerified, IsActive, CreatedDate, IsDeleted)
SELECT NEWID(), s.SynthEmail, UPPER(s.SynthEmail), NULL, 0, 1, SYSUTCDATETIME(), 0
FROM Src s
WHERE NOT EXISTS (
  SELECT 1 FROM sec.GlobalIdentity g WHERE g.NormalizedEmail=UPPER(s.SynthEmail) AND g.IsDeleted=0);

;WITH Src AS (
  SELECT emp.Id AS EmployeeId,
    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion
      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId,
    LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail
  FROM @Emp e
  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0
)
INSERT INTO sec.GlobalIdentityEmployee (PublicId, GlobalIdentityId, EmployeeId, CompanyId, LegalEntityId, CountryCode, LinkStatus, LinkedAt, IsDeleted)
SELECT NEWID(), g.Id, s.EmployeeId, @CompanyId, s.LegalEntityId, N'AE', N'Verified', SYSUTCDATETIME(), 0
FROM Src s
INNER JOIN sec.GlobalIdentity g ON g.NormalizedEmail=UPPER(s.SynthEmail) AND g.IsDeleted=0
WHERE NOT EXISTS (
  SELECT 1 FROM sec.GlobalIdentityEmployee gie
  WHERE gie.GlobalIdentityId=g.Id AND gie.EmployeeId=s.EmployeeId AND gie.IsDeleted=0);

UPDATE gie
SET gie.LegalEntityId = x.LegalEntityId, gie.CountryCode = N'AE'
FROM sec.GlobalIdentityEmployee gie
INNER JOIN (
  SELECT emp.Id AS EmployeeId,
    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion
      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId
  FROM @Emp e
  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0
) x ON x.EmployeeId = gie.EmployeeId
WHERE gie.CompanyId=@CompanyId AND gie.IsDeleted=0;

;WITH Demo AS (
  SELECT e.Id AS EmployeeId, LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail
  FROM emp.Employee e
  WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%'
)
INSERT INTO sec.GlobalIdentity (PublicId, Email, NormalizedEmail, PasswordHash, EmailVerified, IsActive, CreatedDate, IsDeleted)
SELECT NEWID(), d.SynthEmail, UPPER(d.SynthEmail), NULL, 0, 1, SYSUTCDATETIME(), 0
FROM Demo d
WHERE NOT EXISTS (SELECT 1 FROM sec.GlobalIdentity g WHERE g.NormalizedEmail=UPPER(d.SynthEmail) AND g.IsDeleted=0);

;WITH Demo AS (
  SELECT e.Id AS EmployeeId, LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail
  FROM emp.Employee e
  WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%'
)
INSERT INTO sec.GlobalIdentityEmployee (PublicId, GlobalIdentityId, EmployeeId, CompanyId, LegalEntityId, CountryCode, LinkStatus, LinkedAt, IsDeleted)
SELECT NEWID(), g.Id, d.EmployeeId, @CompanyId, @LeAbsAe, N'AE', N'Verified', SYSUTCDATETIME(), 0
FROM Demo d
INNER JOIN sec.GlobalIdentity g ON g.NormalizedEmail=UPPER(d.SynthEmail) AND g.IsDeleted=0
WHERE NOT EXISTS (
  SELECT 1 FROM sec.GlobalIdentityEmployee gie
  WHERE gie.EmployeeId=d.EmployeeId AND gie.CompanyId=@CompanyId AND gie.IsDeleted=0);

UPDATE gie SET LegalEntityId=@LeAbsAe, CountryCode=N'AE'
FROM sec.GlobalIdentityEmployee gie
INNER JOIN emp.Employee e ON e.Id=gie.EmployeeId
WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%' AND gie.IsDeleted=0;

SELECT
  (SELECT COUNT(*) FROM emp.Employee e INNER JOIN @Emp x ON x.PublicId=e.PublicId WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0) AS SeededEmployees,
  (SELECT COUNT(*) FROM sec.GlobalIdentityEmployee gie WHERE gie.CompanyId=@CompanyId AND gie.IsDeleted=0
     AND gie.LegalEntityId IN (@LeFinserv,@LeBullion,@LeTrades,@LeAbsAe)) AS UaeLinkedEmployees;

COMMIT TRAN;