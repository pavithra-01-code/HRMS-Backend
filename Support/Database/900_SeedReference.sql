SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Reference data only. NO users, NO passwords and NO credentials are seeded (the reference project's Schema.sql seeds a real admin hash - do not copy that).
-- The first administrator is created by the API bootstrap command using a one-time password read from configuration.

-- 1. Global permission catalogue: <Module>.<Action>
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

-- 2. Per-company defaults. Call once after a company row exists:  EXEC [plt].[uspSeedCompanyDefaults] @CompanyId = 1;
CREATE OR ALTER PROCEDURE [plt].[uspSeedCompanyDefaults]
    @CompanyId bigint
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM [org].[Company] WHERE [Id] = @CompanyId)
        THROW 50001, 'Company does not exist.', 1;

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
                 (N'Employee', N'Self service', 9)) r(Name, Description, Ord)
    WHERE NOT EXISTS (SELECT 1 FROM [sec].[Role] x WHERE x.[CompanyId] = @CompanyId AND x.[NormalizedName] = UPPER(r.Name) AND x.[IsDeleted] = 0);

    INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
    SELECT @CompanyId, r.[Id], p.[Id]
    FROM   [sec].[Role] r
    CROSS JOIN [sec].[Permission] p
    WHERE  r.[CompanyId] = @CompanyId AND r.[NormalizedName] = N'SUPER ADMIN' AND r.[IsDeleted] = 0
      AND  NOT EXISTS (SELECT 1 FROM [sec].[RolePermission] rp WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);

    /* Platform dropdown masters — Lookup Categories + Values (Wave 1–3). */
    INSERT INTO [plt].[LookupCategory] ([CompanyId], [Code], [Name], [Description])
    SELECT @CompanyId, c.Code, c.Name, c.Description
    FROM (VALUES
        (N'GENDER', N'Gender', N'Employee / candidate gender'),
        (N'MARITAL_STATUS', N'Marital status', N'Marital status'),
        (N'BLOOD_GROUP', N'Blood group', N'Medical blood group'),
        (N'EMPLOYMENT_TYPE', N'Employment type', N'Full-time, contract, etc.'),
        (N'EMPLOYMENT_STATUS', N'Employment status', N'Directory employment status'),
        (N'RELATIONSHIP', N'Relationship', N'Family / emergency contact relationship'),
        (N'WORK_MODE', N'Work mode', N'Onsite / remote / hybrid'),
        (N'COUNTRY', N'Country', N'Country of residence / work'),
        (N'QUALIFICATION_LEVEL', N'Qualification level', N'Education qualification level'),
        (N'SKILL_LEVEL', N'Skill level', N'Skill proficiency'),
        (N'BANK_ACCOUNT_TYPE', N'Bank account type', N'Salary bank account type'),
        (N'REFERENCE_TYPE', N'Reference type', N'Professional / personal reference'),
        (N'SEPARATION_TYPE', N'Separation type', N'Exit / offboarding separation type'),
        (N'EXIT_REASON', N'Exit reason', N'Reason for separation'),
        (N'ASSET_CONDITION', N'Asset condition', N'Asset / handover condition'),
        (N'LEAVE_ADJUSTMENT_REASON', N'Leave adjustment reason', N'Manual leave balance adjustment'),
        (N'HOLD_SALARY_REASON', N'Hold salary reason', N'Payroll hold reason'),
        (N'CANDIDATE_SOURCE', N'Candidate source', N'Recruitment candidate source'),
        (N'REJECTION_REASON', N'Rejection reason', N'Candidate / offer rejection reason'),
        (N'DOCUMENT_CATEGORY', N'Document category', N'HR document category'),
        (N'ANNOUNCEMENT_CATEGORY', N'Announcement category', N'Company announcement category'),
        (N'POLICY_CATEGORY', N'Policy category', N'Company policy category'),
        (N'TICKET_CATEGORY', N'Ticket category', N'Helpdesk ticket category'),
        (N'TICKET_PRIORITY', N'Ticket priority', N'Helpdesk priority'),
        (N'ASSET_FOLLOWUP_REASON', N'Asset follow-up reason', N'Asset fulfilment follow-up'),
        (N'INDUSTRY', N'Industry', N'Company industry'),
        (N'COMPANY_SIZE', N'Company size', N'Organisation headcount band'),
        (N'ENTITY_TYPE', N'Entity type', N'Legal entity type'),
        (N'WORK_WEEK_PATTERN', N'Work week pattern', N'Working days pattern'),
        (N'WEEKLY_OFF_PATTERN', N'Weekly off pattern', N'Weekly off configuration'),
        (N'BANK_FILE_FORMAT', N'Bank file format', N'Salary bank file format'),
        (N'COURSE_CATEGORY', N'Course category', N'Learning course category'),
        (N'COURSE_FORMAT', N'Course format', N'Learning delivery format'),
        (N'SURVEY_TYPE', N'Survey type', N'Engagement survey type'),
        (N'PERFORMANCE_RATING', N'Performance rating', N'Performance rating scale'),
        (N'CURRENCY', N'Currency', N'Payroll / org currency'),
        (N'INDIAN_STATE', N'Indian state', N'State / UT for addresses and statutory'),
        (N'TIMEZONE', N'Time zone', N'Location / system time zone'),
        (N'HOLIDAY_TYPE', N'Holiday type', N'Holiday calendar type'),
        (N'ATTENDANCE_REG_REASON', N'Attendance regularization reason', N'Missing punch / regularization reason'),
        (N'ON_DUTY_TYPE', N'On-duty type', N'On-duty request type'),
        (N'HOURLY_PERMISSION_TYPE', N'Hourly permission type', N'Hourly permission request type'),
        (N'DAY_PORTION', N'Day portion', N'Full day / first half / second half'),
        (N'ASSET_LICENSE_TYPE', N'Asset license type', N'Software license type'),
        (N'DEPRECIATION_METHOD', N'Depreciation method', N'Asset depreciation method'),
        (N'ASSET_REQUEST_SOURCE', N'Asset request source', N'Who raised the asset request'),
        (N'PAYMENT_MODE', N'Payment mode', N'F&F / settlement payment mode'),
        (N'DOCUMENT_PROOF_TYPE', N'Document proof type', N'Employee document proof type'),
        (N'CERTIFICATION_STATUS', N'Certification status', N'Training / certification status'),
        (N'PRIVACY_REJECT_REASON', N'Privacy reject reason', N'DSR rejection reason'),
        (N'TAX_REGIME', N'Tax regime', N'Income-tax regime'),
        (N'MOVEMENT_TYPE', N'Movement type', N'Promotion / transfer / role change'),
        (N'PERFORMANCE_CYCLE_TYPE', N'Performance cycle type', N'Review cycle type'),
        (N'PF_MODE', N'PF contribution mode', N'PF on capped wages or actual'),
        (N'LWF_FREQUENCY', N'LWF frequency', N'Labour welfare fund frequency'),
        (N'PAY_DAY_RULE', N'Pay day rule', N'Pay schedule day rule'),
        (N'PAYSLIP_PASSWORD', N'Payslip password format', N'Payslip PDF password scheme'),
        (N'LEAVE_ACCRUAL', N'Leave accrual method', N'Leave type accrual frequency'),
        (N'UI_LANGUAGE', N'UI language', N'Application language'),
        (N'WEEK_START', N'Week start day', N'Calendar week start'),
        (N'INDUCTION_CATEGORY', N'Induction category', N'Induction checklist category'),
        (N'INDUCTION_TASK_TYPE', N'Induction task type', N'Induction checklist task type')
    ) c(Code, Name, Description)
    WHERE NOT EXISTS (SELECT 1 FROM [plt].[LookupCategory] x WHERE x.[CompanyId] = @CompanyId AND x.[Code] = c.Code AND x.[IsDeleted] = 0);

    INSERT INTO [plt].[LookupValue] ([CompanyId], [LookupCategoryId], [Code], [Name], [DisplayOrder])
    SELECT @CompanyId, cat.[Id], v.Code, v.Name, v.Ord
    FROM (VALUES
        /* Wave 1 — people profile */
        (N'GENDER', N'MALE', N'Male', 1), (N'GENDER', N'FEMALE', N'Female', 2), (N'GENDER', N'OTHER', N'Other', 3),
                 (N'MARITAL_STATUS', N'SINGLE', N'Single', 1), (N'MARITAL_STATUS', N'MARRIED', N'Married', 2),
                 (N'MARITAL_STATUS', N'DIVORCED', N'Divorced', 3), (N'MARITAL_STATUS', N'WIDOWED', N'Widowed', 4),
                 (N'BLOOD_GROUP', N'A+', N'A+', 1), (N'BLOOD_GROUP', N'A-', N'A-', 2), (N'BLOOD_GROUP', N'B+', N'B+', 3),
                 (N'BLOOD_GROUP', N'B-', N'B-', 4), (N'BLOOD_GROUP', N'AB+', N'AB+', 5), (N'BLOOD_GROUP', N'AB-', N'AB-', 6),
                 (N'BLOOD_GROUP', N'O+', N'O+', 7), (N'BLOOD_GROUP', N'O-', N'O-', 8),
        (N'EMPLOYMENT_TYPE', N'FULL_TIME', N'Full-time', 1), (N'EMPLOYMENT_TYPE', N'PART_TIME', N'Part-time', 2),
                 (N'EMPLOYMENT_TYPE', N'CONTRACT', N'Contract', 3), (N'EMPLOYMENT_TYPE', N'INTERN', N'Intern', 4),
        (N'EMPLOYMENT_TYPE', N'FREELANCE', N'Freelance', 5),
        (N'EMPLOYMENT_STATUS', N'ACTIVE', N'Active', 1), (N'EMPLOYMENT_STATUS', N'PROBATION', N'Probation', 2),
        (N'EMPLOYMENT_STATUS', N'ON_LEAVE', N'On leave', 3), (N'EMPLOYMENT_STATUS', N'ON_NOTICE', N'On notice', 4),
        (N'EMPLOYMENT_STATUS', N'INACTIVE', N'Inactive', 5), (N'EMPLOYMENT_STATUS', N'EXITED', N'Exited', 6),
        (N'RELATIONSHIP', N'FATHER', N'Father', 1), (N'RELATIONSHIP', N'MOTHER', N'Mother', 2),
        (N'RELATIONSHIP', N'SPOUSE', N'Spouse', 3), (N'RELATIONSHIP', N'SIBLING', N'Sibling', 4),
        (N'RELATIONSHIP', N'CHILD', N'Child', 5), (N'RELATIONSHIP', N'FRIEND', N'Friend', 6),
        (N'RELATIONSHIP', N'GUARDIAN', N'Guardian', 7), (N'RELATIONSHIP', N'OTHER', N'Other', 8),
        (N'WORK_MODE', N'ONSITE', N'Onsite', 1), (N'WORK_MODE', N'REMOTE', N'Remote', 2), (N'WORK_MODE', N'HYBRID', N'Hybrid', 3),
        (N'COUNTRY', N'IN', N'India', 1), (N'COUNTRY', N'LK', N'Sri Lanka', 2),
        (N'COUNTRY', N'MU', N'Mauritius', 3), (N'COUNTRY', N'AE', N'Dubai / UAE', 4),
        (N'QUALIFICATION_LEVEL', N'SSLC', N'SSLC', 1), (N'QUALIFICATION_LEVEL', N'HSC', N'HSC', 2),
        (N'QUALIFICATION_LEVEL', N'UG', N'Undergraduate', 3), (N'QUALIFICATION_LEVEL', N'PG', N'Postgraduate', 4),
        (N'SKILL_LEVEL', N'BEGINNER', N'Beginner', 1), (N'SKILL_LEVEL', N'INTERMEDIATE', N'Intermediate', 2),
        (N'SKILL_LEVEL', N'ADVANCED', N'Advanced', 3), (N'SKILL_LEVEL', N'EXPERT', N'Expert', 4),
        (N'BANK_ACCOUNT_TYPE', N'SAVINGS', N'Savings', 1), (N'BANK_ACCOUNT_TYPE', N'CURRENT', N'Current', 2),
        (N'BANK_ACCOUNT_TYPE', N'SALARY', N'Salary', 3),
        (N'REFERENCE_TYPE', N'PROFESSIONAL', N'Professional', 1), (N'REFERENCE_TYPE', N'PERSONAL', N'Personal', 2),
        /* Wave 2 — ops */
        (N'SEPARATION_TYPE', N'RESIGNATION', N'Resignation', 1), (N'SEPARATION_TYPE', N'TERMINATION', N'Termination', 2),
        (N'SEPARATION_TYPE', N'END_OF_CONTRACT', N'End of contract', 3), (N'SEPARATION_TYPE', N'RETIREMENT', N'Retirement', 4),
        (N'SEPARATION_TYPE', N'ABSCONDING', N'Absconding', 5), (N'SEPARATION_TYPE', N'MUTUAL_SEPARATION', N'Mutual separation', 6),
        (N'SEPARATION_TYPE', N'DEATH_IN_SERVICE', N'Death in service', 7),
        (N'EXIT_REASON', N'BETTER_GROWTH', N'Better growth / opportunity', 1),
        (N'EXIT_REASON', N'HIGHER_COMPENSATION', N'Higher compensation', 2),
        (N'EXIT_REASON', N'RELOCATION', N'Relocation', 3), (N'EXIT_REASON', N'PERSONAL', N'Personal reasons', 4),
        (N'EXIT_REASON', N'HEALTH', N'Health', 5), (N'EXIT_REASON', N'HIGHER_EDUCATION', N'Higher education', 6),
        (N'EXIT_REASON', N'CAREER_CHANGE', N'Career change', 7), (N'EXIT_REASON', N'WORK_ENVIRONMENT', N'Work environment', 8),
        (N'EXIT_REASON', N'MANAGER_ISSUES', N'Manager / leadership issues', 9), (N'EXIT_REASON', N'OTHER', N'Other', 10),
        (N'ASSET_CONDITION', N'NEW', N'New', 1), (N'ASSET_CONDITION', N'EXCELLENT', N'Excellent', 2),
        (N'ASSET_CONDITION', N'GOOD', N'Good', 3), (N'ASSET_CONDITION', N'FAIR', N'Fair', 4),
        (N'ASSET_CONDITION', N'DAMAGED', N'Damaged', 5), (N'ASSET_CONDITION', N'MISSING', N'Missing', 6),
        (N'ASSET_CONDITION', N'NOT_ASSIGNED', N'Not assigned', 7),
        (N'LEAVE_ADJUSTMENT_REASON', N'COMP_OFF', N'Comp-off credit', 1),
        (N'LEAVE_ADJUSTMENT_REASON', N'JOINING_BONUS', N'Joining bonus leave', 2),
        (N'LEAVE_ADJUSTMENT_REASON', N'CORRECTION', N'Balance correction', 3),
        (N'LEAVE_ADJUSTMENT_REASON', N'ENCASHMENT', N'Encashment adjustment', 4),
        (N'LEAVE_ADJUSTMENT_REASON', N'OTHER', N'Other', 5),
        (N'HOLD_SALARY_REASON', N'EXIT_CLEARANCE', N'Exit clearance pending', 1),
        (N'HOLD_SALARY_REASON', N'COMPLIANCE', N'Compliance hold', 2),
        (N'HOLD_SALARY_REASON', N'DISCIPLINARY', N'Disciplinary', 3),
        (N'HOLD_SALARY_REASON', N'EMPLOYEE_REQUEST', N'Requested by employee', 4),
        (N'HOLD_SALARY_REASON', N'OTHER', N'Other', 5),
        (N'CANDIDATE_SOURCE', N'LINKEDIN', N'LinkedIn', 1), (N'CANDIDATE_SOURCE', N'NAUKRI', N'Naukri', 2),
        (N'CANDIDATE_SOURCE', N'REFERRAL', N'Employee referral', 3), (N'CANDIDATE_SOURCE', N'CAREERS_PAGE', N'Careers page', 4),
        (N'CANDIDATE_SOURCE', N'AGENCY', N'Agency', 5), (N'CANDIDATE_SOURCE', N'CAMPUS', N'Campus', 6),
        (N'CANDIDATE_SOURCE', N'OTHER', N'Other', 7),
        (N'REJECTION_REASON', N'SKILLS_MISMATCH', N'Skills do not match', 1),
        (N'REJECTION_REASON', N'EXPERIENCE', N'Insufficient experience', 2),
        (N'REJECTION_REASON', N'COMPENSATION', N'Compensation expectations', 3),
        (N'REJECTION_REASON', N'CULTURE_FIT', N'Culture fit', 4),
        (N'REJECTION_REASON', N'POSITION_FILLED', N'Position filled', 5),
        (N'REJECTION_REASON', N'CANDIDATE_WITHDREW', N'Candidate withdrew', 6),
        (N'REJECTION_REASON', N'OTHER', N'Other', 7),
        (N'DOCUMENT_CATEGORY', N'POLICY', N'Policy', 1), (N'DOCUMENT_CATEGORY', N'CONTRACT', N'Contract', 2),
        (N'DOCUMENT_CATEGORY', N'ID_PROOF', N'ID proof', 3), (N'DOCUMENT_CATEGORY', N'PAYROLL', N'Payroll', 4),
        (N'DOCUMENT_CATEGORY', N'COMPLIANCE', N'Compliance', 5), (N'DOCUMENT_CATEGORY', N'OTHER', N'Other', 6),
        (N'ANNOUNCEMENT_CATEGORY', N'COMPANY', N'Company', 1), (N'ANNOUNCEMENT_CATEGORY', N'HR', N'HR', 2),
        (N'ANNOUNCEMENT_CATEGORY', N'IT', N'IT', 3), (N'ANNOUNCEMENT_CATEGORY', N'EVENTS', N'Events', 4),
        (N'ANNOUNCEMENT_CATEGORY', N'GENERAL', N'General', 5),
        (N'POLICY_CATEGORY', N'CONDUCT', N'Code of conduct', 1), (N'POLICY_CATEGORY', N'LEAVE', N'Leave', 2),
        (N'POLICY_CATEGORY', N'ATTENDANCE', N'Attendance', 3), (N'POLICY_CATEGORY', N'SECURITY', N'Security', 4),
        (N'POLICY_CATEGORY', N'COMPLIANCE', N'Compliance', 5),
        (N'TICKET_CATEGORY', N'PAYROLL', N'Payroll', 1), (N'TICKET_CATEGORY', N'HR', N'HR', 2),
        (N'TICKET_CATEGORY', N'IT_ACCESS', N'IT access', 3), (N'TICKET_CATEGORY', N'FACILITIES', N'Facilities', 4),
        (N'TICKET_CATEGORY', N'OTHER', N'Other', 5),
        (N'TICKET_PRIORITY', N'URGENT', N'Urgent', 1), (N'TICKET_PRIORITY', N'HIGH', N'High', 2),
        (N'TICKET_PRIORITY', N'MEDIUM', N'Medium', 3), (N'TICKET_PRIORITY', N'LOW', N'Low', 4),
        (N'ASSET_FOLLOWUP_REASON', N'ON_ORDER', N'On order / PO raised', 1),
        (N'ASSET_FOLLOWUP_REASON', N'VENDOR_DELAY', N'Vendor delay', 2),
        (N'ASSET_FOLLOWUP_REASON', N'BUDGET_HOLD', N'Budget hold', 3),
        (N'ASSET_FOLLOWUP_REASON', N'OTHER', N'Other', 4),
        /* Wave 3 — org / learning */
        (N'INDUSTRY', N'IT_SERVICES', N'IT services', 1), (N'INDUSTRY', N'PRODUCT', N'Product / SaaS', 2),
        (N'INDUSTRY', N'BFSI', N'BFSI', 3), (N'INDUSTRY', N'MANUFACTURING', N'Manufacturing', 4),
        (N'INDUSTRY', N'CONSULTING', N'Consulting', 5), (N'INDUSTRY', N'OTHER', N'Other', 6),
        (N'COMPANY_SIZE', N'MICRO', N'1–10', 1), (N'COMPANY_SIZE', N'SMALL', N'11–50', 2),
        (N'COMPANY_SIZE', N'MEDIUM', N'51–250', 3), (N'COMPANY_SIZE', N'LARGE', N'251–1000', 4),
        (N'COMPANY_SIZE', N'ENTERPRISE', N'1000+', 5),
        (N'ENTITY_TYPE', N'PRIVATE_LIMITED', N'Private limited', 1), (N'ENTITY_TYPE', N'LLP', N'LLP', 2),
        (N'ENTITY_TYPE', N'FOREIGN_SUBSIDIARY', N'Foreign subsidiary', 3),
        (N'WORK_WEEK_PATTERN', N'FIVE_DAY', N'Five day', 1), (N'WORK_WEEK_PATTERN', N'ALT_SATURDAY', N'Alternate Saturday', 2),
        (N'WORK_WEEK_PATTERN', N'SIX_DAY', N'Six day', 3),
        (N'WEEKLY_OFF_PATTERN', N'SAT_SUN', N'Saturday–Sunday', 1), (N'WEEKLY_OFF_PATTERN', N'SUN_ONLY', N'Sunday only', 2),
        (N'WEEKLY_OFF_PATTERN', N'FRI_SAT', N'Friday–Saturday', 3), (N'WEEKLY_OFF_PATTERN', N'ROTATIONAL', N'Rotational', 4),
        (N'BANK_FILE_FORMAT', N'HDFC_ENET', N'HDFC eNet', 1), (N'BANK_FILE_FORMAT', N'ICICI', N'ICICI', 2),
        (N'BANK_FILE_FORMAT', N'SBI', N'SBI', 3), (N'BANK_FILE_FORMAT', N'NEFT_GENERIC', N'NEFT generic', 4),
        (N'COURSE_CATEGORY', N'COMPLIANCE', N'Compliance', 1), (N'COURSE_CATEGORY', N'TECHNICAL', N'Technical', 2),
        (N'COURSE_CATEGORY', N'SOFT_SKILLS', N'Soft skills', 3), (N'COURSE_CATEGORY', N'LEADERSHIP', N'Leadership', 4),
        (N'COURSE_FORMAT', N'SELF_PACED', N'Self-paced', 1), (N'COURSE_FORMAT', N'LIVE', N'Live', 2),
        (N'COURSE_FORMAT', N'BLENDED', N'Blended', 3),
        (N'SURVEY_TYPE', N'ENPS', N'eNPS', 1), (N'SURVEY_TYPE', N'PULSE', N'Pulse', 2),
        (N'SURVEY_TYPE', N'ENGAGEMENT', N'Engagement', 3),
        (N'PERFORMANCE_RATING', N'OUTSTANDING', N'Outstanding', 1), (N'PERFORMANCE_RATING', N'EXCEEDS', N'Exceeds expectations', 2),
        (N'PERFORMANCE_RATING', N'MEETS', N'Meets expectations', 3), (N'PERFORMANCE_RATING', N'NEEDS_IMPROVEMENT', N'Needs improvement', 4),
        (N'PERFORMANCE_RATING', N'BELOW', N'Below expectations', 5),
        /* Gap fills */
        (N'RELATIONSHIP', N'SON', N'Son', 9), (N'RELATIONSHIP', N'DAUGHTER', N'Daughter', 10),
        (N'ASSET_CONDITION', N'INCORRECT_ASSIGNMENT', N'Incorrect assignment', 8),
        (N'HOLD_SALARY_REASON', N'BANK_VERIFICATION', N'Bank details being verified', 6),
        (N'DOCUMENT_CATEGORY', N'LETTER', N'Letter', 7), (N'DOCUMENT_CATEGORY', N'IDENTITY', N'Identity', 8),
        (N'ANNOUNCEMENT_CATEGORY', N'POLICY_UPDATE', N'Policy update', 6),
        (N'ANNOUNCEMENT_CATEGORY', N'CELEBRATION', N'Celebration', 7), (N'ANNOUNCEMENT_CATEGORY', N'WELLNESS', N'Wellness', 8),
        (N'POLICY_CATEGORY', N'BENEFITS', N'Benefits', 6), (N'POLICY_CATEGORY', N'WORKPLACE', N'Workplace', 7),
        (N'TICKET_CATEGORY', N'LEAVE', N'Leave', 6), (N'TICKET_CATEGORY', N'BENEFITS', N'Benefits', 7),
        (N'TICKET_CATEGORY', N'LETTERS', N'Letters', 8), (N'TICKET_CATEGORY', N'POLICY', N'Policy', 9),
        (N'ASSET_FOLLOWUP_REASON', N'WAITING_RETURN', N'Waiting employee return', 5),
        (N'INDUSTRY', N'HEALTHCARE', N'Healthcare', 7), (N'INDUSTRY', N'RETAIL', N'Retail', 8),
        (N'INDUSTRY', N'EDUCATION', N'Education', 9), (N'INDUSTRY', N'SAAS', N'SaaS', 10),
        (N'WEEKLY_OFF_PATTERN', N'SECOND_FOURTH_SAT', N'Sunday + 2nd & 4th Saturday', 5),
        (N'BANK_FILE_FORMAT', N'ICICI_CIB', N'ICICI Bank · CIB bulk payments', 5),
        (N'BANK_FILE_FORMAT', N'SBI_CMP', N'SBI · CMP (yono Business)', 6),
        (N'BANK_FILE_FORMAT', N'AXIS_CORPORATE', N'Axis Bank · Corporate connect', 7),
        (N'COURSE_CATEGORY', N'ONBOARDING', N'Onboarding', 5),
        (N'PERFORMANCE_RATING', N'PARTIAL', N'Partially meets expectations', 6),
        /* Wave 4 */
        (N'CURRENCY', N'INR', N'INR', 1), (N'CURRENCY', N'USD', N'USD', 2), (N'CURRENCY', N'EUR', N'EUR', 3),
        (N'CURRENCY', N'GBP', N'GBP', 4), (N'CURRENCY', N'SGD', N'SGD', 5), (N'CURRENCY', N'AED', N'AED', 6),
        (N'CURRENCY', N'LKR', N'LKR', 7),
        (N'INDIAN_STATE', N'AP', N'Andhra Pradesh', 1), (N'INDIAN_STATE', N'AS', N'Assam', 2),
        (N'INDIAN_STATE', N'BR', N'Bihar', 3), (N'INDIAN_STATE', N'CG', N'Chhattisgarh', 4),
        (N'INDIAN_STATE', N'DL', N'Delhi', 5), (N'INDIAN_STATE', N'GA', N'Goa', 6),
        (N'INDIAN_STATE', N'GJ', N'Gujarat', 7), (N'INDIAN_STATE', N'HR', N'Haryana', 8),
        (N'INDIAN_STATE', N'JH', N'Jharkhand', 9), (N'INDIAN_STATE', N'KA', N'Karnataka', 10),
        (N'INDIAN_STATE', N'KL', N'Kerala', 11), (N'INDIAN_STATE', N'MP', N'Madhya Pradesh', 12),
        (N'INDIAN_STATE', N'MH', N'Maharashtra', 13), (N'INDIAN_STATE', N'OD', N'Odisha', 14),
        (N'INDIAN_STATE', N'PB', N'Punjab', 15), (N'INDIAN_STATE', N'RJ', N'Rajasthan', 16),
        (N'INDIAN_STATE', N'TN', N'Tamil Nadu', 17), (N'INDIAN_STATE', N'TS', N'Telangana', 18),
        (N'INDIAN_STATE', N'UP', N'Uttar Pradesh', 19), (N'INDIAN_STATE', N'UK', N'Uttarakhand', 20),
        (N'INDIAN_STATE', N'WB', N'West Bengal', 21),
        (N'TIMEZONE', N'ASIA_KOLKATA', N'India (IST)', 1), (N'TIMEZONE', N'ASIA_DUBAI', N'Dubai (GST)', 2),
        (N'TIMEZONE', N'ASIA_SINGAPORE', N'Singapore', 3), (N'TIMEZONE', N'EUROPE_LONDON', N'London', 4),
        (N'TIMEZONE', N'AMERICA_NEW_YORK', N'New York', 5), (N'TIMEZONE', N'AMERICA_LOS_ANGELES', N'Los Angeles', 6),
        (N'TIMEZONE', N'UTC', N'UTC', 7),
        (N'HOLIDAY_TYPE', N'PUBLIC', N'Public', 1), (N'HOLIDAY_TYPE', N'RESTRICTED', N'Restricted / optional', 2),
        (N'HOLIDAY_TYPE', N'COMPANY', N'Company', 3),
        (N'ATTENDANCE_REG_REASON', N'FORGOT_CHECKIN', N'Forgot to check-in', 1),
        (N'ATTENDANCE_REG_REASON', N'FORGOT_CHECKOUT', N'Forgot to check-out', 2),
        (N'ATTENDANCE_REG_REASON', N'SPECIAL_PERMISSION', N'Special permission', 3),
        (N'ON_DUTY_TYPE', N'OTHER_OFFICE', N'Visiting other office', 1),
        (N'ON_DUTY_TYPE', N'CLIENT_VISIT', N'Client visit', 2),
        (N'ON_DUTY_TYPE', N'TRAINING', N'Training / event', 3), (N'ON_DUTY_TYPE', N'OTHER', N'Other', 4),
        (N'HOURLY_PERMISSION_TYPE', N'PERMISSION', N'Permission', 1),
        (N'HOURLY_PERMISSION_TYPE', N'PERSONAL', N'Personal work', 2),
        (N'HOURLY_PERMISSION_TYPE', N'OFFICIAL', N'Official work', 3),
        (N'DAY_PORTION', N'FULL_DAY', N'Full day', 1), (N'DAY_PORTION', N'FIRST_HALF', N'First half', 2),
        (N'DAY_PORTION', N'SECOND_HALF', N'Second half', 3),
        (N'ASSET_LICENSE_TYPE', N'PERPETUAL', N'Perpetual', 1), (N'ASSET_LICENSE_TYPE', N'SUBSCRIPTION', N'Subscription', 2),
        (N'ASSET_LICENSE_TYPE', N'NAMED_USER', N'Named user', 3), (N'ASSET_LICENSE_TYPE', N'OEM', N'OEM', 4),
        (N'DEPRECIATION_METHOD', N'STRAIGHT_LINE', N'Straight line', 1),
        (N'DEPRECIATION_METHOD', N'WDV', N'WDV', 2), (N'DEPRECIATION_METHOD', N'NONE', N'None', 3),
        (N'ASSET_REQUEST_SOURCE', N'SELF', N'Self', 1), (N'ASSET_REQUEST_SOURCE', N'HR_ONBOARDING', N'HR onboarding', 2),
        (N'ASSET_REQUEST_SOURCE', N'MANAGER', N'Manager', 3),
        (N'PAYMENT_MODE', N'BANK_TRANSFER', N'Bank transfer', 1), (N'PAYMENT_MODE', N'NEFT', N'NEFT', 2),
        (N'PAYMENT_MODE', N'RTGS', N'RTGS', 3), (N'PAYMENT_MODE', N'IMPS', N'IMPS', 4),
        (N'PAYMENT_MODE', N'CHEQUE', N'Cheque', 5), (N'PAYMENT_MODE', N'OTHER', N'Other', 6),
        (N'DOCUMENT_PROOF_TYPE', N'ID_PROOF', N'ID proof', 1), (N'DOCUMENT_PROOF_TYPE', N'ADDRESS_PROOF', N'Address proof', 2),
        (N'DOCUMENT_PROOF_TYPE', N'EDUCATION', N'Education', 3), (N'DOCUMENT_PROOF_TYPE', N'EXPERIENCE', N'Experience', 4),
        (N'DOCUMENT_PROOF_TYPE', N'OTHER', N'Other', 5),
        (N'CERTIFICATION_STATUS', N'ACTIVE', N'Active', 1), (N'CERTIFICATION_STATUS', N'EXPIRED', N'Expired', 2),
        (N'CERTIFICATION_STATUS', N'REVOKED', N'Revoked', 3),
        (N'PRIVACY_REJECT_REASON', N'IDENTITY_NOT_VERIFIED', N'Identity could not be verified', 1),
        (N'PRIVACY_REJECT_REASON', N'STATUTORY_RETENTION', N'Records must be kept by law', 2),
        (N'PRIVACY_REJECT_REASON', N'LEGAL_HOLD', N'Data is under legal hold', 3),
        (N'PRIVACY_REJECT_REASON', N'DUPLICATE', N'Duplicate of an earlier request', 4),
        (N'PRIVACY_REJECT_REASON', N'MANIFESTLY_UNFOUNDED', N'Manifestly unfounded or excessive', 5),
        (N'TAX_REGIME', N'NEW', N'New regime (115BAC)', 1), (N'TAX_REGIME', N'OLD', N'Old regime', 2),
        (N'MOVEMENT_TYPE', N'PROMOTION', N'Promotion', 1), (N'MOVEMENT_TYPE', N'TRANSFER', N'Transfer', 2),
        (N'MOVEMENT_TYPE', N'ROLE_CHANGE', N'Role change', 3),
        (N'PERFORMANCE_CYCLE_TYPE', N'ANNUAL', N'Annual', 1), (N'PERFORMANCE_CYCLE_TYPE', N'MID_YEAR', N'Mid-year', 2),
        (N'PERFORMANCE_CYCLE_TYPE', N'QUARTERLY', N'Quarterly', 3),
        (N'PF_MODE', N'CAPPED', N'On wages up to ceiling', 1), (N'PF_MODE', N'ACTUAL', N'On actual Basic', 2),
        (N'LWF_FREQUENCY', N'MONTHLY', N'Monthly', 1), (N'LWF_FREQUENCY', N'HALF_YEARLY', N'Half-yearly', 2),
        (N'LWF_FREQUENCY', N'YEARLY', N'Yearly', 3),
        (N'PAY_DAY_RULE', N'LAST_WORKING_DAY', N'Last working day', 1),
        (N'PAY_DAY_RULE', N'FIXED_DAY', N'Fixed day of month', 2),
        (N'PAY_DAY_RULE', N'FIRST_WORKING_DAY', N'First working day', 3),
        (N'PAYSLIP_PASSWORD', N'PAN', N'PAN', 1), (N'PAYSLIP_PASSWORD', N'DOB', N'Date of birth', 2),
        (N'PAYSLIP_PASSWORD', N'NAME_DOB', N'Name + DOB', 3), (N'PAYSLIP_PASSWORD', N'CODE_DOB', N'Employee code + DOB', 4),
        (N'PAYSLIP_PASSWORD', N'NONE', N'No password', 5),
        (N'LEAVE_ACCRUAL', N'MONTHLY', N'Monthly', 1), (N'LEAVE_ACCRUAL', N'QUARTERLY', N'Quarterly', 2),
        (N'LEAVE_ACCRUAL', N'YEARLY', N'Yearly', 3), (N'LEAVE_ACCRUAL', N'NONE', N'None', 4),
        (N'UI_LANGUAGE', N'EN_IN', N'English (India)', 1), (N'UI_LANGUAGE', N'EN_US', N'English (US)', 2),
        (N'UI_LANGUAGE', N'EN_GB', N'English (UK)', 3), (N'UI_LANGUAGE', N'HI_IN', N'Hindi', 4),
        (N'UI_LANGUAGE', N'KN_IN', N'Kannada', 5), (N'UI_LANGUAGE', N'TA_IN', N'Tamil', 6),
        (N'UI_LANGUAGE', N'MR_IN', N'Marathi', 7),
        (N'WEEK_START', N'MONDAY', N'Monday', 1), (N'WEEK_START', N'SUNDAY', N'Sunday', 2),
        (N'WEEK_START', N'SATURDAY', N'Saturday', 3),
        (N'INDUCTION_CATEGORY', N'HR', N'HR', 1), (N'INDUCTION_CATEGORY', N'IT', N'IT', 2),
        (N'INDUCTION_CATEGORY', N'ADMIN', N'Admin', 3), (N'INDUCTION_CATEGORY', N'DEPARTMENT', N'Department', 4),
        (N'INDUCTION_CATEGORY', N'TRAINING', N'Training', 5), (N'INDUCTION_CATEGORY', N'COMPLIANCE', N'Compliance', 6),
        (N'INDUCTION_CATEGORY', N'SURVEY', N'Survey', 7), (N'INDUCTION_CATEGORY', N'EMPLOYEE', N'Employee', 8),
        (N'INDUCTION_CATEGORY', N'FINANCE', N'Finance', 9), (N'INDUCTION_CATEGORY', N'PAYROLL', N'Payroll', 10),
        (N'INDUCTION_TASK_TYPE', N'MASTER_DATA', N'Master data', 1), (N'INDUCTION_TASK_TYPE', N'DOCUMENT', N'Document', 2),
        (N'INDUCTION_TASK_TYPE', N'ALLOCATION', N'Allocation', 3), (N'INDUCTION_TASK_TYPE', N'IDENTITY', N'Identity', 4),
        (N'INDUCTION_TASK_TYPE', N'ACCESS', N'Access', 5), (N'INDUCTION_TASK_TYPE', N'TRAINING', N'Training', 6),
        (N'INDUCTION_TASK_TYPE', N'COMPLIANCE', N'Compliance', 7), (N'INDUCTION_TASK_TYPE', N'ACTIVITY', N'Activity', 8),
        (N'INDUCTION_TASK_TYPE', N'REVIEW', N'Review', 9)
    ) v(Cat, Code, Name, Ord)
    JOIN [plt].[LookupCategory] cat ON cat.[CompanyId] = @CompanyId AND cat.[Code] = v.Cat AND cat.[IsDeleted] = 0
    WHERE NOT EXISTS (SELECT 1 FROM [plt].[LookupValue] x WHERE x.[LookupCategoryId] = cat.[Id] AND x.[Code] = v.Code AND x.[IsDeleted] = 0);

    INSERT INTO [ofb].[OffboardingNoticePolicy] ([CompanyId], [SeparationType], [NoticeDays], [RequiresManagerReview])
    SELECT @CompanyId, n.T, n.D, n.R
    FROM (VALUES (N'Resignation', 30, 1), (N'Termination', 0, 0), (N'Retirement', 90, 1), (N'EndOfContract', 0, 0)) n(T, D, R)
    WHERE NOT EXISTS (SELECT 1 FROM [ofb].[OffboardingNoticePolicy] x WHERE x.[CompanyId] = @CompanyId AND x.[SeparationType] = n.T AND x.[IsDeleted] = 0);

    INSERT INTO [att].[AttendanceReason] ([CompanyId], [Code], [Name], [DisplayOrder], [IsActive], [CreatedDate])
    SELECT @CompanyId, r.[Code], r.[Name], r.[Ord], 1, SYSUTCDATETIME()
    FROM (VALUES (N'FORGOT_CHECKIN', N'Forgot to check-in', 1),
                 (N'FORGOT_CHECKOUT', N'Forgot to check-out', 2),
                 (N'SPECIAL_PERMISSION', N'Special permission', 3)) r([Code], [Name], [Ord])
    WHERE NOT EXISTS (SELECT 1 FROM [att].[AttendanceReason] x WHERE x.[CompanyId] = @CompanyId AND x.[Code] = r.[Code] AND x.[IsDeleted] = 0);
END
GO
