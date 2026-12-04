param([switch]$Apply)
# Update only the requested existing signed assemblies for the approved Dev release.
$ErrorActionPreference = 'Stop'
$releaseRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$releaseEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$releaseCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$releaseWork = Join-Path $PSScriptRoot ('.work/regularization-release/' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$releaseConfig = Get-Content -Raw -LiteralPath (Join-Path $releaseRoot 'power.config.json') | ConvertFrom-Json
if ($releaseConfig.environmentId -cne 'b58b083e-d27d-eabd-a143-2a49dcb9d89a') { throw 'Unexpected configured target environment.' }
New-Item -ItemType Directory -Path $releaseWork -Force | Out-Null
function Request-ConversionRelease([string]$Path, [string]$Method = 'GET', $Body = $null, [string]$ETag = '') {
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Deployment requires -Apply and owner authorization.' }
    $releaseArgs = @('api','request','--target','dataverse','--environment',$releaseEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-solution;agent=codex')
    if ($null -ne $Body) {
        $releasePayload = Join-Path $releaseWork 'request.json'
        [IO.File]::WriteAllText($releasePayload, ($Body | ConvertTo-Json -Depth 10 -Compress), (New-Object Text.UTF8Encoding($false)))
        $releaseArgs += @('--body-file',$releasePayload,'--header','MSCRM.SolutionUniqueName:A365_DailyOperations')
    }
    if ($ETag) { $releaseArgs += @('--header',"If-Match:$ETag") }
    $releaseRaw = & $releaseCli @releaseArgs
    if ($LASTEXITCODE -ne 0) { throw "Release request failed: $Method $Path. Inspect state before retrying." }
    if ($releaseRaw) { return (($releaseRaw -join "`n") | ConvertFrom-Json) }
}
$releaseWho = Request-ConversionRelease '/api/data/v9.2/WhoAmI'
$releaseTargets = @(
    @{Name='A365.Leave.Plugins';Previous='1.0.3.21';Version='1.0.3.22'}
)
$releasePrepared = @()
# Back up and validate each requested assembly before changing it.
foreach ($target in $releaseTargets) {
    $assemblyPath = Join-Path $releaseRoot "plugins/$($target.Name)/bin/$($target.Name).dll"
    $localIdentity = [Reflection.AssemblyName]::GetAssemblyName($assemblyPath)
    $localToken = ($localIdentity.GetPublicKeyToken() | ForEach-Object { $_.ToString('x2') }) -join ''
    if ($localIdentity.Name -cne $target.Name -or $localIdentity.Version.ToString() -cne $target.Version) { throw 'Unexpected local release identity/version.' }
    $registered = Request-ConversionRelease ("/api/data/v9.2/pluginassemblies?`$select=pluginassemblyid,name,version,publickeytoken,content&`$filter=name eq '$($target.Name)'")
    if (@($registered.value).Count -ne 1) { throw 'Expected one existing registered assembly.' }
    $before = $registered.value[0]
    if ($before.publickeytoken -cne $localToken -or $before.version -cne $target.Previous) { throw "Unexpected registered identity/version for $($target.Name). Review before deployment." }
    $backup = Join-Path $releaseWork "$($target.Name)-before.dll"
    [IO.File]::WriteAllBytes($backup, [Convert]::FromBase64String($before.content))
    $releasePrepared += @{Name=$target.Name;Id=$before.pluginassemblyid;Previous=$before.version;Version=$target.Version;ETag=$before.'@odata.etag';LocalPath=$assemblyPath;SHA256=(Get-FileHash -LiteralPath $assemblyPath -Algorithm SHA256).Hash;Backup=$backup;BackupSHA256=(Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash}
}
$regularizationType = Request-ConversionRelease "/api/data/v9.2/plugintypes?`$select=plugintypeid&`$filter=typename eq 'A365.Leave.Plugins.RecordEmployeeRegularization'"
if (@($regularizationType.value).Count -ne 1) { throw 'Expected the existing regularization plugin type.' }
$regularizationTypeId = $regularizationType.value[0].plugintypeid
$regularizationSteps = Request-ConversionRelease "/api/data/v9.2/sdkmessageprocessingsteps?`$select=sdkmessageprocessingstepid,name,stage,mode,filteringattributes,statecode&`$filter=_eventhandler_value eq $regularizationTypeId"
if (@($regularizationSteps.value).Count -ne 1) { throw 'Expected one existing regularization step.' }
$regularizationStep = $regularizationSteps.value[0]
if ($regularizationStep.stage -ne 40 -or $regularizationStep.mode -ne 0 -or $regularizationStep.statecode -ne 0 -or $regularizationStep.filteringattributes -cne 'a365_employmenttype') { throw 'Unexpected regularization step configuration.' }
$regularizationImages = Request-ConversionRelease "/api/data/v9.2/sdkmessageprocessingstepimages?`$select=entityalias,imagetype,attributes,messagepropertyname&`$filter=_sdkmessageprocessingstepid_value eq $($regularizationStep.sdkmessageprocessingstepid)"
$regularizationImage = @($regularizationImages.value | Where-Object { $_.entityalias -ceq 'EmploymentBefore' -and $_.imagetype -eq 0 -and $_.messagepropertyname -ceq 'Target' -and $_.attributes -ceq 'a365_employmenttype' })
if ($regularizationImage.Count -ne 1) { throw 'Expected the registered employment-type before-image.' }
if (-not $Apply) { Write-Host 'Registered identity, transition step, before-image and backups verified. No deployment without -Apply.'; return }
$releaseResults = @()
foreach ($target in $releasePrepared) {
    Request-ConversionRelease "/api/data/v9.2/pluginassemblies($($target.Id))" 'PATCH' @{content=[Convert]::ToBase64String([IO.File]::ReadAllBytes($target.LocalPath))} $target.ETag | Out-Null
    $after = Request-ConversionRelease "/api/data/v9.2/pluginassemblies($($target.Id))?`$select=name,version,content"
    $download = Join-Path $releaseWork "$($target.Name)-verified.dll"
    [IO.File]::WriteAllBytes($download, [Convert]::FromBase64String($after.content))
    if ($after.version -cne $target.Version -or (Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -cne $target.SHA256) { throw 'Deployed version/hash did not match the tested local DLL. Stop and inspect.' }
    $releaseResults += @{Name=$target.Name;Id=$target.Id;PreviousVersion=$target.Previous;Version=$after.version;SHA256=$target.SHA256;BackupSHA256=$target.BackupSHA256}
    Write-Host "Verified deployed $($target.Name) $($after.version) and matching SHA256."
}
$releaseEvidence = @{Environment=$releaseEnvironment;EnvironmentId=$releaseConfig.environmentId;OrganizationId=$releaseWho.OrganizationId;VerifiedAt=[DateTime]::UtcNow.ToString('o');Assemblies=$releaseResults;BackupDirectory=$releaseWork;Scope='Existing assemblies only; no schema, role, registration, payment or history changes';AppDeployment='Pending'}
$releaseEvidence.RegularizationStep = $regularizationStep
$releaseEvidence.RegularizationBeforeImage = $regularizationImage[0]
[IO.File]::WriteAllText((Join-Path $releaseRoot 'docs/employee-regularization-deployment.json'), ($releaseEvidence | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding($false)))
