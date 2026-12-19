/* Clear Flow Member (AIPL-FLOW-MB) offboarding case data for UAT retest. Does not delete the employee. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @EmployeeId bigint;
DECLARE @OffboardingId bigint;
DECLARE @CaseNumber nvarchar(50);

SELECT TOP 1 @EmployeeId = Id
FROM emp.Employee
WHERE EmployeeCode = N'AIPL-FLOW-MB' AND IsDeleted = 0
ORDER BY Id;

IF @EmployeeId IS NULL
BEGIN
    PRINT 'FLOW_MEMBER_EMPLOYEE_NOT_FOUND';
    RETURN;
END

PRINT CONCAT('EMPLOYEE_ID=', @EmployeeId);

DECLARE ofb_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT Id, CaseNumber FROM ofb.Offboarding WHERE EmployeeId = @EmployeeId;

OPEN ofb_cursor;
FETCH NEXT FROM ofb_cursor INTO @OffboardingId, @CaseNumber;

WHILE @@FETCH_STATUS = 0
BEGIN
    PRINT CONCAT('CLEARING_CASE=', @CaseNumber, ' ID=', @OffboardingId);

    IF OBJECT_ID(N'ofb.WorkHandoverRequirementResponse', N'U') IS NOT NULL
        DELETE r FROM ofb.WorkHandoverRequirementResponse r
        INNER JOIN ofb.WorkHandoverRequirement req ON req.Id = r.WorkHandoverRequirementId
        INNER JOIN ofb.WorkHandoverItem wi ON wi.Id = req.WorkHandoverItemId
        INNER JOIN ofb.WorkHandover wh ON wh.Id = wi.WorkHandoverId
        WHERE wh.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.WorkHandoverRequirement', N'U') IS NOT NULL
        DELETE req FROM ofb.WorkHandoverRequirement req
        INNER JOIN ofb.WorkHandoverItem wi ON wi.Id = req.WorkHandoverItemId
        INNER JOIN ofb.WorkHandover wh ON wh.Id = wi.WorkHandoverId
        WHERE wh.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.WorkHandoverItem', N'U') IS NOT NULL
        DELETE i FROM ofb.WorkHandoverItem i
        INNER JOIN ofb.WorkHandover wh ON wh.Id = i.WorkHandoverId
        WHERE wh.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.WorkHandover', N'U') IS NOT NULL
        DELETE FROM ofb.WorkHandover WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.AssetHandoverItem', N'U') IS NOT NULL
        DELETE i FROM ofb.AssetHandoverItem i
        INNER JOIN ofb.AssetHandover ah ON ah.Id = i.AssetHandoverId
        WHERE ah.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.AssetHandover', N'U') IS NOT NULL
        DELETE FROM ofb.AssetHandover WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.ExitInterviewFeedback', N'U') IS NOT NULL
        DELETE f FROM ofb.ExitInterviewFeedback f
        INNER JOIN ofb.ExitInterview ei ON ei.Id = f.ExitInterviewId
        WHERE ei.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.ExitInterviewHistory', N'U') IS NOT NULL
        DELETE h FROM ofb.ExitInterviewHistory h
        INNER JOIN ofb.ExitInterview ei ON ei.Id = h.ExitInterviewId
        WHERE ei.OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.ExitInterview', N'U') IS NOT NULL
        DELETE FROM ofb.ExitInterview WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.FullAndFinalSettlement', N'U') IS NOT NULL
        DELETE FROM ofb.FullAndFinalSettlement WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.OffboardingDocumentEmailLog', N'U') IS NOT NULL
        DELETE FROM ofb.OffboardingDocumentEmailLog WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.OffboardingDocument', N'U') IS NOT NULL
        DELETE FROM ofb.OffboardingDocument WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.OffboardingException', N'U') IS NOT NULL
        DELETE FROM ofb.OffboardingException WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.OffboardingHistory', N'U') IS NOT NULL
        DELETE FROM ofb.OffboardingHistory WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.OffboardingAccessToken', N'U') IS NOT NULL
        DELETE FROM ofb.OffboardingAccessToken WHERE OffboardingId = @OffboardingId;

    IF OBJECT_ID(N'ofb.ClearanceTask', N'U') IS NOT NULL
        DELETE FROM ofb.ClearanceTask WHERE OffboardingId = @OffboardingId;

    DELETE FROM ofb.Offboarding WHERE Id = @OffboardingId;
    PRINT CONCAT('DELETED_CASE=', @CaseNumber);

    FETCH NEXT FROM ofb_cursor INTO @OffboardingId, @CaseNumber;
END

CLOSE ofb_cursor;
DEALLOCATE ofb_cursor;

-- Reactivate employee + linked login for retest
UPDATE emp.Employee
SET IsActive = 1,
    EmploymentStatus = N'Active',
    ModifiedDate = SYSUTCDATETIME()
WHERE Id = @EmployeeId;

UPDATE sec.[User]
SET IsActive = 1,
    FailedAccessCount = 0,
    LockoutEndDate = NULL,
    MustChangePassword = 0,
    ModifiedDate = SYSUTCDATETIME()
WHERE EmployeeId = @EmployeeId AND IsDeleted = 0;

SELECT e.Id AS EmployeeId, e.EmployeeCode, e.IsActive AS EmployeeActive, e.EmploymentStatus,
       u.Id AS UserId, u.Email, u.IsActive AS UserActive
FROM emp.Employee e
LEFT JOIN sec.[User] u ON u.EmployeeId = e.Id AND u.IsDeleted = 0
WHERE e.Id = @EmployeeId;

SELECT COUNT(*) AS RemainingOffboardingRows
FROM ofb.Offboarding
WHERE EmployeeId = @EmployeeId;
GO
