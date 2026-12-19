SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Reporting views. Screens that need 3+ joins read from a view so C# LINQ stays a single Where/Select.
-- All views are tenant-safe: they expose CompanyId and filter soft-deleted rows.

CREATE OR ALTER VIEW [rpt].[vEmployeeDirectory]
AS
SELECT  e.[Id]                       AS [EmployeeId],
        e.[PublicId],
        e.[CompanyId],
        e.[EmployeeCode],
        e.[FirstName],
        e.[LastName],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [FullName],
        e.[WorkEmail],
        e.[Phone],
        e.[JoinDate],
        e.[EmploymentType],
        e.[EmploymentStatus],
        e.[DepartmentId],
        d.[Name]                     AS [DepartmentName],
        e.[DesignationId],
        g.[Name]                     AS [DesignationName],
        e.[BranchId],
        b.[Name]                     AS [BranchName],
        e.[ReportingManagerId],
        CONCAT(m.[FirstName], N' ', m.[LastName]) AS [ReportingManagerName]
FROM    [emp].[Employee] e
LEFT JOIN [org].[Department]  d ON d.[Id] = e.[DepartmentId]
LEFT JOIN [org].[Designation] g ON g.[Id] = e.[DesignationId]
LEFT JOIN [org].[Branch]      b ON b.[Id] = e.[BranchId]
LEFT JOIN [emp].[Employee]    m ON m.[Id] = e.[ReportingManagerId] AND m.[IsDeleted] = 0
WHERE   e.[IsDeleted] = 0;
GO

CREATE OR ALTER VIEW [rpt].[vLeaveBalanceSummary]
AS
SELECT  lb.[Id]                      AS [LeaveBalanceId],
        lb.[CompanyId],
        lb.[EmployeeId],
        e.[EmployeeCode],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [EmployeeName],
        lb.[LeaveTypeId],
        lt.[Code]                    AS [LeaveTypeCode],
        lt.[Name]                    AS [LeaveTypeName],
        lb.[BalanceYear],
        lb.[EntitledDays],
        lb.[CarriedForwardDays],
        lb.[UsedDays],
        lb.[RemainingDays]
FROM    [lve].[LeaveBalance] lb
JOIN    [emp].[Employee]  e  ON e.[Id]  = lb.[EmployeeId]
JOIN    [lve].[LeaveType] lt ON lt.[Id] = lb.[LeaveTypeId]
WHERE   lb.[IsDeleted] = 0 AND e.[IsDeleted] = 0;
GO

CREATE OR ALTER VIEW [rpt].[vLeaveCalendar]
AS
SELECT  d.[LeaveDate],
        r.[CompanyId],
        r.[Id]                       AS [LeaveRequestId],
        r.[EmployeeId],
        e.[EmployeeCode],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [EmployeeName],
        e.[DepartmentId],
        r.[LeaveTypeId],
        lt.[Name]                    AS [LeaveTypeName],
        d.[DayType],
        d.[Unit],
        r.[Status]
FROM    [lve].[LeaveRequestDay] d
JOIN    [lve].[LeaveRequest]    r  ON r.[Id]  = d.[LeaveRequestId]
JOIN    [emp].[Employee]        e  ON e.[Id]  = r.[EmployeeId]
JOIN    [lve].[LeaveType]       lt ON lt.[Id] = r.[LeaveTypeId]
WHERE   d.[IsDeleted] = 0 AND r.[IsDeleted] = 0 AND e.[IsDeleted] = 0;
GO

CREATE OR ALTER VIEW [rpt].[vAttendanceDaily]
AS
SELECT  a.[Id]                       AS [AttendanceId],
        a.[CompanyId],
        a.[EmployeeId],
        e.[EmployeeCode],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [EmployeeName],
        e.[DepartmentId],
        a.[AttendanceDate],
        a.[ShiftId],
        s.[Name]                     AS [ShiftName],
        a.[FirstCheckIn],
        a.[LastCheckOut],
        a.[Status],
        a.[WorkHours],
        a.[OvertimeHours],
        a.[LateMinutes],
        a.[Source]
FROM    [att].[Attendance] a
JOIN    [emp].[Employee]   e ON e.[Id] = a.[EmployeeId]
LEFT JOIN [att].[Shift]    s ON s.[Id] = a.[ShiftId]
WHERE   a.[IsDeleted] = 0 AND e.[IsDeleted] = 0;
GO

CREATE OR ALTER VIEW [rpt].[vPayslipList]
AS
SELECT  p.[Id]                       AS [PayslipId],
        p.[CompanyId],
        l.[EmployeeId],
        e.[EmployeeCode],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [EmployeeName],
        r.[Id]                       AS [PayrollRunId],
        r.[RunCode],
        r.[PayrollMonth],
        r.[PayrollYear],
        r.[CurrencyCode],
        l.[GrossAmount],
        l.[TotalDeductions],
        l.[NetAmount],
        p.[Status],
        p.[PublishedDate]
FROM    [pay].[Payslip]     p
JOIN    [pay].[PayrollLine] l ON l.[Id] = p.[PayrollLineId]
JOIN    [pay].[PayrollRun]  r ON r.[Id] = l.[PayrollRunId]
JOIN    [emp].[Employee]    e ON e.[Id] = l.[EmployeeId]
WHERE   p.[IsDeleted] = 0 AND r.[IsDeleted] = 0;
GO
