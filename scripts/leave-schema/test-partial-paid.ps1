$ErrorActionPreference = 'Stop'
$splitRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$splitSdk = 'C:/Users/Jomari/AppData/Local/Microsoft/PowerAppsCLI/Microsoft.PowerApps.CLI.2.13.1/tools/Microsoft.Xrm.Sdk.dll'
$splitAssembly = Join-Path $splitRoot 'plugins/A365.Leave.Plugins/bin/A365.Leave.Plugins.dll'
[Reflection.Assembly]::LoadFrom($splitSdk) | Out-Null
[Reflection.Assembly]::LoadFrom($splitAssembly) | Out-Null
Add-Type -Path (Join-Path $splitRoot 'plugins/A365.Leave.Plugins/PartialPaidLeave.Tests.cs') -ReferencedAssemblies @($splitSdk, $splitAssembly, 'System.Runtime.Serialization', 'System.Web.Extensions')
$splitChecks = [PartialPaidLeaveTests]::Run()
$calendarChecks = [PartialPaidLeaveTests]::RunCalendarCorrection()
Write-Host "Passed $calendarChecks calendar correction checks: read-only preview, stale review, rollback, canonical keys, audit, retries and authorization."
Write-Host "Passed $splitChecks partial-paid issuance checks using synthetic services. No live records, Dataverse calls or email."
$annualChecks = [PartialPaidLeaveTests]::RunAnnualAllocation()
$syncChecks = [PartialPaidLeaveTests]::RunEmployeeSync()
$sickChecks = [PartialPaidLeaveTests]::RunSickEligibility()
Write-Host "Passed $sickChecks sick-leave eligibility checks: probationary, January reset, regularization, refresh and retries."
Write-Host "Passed $syncChecks employee leave setup checks: accrual, conversion, authorization, rollback and retries."
Write-Host "Passed $annualChecks annual allocation checks: first-of-month VL, exact annual rounding, period boundaries and retries."
$automaticChecks = [PartialPaidLeaveTests]::RunAutomaticCredits()
Write-Host "Passed $automaticChecks automatic credit checks: personal scope, admin paging, regularization, eligibility adjustments, worker redelivery and retry."
