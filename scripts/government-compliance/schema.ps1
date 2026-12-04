param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$gcRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$gcEnvironment = 'https://org9a7651f0.crm5.dynamics.com'
$gcSolution = 'A365_DailyOperations'
$gcCli = 'C:/Users/Jomari/AppData/Local/npm-cache/_npx/85d9fc08972aaccb/node_modules/@microsoft/dataverse/bin/win-x64/dataverse.exe'
$gcWork = Join-Path $PSScriptRoot '.work'
New-Item -ItemType Directory -Force -Path $gcWork | Out-Null
function Compliance-Api([string]$Path, [string]$Method = 'GET', $Body = $null) {
    if ($Path -notmatch '^/api/data/v9\.2/(EntityDefinitions|RelationshipDefinitions|solutions\?|AddSolutionComponent|PublishXml)') { throw 'Outside approved compliance metadata scope.' }
    if ($Method -ne 'GET' -and -not $Apply) { throw 'Explicit -Apply required.' }
    $gcArgs = @('api','request','--target','dataverse','--environment',$gcEnvironment,'--path',$Path,'--method',$Method,'--context','app=dataverse-skills/1.16.0;skill=dv-metadata;agent=codex')
    if ($Method -ne 'GET') {
        $gcBodyFile = Join-Path $gcWork 'request.json'
        [IO.File]::WriteAllText($gcBodyFile, ($Body | ConvertTo-Json -Depth 50 -Compress), (New-Object Text.UTF8Encoding($false)))
        $gcArgs += @('--body-file',$gcBodyFile,'--header',"MSCRM.SolutionUniqueName:$gcSolution",'--header','Prefer:return=representation')
    }
    $gcResult = & $gcCli @gcArgs
    if ($LASTEXITCODE -ne 0) { throw "Compliance metadata request failed: $Method $Path. $($gcResult -join ' ') Inspect current state before retrying." }
    if ($gcResult) { return (($gcResult -join "`n") | ConvertFrom-Json) }
}
function Compliance-Label([string]$Text) { return @{ LocalizedLabels = @(@{Label=$Text;LanguageCode=1033}) } }
function Compliance-Field([string]$Schema, [string]$Label, [string]$Type, $Extra = @{}) {
    $gcField = @{'@odata.type'="Microsoft.Dynamics.CRM.${Type}AttributeMetadata";SchemaName=$Schema;DisplayName=(Compliance-Label $Label);RequiredLevel=@{Value='None'};IsAuditEnabled=@{Value=$true}}
    foreach ($gcKey in $Extra.Keys) { $gcField[$gcKey] = $Extra[$gcKey] }
    return $gcField
}
function Compliance-Choice([string]$Schema, [string]$Label, [string[]]$Labels) {
    $gcOptions = @()
    for ($gcIndex=0; $gcIndex -lt $Labels.Count; $gcIndex++) { $gcOptions += @{Value=(749910000+$gcIndex);Label=(Compliance-Label $Labels[$gcIndex])} }
    return Compliance-Field $Schema $Label 'Picklist' @{ OptionSet=@{'@odata.type'='Microsoft.Dynamics.CRM.OptionSetMetadata';IsGlobal=$false;OptionSetType='Picklist';Options=$gcOptions} }
}
function Compliance-Table([string]$Schema, [string]$Display, [object[]]$Fields) {
    $gcLogical = $Schema.ToLowerInvariant()
    $gcFound = Compliance-Api "/api/data/v9.2/EntityDefinitions?`$select=LogicalName,SchemaName,OwnershipType,MetadataId&`$filter=LogicalName eq '$gcLogical'"
    if (@($gcFound.value).Count) {
        if ($gcFound.value[0].SchemaName -cne $Schema -or $gcFound.value[0].OwnershipType -cne 'OrganizationOwned') { throw "Incompatible existing table $gcLogical" }
        # Do not silently accept a partially created or differently configured table.
        $gcExisting = Compliance-Api "/api/data/v9.2/EntityDefinitions(LogicalName='$gcLogical')?`$select=LogicalName,IsAuditEnabled,IsOptimisticConcurrencyEnabled&`$expand=Attributes(`$select=LogicalName,AttributeType,SchemaName)"
        if (-not $gcExisting.IsAuditEnabled.Value -or -not $gcExisting.IsOptimisticConcurrencyEnabled) { throw "Audit/concurrency mismatch for $gcLogical" }
        foreach ($gcField in $Fields) {
            $gcMatch = @($gcExisting.Attributes | Where-Object SchemaName -CEQ $gcField.SchemaName)
            if ($gcMatch.Count -gt 1) { throw "Duplicate field $gcLogical/$($gcField.SchemaName)." }
            if ($gcMatch.Count -eq 0) { Compliance-Api "/api/data/v9.2/EntityDefinitions(LogicalName='$gcLogical')/Attributes" POST $gcField | Out-Null }
        }
        return
    }
    Compliance-Api '/api/data/v9.2/EntityDefinitions' POST @{
        '@odata.type'='Microsoft.Dynamics.CRM.EntityMetadata';SchemaName=$Schema;DisplayName=(Compliance-Label $Display);DisplayCollectionName=(Compliance-Label "$Display Records")
        OwnershipType='OrganizationOwned';HasActivities=$false;HasNotes=$false;IsActivity=$false;IsAuditEnabled=@{Value=$true};IsOptimisticConcurrencyEnabled=$true;PrimaryNameAttribute='a365_name'
        Attributes=$Fields
    } | Out-Null
}
function Compliance-Lookup([string]$Table, [string]$Schema, [string]$Display, [string]$Target) {
    $gcLogical = $Schema.ToLowerInvariant()
    $gcFound = Compliance-Api "/api/data/v9.2/EntityDefinitions(LogicalName='$Table')/ManyToOneRelationships?`$select=ReferencingAttribute,ReferencedEntity,CascadeConfiguration&`$filter=ReferencingAttribute eq '$gcLogical'"
    if (@($gcFound.value).Count) {
        if (@($gcFound.value).Count -ne 1 -or $gcFound.value[0].ReferencedEntity -cne $Target -or $gcFound.value[0].CascadeConfiguration.Delete -cne 'Restrict') { throw "Incompatible relationship $Table/$gcLogical" }
        return
    }
    Compliance-Api '/api/data/v9.2/RelationshipDefinitions' POST @{
        '@odata.type'='Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata';SchemaName="${Table}_${gcLogical}";ReferencedEntity=$Target;ReferencingEntity=$Table
        Lookup=@{'@odata.type'='Microsoft.Dynamics.CRM.LookupAttributeMetadata';SchemaName=$Schema;DisplayName=(Compliance-Label $Display);RequiredLevel=@{Value='None'};IsAuditEnabled=@{Value=$true}}
        CascadeConfiguration=@{Assign='NoCascade';Delete='Restrict';Merge='NoCascade';Reparent='NoCascade';Share='NoCascade';Unshare='NoCascade'}
    } | Out-Null
}
$gcConfig = Get-Content -Raw (Join-Path $gcRoot 'power.config.json') | ConvertFrom-Json
if ($gcConfig.environmentId -cne 'b58b083e-d27d-eabd-a143-2a49dcb9d89a') { throw 'Unexpected Code App environment.' }
$gcContainer = Compliance-Api "/api/data/v9.2/solutions?`$select=solutionid,uniquename,ismanaged&`$expand=publisherid(`$select=customizationprefix,customizationoptionvalueprefix)&`$filter=uniquename eq '$gcSolution'"
if (@($gcContainer.value).Count -ne 1 -or $gcContainer.value[0].ismanaged -or $gcContainer.value[0].publisherid.customizationprefix -cne 'a365' -or $gcContainer.value[0].publisherid.customizationoptionvalueprefix -ne 74991) { throw 'Unexpected solution/publisher.' }
$gcCandidates = Compliance-Api '/api/data/v9.2/EntityDefinitions?$select=LogicalName,SchemaName,DisplayName&$filter=LogicalName eq ''a365_governmentcompliance'' or LogicalName eq ''a365_complianceevidence'''
Write-Host "Existing compliance metadata matches: $(@($gcCandidates.value).Count)."
$gcAmount = Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_ledgertransaction'')/Attributes(LogicalName=''a365_amount'')/Microsoft.Dynamics.CRM.DecimalAttributeMetadata?$select=Precision,MinValue,MaxValue'
if ($gcAmount.Precision -ne 2 -or $gcAmount.MinValue -ne -1000000000 -or $gcAmount.MaxValue -ne 1000000000) { throw 'Ledger numeric contract changed; review before provisioning.' }
if (-not $Apply) { Write-Host 'Read-only compliance metadata preflight passed. No changes.'; return }
$gcName = Compliance-Field 'a365_Name' 'Name' 'String' @{MaxLength=850;IsPrimaryName=$true;RequiredLevel=@{Value='ApplicationRequired'}}
$gcDate = @{Format='DateOnly';DateTimeBehavior=@{Value='DateOnly'}}
$gcItemFields = @(
    $gcName
    (Compliance-Field 'a365_Year' 'Year' 'Integer' @{MinValue=1900;MaxValue=9999})
    (Compliance-Field 'a365_Month' 'Month' 'Integer' @{MinValue=1;MaxValue=12})
    (Compliance-Choice 'a365_GovernmentAgency' 'Government Agency' @('BIR','SSS','PHIC / PhilHealth','HDMF / Pag-IBIG'))
    (Compliance-Choice 'a365_PaymentType' 'Payment Type' @())
    (Compliance-Choice 'a365_ComplianceStatus' 'Status' @('Pending Payment','Paid'))
    (Compliance-Field 'a365_DueDate' 'Due Date' 'DateTime' $gcDate)
    (Compliance-Field 'a365_AmountDue' 'Amount Due' 'Decimal' @{Precision=2;MinValue=-1000000000;MaxValue=1000000000})
    (Compliance-Field 'a365_PaymentDate' 'Payment Date' 'DateTime' $gcDate)
    (Compliance-Field 'a365_PaidOn' 'Paid On' 'DateTime' @{Format='DateAndTime';DateTimeBehavior=@{Value='UserLocal'}})
    (Compliance-Field 'a365_UnlockedOn' 'Unlocked On' 'DateTime' @{Format='DateAndTime';DateTimeBehavior=@{Value='UserLocal'}})
    (Compliance-Field 'a365_CopyOperationId' 'Copy Operation ID' 'String' @{MaxLength=36})
)
Compliance-Table 'a365_GovernmentCompliance' 'Government Compliance' $gcItemFields
# Name is supplied by the native guard/business command. A client-required
# primary name would stop maker/form entry before that guard can generate it.
$gcPrimaryName = Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_governmentcompliance'')/Attributes(LogicalName=''a365_name'')/Microsoft.Dynamics.CRM.StringAttributeMetadata?$select=RequiredLevel'
if ($gcPrimaryName.RequiredLevel.Value -cne 'None') {
    Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_governmentcompliance'')/Attributes(LogicalName=''a365_name'')' PUT (Compliance-Field 'a365_Name' 'Name' 'String' @{MaxLength=850;IsPrimaryName=$true;RequiredLevel=@{Value='None'}}) | Out-Null
}
# Owner superseded SharePoint with Dataverse attachments on 2026-12-01.
# Native annotation CRUD can be guarded; file-column commit/delete messages in
# this environment explicitly disallow custom processing steps. Reuse Notes
# binaries through a self-lookup, never a third custom business table.
$gcEvidenceFields = @(
    $gcName
    (Compliance-Choice 'a365_EvidenceCategory' 'Evidence Category' @('Source Document','Confirmation Email','Payment Receipt'))
    (Compliance-Choice 'a365_ReferenceType' 'Reference Type' @('Uploaded File','URL'))
    (Compliance-Field 'a365_Url' 'URL' 'Memo' @{MaxLength=1048576})
)
Compliance-Table 'a365_ComplianceEvidence' 'Compliance Evidence' $gcEvidenceFields
$gcNotes = Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_complianceevidence'')?$select=HasNotes'
if (-not $gcNotes.HasNotes) { Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_complianceevidence'')' PUT @{'@odata.type'='Microsoft.Dynamics.CRM.EntityMetadata';HasNotes=$true} | Out-Null }
Compliance-Lookup 'a365_governmentcompliance' 'a365_PaidBy' 'Paid By' 'systemuser'
Compliance-Lookup 'a365_governmentcompliance' 'a365_UnlockedBy' 'Unlocked By' 'systemuser'
Compliance-Lookup 'a365_governmentcompliance' 'a365_CopiedFrom' 'Copied From' 'a365_governmentcompliance'
Compliance-Lookup 'a365_complianceevidence' 'a365_ComplianceItem' 'Compliance Item' 'a365_governmentcompliance'
Compliance-Lookup 'a365_complianceevidence' 'a365_FileEvidence' 'Original File Evidence' 'a365_complianceevidence'
Compliance-Lookup 'a365_ledgertransaction' 'a365_SourceCompliance' 'Source Compliance Item' 'a365_governmentcompliance'
$gcKeys = Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_governmentcompliance'')/Keys?$select=SchemaName,KeyAttributes,EntityKeyIndexStatus'
if (-not @($gcKeys.value | Where-Object SchemaName -CEQ 'a365_ComplianceCopySource').Count) {
    Compliance-Api '/api/data/v9.2/EntityDefinitions(LogicalName=''a365_governmentcompliance'')/Keys' POST @{SchemaName='a365_ComplianceCopySource';DisplayName=(Compliance-Label 'Unique copy operation and source');KeyAttributes=@('a365_copyoperationid','a365_copiedfrom')} | Out-Null
}
$gcEvidence = [ordered]@{Date=(Get-Date -Format 'yyyy-MM-dd');Environment=$gcEnvironment;Solution=$gcSolution;Phase='Dataverse evidence schema provisioned; see separate server/permission verification';Tables=@()}
foreach ($gcTable in @('a365_governmentcompliance','a365_complianceevidence','a365_ledgertransaction')) {
    $gcMeta = Compliance-Api "/api/data/v9.2/EntityDefinitions(LogicalName='$gcTable')?`$select=MetadataId,LogicalName,SchemaName,EntitySetName,PrimaryIdAttribute,IsAuditEnabled,IsOptimisticConcurrencyEnabled&`$expand=Attributes(`$select=LogicalName,SchemaName,AttributeType),ManyToOneRelationships(`$select=ReferencingAttribute,ReferencedEntity,ReferencingEntityNavigationPropertyName,CascadeConfiguration),Keys(`$select=SchemaName,KeyAttributes,EntityKeyIndexStatus)"
    Compliance-Api '/api/data/v9.2/AddSolutionComponent' POST @{ComponentId=$gcMeta.MetadataId;ComponentType=1;SolutionUniqueName=$gcSolution;AddRequiredComponents=$false} | Out-Null
    $gcEvidence.Tables += $gcMeta
}
Compliance-Api '/api/data/v9.2/PublishXml' POST @{ParameterXml='<importexportxml><entities><entity>a365_governmentcompliance</entity><entity>a365_complianceevidence</entity><entity>a365_ledgertransaction</entity></entities></importexportxml>'} | Out-Null
$gcEvidence | ConvertTo-Json -Depth 30 | Set-Content -Encoding UTF8 (Join-Path $gcRoot 'docs/government-compliance-schema-verification.json')
Write-Host 'Compliance schema verified/provisioned. This script changes no roles, financial records or app deployment; inspect separate server/permission reports for activation status.'
