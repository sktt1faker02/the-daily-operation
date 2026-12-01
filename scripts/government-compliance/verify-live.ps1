$ErrorActionPreference = 'Stop'
$gcRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$gcCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$gcEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$gcWork = Join-Path $PSScriptRoot '.work/verification'
New-Item -ItemType Directory -Force -Path $gcWork | Out-Null
$gcChecks = New-Object Collections.Generic.List[string]
function Compliance-Check([bool]$Condition, [string]$Label) { if (-not $Condition) { throw "Verification failed: $Label" }; $gcChecks.Add($Label) }
function Compliance-Read([string]$Path, $Command = $null, [string]$Caller = '') {
    if ($Path -notmatch '^/api/data/v9\.2/(WhoAmI|a365_LedgerCommand$|a365_governmentcompliances\?|a365_complianceevidences\?|a365_employees\?|EntityDefinitions|roles\?|RetrieveRolePrivilegesRole|systemusers\(|sdkmessageprocessingsteps\?)') { throw 'Outside compliance verification scope.' }
    $gcArgs = @('api','request','--target','dataverse','--environment',$gcEnvironment,'--path',$Path,'--context','app=dataverse-skills/1.16.0;skill=dv-query;agent=codex')
    if ($null -ne $Command) {
        if ($Path -cne '/api/data/v9.2/a365_LedgerCommand' -or $Command.command -notin @('complianceOptions','complianceList','complianceCopyPreview','list')) { throw 'Only read-only commands are permitted.' }
        $gcBodyFile = Join-Path $gcWork 'request.json'
        [IO.File]::WriteAllText($gcBodyFile, (@{Request=($Command | ConvertTo-Json -Depth 10 -Compress)} | ConvertTo-Json -Compress), (New-Object Text.UTF8Encoding($false)))
        $gcArgs += @('--method','POST','--body-file',$gcBodyFile)
    }
    if ($Caller) { $gcArgs += @('--header',"CallerObjectId:$Caller") }
    $gcPrevious = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    $gcOutput = & $gcCli @gcArgs 2>&1; $gcExit = $LASTEXITCODE; $ErrorActionPreference = $gcPrevious
    if ($gcExit -ne 0) { return @{Success=$false;Data=$null;Message=($gcOutput -join ' ')} }
    $gcData = ($gcOutput -join "`n") | ConvertFrom-Json
    if ($null -ne $Command) { $gcData = $gcData.Response | ConvertFrom-Json }
    return @{Success=$true;Data=$gcData;Message=''}
}
$gcOptions = Compliance-Read '/api/data/v9.2/a365_LedgerCommand' @{command='complianceOptions'}
Compliance-Check $gcOptions.Success 'Live options command succeeds for the current Payroll Admin'
Compliance-Check (@($gcOptions.Data.agencies).Count -eq 4) 'Four live agency options returned'
$gcList = Compliance-Read '/api/data/v9.2/a365_LedgerCommand' @{command='complianceList';year='2026';month='12'}
Compliance-Check ($gcList.Success -and $gcList.Data.PSObject.Properties.Name -contains 'rows') 'Live bounded monthly list contract succeeds'
$gcLedger = Compliance-Read '/api/data/v9.2/a365_LedgerCommand' @{command='list'}
Compliance-Check ($gcLedger.Success -and @($gcLedger.Data.categories).Count -eq 9) 'Existing Ledger list and category contract still succeeds'
$gcKeys = Compliance-Read '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_governmentcompliance'')/Keys?$select=SchemaName,EntityKeyIndexStatus,KeyAttributes'
Compliance-Check ($gcKeys.Success -and @($gcKeys.Data.value | Where-Object { $_.SchemaName -ceq 'a365_ComplianceCopySource' -and $_.EntityKeyIndexStatus -ceq 'Active' }).Count -eq 1) 'Copy operation/source alternate key is Active'
$gcRole = Compliance-Read '/api/data/v9.2/roles?$select=roleid&$filter=name eq ''A365 - Payroll Employee'''
Compliance-Check ($gcRole.Success -and @($gcRole.Data.value).Count -eq 1) 'Existing Payroll Employee role resolved'
$gcPrivileges = Compliance-Read "/api/data/v9.2/RetrieveRolePrivilegesRole(RoleId=$($gcRole.Data.value[0].roleid))"
Compliance-Check $gcPrivileges.Success 'Employee role privileges read without changes'
foreach ($gcTable in @('a365_governmentcompliance','a365_complianceevidence')) {
    $gcMeta = Compliance-Read "/api/data/v9.2/EntityDefinitions(LogicalName='$gcTable')?`$select=LogicalName,Privileges,IsAuditEnabled,IsOptimisticConcurrencyEnabled"
    Compliance-Check ($gcMeta.Success -and $gcMeta.Data.IsAuditEnabled.Value -and $gcMeta.Data.IsOptimisticConcurrencyEnabled) "Auditing/concurrency enabled: $gcTable"
    Compliance-Check (@($gcPrivileges.Data.RolePrivileges | Where-Object { $gcMeta.Data.Privileges.PrivilegeId -contains $_.PrivilegeId }).Count -eq 0) "Employee role has no privileges: $gcTable"
}
$gcSteps = Compliance-Read '/api/data/v9.2/sdkmessageprocessingsteps?$select=name,statecode,stage,mode&$filter=startswith(name,''A365 Ledger ProtectComplianceWrites '')'
Compliance-Check ($gcSteps.Success -and @($gcSteps.Data.value).Count -ge 9 -and @($gcSteps.Data.value | Where-Object { $_.stage -ne 20 -or $_.mode -ne 0 -or $_.statecode -ne 0 }).Count -eq 0) 'Compliance native-write guards are active synchronous PreOperation steps'
$gcOrdinary = 0
$gcLinks = Compliance-Read '/api/data/v9.2/a365_employees?$select=_a365_systemuser_value&$filter=_a365_systemuser_value ne null&$top=50'
if ($gcLinks.Success) {
    foreach ($gcUser in @($gcLinks.Data.value._a365_systemuser_value | Select-Object -Unique)) {
        $gcUserRoles = Compliance-Read "/api/data/v9.2/systemusers($gcUser)/systemuserroles_association?`$select=name"
        if (-not $gcUserRoles.Success) { continue }
        $gcNames = @($gcUserRoles.Data.value.name)
        if ($gcNames -notcontains 'A365 - Payroll Employee' -or $gcNames -contains 'A365 - Payroll Admin' -or $gcNames -contains 'System Administrator') { continue }
        $gcDirectory = Compliance-Read "/api/data/v9.2/systemusers($gcUser)?`$select=azureactivedirectoryobjectid"
        if (-not $gcDirectory.Success -or -not $gcDirectory.Data.azureactivedirectoryobjectid) { continue }
        $gcCaller = $gcDirectory.Data.azureactivedirectoryobjectid
        $gcWho = Compliance-Read '/api/data/v9.2/WhoAmI' $null $gcCaller
        if (-not $gcWho.Success -or $gcWho.Data.UserId -ine $gcUser) { continue }
        $gcDenied = Compliance-Read '/api/data/v9.2/a365_LedgerCommand' @{command='complianceList';year='2026';month='12'} $gcCaller
        Compliance-Check (-not $gcDenied.Success -and $gcDenied.Message -like '*Payroll Admin access is required*') 'Verified employee cannot invoke compliance reads'
        foreach ($gcSet in @('a365_governmentcompliances','a365_complianceevidences')) {
            $gcId = if ($gcSet -ceq 'a365_governmentcompliances') { 'a365_governmentcomplianceid' } else { 'a365_complianceevidenceid' }
            $gcDirect = Compliance-Read "/api/data/v9.2/${gcSet}?`$select=$gcId&`$top=1" $null $gcCaller
            Compliance-Check (-not $gcDirect.Success -and $gcDirect.Message -match '403|prvRead|ReadAccess|access|permission') "Verified employee cannot directly read $gcSet"
        }
        $gcOrdinary++; if ($gcOrdinary -ge 2) { break }
    }
}
$gcReport = [ordered]@{VerifiedAt=[datetime]::UtcNow.ToString('o');Environment=$gcEnvironment;Checks=$gcChecks;ActiveGuards=@($gcSteps.Data.value).Count;OrdinaryEmployeeAccountsVerified=$gcOrdinary;PaymentTypeCount=@($gcOptions.Data.paymentTypes).Count;BusinessRecordsWritten=$false;AppDeployed=$false;FinancialRollbackConcurrencyVerified=$false;LiveAttachmentAccessVerified=$false;Limits='Real create/payment/unlock/copy/file checks require owner Payment Type choices and controlled test records. Browser checks use synthetic data. Direct document-ID and signed-in Power Apps checks remain pending.'}
$gcReport | ConvertTo-Json -Depth 12 | Set-Content -Encoding UTF8 (Join-Path $gcRoot 'docs/government-compliance-live-verification.json')
Write-Host "Passed $($gcChecks.Count) read-only Dev checks; $gcOrdinary ordinary employee accounts verified. No business records written. Financial and attachment end-to-end checks remain pending."
