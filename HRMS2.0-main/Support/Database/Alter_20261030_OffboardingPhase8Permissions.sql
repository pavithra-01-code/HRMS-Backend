/* Phase 8: seed Offboarding permissions introduced in Phases 6F–7 (idempotent). */
;WITH p(Code, Name, Description) AS (
    SELECT v.Code, v.Name, v.Description
    FROM (VALUES
        (N'Offboarding.RecordPayment', N'Record Offboarding Payment', N'Record Finance payment on final settlement'),
        (N'Offboarding.ViewDeactivationReadiness', N'View Offboarding Deactivation Readiness', N'View account deactivation readiness checklist'),
        (N'Offboarding.DeactivateAccount', N'Deactivate Offboarding Account', N'Deactivate employee login during offboarding closure'),
        (N'Offboarding.Complete', N'Complete Offboarding', N'Complete / close an offboarding case'),
        (N'Offboarding.ApproveException', N'Approve Offboarding Exception', N'Approve privileged settlement or deactivation exceptions')
    ) v(Code, Name, Description)
)
INSERT INTO [sec].[Permission] ([Code], [Name], [Module], [Description])
SELECT p.Code, p.Name, N'Offboarding', p.Description
FROM p
WHERE NOT EXISTS (SELECT 1 FROM [sec].[Permission] x WHERE x.[Code] = p.Code);
GO

/* Grant new permissions to existing Super Admin roles (company-scoped). */
INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
SELECT r.[CompanyId], r.[Id], p.[Id]
FROM [sec].[Role] r
CROSS JOIN [sec].[Permission] p
WHERE r.[NormalizedName] = N'SUPER ADMIN'
  AND r.[IsDeleted] = 0
  AND p.[Code] IN (
      N'Offboarding.RecordPayment',
      N'Offboarding.ViewDeactivationReadiness',
      N'Offboarding.DeactivateAccount',
      N'Offboarding.Complete',
      N'Offboarding.ApproveException')
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[RolePermission] rp
      WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);
GO
