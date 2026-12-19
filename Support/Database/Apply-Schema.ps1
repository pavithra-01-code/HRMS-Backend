<#
.SYNOPSIS
    Applies the HRMS database scripts, in file-name order, to an EXISTING (empty) database.
.EXAMPLE
    ./Apply-Schema.ps1 -Server "localhost" -Database "uatHRMS"                       # Windows authentication
    ./Apply-Schema.ps1 -Server "10.0.0.5" -Database "uatHRMS" -User "sa" -Password $env:HRMS_SQL_PASSWORD -IncludeSeed
.NOTES
    Every script is idempotent, so the runner can be executed repeatedly.
    Order: numbered scripts (000..900) by name, then Alter_YYYYMMDD_*.sql by name.
    -IncludeSeed  also runs 900_SeedReference.sql (permission catalogue + uspSeedCompanyDefaults).
    -IncludeRls   also runs 820_RowLevelSecurity.sql (creates the tenant policy in the DISABLED state).
#>
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Database,
    [string]$User,
    [string]$Password,
    [switch]$IncludeSeed,
    [switch]$IncludeRls
)

$ErrorActionPreference = 'Stop'
$sqlcmd = (Get-Command sqlcmd -ErrorAction Stop).Source

if ($User) { $env:SQLCMDPASSWORD = $Password }

$all     = Get-ChildItem -Path $PSScriptRoot -Filter '*.sql'
$base    = $all | Where-Object { $_.Name -match '^\d{3}_' } | Sort-Object Name
$alters  = $all | Where-Object { $_.Name -like 'Alter_*' } | Sort-Object Name
$files   = @($base) + @($alters)
foreach ($f in $files) {
    if ($f.Name -like '820_*' -and -not $IncludeRls) { Write-Host "skip  $($f.Name)"; continue }
    if ($f.Name -like '900_*' -and -not $IncludeSeed) { Write-Host "skip  $($f.Name)"; continue }

    $args = @('-S', $Server, '-d', $Database, '-b', '-I', '-C', '-i', $f.FullName)
    if ($User) { $args += @('-U', $User, '-P', $Password) } else { $args += '-E' }

    Write-Host "apply $($f.Name)"
    & $sqlcmd @args
    if ($LASTEXITCODE -ne 0) { throw "Script failed: $($f.Name)" }
}
Write-Host 'Schema applied.'
