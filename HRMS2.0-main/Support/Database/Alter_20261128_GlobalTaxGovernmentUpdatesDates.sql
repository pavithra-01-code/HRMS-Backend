SET NOCOUNT ON;
UPDATE tax.ConfigRecord SET EffectiveFrom = '2026-12-01',
  PayloadJson = N'{"updateType":"TaxRateChange","notificationNumber":"Notification No. 32/2026","issuedDate":"2026-11-05","impactLevel":"High","description":"TEST ONLY — Finance Act amendments revising income-tax slabs for FY 2026-27.","proposedChange":"Replace slab schedule (TEST ONLY).","attachmentName":"Notification_32_2026.pdf","sourceUrl":""}'
WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_IND_SLABS_2627' AND IsDeleted = 0;

UPDATE tax.ConfigRecord SET EffectiveFrom = '2026-12-15',
  PayloadJson = N'{"updateType":"WithholdingTable","notificationNumber":"IRS Pub 15-T 2026","issuedDate":"2026-11-01","impactLevel":"High","description":"TEST ONLY — federal withholding table refresh.","proposedChange":"Refresh tables (TEST ONLY).","attachmentName":"IRS_15T_2026.pdf","sourceUrl":""}'
WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_USA_WH_2026' AND IsDeleted = 0;

UPDATE tax.ConfigRecord SET EffectiveFrom = '2027-01-01',
  PayloadJson = N'{"updateType":"ThresholdChange","notificationNumber":"MRA GN 2026/04","issuedDate":"2026-10-28","impactLevel":"Medium","description":"TEST ONLY — PAYE threshold revision under review.","proposedChange":"Raise threshold (TEST ONLY).","attachmentName":"MRA_GN_2026_04.pdf","sourceUrl":""}'
WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_MUS_PAYE_THR' AND IsDeleted = 0;

UPDATE tax.ConfigRecord SET EffectiveFrom = '2026-11-25',
  PayloadJson = N'{"updateType":"Compliance","notificationNumber":"GPSSA Circ. 2026-01","issuedDate":"2026-11-10","impactLevel":"High","description":"TEST ONLY — social security contribution update.","proposedChange":"Update caps (TEST ONLY).","attachmentName":"GPSSA_2026_01.pdf","sourceUrl":""}'
WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_ARE_SS_2026' AND IsDeleted = 0;

UPDATE tax.ConfigRecord SET EffectiveFrom = '2027-04-01',
  PayloadJson = N'{"updateType":"ReliefChange","notificationNumber":"Draft CBDT Note 2026","issuedDate":"2026-11-12","impactLevel":"Low","description":"TEST ONLY — draft clarification.","proposedChange":"Clarify docs (TEST ONLY).","attachmentName":"","sourceUrl":""}'
WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_IND_80C_DRAFT' AND IsDeleted = 0;

SELECT Code, EffectiveFrom, Status FROM tax.ConfigRecord WHERE ScreenKey = N'GovernmentUpdates' AND IsDeleted = 0 ORDER BY Code;
GO
