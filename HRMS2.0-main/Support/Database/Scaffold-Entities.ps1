<#
.SYNOPSIS
  Regenerates EF Core entities and the DbContext from the database (database-first).
.DESCRIPTION
  Run after Apply-Schema.ps1 and after every Alter_*.sql. Generated files must not be edited by hand;
  hand-written code goes in partial classes (see docs/BACKEND_DESIGN.md).
  Requires: dotnet-ef tool, and a Backend project that references Microsoft.EntityFrameworkCore.SqlServer
  and Microsoft.EntityFrameworkCore.Design.
.EXAMPLE
  .\Scaffold-Entities.ps1 -Server localhost -Database uatHRMS
  .\Scaffold-Entities.ps1 -Server localhost -Database uatHRMS -User sa   # password read from SQLCMDPASSWORD
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Database,
    [string]$User,
    [string]$Project = (Join-Path $PSScriptRoot '..\..')
)

$ErrorActionPreference = 'Stop'

$auth = if ($User) { "User Id=$User;Password=$env:SQLCMDPASSWORD;" } else { 'Integrated Security=True;' }
$connection = "Server=$Server;Database=$Database;${auth}TrustServerCertificate=True;Encrypt=True"

$schemas = 'org','sec','plt','wf','emp','att','lve','pay','exp','prf','trn','hlp','svy','rec','onb','ofb','ast','rpt'
$schemaArgs = $schemas | ForEach-Object { '--schema'; $_ }

dotnet ef dbcontext scaffold $connection Microsoft.EntityFrameworkCore.SqlServer `
    --project $Project `
    --context HrmsDbContext `
    --context-dir DBContext `
    --output-dir Entities `
    --namespace Hrms.Entities `
    --context-namespace Hrms.DBContext `
    --data-annotations `
    --no-onconfiguring `
    --force `
    @schemaArgs

if ($LASTEXITCODE -ne 0) { throw "Scaffold failed with exit code $LASTEXITCODE" }

# Generated files must declare a nullable context or CS8669 fails under <Nullable>enable</Nullable>.
$generated = @(
    Get-ChildItem (Join-Path $Project 'Entities\*.cs')
    Get-Item (Join-Path $Project 'DBContext\HrmsDbContext.cs') -ErrorAction SilentlyContinue
)
foreach ($file in $generated) {
    $text = [System.IO.File]::ReadAllText($file.FullName)
    if ($text -notmatch '(?m)^#nullable') {
        [System.IO.File]::WriteAllText($file.FullName, "#nullable enable`r`n" + $text)
    }
}

Write-Host "Scaffold complete. Review 'git diff' before committing." -ForegroundColor Green
