-- uatHRMS: enable web check-in/out for approved WFH rows that cover company-local today.
-- Run in SSMS against uatHRMS after manager approval if Check in/out still missing (legacy rows).

DECLARE @Today date = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'India Standard Time' AS date);

UPDATE r
SET AllowWebPunch = 1,
    ModifiedDate = SYSUTCDATETIME()
FROM att.AttendanceRegularization r
WHERE r.IsDeleted = 0
  AND r.AllowWebPunch = 0
  AND r.Status IN (N'Approved', N'Verified')
  AND REPLACE(REPLACE(REPLACE(LOWER(LTRIM(RTRIM(r.RegularizationType))), N' ', N''), N'-', N''), N'_', N'')
      IN (N'workfromhome', N'wfh')
  AND r.AttendanceDate <= @Today
  AND ISNULL(r.EndDate, r.AttendanceDate) >= @Today;

SELECT @@ROWCOUNT AS RowsUpdated;
