# Leave automatic-credit repair — prepared December 3, 2026

## Confirmed failure

The live `a365_LeaveCommand` API returned `LEAVE: Unknown Leave command.` for
the read-only `autoStatus` request (correlation
`32e07008-5395-4df4-88d0-2063fcdf1629`). This confirms the app/backend mismatch,
rather than a missing-history or browser-cache problem.

PAC `org who` verified The Daily Operation - Dev:
`https://org9a7651f0.crm5.dynamics.com`, environment
`b58b083e-d27d-eabd-a143-2a49dcb9d89a`. The live Leave assembly
`1d8034c7-e2cd-f111-a05a-000d3a8014e4` is version `1.0.3.13`; its only
registered types are LeaveCommand and ProtectLeaveWrites. No automatic-credit
or regularization steps were returned by the registration-name query.

## Prepared repair

Deploy the existing, owner-confirmed December 1 Leave implementation only:

1. Back up the current Leave DLL and affected registration metadata. Recheck the
   active organization and existing `A365_DailyOperations` solution.
2. Update that assembly to the signed `1.0.3.15` DLL built from the current Leave
   sources. Prepared SHA256:
   `45AF8301BCDFC1E37676FD7BBAE937C08F41476C9631E52B0AF83528CD467E1B`.
3. Register `A365.Leave.Plugins.AutomaticCreditWorker` with two server-only,
   asynchronous PostOperation steps on `a365_leavecoordination`: Create and Update.
   The Update step filters `a365_name`; each has PostImage alias `CreditJob`,
   containing `a365_name,a365_token` (Create uses message property `Id`, Update
   uses `Target`). Run in the calling user's context; the API
   retains admin authorization and validates the dedicated job/attempt identity.
4. Register `A365.Leave.Plugins.RecordEmployeeRegularization` with a server-only,
   synchronous PostOperation employee Update step filtered to
   `a365_employmenttype`; PreImage alias `EmploymentBefore` contains that column.
   This records future Probationary-to-Regular transitions in the same transaction.
5. Add the new registrations to the existing solution and verify exact type,
   message, table, enabled state, stage, mode, image and filtering settings.
   Preserve existing API bindings and direct-write guards.

No new tables, columns, roles, reset, migration, Government Compliance backend,
or frontend deployment is part of this repair. The screenshot already shows the
matching frontend recovery. Opening Leave pages after release enables the
previously approved automatic current-year credit workflow: admin pages queue
bounded server processing and personal history updates only the authenticated
employee. Original credit/usage records and payroll snapshots remain preserved.

## Verification

Signed compilation and 502 synthetic server checks pass: policy, annual rounding,
issuance, eligibility, regularization, personal isolation, background paging,
worker redelivery/retry, refresh preservation and conversions. No live financial
records or emails were created by preparation. The preceding frontend checks
passed 680 tests, source lint, production build and five desktop/mobile scenarios.

After authorized deployment, verify DLL identity/hash, all registrations and the
read-only status command. Verify admin-job completion and personal balance access
in their actual user contexts; inspect failures before retrying. Never impersonate
an employee by supplying another employee ID. Live concurrency and ordinary-user
access remain unverified until those checks are possible.

## Recovery boundary

On registration/deployment failure, disable newly added steps and restore the
verified prior assembly/registrations before further page-triggered updates.
Restoring code cannot undo committed credit movements. If credits have already
posted, preserve their audit history and investigate; never delete transactions
or restore stale balances as a deployment rollback.

## Deployed result

The owner authorized deployment to Dev. Version `1.0.3.15` is live and its
SHA256 matches the tested DLL. All three steps and required images are enabled
and registered in the existing solution. Deployment evidence:
[leave-automatic-credit-deployment.json](leave-automatic-credit-deployment.json).
The original `1.0.3.13` DLL and intermediate `1.0.3.14` DLL are backed up under
`scripts/leave-schema/.work/automatic-credit-release/`.

Live verification exposed and corrected a system-originated async identity
problem in `1.0.3.14`. The job now saves the authenticated requesting admin in
its existing bounded coordination payload. The worker restores that admin as
effective caller, and `autoStep`/`autoFail` recheck the caller's Payroll Admin
role plus the saved job identity and attempt. No role grants or authorization
bypass were introduced. Regressions cover a system initiator, non-admin effective
caller, mismatched requesting admin and stale worker delivery.

The authorized retry completed the December 3 automatic job across all eight
employee records. The signed-in owner's own personal update and scoped leave/
credit reads also passed. This exercises actual backend processing, not just
metadata or synthetic responses. Current-year automatic credit movements may
have been appended by that workflow; original transactions remain preserved.
No reset, migration, schema/security change, email or frontend deployment ran.

Ordinary Employee-role isolation, live processing beyond one page, concurrent
live sessions and a real future
employment transition remain unverified. The old failed background attempt is
retained for diagnosis; its old attempt cannot modify the completed replacement
job. Do not treat that earlier system job as the current update outcome.


Final checks after the correction: all 680 application tests across 64 files,
502 server checks, source lint excluding generated artifacts/work directories,
TypeScript/production build and diff checks pass. Build retains existing large
chunk warnings. Five synthetic desktop/mobile Playwright scenarios pass after
local navigation timeouts were diagnosed using an instrumented copy of the same
scenario script; external traffic remained blocked. Live backend verification
above is separate from these synthetic browser checks.
