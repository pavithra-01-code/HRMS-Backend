/*
  Wave 4 — remaining HRMS dropdown categories + gap values for existing categories.
  Idempotent. Run after 900_SeedReference.sql (updated procedure) OR standalone.
*/
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @CompanyId BIGINT;
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT [Id] FROM [org].[Company] WHERE [IsDeleted] = 0;
OPEN cur;
FETCH NEXT FROM cur INTO @CompanyId;
WHILE @@FETCH_STATUS = 0
BEGIN
    INSERT INTO [plt].[LookupCategory] ([CompanyId], [Code], [Name], [Description])
    SELECT @CompanyId, c.Code, c.Name, c.Description
    FROM (VALUES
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
        /* Gap fills on existing categories */
        (N'RELATIONSHIP', N'SON', N'Son', 9),
        (N'RELATIONSHIP', N'DAUGHTER', N'Daughter', 10),
        (N'ASSET_CONDITION', N'INCORRECT_ASSIGNMENT', N'Incorrect assignment', 8),
        (N'HOLD_SALARY_REASON', N'BANK_VERIFICATION', N'Bank details being verified', 6),
        (N'DOCUMENT_CATEGORY', N'LETTER', N'Letter', 7),
        (N'DOCUMENT_CATEGORY', N'IDENTITY', N'Identity', 8),
        (N'ANNOUNCEMENT_CATEGORY', N'POLICY_UPDATE', N'Policy update', 6),
        (N'ANNOUNCEMENT_CATEGORY', N'CELEBRATION', N'Celebration', 7),
        (N'ANNOUNCEMENT_CATEGORY', N'WELLNESS', N'Wellness', 8),
        (N'POLICY_CATEGORY', N'BENEFITS', N'Benefits', 6),
        (N'POLICY_CATEGORY', N'WORKPLACE', N'Workplace', 7),
        (N'TICKET_CATEGORY', N'LEAVE', N'Leave', 6),
        (N'TICKET_CATEGORY', N'BENEFITS', N'Benefits', 7),
        (N'TICKET_CATEGORY', N'LETTERS', N'Letters', 8),
        (N'TICKET_CATEGORY', N'POLICY', N'Policy', 9),
        (N'ASSET_FOLLOWUP_REASON', N'WAITING_RETURN', N'Waiting employee return', 5),
        (N'INDUSTRY', N'HEALTHCARE', N'Healthcare', 7),
        (N'INDUSTRY', N'RETAIL', N'Retail', 8),
        (N'INDUSTRY', N'EDUCATION', N'Education', 9),
        (N'INDUSTRY', N'SAAS', N'SaaS', 10),
        (N'WEEKLY_OFF_PATTERN', N'SECOND_FOURTH_SAT', N'Sunday + 2nd & 4th Saturday', 5),
        (N'BANK_FILE_FORMAT', N'ICICI_CIB', N'ICICI Bank · CIB bulk payments', 5),
        (N'BANK_FILE_FORMAT', N'SBI_CMP', N'SBI · CMP (yono Business)', 6),
        (N'BANK_FILE_FORMAT', N'AXIS_CORPORATE', N'Axis Bank · Corporate connect', 7),
        (N'COURSE_CATEGORY', N'ONBOARDING', N'Onboarding', 5),
        (N'PERFORMANCE_RATING', N'PARTIAL', N'Partially meets expectations', 6),
        /* Wave 4 — new categories */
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
        (N'ON_DUTY_TYPE', N'TRAINING', N'Training / event', 3),
        (N'ON_DUTY_TYPE', N'OTHER', N'Other', 4),
        (N'HOURLY_PERMISSION_TYPE', N'PERMISSION', N'Permission', 1),
        (N'HOURLY_PERMISSION_TYPE', N'PERSONAL', N'Personal work', 2),
        (N'HOURLY_PERMISSION_TYPE', N'OFFICIAL', N'Official work', 3),
        (N'DAY_PORTION', N'FULL_DAY', N'Full day', 1),
        (N'DAY_PORTION', N'FIRST_HALF', N'First half', 2),
        (N'DAY_PORTION', N'SECOND_HALF', N'Second half', 3),
        (N'ASSET_LICENSE_TYPE', N'PERPETUAL', N'Perpetual', 1),
        (N'ASSET_LICENSE_TYPE', N'SUBSCRIPTION', N'Subscription', 2),
        (N'ASSET_LICENSE_TYPE', N'NAMED_USER', N'Named user', 3),
        (N'ASSET_LICENSE_TYPE', N'OEM', N'OEM', 4),
        (N'DEPRECIATION_METHOD', N'STRAIGHT_LINE', N'Straight line', 1),
        (N'DEPRECIATION_METHOD', N'WDV', N'WDV', 2),
        (N'DEPRECIATION_METHOD', N'NONE', N'None', 3),
        (N'ASSET_REQUEST_SOURCE', N'SELF', N'Self', 1),
        (N'ASSET_REQUEST_SOURCE', N'HR_ONBOARDING', N'HR onboarding', 2),
        (N'ASSET_REQUEST_SOURCE', N'MANAGER', N'Manager', 3),
        (N'PAYMENT_MODE', N'BANK_TRANSFER', N'Bank transfer', 1),
        (N'PAYMENT_MODE', N'NEFT', N'NEFT', 2),
        (N'PAYMENT_MODE', N'RTGS', N'RTGS', 3),
        (N'PAYMENT_MODE', N'IMPS', N'IMPS', 4),
        (N'PAYMENT_MODE', N'CHEQUE', N'Cheque', 5),
        (N'PAYMENT_MODE', N'OTHER', N'Other', 6),
        (N'DOCUMENT_PROOF_TYPE', N'ID_PROOF', N'ID proof', 1),
        (N'DOCUMENT_PROOF_TYPE', N'ADDRESS_PROOF', N'Address proof', 2),
        (N'DOCUMENT_PROOF_TYPE', N'EDUCATION', N'Education', 3),
        (N'DOCUMENT_PROOF_TYPE', N'EXPERIENCE', N'Experience', 4),
        (N'DOCUMENT_PROOF_TYPE', N'OTHER', N'Other', 5),
        (N'CERTIFICATION_STATUS', N'ACTIVE', N'Active', 1),
        (N'CERTIFICATION_STATUS', N'EXPIRED', N'Expired', 2),
        (N'CERTIFICATION_STATUS', N'REVOKED', N'Revoked', 3),
        (N'PRIVACY_REJECT_REASON', N'IDENTITY_NOT_VERIFIED', N'Identity could not be verified', 1),
        (N'PRIVACY_REJECT_REASON', N'STATUTORY_RETENTION', N'Records must be kept by law', 2),
        (N'PRIVACY_REJECT_REASON', N'LEGAL_HOLD', N'Data is under legal hold', 3),
        (N'PRIVACY_REJECT_REASON', N'DUPLICATE', N'Duplicate of an earlier request', 4),
        (N'PRIVACY_REJECT_REASON', N'MANIFESTLY_UNFOUNDED', N'Manifestly unfounded or excessive', 5),
        (N'TAX_REGIME', N'NEW', N'New regime (115BAC)', 1),
        (N'TAX_REGIME', N'OLD', N'Old regime', 2),
        (N'MOVEMENT_TYPE', N'PROMOTION', N'Promotion', 1),
        (N'MOVEMENT_TYPE', N'TRANSFER', N'Transfer', 2),
        (N'MOVEMENT_TYPE', N'ROLE_CHANGE', N'Role change', 3),
        (N'PERFORMANCE_CYCLE_TYPE', N'ANNUAL', N'Annual', 1),
        (N'PERFORMANCE_CYCLE_TYPE', N'MID_YEAR', N'Mid-year', 2),
        (N'PERFORMANCE_CYCLE_TYPE', N'QUARTERLY', N'Quarterly', 3),
        (N'PF_MODE', N'CAPPED', N'On wages up to ceiling', 1),
        (N'PF_MODE', N'ACTUAL', N'On actual Basic', 2),
        (N'LWF_FREQUENCY', N'MONTHLY', N'Monthly', 1),
        (N'LWF_FREQUENCY', N'HALF_YEARLY', N'Half-yearly', 2),
        (N'LWF_FREQUENCY', N'YEARLY', N'Yearly', 3),
        (N'PAY_DAY_RULE', N'LAST_WORKING_DAY', N'Last working day', 1),
        (N'PAY_DAY_RULE', N'FIXED_DAY', N'Fixed day of month', 2),
        (N'PAY_DAY_RULE', N'FIRST_WORKING_DAY', N'First working day', 3),
        (N'PAYSLIP_PASSWORD', N'PAN', N'PAN', 1),
        (N'PAYSLIP_PASSWORD', N'DOB', N'Date of birth', 2),
        (N'PAYSLIP_PASSWORD', N'NAME_DOB', N'Name + DOB', 3),
        (N'PAYSLIP_PASSWORD', N'CODE_DOB', N'Employee code + DOB', 4),
        (N'PAYSLIP_PASSWORD', N'NONE', N'No password', 5),
        (N'LEAVE_ACCRUAL', N'MONTHLY', N'Monthly', 1),
        (N'LEAVE_ACCRUAL', N'QUARTERLY', N'Quarterly', 2),
        (N'LEAVE_ACCRUAL', N'YEARLY', N'Yearly', 3),
        (N'LEAVE_ACCRUAL', N'NONE', N'None', 4),
        (N'UI_LANGUAGE', N'EN_IN', N'English (India)', 1),
        (N'UI_LANGUAGE', N'EN_US', N'English (US)', 2),
        (N'UI_LANGUAGE', N'EN_GB', N'English (UK)', 3),
        (N'UI_LANGUAGE', N'HI_IN', N'Hindi', 4),
        (N'UI_LANGUAGE', N'KN_IN', N'Kannada', 5),
        (N'UI_LANGUAGE', N'TA_IN', N'Tamil', 6),
        (N'UI_LANGUAGE', N'MR_IN', N'Marathi', 7),
        (N'WEEK_START', N'MONDAY', N'Monday', 1),
        (N'WEEK_START', N'SUNDAY', N'Sunday', 2),
        (N'WEEK_START', N'SATURDAY', N'Saturday', 3),
        (N'INDUCTION_CATEGORY', N'HR', N'HR', 1),
        (N'INDUCTION_CATEGORY', N'IT', N'IT', 2),
        (N'INDUCTION_CATEGORY', N'ADMIN', N'Admin', 3),
        (N'INDUCTION_CATEGORY', N'DEPARTMENT', N'Department', 4),
        (N'INDUCTION_CATEGORY', N'TRAINING', N'Training', 5),
        (N'INDUCTION_CATEGORY', N'COMPLIANCE', N'Compliance', 6),
        (N'INDUCTION_CATEGORY', N'SURVEY', N'Survey', 7),
        (N'INDUCTION_CATEGORY', N'EMPLOYEE', N'Employee', 8),
        (N'INDUCTION_CATEGORY', N'FINANCE', N'Finance', 9),
        (N'INDUCTION_CATEGORY', N'PAYROLL', N'Payroll', 10),
        (N'INDUCTION_TASK_TYPE', N'MASTER_DATA', N'Master data', 1),
        (N'INDUCTION_TASK_TYPE', N'DOCUMENT', N'Document', 2),
        (N'INDUCTION_TASK_TYPE', N'ALLOCATION', N'Allocation', 3),
        (N'INDUCTION_TASK_TYPE', N'IDENTITY', N'Identity', 4),
        (N'INDUCTION_TASK_TYPE', N'ACCESS', N'Access', 5),
        (N'INDUCTION_TASK_TYPE', N'TRAINING', N'Training', 6),
        (N'INDUCTION_TASK_TYPE', N'COMPLIANCE', N'Compliance', 7),
        (N'INDUCTION_TASK_TYPE', N'ACTIVITY', N'Activity', 8),
        (N'INDUCTION_TASK_TYPE', N'REVIEW', N'Review', 9)
    ) v(Cat, Code, Name, Ord)
    JOIN [plt].[LookupCategory] cat ON cat.[CompanyId] = @CompanyId AND cat.[Code] = v.Cat AND cat.[IsDeleted] = 0
    WHERE NOT EXISTS (SELECT 1 FROM [plt].[LookupValue] x WHERE x.[LookupCategoryId] = cat.[Id] AND x.[Code] = v.Code AND x.[IsDeleted] = 0);

    FETCH NEXT FROM cur INTO @CompanyId;
END
CLOSE cur; DEALLOCATE cur;

SELECT COUNT(DISTINCT cat.Code) AS Categories, COUNT(DISTINCT val.Id) AS ValuesActive
FROM plt.LookupCategory cat
LEFT JOIN plt.LookupValue val ON val.LookupCategoryId = cat.Id AND val.IsDeleted = 0 AND val.IsActive = 1
WHERE cat.IsDeleted = 0 AND cat.IsActive = 1
  AND cat.CompanyId = (SELECT TOP 1 Id FROM org.Company WHERE IsDeleted = 0 ORDER BY Id);

SELECT cat.Code, cat.Name, COUNT(val.Id) AS ValueCount
FROM plt.LookupCategory cat
LEFT JOIN plt.LookupValue val ON val.LookupCategoryId = cat.Id AND val.IsDeleted = 0 AND val.IsActive = 1
WHERE cat.IsDeleted = 0 AND cat.IsActive = 1
  AND cat.CompanyId = (SELECT TOP 1 Id FROM org.Company WHERE IsDeleted = 0 ORDER BY Id)
GROUP BY cat.Code, cat.Name
ORDER BY cat.Code;
GO
