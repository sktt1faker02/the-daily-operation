param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$loadRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$loadEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$loadAssemblyId = '1d8034c7-e2cd-f111-a05a-000d3a8014e4'
$loadHash = 'DF78C60C5ACF2EFD7D1DF95EC8BC53F139F1357FC4CFBFEEBED54EF8DED665E8'
$loadPriorHash = '45AF8301BCDFC1E37676FD7BBAE937C08F41476C9631E52B0AF83528CD467E1B'
$loadCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$loadWork = Join-Path $PSScriptRoot '.work/conversion-load-release'
New-Item -ItemType Directory -Force -Path $loadWork | Out-Null
$loadDll = Join-Path $loadRoot 'plugins/A365.Leave.Plugins/bin/A365.Leave.Plugins.dll'
if ((Get-Content -Raw (Join-Path $loadRoot 'power.config.json') | ConvertFrom-Json).environmentId -cne 'b58b083e-d27d-eabd-a143-2a49dcb9d89a') { throw 'Unexpected configured environment.' }
if ((Get-FileHash $loadDll -Algorithm SHA256).Hash -cne $loadHash) { throw 'DLL differs from the tested conversion load release.' }
function Request-LoadRelease([string]$Path,[string]$Method='GET',$Body=$null,[string]$ETag='') {
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Use -Apply for authorized deployment.' }
    $loadArgs = @('api','request','--target','dataverse','--environment',$loadEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-solution;agent=codex')
    if ($Body) {
        $loadPayload = Join-Path $loadWork 'request.json'
        [IO.File]::WriteAllText($loadPayload,($Body | ConvertTo-Json -Depth 10 -Compress),(New-Object Text.UTF8Encoding($false)))
        $loadArgs += @('--body-file',$loadPayload)
    }
    if ($ETag) { $loadArgs += @('--header',"If-Match:$ETag") }
    $loadOutput = & $loadCli @loadArgs
    if ($LASTEXITCODE -ne 0) { throw "Leave conversion deployment failed: $($loadOutput -join ' ')" }
    if ($loadOutput) { return (($loadOutput -join "`n") | ConvertFrom-Json) }
}
$loadPath = "/api/data/v9.2/pluginassemblies($loadAssemblyId)"
$loadBefore = Request-LoadRelease ($loadPath + '?$select=name,version,content,publickeytoken')
if ($loadBefore.name -cne 'A365.Leave.Plugins' -or $loadBefore.version -notin @('1.0.3.15','1.0.3.16')) { throw 'Unexpected existing Leave assembly.' }
$loadBeforeFile = Join-Path $loadWork ("before-" + $loadBefore.version + '.dll')
if (-not (Test-Path $loadBeforeFile)) { [IO.File]::WriteAllBytes($loadBeforeFile,[Convert]::FromBase64String($loadBefore.content)) }
$loadCurrentFile = Join-Path $loadWork 'current.dll'
[IO.File]::WriteAllBytes($loadCurrentFile,[Convert]::FromBase64String($loadBefore.content))
$loadBeforeHash = (Get-FileHash $loadCurrentFile -Algorithm SHA256).Hash
if ($loadBeforeHash -notin @($loadPriorHash,$loadHash)) { throw 'Existing backend differs from the known deployment; inspect before replacement.' }
$loadLocalName = [Reflection.AssemblyName]::GetAssemblyName($loadDll)
$loadToken = ($loadLocalName.GetPublicKeyToken() | ForEach-Object {$_.ToString('x2')}) -join ''
if ($loadBefore.publickeytoken -cne $loadToken -or $loadLocalName.Version.ToString() -cne '1.0.3.16') { throw 'Unexpected signing identity/version.' }
if (-not $Apply) { @{Environment=$loadEnvironment;BeforeVersion=$loadBefore.version;PreparedSHA256=$loadHash;BackupSHA256=$loadBeforeHash;Applied=$false} | ConvertTo-Json; return }
Request-LoadRelease $loadPath PATCH @{content=[Convert]::ToBase64String([IO.File]::ReadAllBytes($loadDll))} $loadBefore.'@odata.etag' | Out-Null
$loadAfter = Request-LoadRelease ($loadPath + '?$select=name,version,content')
$loadVerified = Join-Path $loadWork 'verified.dll'
[IO.File]::WriteAllBytes($loadVerified,[Convert]::FromBase64String($loadAfter.content))
if ($loadAfter.version -cne '1.0.3.16' -or (Get-FileHash $loadVerified -Algorithm SHA256).Hash -cne $loadHash) { throw 'Live backend hash/version does not match the tested release.' }
$loadEvidence = @{Environment=$loadEnvironment;Version=$loadAfter.version;SHA256=$loadHash;BackupSHA256=$loadBeforeHash;VerifiedAt=[DateTime]::UtcNow.ToString('o');Changes='Existing Leave assembly only; no registrations/schema/roles/frontend publication';BusinessDataWrites='None; real loading remains behind app confirmation'}
$loadEvidence | ConvertTo-Json | Set-Content (Join-Path $loadRoot 'docs/leave-conversion-load-deployment.json') -Encoding UTF8
$loadEvidence | ConvertTo-Json
