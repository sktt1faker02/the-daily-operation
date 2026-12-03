param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$syncRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$syncEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$syncAssemblyId = '1d8034c7-e2cd-f111-a05a-000d3a8014e4'
$syncHash = '07F07B198F7AE1FA3EEF766C35C6B3AACA9F6F1E90693BD754007BC80F0B7C10'
$syncPriorHash = 'DF78C60C5ACF2EFD7D1DF95EC8BC53F139F1357FC4CFBFEEBED54EF8DED665E8'
$syncCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$syncWork = Join-Path $PSScriptRoot '.work/sync-performance-release'
New-Item -ItemType Directory -Force -Path $syncWork | Out-Null
$syncDll = Join-Path $syncRoot 'plugins/A365.Leave.Plugins/bin/A365.Leave.Plugins.dll'
if ((Get-Content -Raw (Join-Path $syncRoot 'power.config.json') | ConvertFrom-Json).environmentId -cne 'b58b083e-d27d-eabd-a143-2a49dcb9d89a') { throw 'Unexpected configured environment.' }
if ((Get-FileHash $syncDll -Algorithm SHA256).Hash -cne $syncHash) { throw 'DLL differs from the tested sync performance release.' }
function Request-SyncRelease([string]$Path,[string]$Method='GET',$Body=$null,[string]$ETag='') {
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Use -Apply for authorized deployment.' }
    $syncArgs = @('api','request','--target','dataverse','--environment',$syncEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-solution;agent=codex')
    if ($Body) {
        $syncPayload = Join-Path $syncWork 'request.json'
        [IO.File]::WriteAllText($syncPayload,($Body | ConvertTo-Json -Depth 10 -Compress),(New-Object Text.UTF8Encoding($false)))
        $syncArgs += @('--body-file',$syncPayload)
    }
    if ($ETag) { $syncArgs += @('--header',"If-Match:$ETag") }
    $syncOutput = & $syncCli @syncArgs
    if ($LASTEXITCODE -ne 0) { throw "Leave sync deployment failed: $($syncOutput -join ' ')" }
    if ($syncOutput) { return (($syncOutput -join "`n") | ConvertFrom-Json) }
}
$syncPath = "/api/data/v9.2/pluginassemblies($syncAssemblyId)"
$syncBefore = Request-SyncRelease ($syncPath + '?$select=name,version,content,publickeytoken')
if ($syncBefore.name -cne 'A365.Leave.Plugins' -or $syncBefore.version -notin @('1.0.3.16','1.0.3.17')) { throw 'Unexpected existing Leave assembly.' }
$syncBeforeFile = Join-Path $syncWork ("before-" + $syncBefore.version + '.dll')
if (-not (Test-Path $syncBeforeFile)) { [IO.File]::WriteAllBytes($syncBeforeFile,[Convert]::FromBase64String($syncBefore.content)) }
$syncCurrentFile = Join-Path $syncWork 'current.dll'
[IO.File]::WriteAllBytes($syncCurrentFile,[Convert]::FromBase64String($syncBefore.content))
$syncBeforeHash = (Get-FileHash $syncCurrentFile -Algorithm SHA256).Hash
if ($syncBeforeHash -notin @($syncPriorHash,$syncHash)) { throw 'Existing backend differs from the known deployment; inspect before replacement.' }
$syncLocalName = [Reflection.AssemblyName]::GetAssemblyName($syncDll)
$syncToken = ($syncLocalName.GetPublicKeyToken() | ForEach-Object {$_.ToString('x2')}) -join ''
if ($syncBefore.publickeytoken -cne $syncToken -or $syncLocalName.Version.ToString() -cne '1.0.3.17') { throw 'Unexpected signing identity/version.' }
if (-not $Apply) { @{Environment=$syncEnvironment;BeforeVersion=$syncBefore.version;PreparedSHA256=$syncHash;BackupSHA256=$syncBeforeHash;Applied=$false} | ConvertTo-Json; return }
Request-SyncRelease $syncPath PATCH @{content=[Convert]::ToBase64String([IO.File]::ReadAllBytes($syncDll))} $syncBefore.'@odata.etag' | Out-Null
$syncAfter = Request-SyncRelease ($syncPath + '?$select=name,version,content')
$syncVerified = Join-Path $syncWork 'verified.dll'
[IO.File]::WriteAllBytes($syncVerified,[Convert]::FromBase64String($syncAfter.content))
if ($syncAfter.version -cne '1.0.3.17' -or (Get-FileHash $syncVerified -Algorithm SHA256).Hash -cne $syncHash) { throw 'Live backend hash/version does not match the tested release.' }
$syncEvidence = @{Environment=$syncEnvironment;Version=$syncAfter.version;SHA256=$syncHash;BackupSHA256=$syncBeforeHash;VerifiedAt=[DateTime]::UtcNow.ToString('o');Changes='Existing Leave assembly only; no registrations/schema/roles/frontend publication';BusinessDataWrites='None from assembly deployment; sync/load verification recorded separately'}
$syncEvidence | ConvertTo-Json | Set-Content (Join-Path $syncRoot 'docs/leave-sync-performance-deployment.json') -Encoding UTF8
$syncEvidence | ConvertTo-Json
