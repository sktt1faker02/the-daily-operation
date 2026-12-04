param(
    [Parameter(Mandatory=$true)][string]$Environment,
    [string]$DataverseCli = 'dataverse',
    [switch]$Apply
)
# Existing policy configuration only. Preview by default; no schema or history writes.
$ErrorActionPreference = 'Stop'
if ($Environment -notmatch '^https://[a-zA-Z0-9.-]+\.crm[0-9]*\.dynamics\.com/?$') { throw 'Supply the intended Dataverse organization HTTPS URL.' }
$calendarRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$calendarWork = Join-Path $PSScriptRoot ('.work/calendar-2027/' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $calendarWork -Force | Out-Null
function Request-Calendar([string]$Path, [string]$Method = 'GET', $Body = $null, [string]$ETag = '') {
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Use -Apply for the reviewed configuration update.' }
    $calendarArgs = @('api','request','--target','dataverse','--environment',$Environment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-data;agent=codex')
    if ($null -ne $Body) {
        $calendarBodyFile = Join-Path $calendarWork 'request.json'
        [IO.File]::WriteAllText($calendarBodyFile, ($Body | ConvertTo-Json -Depth 30 -Compress), (New-Object Text.UTF8Encoding($false)))
        $calendarArgs += @('--body-file',$calendarBodyFile)
    }
    if ($ETag) { $calendarArgs += @('--header',"If-Match:$ETag") }
    $calendarRaw = & $DataverseCli @calendarArgs
    if ($LASTEXITCODE -ne 0) { throw "Calendar request failed: $Method $Path. Inspect the target before retrying." }
    if ($calendarRaw) { return (($calendarRaw -join "`n") | ConvertFrom-Json) }
}
$calendarWho = Request-Calendar '/api/data/v9.2/WhoAmI'
$calendarMetadata = Request-Calendar "/api/data/v9.2/EntityDefinitions(LogicalName='a365_leavepolicy')?`$select=EntitySetName,PrimaryIdAttribute&`$expand=Attributes(`$select=LogicalName)"
foreach ($calendarField in @('a365_name','a365_policyjson')) {
    if (-not @($calendarMetadata.Attributes | Where-Object LogicalName -CEQ $calendarField).Count) { throw "Required policy field is missing: $calendarField" }
}
$calendarRows = Request-Calendar "/api/data/v9.2/$($calendarMetadata.EntitySetName)?`$select=$($calendarMetadata.PrimaryIdAttribute),a365_policyjson&`$filter=a365_name eq 'active'"
if (@($calendarRows.value).Count -ne 1) { throw 'Expected exactly one existing active Leave policy. No policy was created.' }
$calendarRow = $calendarRows.value[0]
$calendarPolicy = $calendarRow.a365_policyjson | ConvertFrom-Json
if ($calendarPolicy.version -cne '2026-10-22.1') { throw 'Review the unsupported policy version before changing it.' }
$calendarYear = @($calendarPolicy.calendars | Where-Object year -eq 2027)
if ($calendarYear.Count -ne 1) { throw 'Expected an existing 2027 calendar. Other years were not changed.' }
$calendarSource = Get-Content -Raw -LiteralPath (Join-Path $calendarRoot 'src/features/leave/approved-policy.json') | ConvertFrom-Json
foreach ($calendarHoliday in @($calendarSource.holidays | Where-Object { $_.date.StartsWith('2027-') })) {
    if (@($calendarPolicy.holidays | Where-Object date -CEQ $calendarHoliday.date).Count -ne 1) { throw "Review missing or duplicate confirmed holiday: $($calendarHoliday.date). No dates were changed." }
}
if (@($calendarPolicy.holidays | Where-Object date -CEQ '2027-02-25').Count) { throw 'February 25, 2027 is a special working day; review the policy before enabling requests.' }
$calendarBackup = Join-Path $calendarWork 'policy-before.json'
[IO.File]::WriteAllText($calendarBackup, $calendarRow.a365_policyjson, (New-Object Text.UTF8Encoding($false)))
if ($calendarYear[0].allowRequests -eq $true) { Write-Host '2027 requests are already enabled; policy preserved. Verify backend version 1.0.3.23 or later.'; return }
$calendarYear[0] | Add-Member -NotePropertyName allowRequests -NotePropertyValue $true -Force
$calendarAfterJson = $calendarPolicy | ConvertTo-Json -Depth 30 -Compress
Write-Host "Target: $Environment; organization $($calendarWho.OrganizationId). Only 2027 allowRequests will become true; complete=$($calendarYear[0].complete)."
if (-not $Apply) { Write-Host "Preview only. Backup: $calendarBackup. Use -Apply after reviewing the target."; return }
if (-not $calendarRow.'@odata.etag') { throw 'A policy ETag is required to avoid overwriting concurrent changes.' }
$calendarRecordPath = "/api/data/v9.2/$($calendarMetadata.EntitySetName)($($calendarRow.($calendarMetadata.PrimaryIdAttribute)))"
Request-Calendar $calendarRecordPath 'PATCH' @{a365_policyjson=$calendarAfterJson} $calendarRow.'@odata.etag' | Out-Null
$calendarVerified = Request-Calendar ($calendarRecordPath + '?$select=a365_policyjson')
if ($calendarVerified.a365_policyjson -cne $calendarAfterJson) { throw 'Saved policy differs from the reviewed update. Inspect before retrying.' }
Write-Host 'Verified 2027 allowRequests=true. Existing dates, calendar completeness, other years and business records were preserved.'
