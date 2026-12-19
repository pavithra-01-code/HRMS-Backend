/* Phase 8.1: seed desk-scoped Offboarding module permissions (idempotent). */
;WITH p(Code, Name, Description) AS (
    SELECT v.Code, v.Name, v.Description
    FROM (VALUES
        (N'Offboarding.ManageAssets', N'Manage Offboarding Assets', N'Manage asset handover and evidence during offboarding'),
        (N'Offboarding.ManageFeedback', N'Manage Offboarding Feedback', N'Assign and manage exit feedback forms'),
        (N'Offboarding.GenerateLetter', N'Generate Offboarding Letters', N'Generate and preview exit letters'),
        (N'Offboarding.ApproveLetter', N'Approve Offboarding Letters', N'Approve and publish exit letters'),
        (N'Offboarding.ManageSettlement', N'Manage Offboarding Settlement', N'Edit and submit final settlement (not Finance payment)')
    ) v(Code, Name, Description)
)
INSERT INTO [sec].[Permission] ([Code], [Name], [Module], [Description])
SELECT p.Code, p.Name, N'Offboarding', p.Description
FROM p
WHERE NOT EXISTS (SELECT 1 FROM [sec].[Permission] x WHERE x.[Code] = p.Code);
GO

INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
SELECT r.[CompanyId], r.[Id], p.[Id]
FROM [sec].[Role] r
CROSS JOIN [sec].[Permission] p
WHERE r.[NormalizedName] = N'SUPER ADMIN'
  AND r.[IsDeleted] = 0
  AND p.[Code] IN (
      N'Offboarding.ManageAssets',
      N'Offboarding.ManageFeedback',
      N'Offboarding.GenerateLetter',
      N'Offboarding.ApproveLetter',
      N'Offboarding.ManageSettlement')
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[RolePermission] rp
      WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);
GO
