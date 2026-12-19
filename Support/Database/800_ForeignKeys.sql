SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Foreign keys are added after every table exists so modules can reference each other freely.

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Company_LogoFileId')
    ALTER TABLE [org].[Company] ADD CONSTRAINT [FK_org_Company_LogoFileId] FOREIGN KEY ([LogoFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Branch_CompanyId')
    ALTER TABLE [org].[Branch] ADD CONSTRAINT [FK_org_Branch_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Department_CompanyId')
    ALTER TABLE [org].[Department] ADD CONSTRAINT [FK_org_Department_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Department_ParentDepartmentId')
    ALTER TABLE [org].[Department] ADD CONSTRAINT [FK_org_Department_ParentDepartmentId] FOREIGN KEY ([ParentDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Department_HeadEmployeeId')
    ALTER TABLE [org].[Department] ADD CONSTRAINT [FK_org_Department_HeadEmployeeId] FOREIGN KEY ([HeadEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Designation_CompanyId')
    ALTER TABLE [org].[Designation] ADD CONSTRAINT [FK_org_Designation_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_User_CompanyId')
    ALTER TABLE [sec].[User] ADD CONSTRAINT [FK_sec_User_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_User_EmployeeId')
    ALTER TABLE [sec].[User] ADD CONSTRAINT [FK_sec_User_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_Role_CompanyId')
    ALTER TABLE [sec].[Role] ADD CONSTRAINT [FK_sec_Role_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO


IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RolePermission_CompanyId')
    ALTER TABLE [sec].[RolePermission] ADD CONSTRAINT [FK_sec_RolePermission_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RolePermission_RoleId')
    ALTER TABLE [sec].[RolePermission] ADD CONSTRAINT [FK_sec_RolePermission_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RolePermission_PermissionId')
    ALTER TABLE [sec].[RolePermission] ADD CONSTRAINT [FK_sec_RolePermission_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [sec].[Permission] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserRole_CompanyId')
    ALTER TABLE [sec].[UserRole] ADD CONSTRAINT [FK_sec_UserRole_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserRole_UserId')
    ALTER TABLE [sec].[UserRole] ADD CONSTRAINT [FK_sec_UserRole_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserRole_RoleId')
    ALTER TABLE [sec].[UserRole] ADD CONSTRAINT [FK_sec_UserRole_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserSession_CompanyId')
    ALTER TABLE [sec].[UserSession] ADD CONSTRAINT [FK_sec_UserSession_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserSession_UserId')
    ALTER TABLE [sec].[UserSession] ADD CONSTRAINT [FK_sec_UserSession_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RefreshToken_CompanyId')
    ALTER TABLE [sec].[RefreshToken] ADD CONSTRAINT [FK_sec_RefreshToken_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RefreshToken_UserId')
    ALTER TABLE [sec].[RefreshToken] ADD CONSTRAINT [FK_sec_RefreshToken_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RefreshToken_SessionId')
    ALTER TABLE [sec].[RefreshToken] ADD CONSTRAINT [FK_sec_RefreshToken_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [sec].[UserSession] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_RefreshToken_ReplacedByTokenId')
    ALTER TABLE [sec].[RefreshToken] ADD CONSTRAINT [FK_sec_RefreshToken_ReplacedByTokenId] FOREIGN KEY ([ReplacedByTokenId]) REFERENCES [sec].[RefreshToken] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserMfa_CompanyId')
    ALTER TABLE [sec].[UserMfa] ADD CONSTRAINT [FK_sec_UserMfa_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_UserMfa_UserId')
    ALTER TABLE [sec].[UserMfa] ADD CONSTRAINT [FK_sec_UserMfa_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_PasswordHistory_CompanyId')
    ALTER TABLE [sec].[PasswordHistory] ADD CONSTRAINT [FK_sec_PasswordHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_PasswordHistory_UserId')
    ALTER TABLE [sec].[PasswordHistory] ADD CONSTRAINT [FK_sec_PasswordHistory_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_LoginHistory_CompanyId')
    ALTER TABLE [sec].[LoginHistory] ADD CONSTRAINT [FK_sec_LoginHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_LoginHistory_UserId')
    ALTER TABLE [sec].[LoginHistory] ADD CONSTRAINT [FK_sec_LoginHistory_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_FileStorage_CompanyId')
    ALTER TABLE [plt].[FileStorage] ADD CONSTRAINT [FK_plt_FileStorage_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_Setting_CompanyId')
    ALTER TABLE [plt].[Setting] ADD CONSTRAINT [FK_plt_Setting_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_LookupCategory_CompanyId')
    ALTER TABLE [plt].[LookupCategory] ADD CONSTRAINT [FK_plt_LookupCategory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_LookupValue_CompanyId')
    ALTER TABLE [plt].[LookupValue] ADD CONSTRAINT [FK_plt_LookupValue_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_LookupValue_LookupCategoryId')
    ALTER TABLE [plt].[LookupValue] ADD CONSTRAINT [FK_plt_LookupValue_LookupCategoryId] FOREIGN KEY ([LookupCategoryId]) REFERENCES [plt].[LookupCategory] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_NumberSequence_CompanyId')
    ALTER TABLE [plt].[NumberSequence] ADD CONSTRAINT [FK_plt_NumberSequence_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_Integration_CompanyId')
    ALTER TABLE [plt].[Integration] ADD CONSTRAINT [FK_plt_Integration_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_Report_CompanyId')
    ALTER TABLE [plt].[Report] ADD CONSTRAINT [FK_plt_Report_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_ActivityLog_CompanyId')
    ALTER TABLE [plt].[ActivityLog] ADD CONSTRAINT [FK_plt_ActivityLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_ActivityLog_UserId')
    ALTER TABLE [plt].[ActivityLog] ADD CONSTRAINT [FK_plt_ActivityLog_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_AuditLog_CompanyId')
    ALTER TABLE [plt].[AuditLog] ADD CONSTRAINT [FK_plt_AuditLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_AuditLog_UserId')
    ALTER TABLE [plt].[AuditLog] ADD CONSTRAINT [FK_plt_AuditLog_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_ExceptionLog_CompanyId')
    ALTER TABLE [plt].[ExceptionLog] ADD CONSTRAINT [FK_plt_ExceptionLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_plt_ExceptionLog_UserId')
    ALTER TABLE [plt].[ExceptionLog] ADD CONSTRAINT [FK_plt_ExceptionLog_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalWorkflow_CompanyId')
    ALTER TABLE [wf].[ApprovalWorkflow] ADD CONSTRAINT [FK_wf_ApprovalWorkflow_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalStep_CompanyId')
    ALTER TABLE [wf].[ApprovalStep] ADD CONSTRAINT [FK_wf_ApprovalStep_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalStep_ApprovalWorkflowId')
    ALTER TABLE [wf].[ApprovalStep] ADD CONSTRAINT [FK_wf_ApprovalStep_ApprovalWorkflowId] FOREIGN KEY ([ApprovalWorkflowId]) REFERENCES [wf].[ApprovalWorkflow] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalStep_ApproverRoleId')
    ALTER TABLE [wf].[ApprovalStep] ADD CONSTRAINT [FK_wf_ApprovalStep_ApproverRoleId] FOREIGN KEY ([ApproverRoleId]) REFERENCES [sec].[Role] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalStep_ApproverUserId')
    ALTER TABLE [wf].[ApprovalStep] ADD CONSTRAINT [FK_wf_ApprovalStep_ApproverUserId] FOREIGN KEY ([ApproverUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalRequest_CompanyId')
    ALTER TABLE [wf].[ApprovalRequest] ADD CONSTRAINT [FK_wf_ApprovalRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalRequest_ApprovalWorkflowId')
    ALTER TABLE [wf].[ApprovalRequest] ADD CONSTRAINT [FK_wf_ApprovalRequest_ApprovalWorkflowId] FOREIGN KEY ([ApprovalWorkflowId]) REFERENCES [wf].[ApprovalWorkflow] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalRequest_RequestedByUserId')
    ALTER TABLE [wf].[ApprovalRequest] ADD CONSTRAINT [FK_wf_ApprovalRequest_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalAction_CompanyId')
    ALTER TABLE [wf].[ApprovalAction] ADD CONSTRAINT [FK_wf_ApprovalAction_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalAction_ApprovalRequestId')
    ALTER TABLE [wf].[ApprovalAction] ADD CONSTRAINT [FK_wf_ApprovalAction_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_ApprovalAction_ApproverUserId')
    ALTER TABLE [wf].[ApprovalAction] ADD CONSTRAINT [FK_wf_ApprovalAction_ApproverUserId] FOREIGN KEY ([ApproverUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_EmailTemplate_CompanyId')
    ALTER TABLE [wf].[EmailTemplate] ADD CONSTRAINT [FK_wf_EmailTemplate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_SmsTemplate_CompanyId')
    ALTER TABLE [wf].[SmsTemplate] ADD CONSTRAINT [FK_wf_SmsTemplate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationRule_CompanyId')
    ALTER TABLE [wf].[NotificationRule] ADD CONSTRAINT [FK_wf_NotificationRule_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationRule_EmailTemplateId')
    ALTER TABLE [wf].[NotificationRule] ADD CONSTRAINT [FK_wf_NotificationRule_EmailTemplateId] FOREIGN KEY ([EmailTemplateId]) REFERENCES [wf].[EmailTemplate] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationRuleRecipient_CompanyId')
    ALTER TABLE [wf].[NotificationRuleRecipient] ADD CONSTRAINT [FK_wf_NotificationRuleRecipient_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationRuleRecipient_NotificationRuleId')
    ALTER TABLE [wf].[NotificationRuleRecipient] ADD CONSTRAINT [FK_wf_NotificationRuleRecipient_NotificationRuleId] FOREIGN KEY ([NotificationRuleId]) REFERENCES [wf].[NotificationRule] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationRuleRecipient_RoleId')
    ALTER TABLE [wf].[NotificationRuleRecipient] ADD CONSTRAINT [FK_wf_NotificationRuleRecipient_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationSendLog_CompanyId')
    ALTER TABLE [wf].[NotificationSendLog] ADD CONSTRAINT [FK_wf_NotificationSendLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_NotificationSendLog_NotificationRuleId')
    ALTER TABLE [wf].[NotificationSendLog] ADD CONSTRAINT [FK_wf_NotificationSendLog_NotificationRuleId] FOREIGN KEY ([NotificationRuleId]) REFERENCES [wf].[NotificationRule] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_Notification_CompanyId')
    ALTER TABLE [wf].[Notification] ADD CONSTRAINT [FK_wf_Notification_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_wf_Notification_UserId')
    ALTER TABLE [wf].[Notification] ADD CONSTRAINT [FK_wf_Notification_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_CompanyId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_BranchId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_DepartmentId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_DesignationId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_ReportingManagerId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_ReportingManagerId] FOREIGN KEY ([ReportingManagerId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_SecondaryManagerId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_SecondaryManagerId] FOREIGN KEY ([SecondaryManagerId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Employee_ShiftId')
    ALTER TABLE [emp].[Employee] ADD CONSTRAINT [FK_emp_Employee_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeAddress_CompanyId')
    ALTER TABLE [emp].[EmployeeAddress] ADD CONSTRAINT [FK_emp_EmployeeAddress_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeAddress_EmployeeId')
    ALTER TABLE [emp].[EmployeeAddress] ADD CONSTRAINT [FK_emp_EmployeeAddress_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBankAccount_CompanyId')
    ALTER TABLE [emp].[EmployeeBankAccount] ADD CONSTRAINT [FK_emp_EmployeeBankAccount_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBankAccount_EmployeeId')
    ALTER TABLE [emp].[EmployeeBankAccount] ADD CONSTRAINT [FK_emp_EmployeeBankAccount_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeIdentity_CompanyId')
    ALTER TABLE [emp].[EmployeeIdentity] ADD CONSTRAINT [FK_emp_EmployeeIdentity_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeIdentity_EmployeeId')
    ALTER TABLE [emp].[EmployeeIdentity] ADD CONSTRAINT [FK_emp_EmployeeIdentity_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeLanguage_CompanyId')
    ALTER TABLE [emp].[EmployeeLanguage] ADD CONSTRAINT [FK_emp_EmployeeLanguage_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeLanguage_EmployeeId')
    ALTER TABLE [emp].[EmployeeLanguage] ADD CONSTRAINT [FK_emp_EmployeeLanguage_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmergencyContact_CompanyId')
    ALTER TABLE [emp].[EmergencyContact] ADD CONSTRAINT [FK_emp_EmergencyContact_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmergencyContact_EmployeeId')
    ALTER TABLE [emp].[EmergencyContact] ADD CONSTRAINT [FK_emp_EmergencyContact_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDependent_CompanyId')
    ALTER TABLE [emp].[EmployeeDependent] ADD CONSTRAINT [FK_emp_EmployeeDependent_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDependent_EmployeeId')
    ALTER TABLE [emp].[EmployeeDependent] ADD CONSTRAINT [FK_emp_EmployeeDependent_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeEducation_CompanyId')
    ALTER TABLE [emp].[EmployeeEducation] ADD CONSTRAINT [FK_emp_EmployeeEducation_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeEducation_EmployeeId')
    ALTER TABLE [emp].[EmployeeEducation] ADD CONSTRAINT [FK_emp_EmployeeEducation_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeExperience_CompanyId')
    ALTER TABLE [emp].[EmployeeExperience] ADD CONSTRAINT [FK_emp_EmployeeExperience_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeExperience_EmployeeId')
    ALTER TABLE [emp].[EmployeeExperience] ADD CONSTRAINT [FK_emp_EmployeeExperience_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeExperience_DocumentFileId')
    ALTER TABLE [emp].[EmployeeExperience] ADD CONSTRAINT [FK_emp_EmployeeExperience_DocumentFileId] FOREIGN KEY ([DocumentFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeCertification_CompanyId')
    ALTER TABLE [emp].[EmployeeCertification] ADD CONSTRAINT [FK_emp_EmployeeCertification_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeCertification_EmployeeId')
    ALTER TABLE [emp].[EmployeeCertification] ADD CONSTRAINT [FK_emp_EmployeeCertification_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeCertification_DocumentFileId')
    ALTER TABLE [emp].[EmployeeCertification] ADD CONSTRAINT [FK_emp_EmployeeCertification_DocumentFileId] FOREIGN KEY ([DocumentFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSkill_CompanyId')
    ALTER TABLE [emp].[EmployeeSkill] ADD CONSTRAINT [FK_emp_EmployeeSkill_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSkill_EmployeeId')
    ALTER TABLE [emp].[EmployeeSkill] ADD CONSTRAINT [FK_emp_EmployeeSkill_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSkill_AssessedByUserId')
    ALTER TABLE [emp].[EmployeeSkill] ADD CONSTRAINT [FK_emp_EmployeeSkill_AssessedByUserId] FOREIGN KEY ([AssessedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDocument_CompanyId')
    ALTER TABLE [emp].[EmployeeDocument] ADD CONSTRAINT [FK_emp_EmployeeDocument_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDocument_EmployeeId')
    ALTER TABLE [emp].[EmployeeDocument] ADD CONSTRAINT [FK_emp_EmployeeDocument_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDocument_FileStorageId')
    ALTER TABLE [emp].[EmployeeDocument] ADD CONSTRAINT [FK_emp_EmployeeDocument_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeDocument_VerifiedByUserId')
    ALTER TABLE [emp].[EmployeeDocument] ADD CONSTRAINT [FK_emp_EmployeeDocument_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeProfileReference_CompanyId')
    ALTER TABLE [emp].[EmployeeProfileReference] ADD CONSTRAINT [FK_emp_EmployeeProfileReference_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeProfileReference_EmployeeId')
    ALTER TABLE [emp].[EmployeeProfileReference] ADD CONSTRAINT [FK_emp_EmployeeProfileReference_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBackgroundVerification_CompanyId')
    ALTER TABLE [emp].[EmployeeBackgroundVerification] ADD CONSTRAINT [FK_emp_EmployeeBackgroundVerification_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBackgroundVerification_EmployeeId')
    ALTER TABLE [emp].[EmployeeBackgroundVerification] ADD CONSTRAINT [FK_emp_EmployeeBackgroundVerification_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBackgroundVerification_ReportFileId')
    ALTER TABLE [emp].[EmployeeBackgroundVerification] ADD CONSTRAINT [FK_emp_EmployeeBackgroundVerification_ReportFileId] FOREIGN KEY ([ReportFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeBackgroundVerification_VerifiedByUserId')
    ALTER TABLE [emp].[EmployeeBackgroundVerification] ADD CONSTRAINT [FK_emp_EmployeeBackgroundVerification_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeIdCard_CompanyId')
    ALTER TABLE [emp].[EmployeeIdCard] ADD CONSTRAINT [FK_emp_EmployeeIdCard_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeIdCard_EmployeeId')
    ALTER TABLE [emp].[EmployeeIdCard] ADD CONSTRAINT [FK_emp_EmployeeIdCard_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeIdCard_PrintedByUserId')
    ALTER TABLE [emp].[EmployeeIdCard] ADD CONSTRAINT [FK_emp_EmployeeIdCard_PrintedByUserId] FOREIGN KEY ([PrintedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeHistory_CompanyId')
    ALTER TABLE [emp].[EmployeeHistory] ADD CONSTRAINT [FK_emp_EmployeeHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeHistory_EmployeeId')
    ALTER TABLE [emp].[EmployeeHistory] ADD CONSTRAINT [FK_emp_EmployeeHistory_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeReferral_CompanyId')
    ALTER TABLE [emp].[EmployeeReferral] ADD CONSTRAINT [FK_emp_EmployeeReferral_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeReferral_ReferrerEmployeeId')
    ALTER TABLE [emp].[EmployeeReferral] ADD CONSTRAINT [FK_emp_EmployeeReferral_ReferrerEmployeeId] FOREIGN KEY ([ReferrerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeReferral_JobPostingId')
    ALTER TABLE [emp].[EmployeeReferral] ADD CONSTRAINT [FK_emp_EmployeeReferral_JobPostingId] FOREIGN KEY ([JobPostingId]) REFERENCES [rec].[JobPosting] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeReferral_CandidateId')
    ALTER TABLE [emp].[EmployeeReferral] ADD CONSTRAINT [FK_emp_EmployeeReferral_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSuggestion_CompanyId')
    ALTER TABLE [emp].[EmployeeSuggestion] ADD CONSTRAINT [FK_emp_EmployeeSuggestion_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSuggestion_EmployeeId')
    ALTER TABLE [emp].[EmployeeSuggestion] ADD CONSTRAINT [FK_emp_EmployeeSuggestion_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_EmployeeSuggestion_ReviewedByUserId')
    ALTER TABLE [emp].[EmployeeSuggestion] ADD CONSTRAINT [FK_emp_EmployeeSuggestion_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_CompanyId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_EmployeeId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_FromDesignationId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_FromDesignationId] FOREIGN KEY ([FromDesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_ToDesignationId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_ToDesignationId] FOREIGN KEY ([ToDesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_ApprovalRequestId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Promotion_ApprovedByUserId')
    ALTER TABLE [emp].[Promotion] ADD CONSTRAINT [FK_emp_Promotion_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_CompanyId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_EmployeeId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_FromBranchId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_FromBranchId] FOREIGN KEY ([FromBranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_ToBranchId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_ToBranchId] FOREIGN KEY ([ToBranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_FromDepartmentId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_FromDepartmentId] FOREIGN KEY ([FromDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_ToDepartmentId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_ToDepartmentId] FOREIGN KEY ([ToDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_ApprovalRequestId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_emp_Transfer_ApprovedByUserId')
    ALTER TABLE [emp].[Transfer] ADD CONSTRAINT [FK_emp_Transfer_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Shift_CompanyId')
    ALTER TABLE [att].[Shift] ADD CONSTRAINT [FK_att_Shift_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Attendance_CompanyId')
    ALTER TABLE [att].[Attendance] ADD CONSTRAINT [FK_att_Attendance_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Attendance_EmployeeId')
    ALTER TABLE [att].[Attendance] ADD CONSTRAINT [FK_att_Attendance_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Attendance_ShiftId')
    ALTER TABLE [att].[Attendance] ADD CONSTRAINT [FK_att_Attendance_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceLog_CompanyId')
    ALTER TABLE [att].[AttendanceLog] ADD CONSTRAINT [FK_att_AttendanceLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceLog_AttendanceId')
    ALTER TABLE [att].[AttendanceLog] ADD CONSTRAINT [FK_att_AttendanceLog_AttendanceId] FOREIGN KEY ([AttendanceId]) REFERENCES [att].[Attendance] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRawPunch_CompanyId')
    ALTER TABLE [att].[AttendanceRawPunch] ADD CONSTRAINT [FK_att_AttendanceRawPunch_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRawPunch_EmployeeId')
    ALTER TABLE [att].[AttendanceRawPunch] ADD CONSTRAINT [FK_att_AttendanceRawPunch_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRawPunch_AttendanceLogId')
    ALTER TABLE [att].[AttendanceRawPunch] ADD CONSTRAINT [FK_att_AttendanceRawPunch_AttendanceLogId] FOREIGN KEY ([AttendanceLogId]) REFERENCES [att].[AttendanceLog] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceReason_CompanyId')
    ALTER TABLE [att].[AttendanceReason] ADD CONSTRAINT [FK_att_AttendanceReason_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_CompanyId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_EmployeeId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_AttendanceReasonId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_AttendanceReasonId] FOREIGN KEY ([AttendanceReasonId]) REFERENCES [att].[AttendanceReason] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_AttachmentFileId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_AttachmentFileId] FOREIGN KEY ([AttachmentFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_ApprovalRequestId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_ReviewedByUserId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_VerifiedByUserId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_OvertimeRequest_CompanyId')
    ALTER TABLE [att].[OvertimeRequest] ADD CONSTRAINT [FK_att_OvertimeRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_OvertimeRequest_EmployeeId')
    ALTER TABLE [att].[OvertimeRequest] ADD CONSTRAINT [FK_att_OvertimeRequest_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_OvertimeRequest_ApprovalRequestId')
    ALTER TABLE [att].[OvertimeRequest] ADD CONSTRAINT [FK_att_OvertimeRequest_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_OvertimeRequest_ReviewedByUserId')
    ALTER TABLE [att].[OvertimeRequest] ADD CONSTRAINT [FK_att_OvertimeRequest_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricDevice_CompanyId')
    ALTER TABLE [att].[BiometricDevice] ADD CONSTRAINT [FK_att_BiometricDevice_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricDevice_BranchId')
    ALTER TABLE [att].[BiometricDevice] ADD CONSTRAINT [FK_att_BiometricDevice_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricDevice_ShiftId')
    ALTER TABLE [att].[BiometricDevice] ADD CONSTRAINT [FK_att_BiometricDevice_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricUserMap_CompanyId')
    ALTER TABLE [att].[BiometricUserMap] ADD CONSTRAINT [FK_att_BiometricUserMap_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricUserMap_EmployeeId')
    ALTER TABLE [att].[BiometricUserMap] ADD CONSTRAINT [FK_att_BiometricUserMap_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_VendorBiometricPunch_CompanyId')
    ALTER TABLE [att].[VendorBiometricPunch] ADD CONSTRAINT [FK_att_VendorBiometricPunch_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_VendorBiometricPunch_EmployeeId')
    ALTER TABLE [att].[VendorBiometricPunch] ADD CONSTRAINT [FK_att_VendorBiometricPunch_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_VendorBiometricPunch_RawPunchId')
    ALTER TABLE [att].[VendorBiometricPunch] ADD CONSTRAINT [FK_att_VendorBiometricPunch_RawPunchId] FOREIGN KEY ([RawPunchId]) REFERENCES [att].[AttendanceRawPunch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_VendorBiometricPunch_AttendanceId')
    ALTER TABLE [att].[VendorBiometricPunch] ADD CONSTRAINT [FK_att_VendorBiometricPunch_AttendanceId] FOREIGN KEY ([AttendanceId]) REFERENCES [att].[Attendance] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricSyncLog_CompanyId')
    ALTER TABLE [att].[BiometricSyncLog] ADD CONSTRAINT [FK_att_BiometricSyncLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricSyncLog_BiometricDeviceId')
    ALTER TABLE [att].[BiometricSyncLog] ADD CONSTRAINT [FK_att_BiometricSyncLog_BiometricDeviceId] FOREIGN KEY ([BiometricDeviceId]) REFERENCES [att].[BiometricDevice] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_BiometricSyncLog_RawPunchId')
    ALTER TABLE [att].[BiometricSyncLog] ADD CONSTRAINT [FK_att_BiometricSyncLog_RawPunchId] FOREIGN KEY ([RawPunchId]) REFERENCES [att].[AttendanceRawPunch] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendar_CompanyId')
    ALTER TABLE [att].[WorkCalendar] ADD CONSTRAINT [FK_att_WorkCalendar_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendar_BranchId')
    ALTER TABLE [att].[WorkCalendar] ADD CONSTRAINT [FK_att_WorkCalendar_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendar_ShiftId')
    ALTER TABLE [att].[WorkCalendar] ADD CONSTRAINT [FK_att_WorkCalendar_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_CompanyId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_WorkCalendarId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_WorkCalendarId] FOREIGN KEY ([WorkCalendarId]) REFERENCES [att].[WorkCalendar] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_BranchId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_DepartmentId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_DesignationId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarAssignment_EmployeeId')
    ALTER TABLE [att].[WorkCalendarAssignment] ADD CONSTRAINT [FK_att_WorkCalendarAssignment_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarDay_CompanyId')
    ALTER TABLE [att].[WorkCalendarDay] ADD CONSTRAINT [FK_att_WorkCalendarDay_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarDay_WorkCalendarId')
    ALTER TABLE [att].[WorkCalendarDay] ADD CONSTRAINT [FK_att_WorkCalendarDay_WorkCalendarId] FOREIGN KEY ([WorkCalendarId]) REFERENCES [att].[WorkCalendar] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarDay_ShiftId')
    ALTER TABLE [att].[WorkCalendarDay] ADD CONSTRAINT [FK_att_WorkCalendarDay_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarWeek_CompanyId')
    ALTER TABLE [att].[WorkCalendarWeek] ADD CONSTRAINT [FK_att_WorkCalendarWeek_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarWeek_WorkCalendarId')
    ALTER TABLE [att].[WorkCalendarWeek] ADD CONSTRAINT [FK_att_WorkCalendarWeek_WorkCalendarId] FOREIGN KEY ([WorkCalendarId]) REFERENCES [att].[WorkCalendar] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_WorkCalendarWeek_ShiftId')
    ALTER TABLE [att].[WorkCalendarWeek] ADD CONSTRAINT [FK_att_WorkCalendarWeek_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_EmployeeWorkCalendar_CompanyId')
    ALTER TABLE [att].[EmployeeWorkCalendar] ADD CONSTRAINT [FK_att_EmployeeWorkCalendar_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_EmployeeWorkCalendar_EmployeeId')
    ALTER TABLE [att].[EmployeeWorkCalendar] ADD CONSTRAINT [FK_att_EmployeeWorkCalendar_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_EmployeeWorkCalendar_WorkCalendarId')
    ALTER TABLE [att].[EmployeeWorkCalendar] ADD CONSTRAINT [FK_att_EmployeeWorkCalendar_WorkCalendarId] FOREIGN KEY ([WorkCalendarId]) REFERENCES [att].[WorkCalendar] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Holiday_CompanyId')
    ALTER TABLE [att].[Holiday] ADD CONSTRAINT [FK_att_Holiday_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Holiday_BranchId')
    ALTER TABLE [att].[Holiday] ADD CONSTRAINT [FK_att_Holiday_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Holiday_ShiftId')
    ALTER TABLE [att].[Holiday] ADD CONSTRAINT [FK_att_Holiday_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_HolidayDepartment_CompanyId')
    ALTER TABLE [att].[HolidayDepartment] ADD CONSTRAINT [FK_att_HolidayDepartment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_HolidayDepartment_HolidayId')
    ALTER TABLE [att].[HolidayDepartment] ADD CONSTRAINT [FK_att_HolidayDepartment_HolidayId] FOREIGN KEY ([HolidayId]) REFERENCES [att].[Holiday] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_HolidayDepartment_DepartmentId')
    ALTER TABLE [att].[HolidayDepartment] ADD CONSTRAINT [FK_att_HolidayDepartment_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Roster_CompanyId')
    ALTER TABLE [att].[Roster] ADD CONSTRAINT [FK_att_Roster_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Roster_EmployeeId')
    ALTER TABLE [att].[Roster] ADD CONSTRAINT [FK_att_Roster_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_Roster_ShiftId')
    ALTER TABLE [att].[Roster] ADD CONSTRAINT [FK_att_Roster_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveType_CompanyId')
    ALTER TABLE [lve].[LeaveType] ADD CONSTRAINT [FK_lve_LeaveType_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicy_CompanyId')
    ALTER TABLE [lve].[LeavePolicy] ADD CONSTRAINT [FK_lve_LeavePolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyItem_CompanyId')
    ALTER TABLE [lve].[LeavePolicyItem] ADD CONSTRAINT [FK_lve_LeavePolicyItem_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyItem_LeavePolicyId')
    ALTER TABLE [lve].[LeavePolicyItem] ADD CONSTRAINT [FK_lve_LeavePolicyItem_LeavePolicyId] FOREIGN KEY ([LeavePolicyId]) REFERENCES [lve].[LeavePolicy] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyItem_LeaveTypeId')
    ALTER TABLE [lve].[LeavePolicyItem] ADD CONSTRAINT [FK_lve_LeavePolicyItem_LeaveTypeId] FOREIGN KEY ([LeaveTypeId]) REFERENCES [lve].[LeaveType] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_CompanyId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_LeavePolicyId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_LeavePolicyId] FOREIGN KEY ([LeavePolicyId]) REFERENCES [lve].[LeavePolicy] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_BranchId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_DepartmentId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_DesignationId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeavePolicyAssignment_EmployeeId')
    ALTER TABLE [lve].[LeavePolicyAssignment] ADD CONSTRAINT [FK_lve_LeavePolicyAssignment_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveBalance_CompanyId')
    ALTER TABLE [lve].[LeaveBalance] ADD CONSTRAINT [FK_lve_LeaveBalance_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveBalance_EmployeeId')
    ALTER TABLE [lve].[LeaveBalance] ADD CONSTRAINT [FK_lve_LeaveBalance_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveBalance_LeaveTypeId')
    ALTER TABLE [lve].[LeaveBalance] ADD CONSTRAINT [FK_lve_LeaveBalance_LeaveTypeId] FOREIGN KEY ([LeaveTypeId]) REFERENCES [lve].[LeaveType] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_CompanyId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_EmployeeId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_LeaveTypeId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_LeaveTypeId] FOREIGN KEY ([LeaveTypeId]) REFERENCES [lve].[LeaveType] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_ApprovalRequestId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_ApprovedByUserId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequest_HrOverrideByUserId')
    ALTER TABLE [lve].[LeaveRequest] ADD CONSTRAINT [FK_lve_LeaveRequest_HrOverrideByUserId] FOREIGN KEY ([HrOverrideByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequestDay_CompanyId')
    ALTER TABLE [lve].[LeaveRequestDay] ADD CONSTRAINT [FK_lve_LeaveRequestDay_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequestDay_LeaveRequestId')
    ALTER TABLE [lve].[LeaveRequestDay] ADD CONSTRAINT [FK_lve_LeaveRequestDay_LeaveRequestId] FOREIGN KEY ([LeaveRequestId]) REFERENCES [lve].[LeaveRequest] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequestAttachment_CompanyId')
    ALTER TABLE [lve].[LeaveRequestAttachment] ADD CONSTRAINT [FK_lve_LeaveRequestAttachment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequestAttachment_LeaveRequestId')
    ALTER TABLE [lve].[LeaveRequestAttachment] ADD CONSTRAINT [FK_lve_LeaveRequestAttachment_LeaveRequestId] FOREIGN KEY ([LeaveRequestId]) REFERENCES [lve].[LeaveRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveRequestAttachment_FileStorageId')
    ALTER TABLE [lve].[LeaveRequestAttachment] ADD CONSTRAINT [FK_lve_LeaveRequestAttachment_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveHandover_CompanyId')
    ALTER TABLE [lve].[LeaveHandover] ADD CONSTRAINT [FK_lve_LeaveHandover_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveHandover_LeaveRequestId')
    ALTER TABLE [lve].[LeaveHandover] ADD CONSTRAINT [FK_lve_LeaveHandover_LeaveRequestId] FOREIGN KEY ([LeaveRequestId]) REFERENCES [lve].[LeaveRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveHandover_HandoverToEmployeeId')
    ALTER TABLE [lve].[LeaveHandover] ADD CONSTRAINT [FK_lve_LeaveHandover_HandoverToEmployeeId] FOREIGN KEY ([HandoverToEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveHandover_SubmittedByUserId')
    ALTER TABLE [lve].[LeaveHandover] ADD CONSTRAINT [FK_lve_LeaveHandover_SubmittedByUserId] FOREIGN KEY ([SubmittedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveHandover_ReviewedByUserId')
    ALTER TABLE [lve].[LeaveHandover] ADD CONSTRAINT [FK_lve_LeaveHandover_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveEncashment_CompanyId')
    ALTER TABLE [lve].[LeaveEncashment] ADD CONSTRAINT [FK_lve_LeaveEncashment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveEncashment_EmployeeId')
    ALTER TABLE [lve].[LeaveEncashment] ADD CONSTRAINT [FK_lve_LeaveEncashment_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveEncashment_LeaveTypeId')
    ALTER TABLE [lve].[LeaveEncashment] ADD CONSTRAINT [FK_lve_LeaveEncashment_LeaveTypeId] FOREIGN KEY ([LeaveTypeId]) REFERENCES [lve].[LeaveType] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveEncashment_ApprovalRequestId')
    ALTER TABLE [lve].[LeaveEncashment] ADD CONSTRAINT [FK_lve_LeaveEncashment_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_lve_LeaveEncashment_ApprovedByUserId')
    ALTER TABLE [lve].[LeaveEncashment] ADD CONSTRAINT [FK_lve_LeaveEncashment_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollPolicy_CompanyId')
    ALTER TABLE [pay].[PayrollPolicy] ADD CONSTRAINT [FK_pay_PayrollPolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollComponent_CompanyId')
    ALTER TABLE [pay].[PayrollComponent] ADD CONSTRAINT [FK_pay_PayrollComponent_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructure_CompanyId')
    ALTER TABLE [pay].[SalaryStructure] ADD CONSTRAINT [FK_pay_SalaryStructure_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructure_BranchId')
    ALTER TABLE [pay].[SalaryStructure] ADD CONSTRAINT [FK_pay_SalaryStructure_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructure_DepartmentId')
    ALTER TABLE [pay].[SalaryStructure] ADD CONSTRAINT [FK_pay_SalaryStructure_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructure_DesignationId')
    ALTER TABLE [pay].[SalaryStructure] ADD CONSTRAINT [FK_pay_SalaryStructure_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructureComponent_CompanyId')
    ALTER TABLE [pay].[SalaryStructureComponent] ADD CONSTRAINT [FK_pay_SalaryStructureComponent_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructureComponent_SalaryStructureId')
    ALTER TABLE [pay].[SalaryStructureComponent] ADD CONSTRAINT [FK_pay_SalaryStructureComponent_SalaryStructureId] FOREIGN KEY ([SalaryStructureId]) REFERENCES [pay].[SalaryStructure] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_SalaryStructureComponent_PayrollComponentId')
    ALTER TABLE [pay].[SalaryStructureComponent] ADD CONSTRAINT [FK_pay_SalaryStructureComponent_PayrollComponentId] FOREIGN KEY ([PayrollComponentId]) REFERENCES [pay].[PayrollComponent] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeePayrollProfile_CompanyId')
    ALTER TABLE [pay].[EmployeePayrollProfile] ADD CONSTRAINT [FK_pay_EmployeePayrollProfile_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeePayrollProfile_EmployeeId')
    ALTER TABLE [pay].[EmployeePayrollProfile] ADD CONSTRAINT [FK_pay_EmployeePayrollProfile_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeePayrollProfile_PayrollPolicyId')
    ALTER TABLE [pay].[EmployeePayrollProfile] ADD CONSTRAINT [FK_pay_EmployeePayrollProfile_PayrollPolicyId] FOREIGN KEY ([PayrollPolicyId]) REFERENCES [pay].[PayrollPolicy] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalary_CompanyId')
    ALTER TABLE [pay].[EmployeeSalary] ADD CONSTRAINT [FK_pay_EmployeeSalary_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalary_EmployeeId')
    ALTER TABLE [pay].[EmployeeSalary] ADD CONSTRAINT [FK_pay_EmployeeSalary_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalary_SalaryStructureId')
    ALTER TABLE [pay].[EmployeeSalary] ADD CONSTRAINT [FK_pay_EmployeeSalary_SalaryStructureId] FOREIGN KEY ([SalaryStructureId]) REFERENCES [pay].[SalaryStructure] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalaryComponent_CompanyId')
    ALTER TABLE [pay].[EmployeeSalaryComponent] ADD CONSTRAINT [FK_pay_EmployeeSalaryComponent_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalaryComponent_EmployeeSalaryId')
    ALTER TABLE [pay].[EmployeeSalaryComponent] ADD CONSTRAINT [FK_pay_EmployeeSalaryComponent_EmployeeSalaryId] FOREIGN KEY ([EmployeeSalaryId]) REFERENCES [pay].[EmployeeSalary] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_EmployeeSalaryComponent_PayrollComponentId')
    ALTER TABLE [pay].[EmployeeSalaryComponent] ADD CONSTRAINT [FK_pay_EmployeeSalaryComponent_PayrollComponentId] FOREIGN KEY ([PayrollComponentId]) REFERENCES [pay].[PayrollComponent] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollRun_CompanyId')
    ALTER TABLE [pay].[PayrollRun] ADD CONSTRAINT [FK_pay_PayrollRun_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollRun_PayrollPolicyId')
    ALTER TABLE [pay].[PayrollRun] ADD CONSTRAINT [FK_pay_PayrollRun_PayrollPolicyId] FOREIGN KEY ([PayrollPolicyId]) REFERENCES [pay].[PayrollPolicy] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollRun_ProcessedByUserId')
    ALTER TABLE [pay].[PayrollRun] ADD CONSTRAINT [FK_pay_PayrollRun_ProcessedByUserId] FOREIGN KEY ([ProcessedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollRun_ApprovedByUserId')
    ALTER TABLE [pay].[PayrollRun] ADD CONSTRAINT [FK_pay_PayrollRun_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollRun_ReleasedByUserId')
    ALTER TABLE [pay].[PayrollRun] ADD CONSTRAINT [FK_pay_PayrollRun_ReleasedByUserId] FOREIGN KEY ([ReleasedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLine_CompanyId')
    ALTER TABLE [pay].[PayrollLine] ADD CONSTRAINT [FK_pay_PayrollLine_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLine_PayrollRunId')
    ALTER TABLE [pay].[PayrollLine] ADD CONSTRAINT [FK_pay_PayrollLine_PayrollRunId] FOREIGN KEY ([PayrollRunId]) REFERENCES [pay].[PayrollRun] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLine_EmployeeId')
    ALTER TABLE [pay].[PayrollLine] ADD CONSTRAINT [FK_pay_PayrollLine_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLineComponent_CompanyId')
    ALTER TABLE [pay].[PayrollLineComponent] ADD CONSTRAINT [FK_pay_PayrollLineComponent_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLineComponent_PayrollLineId')
    ALTER TABLE [pay].[PayrollLineComponent] ADD CONSTRAINT [FK_pay_PayrollLineComponent_PayrollLineId] FOREIGN KEY ([PayrollLineId]) REFERENCES [pay].[PayrollLine] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollLineComponent_PayrollComponentId')
    ALTER TABLE [pay].[PayrollLineComponent] ADD CONSTRAINT [FK_pay_PayrollLineComponent_PayrollComponentId] FOREIGN KEY ([PayrollComponentId]) REFERENCES [pay].[PayrollComponent] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Payslip_CompanyId')
    ALTER TABLE [pay].[Payslip] ADD CONSTRAINT [FK_pay_Payslip_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Payslip_PayrollLineId')
    ALTER TABLE [pay].[Payslip] ADD CONSTRAINT [FK_pay_Payslip_PayrollLineId] FOREIGN KEY ([PayrollLineId]) REFERENCES [pay].[PayrollLine] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Payslip_FileStorageId')
    ALTER TABLE [pay].[Payslip] ADD CONSTRAINT [FK_pay_Payslip_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAdjustment_CompanyId')
    ALTER TABLE [pay].[PayrollAdjustment] ADD CONSTRAINT [FK_pay_PayrollAdjustment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAdjustment_EmployeeId')
    ALTER TABLE [pay].[PayrollAdjustment] ADD CONSTRAINT [FK_pay_PayrollAdjustment_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAdjustment_SourcePayrollRunId')
    ALTER TABLE [pay].[PayrollAdjustment] ADD CONSTRAINT [FK_pay_PayrollAdjustment_SourcePayrollRunId] FOREIGN KEY ([SourcePayrollRunId]) REFERENCES [pay].[PayrollRun] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAdjustment_ApplyPayrollRunId')
    ALTER TABLE [pay].[PayrollAdjustment] ADD CONSTRAINT [FK_pay_PayrollAdjustment_ApplyPayrollRunId] FOREIGN KEY ([ApplyPayrollRunId]) REFERENCES [pay].[PayrollRun] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Bonus_CompanyId')
    ALTER TABLE [pay].[Bonus] ADD CONSTRAINT [FK_pay_Bonus_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Bonus_EmployeeId')
    ALTER TABLE [pay].[Bonus] ADD CONSTRAINT [FK_pay_Bonus_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Bonus_ApplyPayrollRunId')
    ALTER TABLE [pay].[Bonus] ADD CONSTRAINT [FK_pay_Bonus_ApplyPayrollRunId] FOREIGN KEY ([ApplyPayrollRunId]) REFERENCES [pay].[PayrollRun] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Loan_CompanyId')
    ALTER TABLE [pay].[Loan] ADD CONSTRAINT [FK_pay_Loan_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Loan_EmployeeId')
    ALTER TABLE [pay].[Loan] ADD CONSTRAINT [FK_pay_Loan_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_TaxDeclaration_CompanyId')
    ALTER TABLE [pay].[TaxDeclaration] ADD CONSTRAINT [FK_pay_TaxDeclaration_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_TaxDeclaration_EmployeeId')
    ALTER TABLE [pay].[TaxDeclaration] ADD CONSTRAINT [FK_pay_TaxDeclaration_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_TaxDeclaration_ApprovedByUserId')
    ALTER TABLE [pay].[TaxDeclaration] ADD CONSTRAINT [FK_pay_TaxDeclaration_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_TaxSlab_CompanyId')
    ALTER TABLE [pay].[TaxSlab] ADD CONSTRAINT [FK_pay_TaxSlab_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollStatutoryRule_CompanyId')
    ALTER TABLE [pay].[PayrollStatutoryRule] ADD CONSTRAINT [FK_pay_PayrollStatutoryRule_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollSecuritySetting_CompanyId')
    ALTER TABLE [pay].[PayrollSecuritySetting] ADD CONSTRAINT [FK_pay_PayrollSecuritySetting_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollSecureSession_CompanyId')
    ALTER TABLE [pay].[PayrollSecureSession] ADD CONSTRAINT [FK_pay_PayrollSecureSession_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollSecureSession_UserId')
    ALTER TABLE [pay].[PayrollSecureSession] ADD CONSTRAINT [FK_pay_PayrollSecureSession_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAuditLog_CompanyId')
    ALTER TABLE [pay].[PayrollAuditLog] ADD CONSTRAINT [FK_pay_PayrollAuditLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAuditLog_UserId')
    ALTER TABLE [pay].[PayrollAuditLog] ADD CONSTRAINT [FK_pay_PayrollAuditLog_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_PayrollAuditLog_EmployeeId')
    ALTER TABLE [pay].[PayrollAuditLog] ADD CONSTRAINT [FK_pay_PayrollAuditLog_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseCategory_CompanyId')
    ALTER TABLE [exp].[ExpenseCategory] ADD CONSTRAINT [FK_exp_ExpenseCategory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseCategoryDesignation_CompanyId')
    ALTER TABLE [exp].[ExpenseCategoryDesignation] ADD CONSTRAINT [FK_exp_ExpenseCategoryDesignation_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseCategoryDesignation_ExpenseCategoryId')
    ALTER TABLE [exp].[ExpenseCategoryDesignation] ADD CONSTRAINT [FK_exp_ExpenseCategoryDesignation_ExpenseCategoryId] FOREIGN KEY ([ExpenseCategoryId]) REFERENCES [exp].[ExpenseCategory] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseCategoryDesignation_DesignationId')
    ALTER TABLE [exp].[ExpenseCategoryDesignation] ADD CONSTRAINT [FK_exp_ExpenseCategoryDesignation_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_CompanyId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_EmployeeId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_ExpenseCategoryId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_ExpenseCategoryId] FOREIGN KEY ([ExpenseCategoryId]) REFERENCES [exp].[ExpenseCategory] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_ReceiptFileId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_ReceiptFileId] FOREIGN KEY ([ReceiptFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_ApprovalRequestId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_ExpenseClaim_ApprovedByUserId')
    ALTER TABLE [exp].[ExpenseClaim] ADD CONSTRAINT [FK_exp_ExpenseClaim_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_TravelRequest_CompanyId')
    ALTER TABLE [exp].[TravelRequest] ADD CONSTRAINT [FK_exp_TravelRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_TravelRequest_EmployeeId')
    ALTER TABLE [exp].[TravelRequest] ADD CONSTRAINT [FK_exp_TravelRequest_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_TravelRequest_ApprovalRequestId')
    ALTER TABLE [exp].[TravelRequest] ADD CONSTRAINT [FK_exp_TravelRequest_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_exp_TravelRequest_ApprovedByUserId')
    ALTER TABLE [exp].[TravelRequest] ADD CONSTRAINT [FK_exp_TravelRequest_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_ReviewCycle_CompanyId')
    ALTER TABLE [prf].[ReviewCycle] ADD CONSTRAINT [FK_prf_ReviewCycle_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Appraisal_CompanyId')
    ALTER TABLE [prf].[Appraisal] ADD CONSTRAINT [FK_prf_Appraisal_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Appraisal_EmployeeId')
    ALTER TABLE [prf].[Appraisal] ADD CONSTRAINT [FK_prf_Appraisal_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Appraisal_ReviewCycleId')
    ALTER TABLE [prf].[Appraisal] ADD CONSTRAINT [FK_prf_Appraisal_ReviewCycleId] FOREIGN KEY ([ReviewCycleId]) REFERENCES [prf].[ReviewCycle] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Appraisal_ReviewerUserId')
    ALTER TABLE [prf].[Appraisal] ADD CONSTRAINT [FK_prf_Appraisal_ReviewerUserId] FOREIGN KEY ([ReviewerUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Appraisal_ApprovalRequestId')
    ALTER TABLE [prf].[Appraisal] ADD CONSTRAINT [FK_prf_Appraisal_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_AppraisalRating_CompanyId')
    ALTER TABLE [prf].[AppraisalRating] ADD CONSTRAINT [FK_prf_AppraisalRating_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_AppraisalRating_AppraisalId')
    ALTER TABLE [prf].[AppraisalRating] ADD CONSTRAINT [FK_prf_AppraisalRating_AppraisalId] FOREIGN KEY ([AppraisalId]) REFERENCES [prf].[Appraisal] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_AppraisalRating_RatedByUserId')
    ALTER TABLE [prf].[AppraisalRating] ADD CONSTRAINT [FK_prf_AppraisalRating_RatedByUserId] FOREIGN KEY ([RatedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Goal_CompanyId')
    ALTER TABLE [prf].[Goal] ADD CONSTRAINT [FK_prf_Goal_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Goal_EmployeeId')
    ALTER TABLE [prf].[Goal] ADD CONSTRAINT [FK_prf_Goal_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Goal_AppraisalId')
    ALTER TABLE [prf].[Goal] ADD CONSTRAINT [FK_prf_Goal_AppraisalId] FOREIGN KEY ([AppraisalId]) REFERENCES [prf].[Appraisal] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Kpi_CompanyId')
    ALTER TABLE [prf].[Kpi] ADD CONSTRAINT [FK_prf_Kpi_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Kpi_DepartmentId')
    ALTER TABLE [prf].[Kpi] ADD CONSTRAINT [FK_prf_Kpi_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_Kpi_DesignationId')
    ALTER TABLE [prf].[Kpi] ADD CONSTRAINT [FK_prf_Kpi_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_ContinuousFeedback_CompanyId')
    ALTER TABLE [prf].[ContinuousFeedback] ADD CONSTRAINT [FK_prf_ContinuousFeedback_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_ContinuousFeedback_SenderEmployeeId')
    ALTER TABLE [prf].[ContinuousFeedback] ADD CONSTRAINT [FK_prf_ContinuousFeedback_SenderEmployeeId] FOREIGN KEY ([SenderEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_prf_ContinuousFeedback_ReceiverEmployeeId')
    ALTER TABLE [prf].[ContinuousFeedback] ADD CONSTRAINT [FK_prf_ContinuousFeedback_ReceiverEmployeeId] FOREIGN KEY ([ReceiverEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingProgram_CompanyId')
    ALTER TABLE [trn].[TrainingProgram] ADD CONSTRAINT [FK_trn_TrainingProgram_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingProgram_TrainerEmployeeId')
    ALTER TABLE [trn].[TrainingProgram] ADD CONSTRAINT [FK_trn_TrainingProgram_TrainerEmployeeId] FOREIGN KEY ([TrainerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingEnrollment_CompanyId')
    ALTER TABLE [trn].[TrainingEnrollment] ADD CONSTRAINT [FK_trn_TrainingEnrollment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingEnrollment_EmployeeId')
    ALTER TABLE [trn].[TrainingEnrollment] ADD CONSTRAINT [FK_trn_TrainingEnrollment_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingEnrollment_TrainingProgramId')
    ALTER TABLE [trn].[TrainingEnrollment] ADD CONSTRAINT [FK_trn_TrainingEnrollment_TrainingProgramId] FOREIGN KEY ([TrainingProgramId]) REFERENCES [trn].[TrainingProgram] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_trn_TrainingEnrollment_ApprovalRequestId')
    ALTER TABLE [trn].[TrainingEnrollment] ADD CONSTRAINT [FK_trn_TrainingEnrollment_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskSlaPolicy_CompanyId')
    ALTER TABLE [hlp].[HelpDeskSlaPolicy] ADD CONSTRAINT [FK_hlp_HelpDeskSlaPolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicket_CompanyId')
    ALTER TABLE [hlp].[HelpDeskTicket] ADD CONSTRAINT [FK_hlp_HelpDeskTicket_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicket_EmployeeId')
    ALTER TABLE [hlp].[HelpDeskTicket] ADD CONSTRAINT [FK_hlp_HelpDeskTicket_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicket_AssignedToUserId')
    ALTER TABLE [hlp].[HelpDeskTicket] ADD CONSTRAINT [FK_hlp_HelpDeskTicket_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicketComment_CompanyId')
    ALTER TABLE [hlp].[HelpDeskTicketComment] ADD CONSTRAINT [FK_hlp_HelpDeskTicketComment_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicketComment_HelpDeskTicketId')
    ALTER TABLE [hlp].[HelpDeskTicketComment] ADD CONSTRAINT [FK_hlp_HelpDeskTicketComment_HelpDeskTicketId] FOREIGN KEY ([HelpDeskTicketId]) REFERENCES [hlp].[HelpDeskTicket] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicketComment_AuthorEmployeeId')
    ALTER TABLE [hlp].[HelpDeskTicketComment] ADD CONSTRAINT [FK_hlp_HelpDeskTicketComment_AuthorEmployeeId] FOREIGN KEY ([AuthorEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_HelpDeskTicketComment_AuthorUserId')
    ALTER TABLE [hlp].[HelpDeskTicketComment] ADD CONSTRAINT [FK_hlp_HelpDeskTicketComment_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_hlp_KnowledgeBaseArticle_CompanyId')
    ALTER TABLE [hlp].[KnowledgeBaseArticle] ADD CONSTRAINT [FK_hlp_KnowledgeBaseArticle_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Survey_CompanyId')
    ALTER TABLE [svy].[Survey] ADD CONSTRAINT [FK_svy_Survey_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Survey_TargetDepartmentId')
    ALTER TABLE [svy].[Survey] ADD CONSTRAINT [FK_svy_Survey_TargetDepartmentId] FOREIGN KEY ([TargetDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Survey_TargetDesignationId')
    ALTER TABLE [svy].[Survey] ADD CONSTRAINT [FK_svy_Survey_TargetDesignationId] FOREIGN KEY ([TargetDesignationId]) REFERENCES [org].[Designation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyQuestion_CompanyId')
    ALTER TABLE [svy].[SurveyQuestion] ADD CONSTRAINT [FK_svy_SurveyQuestion_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyQuestion_SurveyId')
    ALTER TABLE [svy].[SurveyQuestion] ADD CONSTRAINT [FK_svy_SurveyQuestion_SurveyId] FOREIGN KEY ([SurveyId]) REFERENCES [svy].[Survey] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyResponse_CompanyId')
    ALTER TABLE [svy].[SurveyResponse] ADD CONSTRAINT [FK_svy_SurveyResponse_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyResponse_SurveyId')
    ALTER TABLE [svy].[SurveyResponse] ADD CONSTRAINT [FK_svy_SurveyResponse_SurveyId] FOREIGN KEY ([SurveyId]) REFERENCES [svy].[Survey] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyResponse_EmployeeId')
    ALTER TABLE [svy].[SurveyResponse] ADD CONSTRAINT [FK_svy_SurveyResponse_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyAnswer_CompanyId')
    ALTER TABLE [svy].[SurveyAnswer] ADD CONSTRAINT [FK_svy_SurveyAnswer_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyAnswer_SurveyResponseId')
    ALTER TABLE [svy].[SurveyAnswer] ADD CONSTRAINT [FK_svy_SurveyAnswer_SurveyResponseId] FOREIGN KEY ([SurveyResponseId]) REFERENCES [svy].[SurveyResponse] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_SurveyAnswer_SurveyQuestionId')
    ALTER TABLE [svy].[SurveyAnswer] ADD CONSTRAINT [FK_svy_SurveyAnswer_SurveyQuestionId] FOREIGN KEY ([SurveyQuestionId]) REFERENCES [svy].[SurveyQuestion] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Announcement_CompanyId')
    ALTER TABLE [svy].[Announcement] ADD CONSTRAINT [FK_svy_Announcement_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Announcement_TargetDepartmentId')
    ALTER TABLE [svy].[Announcement] ADD CONSTRAINT [FK_svy_Announcement_TargetDepartmentId] FOREIGN KEY ([TargetDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Announcement_TargetBranchId')
    ALTER TABLE [svy].[Announcement] ADD CONSTRAINT [FK_svy_Announcement_TargetBranchId] FOREIGN KEY ([TargetBranchId]) REFERENCES [org].[Branch] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_svy_Announcement_PublishedByUserId')
    ALTER TABLE [svy].[Announcement] ADD CONSTRAINT [FK_svy_Announcement_PublishedByUserId] FOREIGN KEY ([PublishedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_JobPosting_CompanyId')
    ALTER TABLE [rec].[JobPosting] ADD CONSTRAINT [FK_rec_JobPosting_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_JobPosting_DepartmentId')
    ALTER TABLE [rec].[JobPosting] ADD CONSTRAINT [FK_rec_JobPosting_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_JobPosting_DesignationId')
    ALTER TABLE [rec].[JobPosting] ADD CONSTRAINT [FK_rec_JobPosting_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_JobPosting_BranchId')
    ALTER TABLE [rec].[JobPosting] ADD CONSTRAINT [FK_rec_JobPosting_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Candidate_CompanyId')
    ALTER TABLE [rec].[Candidate] ADD CONSTRAINT [FK_rec_Candidate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Candidate_JobPostingId')
    ALTER TABLE [rec].[Candidate] ADD CONSTRAINT [FK_rec_Candidate_JobPostingId] FOREIGN KEY ([JobPostingId]) REFERENCES [rec].[JobPosting] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Candidate_ResumeFileId')
    ALTER TABLE [rec].[Candidate] ADD CONSTRAINT [FK_rec_Candidate_ResumeFileId] FOREIGN KEY ([ResumeFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateDocument_CompanyId')
    ALTER TABLE [rec].[CandidateDocument] ADD CONSTRAINT [FK_rec_CandidateDocument_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateDocument_CandidateId')
    ALTER TABLE [rec].[CandidateDocument] ADD CONSTRAINT [FK_rec_CandidateDocument_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateDocument_FileStorageId')
    ALTER TABLE [rec].[CandidateDocument] ADD CONSTRAINT [FK_rec_CandidateDocument_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateResumeIndex_CompanyId')
    ALTER TABLE [rec].[CandidateResumeIndex] ADD CONSTRAINT [FK_rec_CandidateResumeIndex_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateResumeIndex_CandidateId')
    ALTER TABLE [rec].[CandidateResumeIndex] ADD CONSTRAINT [FK_rec_CandidateResumeIndex_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_CandidateResumeIndex_FileStorageId')
    ALTER TABLE [rec].[CandidateResumeIndex] ADD CONSTRAINT [FK_rec_CandidateResumeIndex_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Interview_CompanyId')
    ALTER TABLE [rec].[Interview] ADD CONSTRAINT [FK_rec_Interview_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Interview_CandidateId')
    ALTER TABLE [rec].[Interview] ADD CONSTRAINT [FK_rec_Interview_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_Interview_InterviewerUserId')
    ALTER TABLE [rec].[Interview] ADD CONSTRAINT [FK_rec_Interview_InterviewerUserId] FOREIGN KEY ([InterviewerUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_OfferLetter_CompanyId')
    ALTER TABLE [rec].[OfferLetter] ADD CONSTRAINT [FK_rec_OfferLetter_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_OfferLetter_CandidateId')
    ALTER TABLE [rec].[OfferLetter] ADD CONSTRAINT [FK_rec_OfferLetter_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_OfferLetter_DesignationId')
    ALTER TABLE [rec].[OfferLetter] ADD CONSTRAINT [FK_rec_OfferLetter_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_OfferLetter_DepartmentId')
    ALTER TABLE [rec].[OfferLetter] ADD CONSTRAINT [FK_rec_OfferLetter_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_rec_OfferLetter_DocumentFileId')
    ALTER TABLE [rec].[OfferLetter] ADD CONSTRAINT [FK_rec_OfferLetter_DocumentFileId] FOREIGN KEY ([DocumentFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_Onboarding_CompanyId')
    ALTER TABLE [onb].[Onboarding] ADD CONSTRAINT [FK_onb_Onboarding_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_Onboarding_EmployeeId')
    ALTER TABLE [onb].[Onboarding] ADD CONSTRAINT [FK_onb_Onboarding_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_Onboarding_OfferLetterId')
    ALTER TABLE [onb].[Onboarding] ADD CONSTRAINT [FK_onb_Onboarding_OfferLetterId] FOREIGN KEY ([OfferLetterId]) REFERENCES [rec].[OfferLetter] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_OnboardingPerformanceReview_CompanyId')
    ALTER TABLE [onb].[OnboardingPerformanceReview] ADD CONSTRAINT [FK_onb_OnboardingPerformanceReview_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_OnboardingPerformanceReview_OnboardingId')
    ALTER TABLE [onb].[OnboardingPerformanceReview] ADD CONSTRAINT [FK_onb_OnboardingPerformanceReview_OnboardingId] FOREIGN KEY ([OnboardingId]) REFERENCES [onb].[Onboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_OnboardingPerformanceReview_ManagerEmployeeId')
    ALTER TABLE [onb].[OnboardingPerformanceReview] ADD CONSTRAINT [FK_onb_OnboardingPerformanceReview_ManagerEmployeeId] FOREIGN KEY ([ManagerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId')
    ALTER TABLE [onb].[OnboardingPerformanceReview] ADD CONSTRAINT [FK_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId] FOREIGN KEY ([ManagerSubmittedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_OnboardingPerformanceReview_HrReviewedByUserId')
    ALTER TABLE [onb].[OnboardingPerformanceReview] ADD CONSTRAINT [FK_onb_OnboardingPerformanceReview_HrReviewedByUserId] FOREIGN KEY ([HrReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplate_CompanyId')
    ALTER TABLE [onb].[InductionChecklistTemplate] ADD CONSTRAINT [FK_onb_InductionChecklistTemplate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplate_DepartmentId')
    ALTER TABLE [onb].[InductionChecklistTemplate] ADD CONSTRAINT [FK_onb_InductionChecklistTemplate_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplate_DesignationId')
    ALTER TABLE [onb].[InductionChecklistTemplate] ADD CONSTRAINT [FK_onb_InductionChecklistTemplate_DesignationId] FOREIGN KEY ([DesignationId]) REFERENCES [org].[Designation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplateItem_CompanyId')
    ALTER TABLE [onb].[InductionChecklistTemplateItem] ADD CONSTRAINT [FK_onb_InductionChecklistTemplateItem_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId')
    ALTER TABLE [onb].[InductionChecklistTemplateItem] ADD CONSTRAINT [FK_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId] FOREIGN KEY ([InductionChecklistTemplateId]) REFERENCES [onb].[InductionChecklistTemplate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplateItem_AssignedDepartmentId')
    ALTER TABLE [onb].[InductionChecklistTemplateItem] ADD CONSTRAINT [FK_onb_InductionChecklistTemplateItem_AssignedDepartmentId] FOREIGN KEY ([AssignedDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistTemplateItem_AssignedToUserId')
    ALTER TABLE [onb].[InductionChecklistTemplateItem] ADD CONSTRAINT [FK_onb_InductionChecklistTemplateItem_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_CompanyId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_EmployeeId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_OnboardingId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_OnboardingId] FOREIGN KEY ([OnboardingId]) REFERENCES [onb].[Onboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_OfferLetterId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_OfferLetterId] FOREIGN KEY ([OfferLetterId]) REFERENCES [rec].[OfferLetter] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_InductionChecklistTemplateId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_InductionChecklistTemplateId] FOREIGN KEY ([InductionChecklistTemplateId]) REFERENCES [onb].[InductionChecklistTemplate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_OwnerUserId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_OwnerUserId] FOREIGN KEY ([OwnerUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_CompletedByUserId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_CompletedByUserId] FOREIGN KEY ([CompletedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklist_CancelledByUserId')
    ALTER TABLE [onb].[InductionChecklist] ADD CONSTRAINT [FK_onb_InductionChecklist_CancelledByUserId] FOREIGN KEY ([CancelledByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_CompanyId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_InductionChecklistId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_InductionChecklistId] FOREIGN KEY ([InductionChecklistId]) REFERENCES [onb].[InductionChecklist] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_TemplateItemId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_TemplateItemId] FOREIGN KEY ([TemplateItemId]) REFERENCES [onb].[InductionChecklistTemplateItem] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_AssignedDepartmentId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_AssignedDepartmentId] FOREIGN KEY ([AssignedDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_AssignedToUserId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_EvidenceFileId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_EvidenceFileId] FOREIGN KEY ([EvidenceFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistItem_CompletedByUserId')
    ALTER TABLE [onb].[InductionChecklistItem] ADD CONSTRAINT [FK_onb_InductionChecklistItem_CompletedByUserId] FOREIGN KEY ([CompletedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistHistory_CompanyId')
    ALTER TABLE [onb].[InductionChecklistHistory] ADD CONSTRAINT [FK_onb_InductionChecklistHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistHistory_InductionChecklistId')
    ALTER TABLE [onb].[InductionChecklistHistory] ADD CONSTRAINT [FK_onb_InductionChecklistHistory_InductionChecklistId] FOREIGN KEY ([InductionChecklistId]) REFERENCES [onb].[InductionChecklist] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistHistory_InductionChecklistItemId')
    ALTER TABLE [onb].[InductionChecklistHistory] ADD CONSTRAINT [FK_onb_InductionChecklistHistory_InductionChecklistItemId] FOREIGN KEY ([InductionChecklistItemId]) REFERENCES [onb].[InductionChecklistItem] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_InductionChecklistHistory_ActionByUserId')
    ALTER TABLE [onb].[InductionChecklistHistory] ADD CONSTRAINT [FK_onb_InductionChecklistHistory_ActionByUserId] FOREIGN KEY ([ActionByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuiz_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingQuiz] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuiz_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingPolicy_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingPolicy] ADD CONSTRAINT [FK_onb_CandidateOnboardingPolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingVideo_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingVideo] ADD CONSTRAINT [FK_onb_CandidateOnboardingVideo_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplate_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingTemplate] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId')
    ALTER TABLE [onb].[CandidateOnboardingTemplate] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId] FOREIGN KEY ([CandidateOnboardingQuizId]) REFERENCES [onb].[CandidateOnboardingQuiz] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplatePolicy_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingTemplatePolicy] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplatePolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId')
    ALTER TABLE [onb].[CandidateOnboardingTemplatePolicy] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId] FOREIGN KEY ([CandidateOnboardingTemplateId]) REFERENCES [onb].[CandidateOnboardingTemplate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId')
    ALTER TABLE [onb].[CandidateOnboardingTemplatePolicy] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId] FOREIGN KEY ([CandidateOnboardingPolicyId]) REFERENCES [onb].[CandidateOnboardingPolicy] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplateVideo_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingTemplateVideo] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplateVideo_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId')
    ALTER TABLE [onb].[CandidateOnboardingTemplateVideo] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId] FOREIGN KEY ([CandidateOnboardingTemplateId]) REFERENCES [onb].[CandidateOnboardingTemplate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId')
    ALTER TABLE [onb].[CandidateOnboardingTemplateVideo] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId] FOREIGN KEY ([CandidateOnboardingVideoId]) REFERENCES [onb].[CandidateOnboardingVideo] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplateDocument_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingTemplateDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplateDocument_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId')
    ALTER TABLE [onb].[CandidateOnboardingTemplateDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId] FOREIGN KEY ([CandidateOnboardingTemplateId]) REFERENCES [onb].[CandidateOnboardingTemplate] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingInvitation_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD CONSTRAINT [FK_onb_CandidateOnboardingInvitation_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId')
    ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD CONSTRAINT [FK_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId] FOREIGN KEY ([CandidateOnboardingTemplateId]) REFERENCES [onb].[CandidateOnboardingTemplate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingInvitation_CandidateId')
    ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD CONSTRAINT [FK_onb_CandidateOnboardingInvitation_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [rec].[Candidate] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingInvitation_ConvertedEmployeeId')
    ALTER TABLE [onb].[CandidateOnboardingInvitation] ADD CONSTRAINT [FK_onb_CandidateOnboardingInvitation_ConvertedEmployeeId] FOREIGN KEY ([ConvertedEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingDocument_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingDocument_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingDocument_FileStorageId')
    ALTER TABLE [onb].[CandidateOnboardingDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingDocument_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingDocument_VerifiedByUserId')
    ALTER TABLE [onb].[CandidateOnboardingDocument] ADD CONSTRAINT [FK_onb_CandidateOnboardingDocument_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingPolicyAck_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingPolicyAck] ADD CONSTRAINT [FK_onb_CandidateOnboardingPolicyAck_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingPolicyAck] ADD CONSTRAINT [FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId')
    ALTER TABLE [onb].[CandidateOnboardingPolicyAck] ADD CONSTRAINT [FK_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId] FOREIGN KEY ([CandidateOnboardingPolicyId]) REFERENCES [onb].[CandidateOnboardingPolicy] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizAttempt_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingQuizAttempt] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizAttempt_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingQuizAttempt] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId')
    ALTER TABLE [onb].[CandidateOnboardingQuizAttempt] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId] FOREIGN KEY ([CandidateOnboardingQuizId]) REFERENCES [onb].[CandidateOnboardingQuiz] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizOverride_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingQuizOverride] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizOverride_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingQuizOverride] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId')
    ALTER TABLE [onb].[CandidateOnboardingQuizOverride] ADD CONSTRAINT [FK_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId] FOREIGN KEY ([CandidateOnboardingQuizId]) REFERENCES [onb].[CandidateOnboardingQuiz] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingVideoProgress_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingVideoProgress] ADD CONSTRAINT [FK_onb_CandidateOnboardingVideoProgress_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingVideoProgress] ADD CONSTRAINT [FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId')
    ALTER TABLE [onb].[CandidateOnboardingVideoProgress] ADD CONSTRAINT [FK_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId] FOREIGN KEY ([CandidateOnboardingVideoId]) REFERENCES [onb].[CandidateOnboardingVideo] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingAudit_CompanyId')
    ALTER TABLE [onb].[CandidateOnboardingAudit] ADD CONSTRAINT [FK_onb_CandidateOnboardingAudit_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId')
    ALTER TABLE [onb].[CandidateOnboardingAudit] ADD CONSTRAINT [FK_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId] FOREIGN KEY ([CandidateOnboardingInvitationId]) REFERENCES [onb].[CandidateOnboardingInvitation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_onb_CandidateOnboardingAudit_ActorUserId')
    ALTER TABLE [onb].[CandidateOnboardingAudit] ADD CONSTRAINT [FK_onb_CandidateOnboardingAudit_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingNoticePolicy_CompanyId')
    ALTER TABLE [ofb].[OffboardingNoticePolicy] ADD CONSTRAINT [FK_ofb_OffboardingNoticePolicy_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_Offboarding_CompanyId')
    ALTER TABLE [ofb].[Offboarding] ADD CONSTRAINT [FK_ofb_Offboarding_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_Offboarding_EmployeeId')
    ALTER TABLE [ofb].[Offboarding] ADD CONSTRAINT [FK_ofb_Offboarding_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_Offboarding_ManagerReviewedByUserId')
    ALTER TABLE [ofb].[Offboarding] ADD CONSTRAINT [FK_ofb_Offboarding_ManagerReviewedByUserId] FOREIGN KEY ([ManagerReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_Offboarding_ApprovalRequestId')
    ALTER TABLE [ofb].[Offboarding] ADD CONSTRAINT [FK_ofb_Offboarding_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_Offboarding_ApprovedByUserId')
    ALTER TABLE [ofb].[Offboarding] ADD CONSTRAINT [FK_ofb_Offboarding_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingAccessToken_CompanyId')
    ALTER TABLE [ofb].[OffboardingAccessToken] ADD CONSTRAINT [FK_ofb_OffboardingAccessToken_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingAccessToken_OffboardingId')
    ALTER TABLE [ofb].[OffboardingAccessToken] ADD CONSTRAINT [FK_ofb_OffboardingAccessToken_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ClearanceTask_CompanyId')
    ALTER TABLE [ofb].[ClearanceTask] ADD CONSTRAINT [FK_ofb_ClearanceTask_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ClearanceTask_OffboardingId')
    ALTER TABLE [ofb].[ClearanceTask] ADD CONSTRAINT [FK_ofb_ClearanceTask_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ClearanceTask_AssignedToUserId')
    ALTER TABLE [ofb].[ClearanceTask] ADD CONSTRAINT [FK_ofb_ClearanceTask_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ClearanceTask_CompletedByUserId')
    ALTER TABLE [ofb].[ClearanceTask] ADD CONSTRAINT [FK_ofb_ClearanceTask_CompletedByUserId] FOREIGN KEY ([CompletedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_FullAndFinalSettlement_CompanyId')
    ALTER TABLE [ofb].[FullAndFinalSettlement] ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_FullAndFinalSettlement_OffboardingId')
    ALTER TABLE [ofb].[FullAndFinalSettlement] ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_FullAndFinalSettlement_ProcessedByUserId')
    ALTER TABLE [ofb].[FullAndFinalSettlement] ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_ProcessedByUserId] FOREIGN KEY ([ProcessedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocument_CompanyId')
    ALTER TABLE [ofb].[OffboardingDocument] ADD CONSTRAINT [FK_ofb_OffboardingDocument_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocument_OffboardingId')
    ALTER TABLE [ofb].[OffboardingDocument] ADD CONSTRAINT [FK_ofb_OffboardingDocument_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocument_FileStorageId')
    ALTER TABLE [ofb].[OffboardingDocument] ADD CONSTRAINT [FK_ofb_OffboardingDocument_FileStorageId] FOREIGN KEY ([FileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocument_UploadedByUserId')
    ALTER TABLE [ofb].[OffboardingDocument] ADD CONSTRAINT [FK_ofb_OffboardingDocument_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocumentEmailLog_CompanyId')
    ALTER TABLE [ofb].[OffboardingDocumentEmailLog] ADD CONSTRAINT [FK_ofb_OffboardingDocumentEmailLog_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocumentEmailLog_OffboardingId')
    ALTER TABLE [ofb].[OffboardingDocumentEmailLog] ADD CONSTRAINT [FK_ofb_OffboardingDocumentEmailLog_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId')
    ALTER TABLE [ofb].[OffboardingDocumentEmailLog] ADD CONSTRAINT [FK_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId] FOREIGN KEY ([OffboardingDocumentId]) REFERENCES [ofb].[OffboardingDocument] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingDocumentEmailLog_SentByUserId')
    ALTER TABLE [ofb].[OffboardingDocumentEmailLog] ADD CONSTRAINT [FK_ofb_OffboardingDocumentEmailLog_SentByUserId] FOREIGN KEY ([SentByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingException_CompanyId')
    ALTER TABLE [ofb].[OffboardingException] ADD CONSTRAINT [FK_ofb_OffboardingException_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingException_OffboardingId')
    ALTER TABLE [ofb].[OffboardingException] ADD CONSTRAINT [FK_ofb_OffboardingException_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingException_ClearanceTaskId')
    ALTER TABLE [ofb].[OffboardingException] ADD CONSTRAINT [FK_ofb_OffboardingException_ClearanceTaskId] FOREIGN KEY ([ClearanceTaskId]) REFERENCES [ofb].[ClearanceTask] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingException_OwnerUserId')
    ALTER TABLE [ofb].[OffboardingException] ADD CONSTRAINT [FK_ofb_OffboardingException_OwnerUserId] FOREIGN KEY ([OwnerUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingException_ResolvedByUserId')
    ALTER TABLE [ofb].[OffboardingException] ADD CONSTRAINT [FK_ofb_OffboardingException_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingHistory_CompanyId')
    ALTER TABLE [ofb].[OffboardingHistory] ADD CONSTRAINT [FK_ofb_OffboardingHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_OffboardingHistory_OffboardingId')
    ALTER TABLE [ofb].[OffboardingHistory] ADD CONSTRAINT [FK_ofb_OffboardingHistory_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_CompanyId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_OffboardingId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_InterviewerEmployeeId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_InterviewerEmployeeId] FOREIGN KEY ([InterviewerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_ScheduledByUserId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_ScheduledByUserId] FOREIGN KEY ([ScheduledByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_PreviousInterviewerEmployeeId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_PreviousInterviewerEmployeeId] FOREIGN KEY ([PreviousInterviewerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_CancelledByUserId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_CancelledByUserId] FOREIGN KEY ([CancelledByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewFeedback_CompanyId')
    ALTER TABLE [ofb].[ExitInterviewFeedback] ADD CONSTRAINT [FK_ofb_ExitInterviewFeedback_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewFeedback_ExitInterviewId')
    ALTER TABLE [ofb].[ExitInterviewFeedback] ADD CONSTRAINT [FK_ofb_ExitInterviewFeedback_ExitInterviewId] FOREIGN KEY ([ExitInterviewId]) REFERENCES [ofb].[ExitInterview] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewFeedback_SubmittedByUserId')
    ALTER TABLE [ofb].[ExitInterviewFeedback] ADD CONSTRAINT [FK_ofb_ExitInterviewFeedback_SubmittedByUserId] FOREIGN KEY ([SubmittedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewFeedback_FinalizedByUserId')
    ALTER TABLE [ofb].[ExitInterviewFeedback] ADD CONSTRAINT [FK_ofb_ExitInterviewFeedback_FinalizedByUserId] FOREIGN KEY ([FinalizedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewHistory_CompanyId')
    ALTER TABLE [ofb].[ExitInterviewHistory] ADD CONSTRAINT [FK_ofb_ExitInterviewHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterviewHistory_ExitInterviewId')
    ALTER TABLE [ofb].[ExitInterviewHistory] ADD CONSTRAINT [FK_ofb_ExitInterviewHistory_ExitInterviewId] FOREIGN KEY ([ExitInterviewId]) REFERENCES [ofb].[ExitInterview] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_CompanyId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_OffboardingId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_OffboardingId] FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_ConfirmedByUserId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_ConfirmedByUserId] FOREIGN KEY ([ConfirmedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_RecipientEmployeeId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_RecipientEmployeeId] FOREIGN KEY ([RecipientEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_PlanFileStorageId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_PlanFileStorageId] FOREIGN KEY ([PlanFileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_PlanSubmittedByUserId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_PlanSubmittedByUserId] FOREIGN KEY ([PlanSubmittedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_ManagerReviewedByUserId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_ManagerReviewedByUserId] FOREIGN KEY ([ManagerReviewedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandover_WorkTransferByUserId')
    ALTER TABLE [ofb].[WorkHandover] ADD CONSTRAINT [FK_ofb_WorkHandover_WorkTransferByUserId] FOREIGN KEY ([WorkTransferByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverItem_CompanyId')
    ALTER TABLE [ofb].[WorkHandoverItem] ADD CONSTRAINT [FK_ofb_WorkHandoverItem_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverItem_WorkHandoverId')
    ALTER TABLE [ofb].[WorkHandoverItem] ADD CONSTRAINT [FK_ofb_WorkHandoverItem_WorkHandoverId] FOREIGN KEY ([WorkHandoverId]) REFERENCES [ofb].[WorkHandover] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverItem_CurrentOwnerEmployeeId')
    ALTER TABLE [ofb].[WorkHandoverItem] ADD CONSTRAINT [FK_ofb_WorkHandoverItem_CurrentOwnerEmployeeId] FOREIGN KEY ([CurrentOwnerEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverItem_ReceivingEmployeeId')
    ALTER TABLE [ofb].[WorkHandoverItem] ADD CONSTRAINT [FK_ofb_WorkHandoverItem_ReceivingEmployeeId] FOREIGN KEY ([ReceivingEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverRequirement_CompanyId')
    ALTER TABLE [ofb].[WorkHandoverRequirement] ADD CONSTRAINT [FK_ofb_WorkHandoverRequirement_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverRequirement_WorkHandoverItemId')
    ALTER TABLE [ofb].[WorkHandoverRequirement] ADD CONSTRAINT [FK_ofb_WorkHandoverRequirement_WorkHandoverItemId] FOREIGN KEY ([WorkHandoverItemId]) REFERENCES [ofb].[WorkHandoverItem] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverRequirementResponse_CompanyId')
    ALTER TABLE [ofb].[WorkHandoverRequirementResponse] ADD CONSTRAINT [FK_ofb_WorkHandoverRequirementResponse_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId')
    ALTER TABLE [ofb].[WorkHandoverRequirementResponse] ADD CONSTRAINT [FK_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId] FOREIGN KEY ([WorkHandoverRequirementId]) REFERENCES [ofb].[WorkHandoverRequirement] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_HrDocumentTemplate_CompanyId')
    ALTER TABLE [ofb].[HrDocumentTemplate] ADD CONSTRAINT [FK_ofb_HrDocumentTemplate_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_HrDocumentSettings_CompanyId')
    ALTER TABLE [ofb].[HrDocumentSettings] ADD CONSTRAINT [FK_ofb_HrDocumentSettings_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetCategory_CompanyId')
    ALTER TABLE [ast].[AssetCategory] ADD CONSTRAINT [FK_ast_AssetCategory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetCategory_ResponsibleDepartmentId')
    ALTER TABLE [ast].[AssetCategory] ADD CONSTRAINT [FK_ast_AssetCategory_ResponsibleDepartmentId] FOREIGN KEY ([ResponsibleDepartmentId]) REFERENCES [org].[Department] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_Asset_CompanyId')
    ALTER TABLE [ast].[Asset] ADD CONSTRAINT [FK_ast_Asset_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_Asset_AssetCategoryId')
    ALTER TABLE [ast].[Asset] ADD CONSTRAINT [FK_ast_Asset_AssetCategoryId] FOREIGN KEY ([AssetCategoryId]) REFERENCES [ast].[AssetCategory] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_Asset_InvoiceFileId')
    ALTER TABLE [ast].[Asset] ADD CONSTRAINT [FK_ast_Asset_InvoiceFileId] FOREIGN KEY ([InvoiceFileId]) REFERENCES [plt].[FileStorage] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_Asset_BranchId')
    ALTER TABLE [ast].[Asset] ADD CONSTRAINT [FK_ast_Asset_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetLicense_CompanyId')
    ALTER TABLE [ast].[AssetLicense] ADD CONSTRAINT [FK_ast_AssetLicense_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetLicense_AssetId')
    ALTER TABLE [ast].[AssetLicense] ADD CONSTRAINT [FK_ast_AssetLicense_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetDisposal_CompanyId')
    ALTER TABLE [ast].[AssetDisposal] ADD CONSTRAINT [FK_ast_AssetDisposal_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetDisposal_AssetId')
    ALTER TABLE [ast].[AssetDisposal] ADD CONSTRAINT [FK_ast_AssetDisposal_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_CompanyId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_EmployeeId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_RequestedByUserId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_ReportingManagerId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_ReportingManagerId] FOREIGN KEY ([ReportingManagerId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_ApprovalRequestId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_ApprovalRequestId] FOREIGN KEY ([ApprovalRequestId]) REFERENCES [wf].[ApprovalRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequest_ApprovedByUserId')
    ALTER TABLE [ast].[AssetRequest] ADD CONSTRAINT [FK_ast_AssetRequest_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestItem_CompanyId')
    ALTER TABLE [ast].[AssetRequestItem] ADD CONSTRAINT [FK_ast_AssetRequestItem_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestItem_AssetRequestId')
    ALTER TABLE [ast].[AssetRequestItem] ADD CONSTRAINT [FK_ast_AssetRequestItem_AssetRequestId] FOREIGN KEY ([AssetRequestId]) REFERENCES [ast].[AssetRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestItem_AssetCategoryId')
    ALTER TABLE [ast].[AssetRequestItem] ADD CONSTRAINT [FK_ast_AssetRequestItem_AssetCategoryId] FOREIGN KEY ([AssetCategoryId]) REFERENCES [ast].[AssetCategory] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestHistory_CompanyId')
    ALTER TABLE [ast].[AssetRequestHistory] ADD CONSTRAINT [FK_ast_AssetRequestHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestHistory_AssetRequestId')
    ALTER TABLE [ast].[AssetRequestHistory] ADD CONSTRAINT [FK_ast_AssetRequestHistory_AssetRequestId] FOREIGN KEY ([AssetRequestId]) REFERENCES [ast].[AssetRequest] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetRequestHistory_ProcessedByUserId')
    ALTER TABLE [ast].[AssetRequestHistory] ADD CONSTRAINT [FK_ast_AssetRequestHistory_ProcessedByUserId] FOREIGN KEY ([ProcessedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_CompanyId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_AssetId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_EmployeeId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_AssetRequestItemId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_AssetRequestItemId] FOREIGN KEY ([AssetRequestItemId]) REFERENCES [ast].[AssetRequestItem] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_AllocatedByUserId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_AllocatedByUserId] FOREIGN KEY ([AllocatedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetAllocation_ReturnApprovedByUserId')
    ALTER TABLE [ast].[AssetAllocation] ADD CONSTRAINT [FK_ast_AssetAllocation_ReturnApprovedByUserId] FOREIGN KEY ([ReturnApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetReturn_CompanyId')
    ALTER TABLE [ast].[AssetReturn] ADD CONSTRAINT [FK_ast_AssetReturn_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetReturn_AssetAllocationId')
    ALTER TABLE [ast].[AssetReturn] ADD CONSTRAINT [FK_ast_AssetReturn_AssetAllocationId] FOREIGN KEY ([AssetAllocationId]) REFERENCES [ast].[AssetAllocation] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetReturn_ReceivedByUserId')
    ALTER TABLE [ast].[AssetReturn] ADD CONSTRAINT [FK_ast_AssetReturn_ReceivedByUserId] FOREIGN KEY ([ReceivedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetTransfer_CompanyId')
    ALTER TABLE [ast].[AssetTransfer] ADD CONSTRAINT [FK_ast_AssetTransfer_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetTransfer_AssetId')
    ALTER TABLE [ast].[AssetTransfer] ADD CONSTRAINT [FK_ast_AssetTransfer_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetTransfer_FromEmployeeId')
    ALTER TABLE [ast].[AssetTransfer] ADD CONSTRAINT [FK_ast_AssetTransfer_FromEmployeeId] FOREIGN KEY ([FromEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetTransfer_ToEmployeeId')
    ALTER TABLE [ast].[AssetTransfer] ADD CONSTRAINT [FK_ast_AssetTransfer_ToEmployeeId] FOREIGN KEY ([ToEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetTransfer_ApprovedByUserId')
    ALTER TABLE [ast].[AssetTransfer] ADD CONSTRAINT [FK_ast_AssetTransfer_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetHistory_CompanyId')
    ALTER TABLE [ast].[AssetHistory] ADD CONSTRAINT [FK_ast_AssetHistory_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetHistory_AssetId')
    ALTER TABLE [ast].[AssetHistory] ADD CONSTRAINT [FK_ast_AssetHistory_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetHistory_PreviousEmployeeId')
    ALTER TABLE [ast].[AssetHistory] ADD CONSTRAINT [FK_ast_AssetHistory_PreviousEmployeeId] FOREIGN KEY ([PreviousEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetHistory_NewEmployeeId')
    ALTER TABLE [ast].[AssetHistory] ADD CONSTRAINT [FK_ast_AssetHistory_NewEmployeeId] FOREIGN KEY ([NewEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetHistory_ProcessedByUserId')
    ALTER TABLE [ast].[AssetHistory] ADD CONSTRAINT [FK_ast_AssetHistory_ProcessedByUserId] FOREIGN KEY ([ProcessedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetMaintenanceRequest_CompanyId')
    ALTER TABLE [ast].[AssetMaintenanceRequest] ADD CONSTRAINT [FK_ast_AssetMaintenanceRequest_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetMaintenanceRequest_AssetId')
    ALTER TABLE [ast].[AssetMaintenanceRequest] ADD CONSTRAINT [FK_ast_AssetMaintenanceRequest_AssetId] FOREIGN KEY ([AssetId]) REFERENCES [ast].[Asset] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ast_AssetMaintenanceRequest_ReportedByEmployeeId')
    ALTER TABLE [ast].[AssetMaintenanceRequest] ADD CONSTRAINT [FK_ast_AssetMaintenanceRequest_ReportedByEmployeeId] FOREIGN KEY ([ReportedByEmployeeId]) REFERENCES [emp].[Employee] ([Id]);
GO
