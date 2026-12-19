"""Generate Seed_UaePayrollMasterEmployees_FromDump.sql from the payroll master CSV."""
from __future__ import annotations

import csv
import re
from pathlib import Path

src = Path(
    r"c:\Users\Atm-it083\.cursor\projects\c-source-Hrms2-0\attachments"
    r"\b7be7212-d8ae-4e54-a79d-7c4eca2dd892"
    r"\payroll-master_202611_20261123141002__1__PayrollMaster_.csv"
)
out = Path(__file__).with_name("Seed_UaePayrollMasterEmployees_FromDump.sql")

le_map = {
    "Aetram Finserv LLC": "FINSERV-AE",
    "Aetram Bullion Trading LLC": "BULLION-AE",
    "Aetram Trades FZCO": "TRADES-AE",
    "Aetram Corporate Services Provider LLC": "AETRAM-AE",
}

dept_map = {
    "Sales": "Sales",
    "Administration": "HR",
    "Finance & Accounts": "Finance",
    "IT Support": "Engineering",
    "Marketing": "Operations",
    "Legal and Compliance Department": "Compliance",
    "Human Resources": "HR",
}


def split_name(full: str) -> tuple[str, str]:
    full = (full or "").strip()
    if not full:
        return "Unknown", "Employee"
    parts = full.split()
    if len(parts) == 1:
        return parts[0][:100], parts[0][:100]
    return parts[0][:100], " ".join(parts[1:])[:100]


def esc(value: str) -> str:
    return (value or "").replace("'", "''")


def parse_date(value: str) -> str:
    value = (value or "").strip()
    if re.match(r"^\d{4}-\d{2}-\d{2}$", value):
        return value
    return "2025-01-01"


with src.open(encoding="cp1252") as handle:
    next(handle)  # title row
    rows = list(csv.DictReader(handle))

lines: list[str] = [
    "-- Seed UAE employees from Payroll Master dump (Nov 2026).",
    "-- Tenant: ABS CompanyId=26 / AETRAM Global Group; LE codes FINSERV-AE, BULLION-AE, TRADES-AE, AETRAM-AE.",
    "-- Idempotent by Employee.PublicId (EmployeeGuid) and EmployeeCode.",
    "SET NOCOUNT ON;",
    "SET XACT_ABORT ON;",
    "SET QUOTED_IDENTIFIER ON;",
    "SET ANSI_NULLS ON;",
    "BEGIN TRAN;",
    "",
    "DECLARE @CompanyId bigint = (SELECT TOP 1 CompanyId FROM gp.Organization WHERE Code=N'AETRAM-GLOBAL' AND IsDeleted=0 ORDER BY Id);",
    "IF @CompanyId IS NULL BEGIN RAISERROR('AETRAM-GLOBAL tenant company was not found.', 16, 1); ROLLBACK TRAN; RETURN; END;",
    "DECLARE @OrgId bigint = (SELECT TOP 1 Id FROM gp.Organization WHERE CompanyId=@CompanyId AND Code=N'AETRAM-GLOBAL' AND IsDeleted=0);",
    "IF @OrgId IS NULL BEGIN RAISERROR('AETRAM-GLOBAL organization was not found.', 16, 1); ROLLBACK TRAN; RETURN; END;",
    "",
    "DECLARE @LeFinserv bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'FINSERV-AE' AND IsDeleted=0);",
    "DECLARE @LeBullion bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'BULLION-AE' AND IsDeleted=0);",
    "DECLARE @LeTrades bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'TRADES-AE' AND IsDeleted=0);",
    "DECLARE @LeAbsAe bigint = (SELECT Id FROM gp.LegalEntity WHERE CompanyId=@CompanyId AND Code=N'AETRAM-AE' AND IsDeleted=0);",
    "IF @LeFinserv IS NULL OR @LeBullion IS NULL OR @LeTrades IS NULL OR @LeAbsAe IS NULL",
    "BEGIN RAISERROR('Missing UAE legal entities (FINSERV-AE/BULLION-AE/TRADES-AE/AETRAM-AE).', 16, 1); ROLLBACK TRAN; RETURN; END;",
    "",
]

for dept in sorted(set(dept_map.values())):
    code = re.sub(r"[^A-Z0-9]", "", dept.upper())[:20] or "DEPT"
    lines.append(
        f"IF NOT EXISTS (SELECT 1 FROM org.Department WHERE CompanyId=@CompanyId AND Name=N'{esc(dept)}' AND IsDeleted=0)"
    )
    lines.append(
        f"    INSERT INTO org.Department (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted)"
        f" VALUES (NEWID(), @CompanyId, N'{esc(code)}', N'{esc(dept)}', 1, SYSUTCDATETIME(), 0);"
    )

lines.extend(
    [
        "",
        "IF NOT EXISTS (SELECT 1 FROM org.Designation WHERE CompanyId=@CompanyId AND Name=N'Associate' AND IsDeleted=0)",
        "    INSERT INTO org.Designation (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted)"
        " VALUES (NEWID(), @CompanyId, N'ASSOCIATE', N'Associate', 1, SYSUTCDATETIME(), 0);",
        "",
        "DECLARE @Emp TABLE (",
        "  PublicId uniqueidentifier NOT NULL,",
        "  EmployeeCode nvarchar(30) NOT NULL,",
        "  FirstName nvarchar(100) NOT NULL,",
        "  LastName nvarchar(100) NOT NULL,",
        "  Nationality nvarchar(60) NULL,",
        "  DeptName nvarchar(200) NOT NULL,",
        "  DesigName nvarchar(200) NOT NULL,",
        "  JoinDate date NOT NULL,",
        "  LeCode nvarchar(40) NOT NULL",
        ");",
        "",
        "INSERT INTO @Emp (PublicId, EmployeeCode, FirstName, LastName, Nationality, DeptName, DesigName, JoinDate, LeCode) VALUES",
    ]
)

vals: list[str] = []
for row in rows:
    le_src = (row.get("Legal Entity / Company") or "").strip()
    le_code = le_map.get(le_src)
    if not le_code:
        continue
    guid = (row.get("EmployeeGuid") or "").strip()
    code = (row.get("Employee ID") or "").strip()
    name = (row.get("Employee Name") or "").strip()
    nat = (row.get("Nationality") or "").strip() or None
    dept = dept_map.get((row.get("Department") or "").strip(), "Operations")
    desig = (row.get("Designation") or "").strip() or "Associate"
    join = parse_date(row.get("Date of Joining") or "")
    first, last = split_name(name)
    if not guid or not code:
        continue
    nat_sql = f"N'{esc(nat)}'" if nat else "NULL"
    vals.append(
        f"('{guid}', N'{esc(code)}', N'{esc(first)}', N'{esc(last)}', {nat_sql},"
        f" N'{esc(dept)}', N'{esc(desig)}', '{join}', N'{le_code}')"
    )

lines.append(",\n".join(vals) + ";")
lines.extend(
    [
        "",
        "INSERT INTO org.Designation (PublicId, CompanyId, Code, Name, IsActive, CreatedDate, IsDeleted)",
        "SELECT NEWID(), @CompanyId,",
        "  LEFT(UPPER(REPLACE(REPLACE(REPLACE(x.DesigName, ' ', ''), '/', ''), '-', '')), 20),",
        "  x.DesigName, 1, SYSUTCDATETIME(), 0",
        "FROM (SELECT DISTINCT DesigName FROM @Emp) x",
        "WHERE NOT EXISTS (",
        "  SELECT 1 FROM org.Designation d WHERE d.CompanyId=@CompanyId AND d.Name=x.DesigName AND d.IsDeleted=0);",
        "",
        "MERGE emp.Employee AS t",
        "USING (",
        "  SELECT e.*, d.Id AS DepartmentId, des.Id AS DesignationId,",
        "    CASE e.LeCode",
        "      WHEN N'FINSERV-AE' THEN @LeFinserv",
        "      WHEN N'BULLION-AE' THEN @LeBullion",
        "      WHEN N'TRADES-AE' THEN @LeTrades",
        "      ELSE @LeAbsAe END AS LegalEntityId",
        "  FROM @Emp e",
        "  INNER JOIN org.Department d ON d.CompanyId=@CompanyId AND d.Name=e.DeptName AND d.IsDeleted=0",
        "  INNER JOIN org.Designation des ON des.CompanyId=@CompanyId AND des.Name=e.DesigName AND des.IsDeleted=0",
        ") s",
        "ON t.PublicId = s.PublicId OR (t.CompanyId=@CompanyId AND t.EmployeeCode=s.EmployeeCode AND t.IsDeleted=0)",
        "WHEN MATCHED THEN UPDATE SET",
        "  t.FirstName=s.FirstName, t.LastName=s.LastName, t.Nationality=s.Nationality,",
        "  t.DepartmentId=s.DepartmentId, t.DesignationId=s.DesignationId, t.JoinDate=s.JoinDate,",
        "  t.IsDeleted=0, t.IsActive=1, t.EmploymentStatus=N'Active', t.ModifiedDate=SYSUTCDATETIME()",
        "WHEN NOT MATCHED THEN INSERT (",
        "  PublicId, CompanyId, EmployeeCode, FirstName, LastName, Nationality, DepartmentId, DesignationId,",
        "  JoinDate, EmploymentType, EmploymentStatus, IsActive, CreatedDate, IsDeleted",
        ") VALUES (",
        "  s.PublicId, @CompanyId, s.EmployeeCode, s.FirstName, s.LastName, s.Nationality, s.DepartmentId, s.DesignationId,",
        "  s.JoinDate, N'FullTime', N'Active', 1, SYSUTCDATETIME(), 0",
        ");",
        "",
        ";WITH Src AS (",
        "  SELECT emp.Id AS EmployeeId,",
        "    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion",
        "      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId,",
        "    LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail",
        "  FROM @Emp e",
        "  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0",
        ")",
        "INSERT INTO sec.GlobalIdentity (PublicId, Email, NormalizedEmail, PasswordHash, EmailVerified, IsActive, CreatedDate, IsDeleted)",
        "SELECT NEWID(), s.SynthEmail, UPPER(s.SynthEmail), NULL, 0, 1, SYSUTCDATETIME(), 0",
        "FROM Src s",
        "WHERE NOT EXISTS (",
        "  SELECT 1 FROM sec.GlobalIdentity g WHERE g.NormalizedEmail=UPPER(s.SynthEmail) AND g.IsDeleted=0);",
        "",
        ";WITH Src AS (",
        "  SELECT emp.Id AS EmployeeId,",
        "    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion",
        "      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId,",
        "    LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail",
        "  FROM @Emp e",
        "  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0",
        ")",
        "INSERT INTO sec.GlobalIdentityEmployee (PublicId, GlobalIdentityId, EmployeeId, CompanyId, LegalEntityId, CountryCode, LinkStatus, LinkedAt, IsDeleted)",
        "SELECT NEWID(), g.Id, s.EmployeeId, @CompanyId, s.LegalEntityId, N'AE', N'Verified', SYSUTCDATETIME(), 0",
        "FROM Src s",
        "INNER JOIN sec.GlobalIdentity g ON g.NormalizedEmail=UPPER(s.SynthEmail) AND g.IsDeleted=0",
        "WHERE NOT EXISTS (",
        "  SELECT 1 FROM sec.GlobalIdentityEmployee gie",
        "  WHERE gie.GlobalIdentityId=g.Id AND gie.EmployeeId=s.EmployeeId AND gie.IsDeleted=0);",
        "",
        "UPDATE gie",
        "SET gie.LegalEntityId = x.LegalEntityId, gie.CountryCode = N'AE'",
        "FROM sec.GlobalIdentityEmployee gie",
        "INNER JOIN (",
        "  SELECT emp.Id AS EmployeeId,",
        "    CASE e.LeCode WHEN N'FINSERV-AE' THEN @LeFinserv WHEN N'BULLION-AE' THEN @LeBullion",
        "      WHEN N'TRADES-AE' THEN @LeTrades ELSE @LeAbsAe END AS LegalEntityId",
        "  FROM @Emp e",
        "  INNER JOIN emp.Employee emp ON emp.PublicId=e.PublicId AND emp.CompanyId=@CompanyId AND emp.IsDeleted=0",
        ") x ON x.EmployeeId = gie.EmployeeId",
        "WHERE gie.CompanyId=@CompanyId AND gie.IsDeleted=0;",
        "",
        ";WITH Demo AS (",
        "  SELECT e.Id AS EmployeeId, LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail",
        "  FROM emp.Employee e",
        "  WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%'",
        ")",
        "INSERT INTO sec.GlobalIdentity (PublicId, Email, NormalizedEmail, PasswordHash, EmailVerified, IsActive, CreatedDate, IsDeleted)",
        "SELECT NEWID(), d.SynthEmail, UPPER(d.SynthEmail), NULL, 0, 1, SYSUTCDATETIME(), 0",
        "FROM Demo d",
        "WHERE NOT EXISTS (SELECT 1 FROM sec.GlobalIdentity g WHERE g.NormalizedEmail=UPPER(d.SynthEmail) AND g.IsDeleted=0);",
        "",
        ";WITH Demo AS (",
        "  SELECT e.Id AS EmployeeId, LOWER(e.EmployeeCode) + N'@uae.aetram.local' AS SynthEmail",
        "  FROM emp.Employee e",
        "  WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%'",
        ")",
        "INSERT INTO sec.GlobalIdentityEmployee (PublicId, GlobalIdentityId, EmployeeId, CompanyId, LegalEntityId, CountryCode, LinkStatus, LinkedAt, IsDeleted)",
        "SELECT NEWID(), g.Id, d.EmployeeId, @CompanyId, @LeAbsAe, N'AE', N'Verified', SYSUTCDATETIME(), 0",
        "FROM Demo d",
        "INNER JOIN sec.GlobalIdentity g ON g.NormalizedEmail=UPPER(d.SynthEmail) AND g.IsDeleted=0",
        "WHERE NOT EXISTS (",
        "  SELECT 1 FROM sec.GlobalIdentityEmployee gie",
        "  WHERE gie.EmployeeId=d.EmployeeId AND gie.CompanyId=@CompanyId AND gie.IsDeleted=0);",
        "",
        "UPDATE gie SET LegalEntityId=@LeAbsAe, CountryCode=N'AE'",
        "FROM sec.GlobalIdentityEmployee gie",
        "INNER JOIN emp.Employee e ON e.Id=gie.EmployeeId",
        "WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0 AND e.EmployeeCode LIKE N'UAE-DEMO-%' AND gie.IsDeleted=0;",
        "",
        "SELECT",
        "  (SELECT COUNT(*) FROM emp.Employee e INNER JOIN @Emp x ON x.PublicId=e.PublicId WHERE e.CompanyId=@CompanyId AND e.IsDeleted=0) AS SeededEmployees,",
        "  (SELECT COUNT(*) FROM sec.GlobalIdentityEmployee gie WHERE gie.CompanyId=@CompanyId AND gie.IsDeleted=0",
        "     AND gie.LegalEntityId IN (@LeFinserv,@LeBullion,@LeTrades,@LeAbsAe)) AS UaeLinkedEmployees;",
        "",
        "COMMIT TRAN;",
    ]
)

out.write_text("\n".join(lines), encoding="utf-8")
print(f"Wrote {out} with {len(vals)} employees")
