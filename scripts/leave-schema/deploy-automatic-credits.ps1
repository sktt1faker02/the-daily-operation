param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$creditRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$creditEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$creditAssemblyId = '1d8034c7-e2cd-f111-a05a-000d3a8014e4'
$creditSolution = 'A365_DailyOperations'
$creditExpectedHash = '45AF8301BCDFC1E37676FD7BBAE937C08F41476C9631E52B0AF83528CD467E1B'
$creditCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$creditWork = Join-Path $PSScriptRoot '.work/automatic-credit-release'
New-Item -ItemType Directory -Force -Path $creditWork | Out-Null
$creditDll = Join-Path $creditRoot 'plugins/A365.Leave.Plugins/bin/A365.Leave.Plugins.dll'
if ((Get-FileHash -LiteralPath $creditDll -Algorithm SHA256).Hash -cne $creditExpectedHash) { throw 'Leave DLL differs from the tested release.' }
if ((Get-Content -Raw (Join-Path $creditRoot 'power.config.json') | ConvertFrom-Json).environmentId -cne 'b58b083e-d27d-eabd-a143-2a49dcb9d89a') { throw 'Unexpected environment.' }
function Request-Credit([string]$Path, [string]$Method = 'GET', $Body = $null, [string]$ETag = '') {
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Use -Apply for authorized deployment.' }
    $creditArgs = @('api','request','--target','dataverse','--environment',$creditEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-solution;agent=codex')
    if ($Method -ne 'GET') {
        $creditBodyFile = Join-Path $creditWork 'request.json'
        [IO.File]::WriteAllText($creditBodyFile, ($Body | ConvertTo-Json -Depth 30 -Compress), (New-Object Text.UTF8Encoding($false)))
        $creditArgs += @('--body-file',$creditBodyFile,'--header',"MSCRM.SolutionUniqueName:$creditSolution",'--header','Prefer:return=representation')
    }
    if ($ETag) { $creditArgs += @('--header',"If-Match:$ETag") }
    $creditOutput = & $creditCli @creditArgs
    if ($LASTEXITCODE -ne 0) { throw "Leave release failed: $Method $Path : $($creditOutput -join ' ')" }
    if ($creditOutput) { return (($creditOutput -join "`n") | ConvertFrom-Json) }
}
$creditMetadata = @{}
function Metadata-Credit([string]$Table) {
    if (-not $creditMetadata.ContainsKey($Table)) {
        $creditMetadata[$Table] = Request-Credit "/api/data/v9.2/EntityDefinitions(LogicalName='$Table')?`$select=LogicalName,EntitySetName,PrimaryIdAttribute&`$expand=ManyToOneRelationships(`$select=ReferencingAttribute,ReferencingEntityNavigationPropertyName,ReferencedEntity)"
    }
    return $creditMetadata[$Table]
}
function Bind-Credit($Body,[string]$Table,[string]$Attribute,[string]$Target,[string]$Id) {
    $creditLinks = @((Metadata-Credit $Table).ManyToOneRelationships | Where-Object { $_.ReferencingAttribute -ceq $Attribute -and $_.ReferencedEntity -ceq $Target })
    if ($creditLinks.Count -ne 1) { throw "Unverified binding $Table/$Attribute -> $Target" }
    $Body["$($creditLinks[0].ReferencingEntityNavigationPropertyName)@odata.bind"] = "/$((Metadata-Credit $Target).EntitySetName)($Id)"
}
function Unique-Credit([string]$Table,[string]$Filter) {
    $creditDefinition = Metadata-Credit $Table
    $creditRows = @( (Request-Credit "/api/data/v9.2/$($creditDefinition.EntitySetName)?`$filter=$Filter").value )
    if ($creditRows.Count -ne 1) { throw "Expected exactly one $Table for $Filter" }
    return $creditRows[0]
}
function Ensure-Credit([string]$Table,[string]$Filter,$Body) {
    $creditDefinition = Metadata-Credit $Table
    $creditRows = @((Request-Credit "/api/data/v9.2/$($creditDefinition.EntitySetName)?`$filter=$Filter").value)
    if ($creditRows.Count -gt 1) { throw "Duplicate $Table registrations." }
    if ($creditRows.Count -eq 1) {
        # Existing named registrations must match; never overwrite them silently.
        foreach ($creditKey in $Body.Keys) {
            if ($creditKey -like '*@odata.bind') { continue }
            if ([string]$creditRows[0].$creditKey -cne [string]$Body[$creditKey]) { throw "Existing $Table differs at $creditKey" }
        }
        return $creditRows[0]
    }
    return Request-Credit "/api/data/v9.2/$($creditDefinition.EntitySetName)" POST $Body
}
function Solution-Credit([string]$Id,[int]$Type) {
    Request-Credit '/api/data/v9.2/AddSolutionComponent' POST @{ComponentId=$Id;ComponentType=$Type;SolutionUniqueName=$creditSolution;AddRequiredComponents=$false} | Out-Null
}
$creditSolutions = @( (Request-Credit "/api/data/v9.2/solutions?`$select=solutionid,uniquename,ismanaged&`$filter=uniquename eq '$creditSolution'").value )
if ($creditSolutions.Count -ne 1 -or $creditSolutions[0].ismanaged) { throw 'Expected existing unmanaged solution.' }
$creditAssemblyPath = "/api/data/v9.2/pluginassemblies($creditAssemblyId)"
$creditLive = Request-Credit ($creditAssemblyPath + '?$select=pluginassemblyid,name,version,content,publickeytoken')
if ($creditLive.name -cne 'A365.Leave.Plugins' -or $creditLive.version -notin @('1.0.3.13','1.0.3.14','1.0.3.15')) { throw 'Unexpected live assembly identity/version.' }
$creditVersionBackup = Join-Path $creditWork ("before-" + $creditLive.version + '.dll')
if (-not (Test-Path -LiteralPath $creditVersionBackup)) { [IO.File]::WriteAllBytes($creditVersionBackup,[Convert]::FromBase64String($creditLive.content)) }
$creditBackup = Join-Path $creditWork 'before.dll'
if (-not (Test-Path -LiteralPath $creditBackup)) {
    [IO.File]::WriteAllBytes($creditBackup,[Convert]::FromBase64String($creditLive.content))
    $creditLive | Select-Object pluginassemblyid,name,version,publickeytoken | ConvertTo-Json | Set-Content (Join-Path $creditWork 'before-assembly.json')
    $creditBeforeTypes = Request-Credit "/api/data/v9.2/plugintypes?`$select=plugintypeid,typename&`$filter=_pluginassemblyid_value eq $creditAssemblyId"
    $creditBeforeTypes | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $creditWork 'before-types.json')
    Request-Credit "/api/data/v9.2/sdkmessageprocessingsteps?`$select=sdkmessageprocessingstepid,name,stage,mode,filteringattributes,statecode,_eventhandler_value&`$filter=startswith(name,'A365 Leave')" | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $creditWork 'before-steps.json')
}
# Resolve actual message/filter identities and relationship names before writes.
$creditSpecs = @(
    @{Type='AutomaticCreditWorker';Table='a365_leavecoordination';Message='Create';Mode=1;Filter='';Alias='CreditJob';ImageType=1;Attributes='a365_name,a365_token'},
    @{Type='AutomaticCreditWorker';Table='a365_leavecoordination';Message='Update';Mode=1;Filter='a365_name';Alias='CreditJob';ImageType=1;Attributes='a365_name,a365_token'},
    @{Type='RecordEmployeeRegularization';Table='a365_employee';Message='Update';Mode=0;Filter='a365_employmenttype';Alias='EmploymentBefore';ImageType=0;Attributes='a365_employmenttype'}
)
foreach ($creditTable in @('plugintype','pluginassembly','sdkmessageprocessingstep','sdkmessage','sdkmessagefilter','sdkmessageprocessingstepimage')) { Metadata-Credit $creditTable | Out-Null }
foreach ($creditSpec in $creditSpecs) {
    $creditSpec.MessageId = (Unique-Credit 'sdkmessage' "name eq '$($creditSpec.Message)'").sdkmessageid
    $creditSpec.FilterId = (Unique-Credit 'sdkmessagefilter' "_sdkmessageid_value eq $($creditSpec.MessageId) and primaryobjecttypecode eq '$($creditSpec.Table)'").sdkmessagefilterid
}
if (-not $Apply) {
    [pscustomobject]@{Environment=$creditEnvironment;AssemblyVersion=$creditLive.version;PreparedSHA256=$creditExpectedHash;BackupSHA256=(Get-FileHash $creditBackup -Algorithm SHA256).Hash;Steps=$creditSpecs;Applied=$false} | ConvertTo-Json -Depth 10
    return
}
Request-Credit $creditAssemblyPath PATCH @{content=[Convert]::ToBase64String([IO.File]::ReadAllBytes($creditDll))} $creditLive.'@odata.etag' | Out-Null
$creditTypes = @{}
foreach ($creditType in @('AutomaticCreditWorker','RecordEmployeeRegularization')) {
    $creditTypeBody = @{typename="A365.Leave.Plugins.$creditType";name="A365.Leave.Plugins.$creditType";friendlyname="A365 $creditType"}
    Bind-Credit $creditTypeBody 'plugintype' 'pluginassemblyid' 'pluginassembly' $creditAssemblyId
    $creditTypes[$creditType] = (Ensure-Credit 'plugintype' "typename eq 'A365.Leave.Plugins.$creditType'" $creditTypeBody).plugintypeid
}
$creditEvidenceSteps = @()
foreach ($creditSpec in $creditSpecs) {
    $creditStepName = "A365 Leave $($creditSpec.Type) $($creditSpec.Table) $($creditSpec.Message)"
    $creditStepBody = @{name=$creditStepName;stage=40;mode=$creditSpec.Mode;rank=1;supporteddeployment=0;filteringattributes=$creditSpec.Filter;asyncautodelete=$false}
    Bind-Credit $creditStepBody 'sdkmessageprocessingstep' 'eventhandler' 'plugintype' $creditTypes[$creditSpec.Type]
    Bind-Credit $creditStepBody 'sdkmessageprocessingstep' 'sdkmessageid' 'sdkmessage' $creditSpec.MessageId
    Bind-Credit $creditStepBody 'sdkmessageprocessingstep' 'sdkmessagefilterid' 'sdkmessagefilter' $creditSpec.FilterId
    $creditStep = Ensure-Credit 'sdkmessageprocessingstep' "name eq '$creditStepName'" $creditStepBody
    $creditStepId = $creditStep.sdkmessageprocessingstepid
    # Keep an incomplete registration disabled until its required image exists.
    Request-Credit "/api/data/v9.2/sdkmessageprocessingsteps($creditStepId)" PATCH @{statecode=1;statuscode=2} | Out-Null
    $creditImageProperty = if ($creditSpec.Message -eq 'Create') { 'Id' } else { 'Target' }
    $creditImageBody = @{name=$creditSpec.Alias;entityalias=$creditSpec.Alias;imagetype=$creditSpec.ImageType;attributes=$creditSpec.Attributes;messagepropertyname=$creditImageProperty}
    Bind-Credit $creditImageBody 'sdkmessageprocessingstepimage' 'sdkmessageprocessingstepid' 'sdkmessageprocessingstep' $creditStepId
    $creditImage = Ensure-Credit 'sdkmessageprocessingstepimage' "_sdkmessageprocessingstepid_value eq $creditStepId and entityalias eq '$($creditSpec.Alias)'" $creditImageBody
    Solution-Credit $creditStepId 92
    Request-Credit "/api/data/v9.2/sdkmessageprocessingsteps($creditStepId)" PATCH @{statecode=0;statuscode=1} | Out-Null
    $creditVerifiedStep = Unique-Credit 'sdkmessageprocessingstep' "sdkmessageprocessingstepid eq $creditStepId"
    if ($creditVerifiedStep.statecode -ne 0 -or $creditVerifiedStep._eventhandler_value -ne $creditTypes[$creditSpec.Type] -or $creditVerifiedStep._sdkmessageid_value -ne $creditSpec.MessageId -or $creditVerifiedStep._sdkmessagefilterid_value -ne $creditSpec.FilterId -or $creditVerifiedStep._impersonatinguserid_value) { throw 'Unexpected step bindings/state.' }
    $creditEvidenceSteps += @{Id=$creditStepId;Name=$creditStepName;ImageId=$creditImage.sdkmessageprocessingstepimageid;Alias=$creditSpec.Alias;Attributes=$creditSpec.Attributes;Mode=$creditSpec.Mode;Stage=40}
}
$creditVerifiedAssembly = Request-Credit ($creditAssemblyPath + '?$select=name,version,content')
$creditDownloaded = Join-Path $creditWork 'verified.dll'
[IO.File]::WriteAllBytes($creditDownloaded,[Convert]::FromBase64String($creditVerifiedAssembly.content))
if ($creditVerifiedAssembly.version -cne '1.0.3.15' -or (Get-FileHash $creditDownloaded -Algorithm SHA256).Hash -cne $creditExpectedHash) { throw 'Deployed assembly failed hash/version verification.' }
$creditEvidence = @{Environment=$creditEnvironment;Version=$creditVerifiedAssembly.version;SHA256=$creditExpectedHash;BackupSHA256=(Get-FileHash $creditBackup -Algorithm SHA256).Hash;Steps=$creditEvidenceSteps;VerifiedAt=[DateTime]::UtcNow.ToString('o');BusinessDataWrites='None from deployment; automatic processing verified separately.'}
$creditEvidence | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $creditRoot 'docs/leave-automatic-credit-deployment.json') -Encoding UTF8
$creditEvidence | ConvertTo-Json -Depth 10
