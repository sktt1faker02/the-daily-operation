param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$gcRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$gcCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$gcEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$gcWork = Join-Path $PSScriptRoot '.work/permissions'
New-Item -ItemType Directory -Force -Path $gcWork | Out-Null
function Compliance-PermissionApi([string]$Path, [string]$Method = 'GET', $Body = $null) {
    if ($Path -notmatch '^/api/data/v9\.2/(roles|EntityDefinitions|RetrieveRolePrivilegesRole|sdkmessageprocessingsteps|plugintypes)') { throw 'Outside compliance role scope.' }
    if ($Method -ne 'GET' -and (-not $Apply -or $Path -notmatch '^/api/data/v9\.2/roles\([0-9a-f-]+\)/Microsoft.Dynamics.CRM.AddPrivilegesRole$')) { throw 'Only explicit additive grants allowed.' }
    $gcArgs = @('api','request','--target','dataverse','--environment',$gcEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-security;agent=codex')
    if ($Method -ne 'GET') { $gcBody = Join-Path $gcWork 'request.json'; [IO.File]::WriteAllText($gcBody, ($Body | ConvertTo-Json -Depth 15 -Compress), (New-Object Text.UTF8Encoding($false))); $gcArgs += @('--body-file',$gcBody,'--header','MSCRM.SolutionUniqueName:A365_DailyOperations') }
    $gcResult = & $gcCli @gcArgs
    if ($LASTEXITCODE -ne 0) { throw "Compliance permission request failed: $($gcResult -join ' ')" }
    if ($gcResult) { return (($gcResult -join "`n") | ConvertFrom-Json) }
}
$gcRoles = Compliance-PermissionApi '/api/data/v9.2/roles?$select=roleid,name,_businessunitid_value&$filter=name eq ''A365 - Payroll Admin'''
if (@($gcRoles.value).Count -ne 1 -or $gcRoles.value[0].roleid -cne '6217c17c-3ea8-f111-aaad-000d3a853079') { throw 'Unexpected Payroll Admin role.' }
$gcRole = $gcRoles.value[0]
$gcExpected = [ordered]@{
    a365_governmentcompliance = @('Create','Read','Write','Append','AppendTo')
    a365_complianceevidence = @('Create','Read','Write','Append','AppendTo')
    annotation = @('Create','Read','Append')
    a365_ledgertransaction = @('Create','Read','Write','Append')
    a365_ledgeroperation = @('Read')
    systemuser = @('Read','AppendTo')
}
$gcGrants = @()
foreach ($gcTable in $gcExpected.Keys) {
    $gcMeta = Compliance-PermissionApi "/api/data/v9.2/EntityDefinitions(LogicalName='$gcTable')?`$select=LogicalName,Privileges"
    foreach ($gcType in $gcExpected[$gcTable]) {
        $gcPrivilege = @($gcMeta.Privileges | Where-Object PrivilegeType -CEQ $gcType)
        $gcDepth = if ($gcTable -ceq 'annotation') { 'Basic' } else { 'Global' }
        if ($gcPrivilege.Count -ne 1 -or ($gcDepth -ceq 'Global' -and -not $gcPrivilege[0].CanBeGlobal) -or ($gcDepth -ceq 'Basic' -and -not $gcPrivilege[0].CanBeBasic)) { throw "Unsupported privilege $gcTable/$gcType/$gcDepth" }
        $gcGrants += @{PrivilegeId=$gcPrivilege[0].PrivilegeId;PrivilegeName=$gcPrivilege[0].Name;Depth=$gcDepth;BusinessUnitId=$gcRole._businessunitid_value}
    }
}
$gcBefore = Compliance-PermissionApi "/api/data/v9.2/RetrieveRolePrivilegesRole(RoleId=$($gcRole.roleid))"
$gcMissing = @($gcGrants | Where-Object { $gcGrant=$_; -not @($gcBefore.RolePrivileges | Where-Object { $_.PrivilegeId -ceq $gcGrant.PrivilegeId -and ($_.Depth -ceq $gcGrant.Depth -or ($gcGrant.Depth -ceq 'Basic' -and $_.Depth -in @('Local','Deep','Global'))) }).Count })
$gcReport = [ordered]@{Date=(Get-Date -Format 'yyyy-MM-dd');Environment=$gcEnvironment;Role=$gcRole.name;RoleId=$gcRole.roleid;ProposedMissingGrants=$gcMissing;Applied=$false;UnrelatedPrivilegesPreserved=$null;AssignmentsChanged=$false;EmployeeGrantsAdded=$false}
$gcPath = Join-Path $gcRoot 'docs/government-compliance-permissions-verification.json'
$gcReport | ConvertTo-Json -Depth 12 | Set-Content -Encoding UTF8 $gcPath
if (-not $Apply) { Write-Host "Read-only compliance role review: $($gcMissing.Count) missing additive grants; none applied."; return }
$gcTypes = Compliance-PermissionApi '/api/data/v9.2/plugintypes?$select=plugintypeid,typename&$filter=typename eq ''A365.Ledger.Plugins.ProtectComplianceWrites'''
if (@($gcTypes.value).Count -ne 1) { throw 'Compliance guard is not registered.' }
foreach ($gcTable in @('a365_governmentcompliance','a365_complianceevidence','annotation')) {
    foreach ($gcMessage in @('Create','Update','Delete')) {
        $gcName = "A365 Ledger ProtectComplianceWrites $gcTable $gcMessage"
        $gcSteps = Compliance-PermissionApi "/api/data/v9.2/sdkmessageprocessingsteps?`$select=name,stage,mode,statecode,_eventhandler_value&`$filter=name eq '$gcName'"
        if (@($gcSteps.value).Count -ne 1 -or $gcSteps.value[0].stage -ne 20 -or $gcSteps.value[0].mode -ne 0 -or $gcSteps.value[0].statecode -ne 0 -or $gcSteps.value[0]._eventhandler_value -cne $gcTypes.value[0].plugintypeid) { throw "Active synchronous compliance guard required: $gcTable/$gcMessage" }
    }
}
if ($gcMissing.Count) { Compliance-PermissionApi "/api/data/v9.2/roles($($gcRole.roleid))/Microsoft.Dynamics.CRM.AddPrivilegesRole" POST @{Privileges=$gcMissing} | Out-Null }
$gcAfter = Compliance-PermissionApi "/api/data/v9.2/RetrieveRolePrivilegesRole(RoleId=$($gcRole.roleid))"
foreach ($gcGrant in $gcGrants) {
    if (-not @($gcAfter.RolePrivileges | Where-Object { $_.PrivilegeId -ceq $gcGrant.PrivilegeId -and ($_.Depth -ceq $gcGrant.Depth -or ($gcGrant.Depth -ceq 'Basic' -and $_.Depth -in @('Local','Deep','Global'))) }).Count) { throw 'An expected compliance privilege is not yet visible.' }
}
foreach ($gcOld in $gcBefore.RolePrivileges) { if (-not @($gcAfter.RolePrivileges | Where-Object { $_.PrivilegeId -ceq $gcOld.PrivilegeId -and $_.Depth -ceq $gcOld.Depth }).Count) { throw 'An unrelated privilege changed. Inspect immediately.' } }
$gcReport.Applied = $true; $gcReport.UnrelatedPrivilegesPreserved = $true
$gcReport | ConvertTo-Json -Depth 12 | Set-Content -Encoding UTF8 $gcPath
Write-Host 'Compliance grants applied and verified; all existing privileges preserved. No role assignments, employee grants, Notes Write/Delete or elevation added.'
