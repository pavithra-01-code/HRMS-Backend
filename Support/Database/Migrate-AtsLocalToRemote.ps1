<#
.SYNOPSIS
  Copies ATS module data from local hrmsDev (CompanyId=1) to remote uatHRMS (CompanyId=9).
#>
param(
  [string]$LocalServer = "(localdb)\MSSQLLocalDB",
  [string]$LocalDb = "hrmsDev",
  [string]$RemoteServer = "tcp:78.46.94.121,5585",
  [string]$RemoteDb = "uatHRMS",
  [string]$RemoteUser = "svc_prod_core_88",
  [string]$RemotePassword = "tkI7A3Apk087",
  [long]$SourceCompanyId = 1,
  [long]$TargetCompanyId = 9
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Data

function Open-Sql([string]$cs) {
  $c = New-Object System.Data.SqlClient.SqlConnection $cs
  $c.Open()
  return $c
}

function Get-Dt([System.Data.SqlClient.SqlConnection]$conn, [string]$sql) {
  $da = New-Object System.Data.SqlClient.SqlDataAdapter $sql, $conn
  $dt = New-Object System.Data.DataTable
  [void]$da.Fill($dt)
  # Prevent PowerShell from unwrapping DataTable into DataRows
  return ,$dt
}

function Get-Rows([System.Data.DataTable]$dt) {
  if ($null -eq $dt) { return @() }
  return @($dt.Rows)
}

function Exec(
  [System.Data.SqlClient.SqlConnection]$conn,
  $tx,
  [string]$sql,
  [hashtable]$params,
  [switch]$Scalar
) {
  $cmd = $conn.CreateCommand()
  if ($tx) { $cmd.Transaction = $tx }
  $cmd.CommandText = $sql
  $cmd.CommandTimeout = 180
  if ($null -eq $params) { $params = @{} }
  foreach ($k in @($params.Keys)) {
    $v = $params[$k]
    if ($null -eq $v -or $v -is [DBNull]) {
      [void]$cmd.Parameters.AddWithValue($k, [DBNull]::Value)
    }
    else {
      [void]$cmd.Parameters.AddWithValue($k, $v)
    }
  }
  if ($Scalar) { return $cmd.ExecuteScalar() }
  return $cmd.ExecuteNonQuery()
}

function Get-Cell($row, [string]$col) {
  if ($null -eq $row) { return $null }
  if (-not $row.Table.Columns.Contains($col)) { return $null }
  $v = $row[$col]
  if ($null -eq $v -or $v -is [DBNull]) { return $null }
  return $v
}

function Ensure-OrgRow(
  [System.Data.SqlClient.SqlConnection]$conn, $tx, [string]$table, [string]$name, [long]$companyId
) {
  $id = Exec $conn $tx "SELECT TOP 1 Id FROM $table WHERE CompanyId=@c AND Name=@n AND IsDeleted=0" @{ c=$companyId; n=$name } -Scalar
  if ($id) { return [long]$id }
  return [long](Exec $conn $tx @"
INSERT INTO $table (PublicId, CompanyId, Name, IsActive, CreatedDate, IsDeleted)
OUTPUT INSERTED.Id VALUES (NEWID(), @c, @n, 1, SYSUTCDATETIME(), 0);
"@ @{ c=$companyId; n=$name } -Scalar)
}

function New-GuidOrKeep($v) {
  if ($null -eq $v -or $v -is [DBNull]) { return [guid]::NewGuid() }
  $g = [guid]$v
  if ($g -eq [guid]::Empty) { return [guid]::NewGuid() }
  return $g
}

$localCs = "Server=$LocalServer;Database=$LocalDb;Integrated Security=True;TrustServerCertificate=True;Encrypt=False"
$remoteCs = "Server=$RemoteServer;Database=$RemoteDb;User ID=$RemoteUser;Password=$RemotePassword;Encrypt=True;TrustServerCertificate=True;Connect Timeout=60"
$local = Open-Sql $localCs
$remote = Open-Sql $remoteCs
Write-Host "Migrating company $SourceCompanyId -> $TargetCompanyId"

$tx = $remote.BeginTransaction()
try {
  $actor = [long](Exec $remote $tx "SELECT TOP 1 Id FROM sec.[User] WHERE CompanyId=@c ORDER BY Id" @{ c=$TargetCompanyId } -Scalar)
  Write-Host "CreatedBy=$actor"

  $deptMap = @{}
  $desigMap = @{}
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT Id, Name FROM org.Department WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $deptMap[[long](Get-Cell $r 'Id')] = Ensure-OrgRow $remote $tx "org.Department" ([string](Get-Cell $r 'Name')) $TargetCompanyId
  }
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT Id, Name FROM org.Designation WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $desigMap[[long](Get-Cell $r 'Id')] = Ensure-OrgRow $remote $tx "org.Designation" ([string](Get-Cell $r 'Name')) $TargetCompanyId
  }
  Write-Host "depts=$($deptMap.Count) desigs=$($desigMap.Count)"

  # Do not name these MD/MG — md is mkdir alias and returns DirectoryInfo
  function Map-DeptId($id) {
    if ($null -eq $id -or $id -is [DBNull]) { return $null }
    $key = [long]$id
    if ($deptMap.ContainsKey($key)) { return $deptMap[$key] }
    return $null
  }
  function Map-DesigId($id) {
    if ($null -eq $id -or $id -is [DBNull]) { return $null }
    $key = [long]$id
    if ($desigMap.ContainsKey($key)) { return $desigMap[$key] }
    return $null
  }

  foreach ($sql in @(
    "DELETE FROM rec.AtsAudit WHERE CompanyId=@c",
    "DELETE FROM rec.ApplicationStageHistory WHERE EXISTS (SELECT 1 FROM rec.JobApplication a WHERE a.Id=JobApplicationId AND a.CompanyId=@c)",
    "IF OBJECT_ID('rec.CandidateDocument','U') IS NOT NULL DELETE FROM rec.CandidateDocument WHERE CompanyId=@c",
    "DELETE FROM rec.Interview WHERE CompanyId=@c",
    "DELETE FROM rec.OfferLetter WHERE CompanyId=@c",
    "DELETE FROM rec.JobApplication WHERE CompanyId=@c",
    "DELETE FROM rec.JobPostingChannel WHERE EXISTS (SELECT 1 FROM rec.JobPosting p WHERE p.Id=JobPostingId AND p.CompanyId=@c)",
    "UPDATE rec.Candidate SET JobPostingId=NULL WHERE CompanyId=@c",
    "DELETE FROM rec.JobPosting WHERE CompanyId=@c",
    "DELETE FROM rec.JobRequisition WHERE CompanyId=@c",
    "DELETE FROM rec.Candidate WHERE CompanyId=@c",
    "IF OBJECT_ID('rec.OfferLetterTemplate','U') IS NOT NULL DELETE FROM rec.OfferLetterTemplate WHERE CompanyId=@c",
    "DELETE FROM rec.AtsConfigItem WHERE CompanyId=@c"
  )) {
    try { [void](Exec $remote $tx $sql @{ c=$TargetCompanyId }) } catch { Write-Host "clear: $($_.Exception.Message)" }
  }

  $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.AtsConfigItem WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    [void](Exec $remote $tx @"
INSERT INTO rec.AtsConfigItem (PublicId,CompanyId,Category,Code,Name,PayloadJson,IsActive,SortOrder,CreatedDate,CreatedBy,IsDeleted)
VALUES (@pid,@c,@cat,@code,@name,@payload,@active,@sort,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      cat = [string](Get-Cell $r 'Category'); code = [string](Get-Cell $r 'Code'); name = [string](Get-Cell $r 'Name')
      payload = [string](Get-Cell $r 'PayloadJson'); active = [bool](Get-Cell $r 'IsActive'); sort = [int](Get-Cell $r 'SortOrder')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    })
    $n++
  }
  Write-Host "AtsConfigItem=$n"

  $jobMap = @{}; $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.JobRequisition WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $newId = [long](Exec $remote $tx @"
INSERT INTO rec.JobRequisition (PublicId,CompanyId,JobCode,Title,HiringType,Openings,Filled,DepartmentId,DesignationId,Skills,Description,PostJob,PostingLinksJson,Status,ApprovalStatus,CreatedDate,CreatedBy,IsDeleted)
OUTPUT INSERTED.Id
VALUES (@pid,@c,@code,@title,@ht,@openings,@filled,@dept,@desig,@skills,@descr,@post,@links,@status,@appr,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      code = [string](Get-Cell $r 'JobCode'); title = [string](Get-Cell $r 'Title'); ht = [string](Get-Cell $r 'HiringType')
      openings = [int](Get-Cell $r 'Openings'); filled = [int](Get-Cell $r 'Filled')
      dept = (Map-DeptId (Get-Cell $r 'DepartmentId')); desig = (Map-DesigId (Get-Cell $r 'DesignationId'))
      skills = (Get-Cell $r 'Skills'); descr = (Get-Cell $r 'Description'); post = [bool](Get-Cell $r 'PostJob')
      links = (Get-Cell $r 'PostingLinksJson'); status = [string](Get-Cell $r 'Status'); appr = [string](Get-Cell $r 'ApprovalStatus')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    } -Scalar)
    $jobMap[[long](Get-Cell $r 'Id')] = $newId
    $n++
  }
  Write-Host "JobRequisition=$n"

  $candMap = @{}; $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.Candidate WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $newId = [long](Exec $remote $tx @"
INSERT INTO rec.Candidate (PublicId,CompanyId,FirstName,LastName,Email,Phone,ExperienceYears,CurrentEmployer,ExpectedSalary,Source,Status,Notes,CreatedDate,CreatedBy,IsDeleted)
OUTPUT INSERTED.Id VALUES (@pid,@c,@fn,@ln,@email,@phone,@exp,@emp,@sal,@src,@status,@notes,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      fn = [string](Get-Cell $r 'FirstName'); ln = [string](Get-Cell $r 'LastName'); email = [string](Get-Cell $r 'Email')
      phone = (Get-Cell $r 'Phone'); exp = (Get-Cell $r 'ExperienceYears'); emp = (Get-Cell $r 'CurrentEmployer')
      sal = (Get-Cell $r 'ExpectedSalary'); src = (Get-Cell $r 'Source'); status = [string](Get-Cell $r 'Status')
      notes = (Get-Cell $r 'Notes'); cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    } -Scalar)
    $candMap[[long](Get-Cell $r 'Id')] = $newId
    $n++
  }
  Write-Host "Candidate=$n"

  $postMap = @{}; $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.JobPosting WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $newId = [long](Exec $remote $tx @"
INSERT INTO rec.JobPosting (PublicId,CompanyId,JobCode,Title,DepartmentId,DesignationId,EmploymentType,Openings,Description,Status,CreatedDate,CreatedBy,IsDeleted)
OUTPUT INSERTED.Id VALUES (@pid,@c,@code,@title,@dept,@desig,@etype,@openings,@descr,@status,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      code = [string](Get-Cell $r 'JobCode'); title = [string](Get-Cell $r 'Title')
      dept = (Map-DeptId (Get-Cell $r 'DepartmentId')); desig = (Map-DesigId (Get-Cell $r 'DesignationId'))
      etype = [string](Get-Cell $r 'EmploymentType'); openings = [int](Get-Cell $r 'Openings')
      descr = (Get-Cell $r 'Description'); status = [string](Get-Cell $r 'Status')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    } -Scalar)
    $postMap[[long](Get-Cell $r 'Id')] = $newId
    $n++
  }
  Write-Host "JobPosting=$n"

  $n = 0
  if ((Exec $remote $tx "SELECT OBJECT_ID('rec.JobPostingChannel','U')" @{} -Scalar)) {
    foreach ($r in (Get-Rows (Get-Dt $local "SELECT c.* FROM rec.JobPostingChannel c INNER JOIN rec.JobPosting p ON p.Id=c.JobPostingId WHERE p.CompanyId=$SourceCompanyId AND c.IsDeleted=0"))) {
      $old = [long](Get-Cell $r 'JobPostingId')
      if (-not $postMap.ContainsKey($old)) { continue }
      [void](Exec $remote $tx @"
INSERT INTO rec.JobPostingChannel
(PublicId,CompanyId,JobPostingId,PlatformType,PlatformName,WebsiteUrl,JobPostingUrl,PostingStatus,PublishedDate,ExpiryDate,Remarks,SortOrder,CreatedDate,CreatedBy,IsDeleted)
VALUES (NEWID(),@c,@jp,@ptype,@pname,@web,@jurl,@status,@pub,@exp,@remarks,@sort,@cd,@by,0)
"@ @{
        c = $TargetCompanyId; jp = $postMap[$old]
        ptype = [string](Get-Cell $r 'PlatformType'); pname = [string](Get-Cell $r 'PlatformName')
        web = (Get-Cell $r 'WebsiteUrl'); jurl = (Get-Cell $r 'JobPostingUrl'); status = [string](Get-Cell $r 'PostingStatus')
        pub = (Get-Cell $r 'PublishedDate'); exp = (Get-Cell $r 'ExpiryDate'); remarks = (Get-Cell $r 'Remarks')
        sort = [int](Get-Cell $r 'SortOrder'); cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
      })
      $n++
    }
  }
  Write-Host "JobPostingChannel=$n"

  $appMap = @{}; $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.JobApplication WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $oc = [long](Get-Cell $r 'CandidateId'); $oj = [long](Get-Cell $r 'JobRequisitionId')
    if (-not $candMap.ContainsKey($oc) -or -not $jobMap.ContainsKey($oj)) { continue }
    $newId = [long](Exec $remote $tx @"
INSERT INTO rec.JobApplication (PublicId,CompanyId,CandidateId,JobRequisitionId,Stage,Source,ReferringEmployeeCode,Gender,Location,ExperienceYears,ExperienceMonths,CurrentCtc,ExpectedCtc,Skills,Remarks,CreatedDate,CreatedBy,IsDeleted)
OUTPUT INSERTED.Id VALUES (@pid,@c,@cand,@job,@stage,@src,@ref,@gender,@loc,@expY,@expM,@cctc,@ectc,@skills,@remarks,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      cand = $candMap[$oc]; job = $jobMap[$oj]
      stage = [string](Get-Cell $r 'Stage'); src = (Get-Cell $r 'Source'); ref = (Get-Cell $r 'ReferringEmployeeCode')
      gender = (Get-Cell $r 'Gender'); loc = (Get-Cell $r 'Location')
      expY = (Get-Cell $r 'ExperienceYears'); expM = (Get-Cell $r 'ExperienceMonths')
      cctc = (Get-Cell $r 'CurrentCtc'); ectc = (Get-Cell $r 'ExpectedCtc')
      skills = (Get-Cell $r 'Skills'); remarks = (Get-Cell $r 'Remarks')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    } -Scalar)
    $appMap[[long](Get-Cell $r 'Id')] = $newId
    $n++
  }
  Write-Host "JobApplication=$n"

  $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT h.* FROM rec.ApplicationStageHistory h INNER JOIN rec.JobApplication a ON a.Id=h.JobApplicationId WHERE a.CompanyId=$SourceCompanyId"))) {
    $oa = [long](Get-Cell $r 'JobApplicationId')
    if (-not $appMap.ContainsKey($oa)) { continue }
    [void](Exec $remote $tx @"
INSERT INTO rec.ApplicationStageHistory (PublicId,CompanyId,JobApplicationId,FromStage,ToStage,CreatedDate,CreatedBy,IsDeleted)
VALUES (NEWID(),@c,@app,@fromStage,@toStage,@cd,@by,0)
"@ @{
      c = $TargetCompanyId; app = $appMap[$oa]
      fromStage = (Get-Cell $r 'FromStage'); toStage = [string](Get-Cell $r 'ToStage')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    })
    $n++
  }
  Write-Host "ApplicationStageHistory=$n"

  $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.Interview WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $candId = $null
    $oc = Get-Cell $r 'CandidateId'
    if ($null -ne $oc -and $candMap.ContainsKey([long]$oc)) { $candId = $candMap[[long]$oc] }
    $appId = $null
    $oa = Get-Cell $r 'JobApplicationId'
    if ($null -ne $oa -and $appMap.ContainsKey([long]$oa)) { $appId = $appMap[[long]$oa] }
    $round = Get-Cell $r 'InterviewRound'; if ($null -eq $round) { $round = 1 }
    $stage = Get-Cell $r 'StageName'; if ([string]::IsNullOrWhiteSpace([string]$stage)) { $stage = 'L1 Interview' }
    [void](Exec $remote $tx @"
INSERT INTO rec.Interview (PublicId,CompanyId,CandidateId,InterviewRound,StageName,ScheduledDate,Status,JobApplicationId,CreatedDate,CreatedBy,IsDeleted)
VALUES (@pid,@c,@cand,@round,@stage,@when,@status,@app,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      cand = $candId; round = [int]$round; stage = [string]$stage
      when = (Get-Cell $r 'ScheduledDate'); status = [string](Get-Cell $r 'Status'); app = $appId
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    })
    $n++
  }
  Write-Host "Interview=$n"

  $n = 0
  $hasRemoteTpl = Exec $remote $tx "SELECT OBJECT_ID('rec.OfferLetterTemplate','U')" @{} -Scalar
  $hasLocalTpl = Exec $local $null "SELECT OBJECT_ID('rec.OfferLetterTemplate','U')" @{} -Scalar
  if ($hasRemoteTpl -and $hasLocalTpl) {
    foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.OfferLetterTemplate WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
      [void](Exec $remote $tx @"
INSERT INTO rec.OfferLetterTemplate (PublicId,CompanyId,Code,Name,Description,LetterType,LayoutStyle,TemplateJson,IsDefault,IsActive,CreatedDate,CreatedBy,IsDeleted)
VALUES (@pid,@c,@code,@name,@descr,@type,@layout,@tpl,@def,@active,@cd,@by,0)
"@ @{
        pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
        code = [string](Get-Cell $r 'Code'); name = [string](Get-Cell $r 'Name'); descr = (Get-Cell $r 'Description')
        type = [string](Get-Cell $r 'LetterType'); layout = [string](Get-Cell $r 'LayoutStyle'); tpl = (Get-Cell $r 'TemplateJson')
        def = [bool](Get-Cell $r 'IsDefault'); active = [bool](Get-Cell $r 'IsActive')
        cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
      })
      $n++
    }
  }
  Write-Host "OfferLetterTemplate=$n"

  $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.OfferLetter WHERE CompanyId=$SourceCompanyId AND IsDeleted=0"))) {
    $candId = $null
    $oc = Get-Cell $r 'CandidateId'
    if ($null -ne $oc -and $candMap.ContainsKey([long]$oc)) { $candId = $candMap[[long]$oc] }
    $appId = $null
    $oa = Get-Cell $r 'JobApplicationId'
    if ($null -ne $oa -and $appMap.ContainsKey([long]$oa)) { $appId = $appMap[[long]$oa] }
    $rev = Get-Cell $r 'RevisionNumber'; if ($null -eq $rev) { $rev = 1 }
    [void](Exec $remote $tx @"
INSERT INTO rec.OfferLetter
(PublicId,CompanyId,CandidateId,OfferNumber,OfferDate,JoinDate,DesignationId,DepartmentId,OfferedSalary,Status,ExpiryDate,JobApplicationId,CandidateResponse,BreakupJson,RevisionNumber,CreatedDate,CreatedBy,IsDeleted)
VALUES (@pid,@c,@cand,@num,@od,@jd,@desig,@dept,@sal,@status,@exp,@app,@resp,@breakup,@rev,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId; cand = $candId
      num = [string](Get-Cell $r 'OfferNumber'); od = (Get-Cell $r 'OfferDate'); jd = (Get-Cell $r 'JoinDate')
      desig = (Map-DesigId (Get-Cell $r 'DesignationId')); dept = (Map-DeptId (Get-Cell $r 'DepartmentId'))
      sal = (Get-Cell $r 'OfferedSalary'); status = [string](Get-Cell $r 'Status'); exp = (Get-Cell $r 'ExpiryDate')
      app = $appId; resp = (Get-Cell $r 'CandidateResponse'); breakup = (Get-Cell $r 'BreakupJson')
      rev = [int]$rev; cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    })
    $n++
  }
  Write-Host "OfferLetter=$n"

  $n = 0
  foreach ($r in (Get-Rows (Get-Dt $local "SELECT * FROM rec.AtsAudit WHERE CompanyId=$SourceCompanyId"))) {
    [void](Exec $remote $tx @"
INSERT INTO rec.AtsAudit (PublicId,CompanyId,Category,Action,EntityPublicId,PreviousJson,UpdatedJson,CreatedDate,CreatedBy,IsDeleted)
VALUES (@pid,@c,@cat,@act,@eid,@prev,@upd,@cd,@by,0)
"@ @{
      pid = (New-GuidOrKeep (Get-Cell $r 'PublicId')); c = $TargetCompanyId
      cat = [string](Get-Cell $r 'Category'); act = [string](Get-Cell $r 'Action')
      eid = (Get-Cell $r 'EntityPublicId'); prev = (Get-Cell $r 'PreviousJson'); upd = (Get-Cell $r 'UpdatedJson')
      cd = [datetime](Get-Cell $r 'CreatedDate'); by = $actor
    })
    $n++
  }
  Write-Host "AtsAudit=$n"

  $tx.Commit()
  Write-Host "Migration committed successfully."
}
catch {
  if ($tx) { try { $tx.Rollback() } catch {} }
  Write-Host "FAILED: $($_.Exception.Message)"
  if ($_.Exception.InnerException) { Write-Host "INNER: $($_.Exception.InnerException.Message)" }
  throw
}
finally {
  if ($local.State -eq 'Open') { $local.Close() }
  if ($remote.State -eq 'Open') { $remote.Close() }
}
