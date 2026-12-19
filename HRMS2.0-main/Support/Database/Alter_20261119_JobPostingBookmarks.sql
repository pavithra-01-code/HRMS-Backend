IF OBJECT_ID(N'rec.JobPostingBookmark', N'U') IS NULL
BEGIN
    CREATE TABLE rec.JobPostingBookmark
    (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_rec_JobPostingBookmark PRIMARY KEY,
        PublicId UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_rec_JobPostingBookmark_PublicId DEFAULT (NEWSEQUENTIALID()),
        CompanyId BIGINT NOT NULL,
        EmployeeId BIGINT NOT NULL,
        JobPostingId BIGINT NOT NULL,
        JobCode NVARCHAR(30) NOT NULL CONSTRAINT DF_rec_JobPostingBookmark_JobCode DEFAULT (N''),
        CreatedDate DATETIME2(3) NOT NULL CONSTRAINT DF_rec_JobPostingBookmark_CreatedDate DEFAULT (SYSUTCDATETIME()),
        CreatedBy BIGINT NULL,
        DeletedDate DATETIME2(3) NULL,
        DeletedBy BIGINT NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_rec_JobPostingBookmark_IsDeleted DEFAULT (0),
        VersionNo ROWVERSION NOT NULL,
        CONSTRAINT FK_rec_JobPostingBookmark_CompanyId FOREIGN KEY (CompanyId) REFERENCES org.Company(Id),
        CONSTRAINT FK_rec_JobPostingBookmark_EmployeeId FOREIGN KEY (EmployeeId) REFERENCES emp.Employee(Id),
        CONSTRAINT FK_rec_JobPostingBookmark_JobPostingId FOREIGN KEY (JobPostingId) REFERENCES rec.JobPosting(Id)
    );

    CREATE UNIQUE INDEX UX_rec_JobPostingBookmark_PublicId ON rec.JobPostingBookmark(PublicId);
    CREATE INDEX IX_rec_JobPostingBookmark_Employee ON rec.JobPostingBookmark(CompanyId, EmployeeId) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_rec_JobPostingBookmark_Employee_Posting
        ON rec.JobPostingBookmark(EmployeeId, JobPostingId) WHERE IsDeleted = 0;
END
GO
