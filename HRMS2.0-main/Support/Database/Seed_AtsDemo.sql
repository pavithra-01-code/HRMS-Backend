/*
  Idempotent ATS demo seed for testing:
  - Job title (designation) + department masters for every active company
  - 14 job requisitions with mixed statuses
  - 24 applicants across pipeline stages / job titles
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @Now datetime2(3) = SYSUTCDATETIME();

;WITH Titles AS (
    SELECT * FROM (VALUES
        (N'System Administrator', 1),
        (N'Analyst', 0),
        (N'Manager', 1),
        (N'Developer', 0),
        (N'Executive', 0),
        (N'Officer', 0),
        (N'Coordinator', 0),
        (N'Intern', 0),
        (N'Lead', 1),
        (N'Associate', 0),
        (N'Software Engineer', 0),
        (N'Senior Software Engineer', 0),
        (N'QA Engineer', 0),
        (N'DevOps Engineer', 0),
        (N'Product Manager', 1),
        (N'Business Analyst', 0),
        (N'HR Business Partner', 0),
        (N'Talent Acquisition Specialist', 0),
        (N'UX Designer', 0),
        (N'Data Analyst', 0),
        (N'Finance Manager', 1),
        (N'Technical Architect', 1),
        (N'Frontend Developer', 0),
        (N'Backend Developer', 0)
    ) v(Name, IsLead)
)
INSERT INTO org.Designation (PublicId, CompanyId, Code, Name, IsLead, CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), c.Id,
       UPPER(LEFT(REPLACE(t.Name, ' ', ''), 12)),
       t.Name, t.IsLead, @Now, 0, 1
FROM org.Company c
CROSS JOIN Titles t
WHERE c.IsDeleted = 0
  AND NOT EXISTS (
        SELECT 1 FROM org.Designation d
        WHERE d.CompanyId = c.Id AND d.Name = t.Name AND d.IsDeleted = 0
      );

;WITH Depts AS (
    SELECT * FROM (VALUES
        (N'Finance', N'FIN'),
        (N'Operations', N'OPS'),
        (N'Engineering', N'ENG'),
        (N'Sales', N'SAL'),
        (N'Compliance', N'CMP'),
        (N'HR', N'HR')
    ) v(Name, Code)
)
INSERT INTO org.Department (PublicId, CompanyId, Code, Name, CreatedDate, IsDeleted, IsActive)
SELECT NEWID(), c.Id, d.Code, d.Name, @Now, 0, 1
FROM org.Company c
CROSS JOIN Depts d
WHERE c.IsDeleted = 0
  AND NOT EXISTS (
        SELECT 1 FROM org.Department x
        WHERE x.CompanyId = c.Id AND x.Name = d.Name AND x.IsDeleted = 0
      );

DECLARE @CompanyId bigint =
(
    SELECT TOP 1 Id FROM org.Company
    WHERE IsDeleted = 0 AND Code IN (N'ABS', N'AETRAM')
    ORDER BY CASE WHEN Code = N'ABS' THEN 0 ELSE 1 END, Id
);

IF @CompanyId IS NULL
    SELECT TOP 1 @CompanyId = Id FROM org.Company WHERE IsDeleted = 0 ORDER BY Id;

IF @CompanyId IS NULL
BEGIN
    RAISERROR('No company found for ATS demo seed.', 16, 1);
    RETURN;
END

DECLARE @Eng bigint = (SELECT Id FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Engineering' AND IsDeleted=0);
DECLARE @Ops bigint = (SELECT Id FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Operations' AND IsDeleted=0);
DECLARE @Hr bigint  = (SELECT Id FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'HR' AND IsDeleted=0);
DECLARE @Fin bigint = (SELECT Id FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'Finance' AND IsDeleted=0);

DECLARE @SSE bigint = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Senior Software Engineer' AND IsDeleted=0);
DECLARE @FE bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Frontend Developer' AND IsDeleted=0);
DECLARE @BE bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Backend Developer' AND IsDeleted=0);
DECLARE @QA bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'QA Engineer' AND IsDeleted=0);
DECLARE @DO bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'DevOps Engineer' AND IsDeleted=0);
DECLARE @PM bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Product Manager' AND IsDeleted=0);
DECLARE @BA bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Business Analyst' AND IsDeleted=0);
DECLARE @HRBP bigint= (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'HR Business Partner' AND IsDeleted=0);
DECLARE @TA bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Talent Acquisition Specialist' AND IsDeleted=0);
DECLARE @UX bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'UX Designer' AND IsDeleted=0);
DECLARE @DA bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Data Analyst' AND IsDeleted=0);
DECLARE @FM bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Finance Manager' AND IsDeleted=0);
DECLARE @AR bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Technical Architect' AND IsDeleted=0);
DECLARE @SE bigint  = (SELECT Id FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Software Engineer' AND IsDeleted=0);

;WITH Jobs AS (
    SELECT * FROM (VALUES
        (N'aaaaaaaa-0001-4000-8000-000000000001', N'JOB-2026-001', N'Senior Software Engineer', N'New', 3, 1, @Eng, @SSE, N'Open', N'Approved', N'C#, .NET, SQL, Azure'),
        (N'aaaaaaaa-0001-4000-8000-000000000002', N'JOB-2026-002', N'Frontend Developer', N'New', 2, 0, @Eng, @FE, N'Open', N'Approved', N'React, TypeScript, CSS'),
        (N'aaaaaaaa-0001-4000-8000-000000000003', N'JOB-2026-003', N'Backend Developer', N'New', 2, 0, @Eng, @BE, N'Open', N'Approved', N'ASP.NET Core, EF Core, Redis'),
        (N'aaaaaaaa-0001-4000-8000-000000000004', N'JOB-2026-004', N'QA Engineer', N'New', 2, 0, @Eng, @QA, N'Open', N'Approved', N'Selenium, Playwright, API testing'),
        (N'aaaaaaaa-0001-4000-8000-000000000005', N'JOB-2026-005', N'DevOps Engineer', N'Replacement', 1, 0, @Eng, @DO, N'Open', N'Approved', N'Azure DevOps, Docker, Kubernetes'),
        (N'aaaaaaaa-0001-4000-8000-000000000006', N'JOB-2026-006', N'Product Manager', N'New', 1, 0, @Ops, @PM, N'Open', N'Approved', N'Roadmaps, stakeholder management'),
        (N'aaaaaaaa-0001-4000-8000-000000000007', N'JOB-2026-007', N'Business Analyst', N'New', 1, 0, @Ops, @BA, N'Open', N'Approved', N'Requirements, process mapping'),
        (N'aaaaaaaa-0001-4000-8000-000000000008', N'JOB-2026-008', N'HR Business Partner', N'New', 1, 0, @Hr, @HRBP, N'Open', N'Approved', N'Employee relations, HRBP'),
        (N'aaaaaaaa-0001-4000-8000-000000000009', N'JOB-2026-009', N'Talent Acquisition Specialist', N'New', 1, 0, @Hr, @TA, N'Draft', N'Draft', N'Sourcing, screening, ATS'),
        (N'aaaaaaaa-0001-4000-8000-000000000010', N'JOB-2026-010', N'UX Designer', N'New', 1, 0, @Eng, @UX, N'Open', N'Approved', N'Figma, user research, prototyping'),
        (N'aaaaaaaa-0001-4000-8000-000000000011', N'JOB-2026-011', N'Data Analyst', N'New', 1, 0, @Fin, @DA, N'Open', N'Approved', N'SQL, Power BI, Excel'),
        (N'aaaaaaaa-0001-4000-8000-000000000012', N'JOB-2026-012', N'Finance Manager', N'Replacement', 1, 1, @Fin, @FM, N'Closed', N'Approved', N'Accounting, budgeting, MIS'),
        (N'aaaaaaaa-0001-4000-8000-000000000013', N'JOB-2026-013', N'Technical Architect', N'New', 1, 0, @Eng, @AR, N'Open', N'Approved', N'Solution design, cloud architecture'),
        (N'aaaaaaaa-0001-4000-8000-000000000014', N'JOB-2026-014', N'Software Engineer', N'New', 4, 0, @Eng, @SE, N'Open', N'Approved', N'Full stack, APIs, testing')
    ) v(PublicId, JobCode, Title, HiringType, Openings, Filled, DepartmentId, DesignationId, Status, ApprovalStatus, Skills)
)
INSERT INTO rec.JobRequisition
    (PublicId, CompanyId, JobCode, Title, HiringType, Openings, Filled, DepartmentId, DesignationId, Skills, Description, Status, ApprovalStatus, CreatedDate, IsDeleted)
SELECT CAST(j.PublicId AS uniqueidentifier), @CompanyId, j.JobCode, j.Title, j.HiringType, j.Openings, j.Filled,
       j.DepartmentId, j.DesignationId, j.Skills, N'Demo requisition for ' + j.Title, j.Status, j.ApprovalStatus, DATEADD(day, -30, @Now), 0
FROM Jobs j
WHERE NOT EXISTS (SELECT 1 FROM rec.JobRequisition r WHERE r.PublicId = CAST(j.PublicId AS uniqueidentifier));

IF OBJECT_ID('tempdb..#AtsApps') IS NOT NULL DROP TABLE #AtsApps;
CREATE TABLE #AtsApps (
    CandPublicId uniqueidentifier NOT NULL,
    AppPublicId uniqueidentifier NOT NULL,
    FirstName nvarchar(100) NOT NULL,
    LastName nvarchar(100) NOT NULL,
    Email nvarchar(256) NOT NULL,
    Phone nvarchar(30) NOT NULL,
    JobCode nvarchar(30) NOT NULL,
    Stage nvarchar(40) NOT NULL,
    Source nvarchar(60) NOT NULL,
    Referral nvarchar(40) NULL,
    Gender nvarchar(20) NOT NULL,
    Location nvarchar(120) NOT NULL,
    ExpYears decimal(4,1) NOT NULL,
    CurrentCtc decimal(18,2) NOT NULL,
    ExpectedCtc decimal(18,2) NOT NULL,
    Skills nvarchar(500) NOT NULL,
    Employer nvarchar(200) NOT NULL
);

INSERT INTO #AtsApps VALUES
(N'bbbbbbbb-0001-4000-8000-000000000001', N'cccccccc-0001-4000-8000-000000000001', N'Aisha', N'Khan', N'aisha.khan@example.com', N'9000000001', N'JOB-2026-001', N'Applied', N'Career Page', NULL, N'Female', N'Chennai', 5.0, 1200000, 1500000, N'C#, Azure', N'Infosys'),
(N'bbbbbbbb-0001-4000-8000-000000000002', N'cccccccc-0001-4000-8000-000000000002', N'Rohan', N'Mehta', N'rohan.mehta@example.com', N'9000000002', N'JOB-2026-001', N'Screening', N'Recruiter Upload', NULL, N'Male', N'Bengaluru', 6.5, 1400000, 1700000, N'.NET, SQL', N'TCS'),
(N'bbbbbbbb-0001-4000-8000-000000000003', N'cccccccc-0001-4000-8000-000000000003', N'Priya', N'Sharma', N'priya.sharma.ats@example.com', N'9000000003', N'JOB-2026-001', N'L1 Interview', N'Employee Referral', N'ABS-001', N'Female', N'Hyderabad', 7.0, 1600000, 1900000, N'Microservices', N'Accenture'),
(N'bbbbbbbb-0001-4000-8000-000000000004', N'cccccccc-0001-4000-8000-000000000004', N'Vikram', N'Singh', N'vikram.singh.ats@example.com', N'9000000004', N'JOB-2026-001', N'Hired', N'Recruiter Upload', NULL, N'Male', N'Pune', 8.0, 1800000, 2100000, N'Architecture', N'Wipro'),
(N'bbbbbbbb-0001-4000-8000-000000000005', N'cccccccc-0001-4000-8000-000000000005', N'Neha', N'Verma', N'neha.verma.ats@example.com', N'9000000005', N'JOB-2026-002', N'Applied', N'Career Page', NULL, N'Female', N'Mumbai', 3.0, 800000, 1000000, N'React, CSS', N'Freshworks'),
(N'bbbbbbbb-0001-4000-8000-000000000006', N'cccccccc-0001-4000-8000-000000000006', N'Arjun', N'Nair', N'arjun.nair.ats@example.com', N'9000000006', N'JOB-2026-002', N'L2 Interview', N'Recruiter Upload', NULL, N'Male', N'Kochi', 4.5, 950000, 1200000, N'TypeScript, Next.js', N'Zoho'),
(N'bbbbbbbb-0001-4000-8000-000000000007', N'cccccccc-0001-4000-8000-000000000007', N'Sana', N'Iqbal', N'sana.iqbal@example.com', N'9000000007', N'JOB-2026-003', N'Screening', N'Employee Referral', N'ABS-030', N'Female', N'Chennai', 4.0, 900000, 1100000, N'ASP.NET, Redis', N'Cognizant'),
(N'bbbbbbbb-0001-4000-8000-000000000008', N'cccccccc-0001-4000-8000-000000000008', N'Karan', N'Patel', N'karan.patel.ats@example.com', N'9000000008', N'JOB-2026-003', N'HR Interview', N'Recruiter Upload', NULL, N'Male', N'Ahmedabad', 5.5, 1100000, 1350000, N'EF Core, APIs', N'L&T'),
(N'bbbbbbbb-0001-4000-8000-000000000009', N'cccccccc-0001-4000-8000-000000000009', N'Meera', N'Das', N'meera.das.ats@example.com', N'9000000009', N'JOB-2026-004', N'Applied', N'Career Page', NULL, N'Female', N'Bengaluru', 2.5, 600000, 750000, N'Selenium', N'Capgemini'),
(N'bbbbbbbb-0001-4000-8000-000000000010', N'cccccccc-0001-4000-8000-000000000010', N'Imran', N'Hussain', N'imran.hussain@example.com', N'9000000010', N'JOB-2026-004', N'Documents', N'Recruiter Upload', NULL, N'Male', N'Hyderabad', 3.5, 700000, 900000, N'Playwright, API', N'IBM'),
(N'bbbbbbbb-0001-4000-8000-000000000011', N'cccccccc-0001-4000-8000-000000000011', N'Divya', N'Rao', N'divya.rao.ats@example.com', N'9000000011', N'JOB-2026-005', N'L1 Interview', N'Recruiter Upload', NULL, N'Female', N'Chennai', 5.0, 1300000, 1600000, N'Azure DevOps, K8s', N'Microsoft'),
(N'bbbbbbbb-0001-4000-8000-000000000012', N'cccccccc-0001-4000-8000-000000000012', N'Suresh', N'Pillai', N'suresh.pillai@example.com', N'9000000012', N'JOB-2026-006', N'Offer', N'Employee Referral', N'ABS-001', N'Male', N'Mumbai', 9.0, 2200000, 2600000, N'Product strategy', N'Amazon'),
(N'bbbbbbbb-0001-4000-8000-000000000013', N'cccccccc-0001-4000-8000-000000000013', N'Anitha', N'Joseph', N'anitha.joseph@example.com', N'9000000013', N'JOB-2026-007', N'Screening', N'Career Page', NULL, N'Female', N'Kochi', 4.0, 850000, 1050000, N'BRD, process maps', N'Deloitte'),
(N'bbbbbbbb-0001-4000-8000-000000000014', N'cccccccc-0001-4000-8000-000000000014', N'Farah', N'Ali', N'farah.ali.ats@example.com', N'9000000014', N'JOB-2026-008', N'L2 Interview', N'Recruiter Upload', NULL, N'Female', N'Dubai', 6.0, 1500000, 1800000, N'HRBP, ER', N'Emirates'),
(N'bbbbbbbb-0001-4000-8000-000000000015', N'cccccccc-0001-4000-8000-000000000015', N'Nikhil', N'Joshi', N'nikhil.joshi@example.com', N'9000000015', N'JOB-2026-009', N'Applied', N'Career Page', NULL, N'Male', N'Pune', 3.0, 650000, 800000, N'Sourcing, LinkedIn', N'Randstad'),
(N'bbbbbbbb-0001-4000-8000-000000000016', N'cccccccc-0001-4000-8000-000000000016', N'Lakshmi', N'Iyer', N'lakshmi.iyer.ats@example.com', N'9000000016', N'JOB-2026-010', N'On Hold', N'Recruiter Upload', NULL, N'Female', N'Bengaluru', 4.0, 1000000, 1250000, N'Figma, research', N'Flipkart'),
(N'bbbbbbbb-0001-4000-8000-000000000017', N'cccccccc-0001-4000-8000-000000000017', N'Omar', N'Siddiqui', N'omar.siddiqui@example.com', N'9000000017', N'JOB-2026-011', N'Rejected', N'Career Page', NULL, N'Male', N'Hyderabad', 2.0, 550000, 700000, N'SQL, Excel', N'Mu Sigma'),
(N'bbbbbbbb-0001-4000-8000-000000000018', N'cccccccc-0001-4000-8000-000000000018', N'Geetha', N'Menon', N'geetha.menon@example.com', N'9000000018', N'JOB-2026-012', N'Hired', N'Recruiter Upload', NULL, N'Female', N'Chennai', 10.0, 2500000, 2800000, N'MIS, budgeting', N'EY'),
(N'bbbbbbbb-0001-4000-8000-000000000019', N'cccccccc-0001-4000-8000-000000000019', N'Hari', N'Krishnan', N'hari.krishnan@example.com', N'9000000019', N'JOB-2026-013', N'L1 Interview', N'Employee Referral', N'ABS-001', N'Male', N'Singapore', 11.0, 3200000, 3800000, N'Cloud, solution design', N'Google'),
(N'bbbbbbbb-0001-4000-8000-000000000020', N'cccccccc-0001-4000-8000-000000000020', N'Pooja', N'Reddy', N'pooja.reddy.ats@example.com', N'9000000020', N'JOB-2026-014', N'Applied', N'Career Page', NULL, N'Female', N'Hyderabad', 1.5, 450000, 600000, N'Java, Spring', N'Fresh graduate'),
(N'bbbbbbbb-0001-4000-8000-000000000021', N'cccccccc-0001-4000-8000-000000000021', N'Aditya', N'Bose', N'aditya.bose.ats@example.com', N'9000000021', N'JOB-2026-014', N'Screening', N'Recruiter Upload', NULL, N'Male', N'Kolkata', 2.0, 500000, 650000, N'Python, Django', N'Startup'),
(N'bbbbbbbb-0001-4000-8000-000000000022', N'cccccccc-0001-4000-8000-000000000022', N'Ritu', N'Malhotra', N'ritu.malhotra@example.com', N'9000000022', N'JOB-2026-002', N'Rejected', N'Career Page', NULL, N'Female', N'Delhi', 3.0, 750000, 950000, N'Angular, RxJS', N'HCL'),
(N'bbbbbbbb-0001-4000-8000-000000000023', N'cccccccc-0001-4000-8000-000000000023', N'Sanjay', N'Gupta', N'sanjay.gupta.ats@example.com', N'9000000023', N'JOB-2026-003', N'Offer', N'Recruiter Upload', NULL, N'Male', N'Noida', 6.0, 1400000, 1700000, N'.NET, messaging', N'Oracle'),
(N'bbbbbbbb-0001-4000-8000-000000000024', N'cccccccc-0001-4000-8000-000000000024', N'Kavya', N'Nair', N'kavya.nair.ats@example.com', N'9000000024', N'JOB-2026-004', N'HR Interview', N'Employee Referral', N'ABS-030', N'Female', N'Chennai', 4.0, 850000, 1050000, N'Automation, CI', N'Thoughtworks');

INSERT INTO rec.Candidate
    (PublicId, CompanyId, FirstName, LastName, Email, Phone, ExperienceYears, CurrentEmployer, ExpectedSalary, Source, Status, Notes, CreatedDate, IsDeleted)
SELECT a.CandPublicId, @CompanyId, a.FirstName, a.LastName, a.Email, a.Phone,
       a.ExpYears, a.Employer, a.ExpectedCtc, a.Source,
       CASE WHEN a.Stage = N'Hired' THEN N'Hired' ELSE N'Active' END,
       N'ATS demo candidate', DATEADD(day, -20, @Now), 0
FROM #AtsApps a
WHERE NOT EXISTS (SELECT 1 FROM rec.Candidate c WHERE c.PublicId = a.CandPublicId);

INSERT INTO rec.JobApplication
    (PublicId, CompanyId, CandidateId, JobRequisitionId, Stage, Source, ReferringEmployeeCode, Gender, Location,
     ExperienceYears, ExperienceMonths, CurrentCtc, ExpectedCtc, Skills, Remarks, CreatedDate, IsDeleted)
SELECT a.AppPublicId, @CompanyId, c.Id, j.Id, a.Stage, a.Source, a.Referral, a.Gender, a.Location,
       a.ExpYears, CAST(ROUND((a.ExpYears % 1) * 12, 0) AS int), a.CurrentCtc, a.ExpectedCtc, a.Skills,
       N'Demo pipeline stage: ' + a.Stage, DATEADD(day, -18, @Now), 0
FROM #AtsApps a
JOIN rec.Candidate c ON c.PublicId = a.CandPublicId
JOIN rec.JobRequisition j ON j.CompanyId = @CompanyId AND j.JobCode = a.JobCode AND j.IsDeleted = 0
WHERE NOT EXISTS (SELECT 1 FROM rec.JobApplication x WHERE x.PublicId = a.AppPublicId);

INSERT INTO rec.ApplicationStageHistory
    (PublicId, CompanyId, JobApplicationId, FromStage, ToStage, Reason, CreatedDate, IsDeleted)
SELECT NEWID(), ja.CompanyId, ja.Id, NULL, N'Applied', N'Created', ja.CreatedDate, 0
FROM rec.JobApplication ja
WHERE ja.CompanyId = @CompanyId
  AND ja.PublicId IN (SELECT AppPublicId FROM #AtsApps)
  AND NOT EXISTS (
        SELECT 1 FROM rec.ApplicationStageHistory h
        WHERE h.JobApplicationId = ja.Id AND h.ToStage = N'Applied' AND h.Reason = N'Created'
      );

INSERT INTO rec.ApplicationStageHistory
    (PublicId, CompanyId, JobApplicationId, FromStage, ToStage, Reason, CreatedDate, IsDeleted)
SELECT NEWID(), ja.CompanyId, ja.Id, N'Applied', ja.Stage,
       CASE WHEN ja.Stage = N'Rejected' THEN N'Not a fit for role'
            WHEN ja.Stage = N'On Hold' THEN N'Position temporarily paused'
            ELSE N'Advanced in pipeline' END,
       DATEADD(day, 2, ja.CreatedDate), 0
FROM rec.JobApplication ja
WHERE ja.CompanyId = @CompanyId
  AND ja.Stage <> N'Applied'
  AND ja.PublicId IN (SELECT AppPublicId FROM #AtsApps)
  AND NOT EXISTS (
        SELECT 1 FROM rec.ApplicationStageHistory h
        WHERE h.JobApplicationId = ja.Id AND h.FromStage = N'Applied' AND h.ToStage = ja.Stage
      );
SELECT
    (SELECT COUNT(*) FROM org.Designation WHERE CompanyId=@CompanyId AND IsDeleted=0) AS Designations,
    (SELECT COUNT(*) FROM org.Department WHERE CompanyId=@CompanyId AND IsDeleted=0) AS Departments,
    (SELECT COUNT(*) FROM rec.JobRequisition WHERE CompanyId=@CompanyId AND IsDeleted=0) AS Jobs,
    (SELECT COUNT(*) FROM rec.JobApplication WHERE CompanyId=@CompanyId AND IsDeleted=0) AS Applications;
GO
