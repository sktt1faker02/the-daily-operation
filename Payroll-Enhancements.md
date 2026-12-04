# Payroll Enhancements

This file is the ongoing change log for Payroll enhancements. Use
`docs/payroll-task-phases.md` as the template and reference for phase-based
planning; keep dated implementation history here.

## Change Log

### 2026-12-04 - Allow 2027 Leave with pending-Eid warning

Owner authorized 2027 requests using confirmed Philippine holidays while
Eid'l Fitr/Adha declarations remain pending. Added a 2027-only `allowRequests`
calendar option, preserving `complete: false`, and a server-driven preview
warning. Confirmed holidays/weekends remain excluded; February 25 remains a
working day. Unknown/incomplete 2028+ years stay blocked. Saved allocations and
current balance-period rules are preserved.

Changed approved policy, server rules/preview, Add Leave, preview transport,
legacy Payroll fallback and targeted rule/service/browser checks. Added a
preview-first, ETag-protected existing-policy update for pipeline targets; no
schema, role or historical-record changes. All 713 app tests, 655 server checks,
104 browser checks, lint and build pass. Published Leave 1.0.3.23 and the Code App
to Dev and verified the assembly hash and active policy's 2027 flag. The owner's
pipeline target still needs that configuration flag after promotion.
Verification and release results:
[2027 calendar follow-up](docs/leave-holiday-calendar.md).

### 2026-12-04 - Repair employee regularization context validation

Fixed the Leave handler's assumption that the immediate parent always supplies
the employee identity. Validated the originating Update Target/before-image and
supported matching nested API snapshots while retaining transition, transaction
and access checks. Added positive, idempotency and invalid-context regressions.

Employee Add/Edit errors now use reviewed messages instead of raw Dataverse
traces. Browser checks cover retained values, pending submission, successful
retry and mobile layout. No leave formulas, history, schema or roles changed.
All 709 app tests, lint, build, three browser scenarios and 587 server assertions
passed. Leave 1.0.3.22 and the Code App were deployed to Dev; DLL hash verified. Live owner
regularization remains to be retried; no actual employee or credit data was
changed for testing.
See [requirements, verification and limits](docs/employee-regularization-fix.md).

### 2026-12-04 - Move Leave Conversion actions into the header

Moved Load active employees, Save, payment status/Mark as paid and Unlock to
the upper-right of the year detail header, matching Payroll. Save is outlined
and Unlock uses the destructive style. Actions wrap on small screens and retain
their existing confirmations, permissions and pending-state guards.

Changed the conversion page/component and added header-placement assertions to
the page test and synthetic browser checks. All 14 browser scenarios pass,
including desktop/mobile placement and existing payment/unlock flows. Full suite:
697/701 initially passed under concurrent load; all 59 tests in the three affected
files passed on isolated retry, covering all four timing failures. Lint and build
passed (existing bundle-size warning); `git diff --check` passed. Published the
Code App successfully to Dev. No live payment or unlock was performed.

### 2026-12-04 - Deduct converted VL atomically when marked Paid

Owner confirmed: Unlock retains the deduction and re-payment applies only the
difference. Payment now appends conversion-linked Cash conversion/Restoration
credit movements with deterministic identities. Leave balance, payment snapshot
and cash Ledger commit together; errors roll back all. Re-payment includes its
own retained days in capacity and never deducts the same days again. Refresh
preserves retained consumption while unlocked without double-counting snapshots.

Paid UI shows original VL separately from remaining VL, and balance/history/
allocation-preview caches refresh after payment. Added strict append-only guards
and a legacy Refresh/re-payment integrity check. Uses existing credit fields,
choices and lookup; no schema/role/generated-source changes or historical migration.

Changed conversion handlers/credits/guards, Refresh integration, service/hook/
confirmation/display and focused tests. All 700 app tests, lint and server checks
pass: 325 Ledger/integration assertions; 91 conversion core, 16 balance, 23 load,
23 Refresh, 9 conversion/Refresh, 255 guards and 24 personal-read checks. See
[requirements and release verification](docs/leave-conversion-vl-deduction.md).

Deployed Leave 1.0.3.21 and the Code App to Dev; Accounting Ledger stays 1.0.0.8.
DLL hash, 14 guards and live remaining-VL reads verified. The 2026 conversion
remains unlocked and unchanged, with zero conversion-linked credit movements:
no real payment, automatic backfill or credit change was performed. Its next
confirmed payment applies the new deduction. Ordinary-role/live financial UAT
remains pending.

### 2026-12-04 - Match conversion roster in Ledger and add Unlock

Read-only live comparison found two extra inactive zero-value Ledger sources
outside the six visible 2026 conversion employees. Posting now uses the same
roster rule as the grid, keeping active zero payouts. Added confirmed, versioned
and audited Unlock, retaining Ledger rows until re-payment. Re-payment updates
existing rows, recreates deleted sources and removes excluded rows atomically;
source-version payment receipts prevent old retries from overwriting corrections.

Changed Leave and Ledger handlers/guards, conversion service/hook/dialog, Ledger
source descriptions and targeted server/UI/browser tests. No schema/role changes,
automatic live Unlock/payment or financial cleanup. See
[requirements and verification](docs/leave-conversion-unlock.md).

Deployed Ledger 1.0.0.8, Leave 1.0.3.20 and the Code App to Dev; hashes and
14 conversion guards verified. A rollback-only live 2026 reconciliation completed
without any persisted source/Ledger changes. Server checks pass (315 Ledger;
89/15/23 Leave; 255 guards), targeted UI/service tests pass (30), both browser
suites, lint and build pass. Full tests passed 696/698 initially; the two
existing timing failures passed in isolation. Real Unlock/payment remains for
the owner to confirm; the two inactive zero rows are retained until re-payment.

### 2026-12-04 - Repair Leave Conversion payment write-guard ancestry

Reproduced the reported Ledger-guard error with the original Leave API context
and no nested Ledger snapshot. Added a narrow transaction/source-bound allowance
for conversion payment coordination, new conversion Ledger rows and the exact
receipt. Native/manual writes, other Leave commands and unrelated source/bulk
writes remain blocked. The integration harness now invokes the real write guard
for every single/paired bulk financial write, including failure and retry paths.

Ledger server suite: 303 assertions; Leave core/balance/load checks: 81/15/23.
Deployed Ledger 1.0.0.7 and Leave 1.0.3.19 with matching DLL hashes. All 695
app tests, lint and build pass. The rollback-only live nested-API probe reaches
missing-source validation; conversion versions/status and Ledger revision/count/
balance remain unchanged. Direct posting is still denied. The 2026 conversion
remains unpaid; no real payment was retried. Normal app requests are unchanged.
See [guard correction and release verification](docs/leave-conversion-ledger.md).

### 2026-12-04 - Post newly paid leave conversions to Ledger

Deployed to Dev after owner confirmation: Leave Mark as Paid now posts one linked Payroll Debit per
recorded employee from the frozen conversion amount, including zero, in the same
server transaction. Added Manila payment dates, actor/time snapshots, stable
source/receipt identities, Ledger source labels, zero-value editing, exclusion
from manual Payroll history review and scoped query invalidation. Confirmation
explains the company-balance impact; posting failures propagate without success.

Changed Leave conversion payment/error handling, Ledger server posting/source
handling, Ledger and conversion UI, server build/tests and browser checks.
Both assemblies compile; 695 app tests, lint, build, 288 Ledger server assertions,
77 conversion core checks, 15 balance checks, 23 load checks, 14 conversion browser
checks and Ledger desktop/mobile browser checks pass. Documentation links and
`git diff --check` pass. See [implementation, checklist and release limits](docs/leave-conversion-ledger.md).

Both server DLLs were backed up and deployed hashes verified; Code App publishing
succeeded. Live year-list reads, 14 conversion guards, 38 Ledger runtime assertions
and direct-post rejection passed. A complete native solution snapshot was pulled
to the ignored release workspace and its DLL hashes verified. See
[deployment evidence](docs/leave-conversion-ledger-deployment.json). No schema/role
changes, real payments or historical posting. Existing paid years are not
backfilled without reviewed original dates. Existing Leave paid locking remains;
no new Unlock/correction policy. Live financial rollback/concurrency and actual
ordinary-role/hosted-browser checks remain unverified.

### 2026-12-03 - Reuse verified accruals and repair conversion-load pipelines

Implemented owner-approved performance improvements and the screenshot's load
failure. Admin sync now fingerprints the Manila day, employee eligibility inputs/
versions and policy, retaining a completed job while those inputs remain current.
Personal/worker checks use the existing 36-character coordination token as an
opaque fingerprint, invalidated by normal financial locks. Cached responses read
actual scoped balances; no business balance is stored in the checkpoint. Worker
pages share policy reads and recheck inputs before completing a queued revision.

Navigation reuses verified per-scope query results for one minute. Employee
create/update invalidates the relevant personal and admin verification queries.
Pending/failed/expired checks retain loading, retry and balance-action gating.

Conversion loading now allows paired Create/CreateMultiple and Update/UpdateMultiple
events only for its existing allowed write scopes. The synthetic conversion data
client now invokes the real guard for both pipelines, retaining rejection of
existing detail updates and credit writes. The former tests missed that pairing.

Signed backend `1.0.3.17` is deployed to the confirmed Dev environment and matches
its tested DLL hash. Live accrual processing completed for eight employees; an
unchanged repeat returned completed in 480 ms without another queue attempt.
The owner's repeated personal check took 312 ms, with the same balances and no
checkpoint write. These are observed API checks, not guaranteed page-load times.

Retried the owner's failed 2026 load: one missing Active employee was added,
the six existing rows remained unchanged and the year stayed unpaid. Repeating
the original request added zero rows. No payment or historical reclassification
was performed. Client reuse changes remain local; no hosted app publication.

All 688 app tests, 533 server checks, five browser scenarios, source lint,
production build and diff checks pass. Build retains existing large-chunk warnings.
Verification and limits: [sync performance](docs/leave-sync-performance.md) and
[deployment evidence](docs/leave-sync-performance-deployment.json).

### 2026-12-03 - Move employee loading into Leave Conversion

Owner requested **Load active employees** in Leave Conversion and removal of
**Sync leave credits** plus the recorded-movement text from balance cards.
Implemented a confirmation action inside each saved unpaid conversion year,
with loading/retry states and edit/payment guards. Removed the obsolete sync
component and updated setup failure guidance to the current navigation.

Added `conversionLoadActive` to the existing Leave API. It reads the paged Active
roster, adds missing rows using existing defaults/rate validation, retains existing
limits/rates/paid history, serializes with employee locks and header row-version
concurrency, and treats committed retries as membership no-ops. It rejects paid
years, stale writes, ambiguous/legacy annual rows and oversized loads before new
conversion writes. No schema, roles, accrual or payment rules changed.

Signed Leave backend `1.0.3.16` is deployed to the previously confirmed Dev
environment; the downloaded DLL matches the tested hash. A validation-only probe
recognizes the new command, and the existing year read succeeds. No real employee
load, financial record change, payment or hosted UI publication was performed.
The new UI remains local. See [requirements/checks](docs/leave-conversion-load-active.md)
and [backend evidence](docs/leave-conversion-load-deployment.json).

Verification: all 685 app tests across 63 files, 523 synthetic server checks,
14 conversion browser checks and three balance-card removal scenarios pass;
source lint, production build and diff checks pass (generated artifacts/work
directories excluded from lint). Build retains existing large-chunk warnings.
Live verification limits are recorded in the linked checklist.

### 2026-12-03 - Fix Refresh preview for mixed SL eligibility

Read-only Dev reconciliation found that Refresh correctly returns zero SL
entitlement for probationary employees, while the client assumed five for every
employee. Updated `posting-service.ts` validation to accept the two approved
entitlements (0 or 5), retaining VL arithmetic, duplicate-ID, malformed-response,
negative-balance and confirmation protections. Added service regressions and
updated `leave-reset-ui-check.mjs` to exercise a mixed roster through the actual
service/dialog, including the automatic-credit boundary.

The owner's saved 2026 balances independently reconcile to 9 VL (10 earned,
1 paid day used, no paid conversion) and 1.5 SL (5 minus 3.5 used). Only the paid
VL portions on November 3 and 10 consume one day in total; saved Unpaid entries
do not consume credits and are not retrospectively reclassified by new accrual.

Verification: 53 targeted checks, all 683 application tests, seven desktop/mobile
browser scenarios, source lint, production build and diff checks pass. Build
retains existing large-chunk warnings. Details and limits: [Refresh eligibility fix](docs/leave-refresh-eligibility-fix.md).
Local client fix only; no backend/schema/role change, balance refresh execution,
historical allocation change, email or hosted app publication.

### 2026-12-03 - Present Leave accrual syncing as loading

Replaced the ordinary automatic-credit banner with a responsive loading panel:
Lucide spinner, polite busy status, "Updating leave balances" and clear accrual
sync wording. Hide zero-record progress and the immediate retry button. Queued
work still polls automatically; one minute without progress offers recovery,
and progress changes restart that timer. Actual failures keep a separate alert.
Saved history remains readable and unverified balances/actions stay gated.

Changed `automatic-credit-update.tsx`, its tests and the Leave browser script.
Five focused tests, all 681 application tests, five desktop/mobile browser
scenarios, source lint, production build and diff checks pass. Build retains
existing large-chunk warnings. Results are in the
[UI verification checklist](docs/leave-data-loading-fix.md). This follow-up is
a local UI change; no backend deployment or credit-rule/data change was made.

### 2026-12-03 - Deploy automatic Leave credit backend and repair worker identity

Owner authorized deployment to The Daily Operation - Dev. Updated the existing
Leave assembly to `1.0.3.15` and registered two async coordination-worker steps
plus the synchronous employee regularization step with verified images. Backups
and hash-checked deployment evidence are retained. No schema or role changes.

Live validation found that system-owned coordination writes produce a system
initiator for the async worker. The corrected job payload retains its requesting
admin; the worker restores that effective caller, and the API rechecks both their
Payroll Admin role and the saved job actor/attempt before work. This adds no
role grants or authorization bypass. Create PostImages use message property Id;
Update images use Target.

Changed `LeaveCommand.cs`, `AutomaticCredits.cs`, `PartialPaidLeave.Tests.cs`,
new `scripts/leave-schema/deploy-automatic-credits.ps1`, and release/evidence docs.
Signed server compilation and 502 synthetic checks pass, including system-origin
execution, non-admin effective callers, mismatched admins and worker redelivery.
The live December 3 job completed for all eight employee records; the signed-in
owner's own personal credit update and scoped Leave/Credit reads passed.
Final checks: all 680 application tests, source lint, production build and five
synthetic desktop/mobile scenarios pass. Build retains existing large-chunk warnings.

The authorized automatic workflow can append current-year credit movements;
original transactions and historical payroll remain preserved. No reset,
migration, email, frontend or Government Compliance backend deployment ran.
Ordinary Employee-role isolation, live concurrency and a real future employment
transition remain unverified. See [release verification](docs/leave-automatic-credit-release.md)
and [deployment evidence](docs/leave-automatic-credit-deployment.json).

### 2026-12-03 - Keep saved Leave history accessible when credit updates fail

Investigated both blocked Leave pages using read-only Dev metadata/data queries.
The live Leave assembly is `1.0.3.13`, modified November 9; the December 1
automatic-credit backend release remains undeployed and no durable credit job
exists at its configured identity. The client gated the entire workspace on the
new update commands, preventing otherwise independent history reads.

Changed `automatic-credit-update.tsx`, new `credit-readiness.ts`, `leave-balances.tsx`,
`leave-records.tsx` and `pages/leave.tsx` to keep saved history/filters/details
available while gating balances and Add/Refresh/Delete until verified completion.
Personal records retain authenticated, employee-scoped server reads. Added page
regressions and updated automatic-update component/browser checks. Investigation
and acceptance checks: [Leave data loading fix](docs/leave-data-loading-fix.md).

Verification: 40 focused tests, all 680 tests across 64 files, five desktop/mobile
Playwright scenarios, source lint (excluding generated artifacts/work directories),
TypeScript/production build and diff checks pass. Build retains existing large-chunk
warnings. Details are recorded in the linked checklist.

Limits: local implementation only; no deployment, schema, security, credit-rule,
stored leave or payroll snapshot changes. This recovery does not deploy automatic
credits. Backend/plugin-worker release and real-account isolation/completion
checks remain outstanding; failed updates cannot confirm current balances.

### 2026-12-01 - Start-of-month VL and automatic leave updates

Phase 3/12, Leave integration: implemented the owner-confirmed plan in PLANS.md.
VL is available at month start, with cumulative decimal rounding toward exactly
10 days annually. An existing full-year Regular employee with 2.33 remaining
through October and six days used reaches 4.00 on December 1, adding 0.84 and
0.83. Opening employee Leave History synchronizes only the authenticated employee;
opening admin Leave Management queues all employees in durable, bounded Dataverse
background pages. Shared identifiers, employee/job locks and attempt checks prevent
duplicate posting on repeat visits, stale worker delivery and retries.

Owner follow-up decisions supersede the earlier probationary VL behavior:
Probationary receives neither VL nor SL. Current-year automatic entitlement is
offset with append-only movements, preserving usage and original records. A future
admin Probationary-to-Regular edit records its Manila date transactionally as a
zero-day ledger marker; VL begins in that month, including a mid-month transition,
and SL receives five days. Existing Regular employees retain year-to-date
eligibility. No new date field is needed. Refresh balance also retains the
regularization evidence when projecting entitlement.

Changed features/files: LeaveCommand.cs (timing, eligibility and write scopes),
EmployeeLeave.cs (credit-only sync and transition recorder), AutomaticCredits.cs
(personal command, durable admin pages and async worker), PersonalLeaveReads.cs
(shared identity resolution), ResetBalances.cs (regularization-aware projection),
automatic-credit-service/update and their tests, both Leave pages and their tests,
sync/refresh wording, server build/test scripts and browser regression scripts.
The implementation and release checklist are in PLANS.md.

Verification: signed server build; 755 synthetic server assertions across policy,
issuance, calendar correction, annual rounding, eligibility, employee sync,
automatic processing, write guards, personal access, refresh and conversions.
Full Vitest: 577 tests across 56 files pass with one worker and a 15-second
timeout. The final retry-control/wording checks also pass (12 targeted tests).
Playwright/Edge: five automatic-update scenarios, 12 personal-history checks and
94 admin Leave checks pass with external requests blocked. Production build
passes with the existing large-chunk warning. Unscoped npm run lint passed before
the final wording edits; its later unsandboxed rerun stalled scanning generated
work, so final lint excludes artifacts/** and scripts/**/.work/** only.

Release limits: not deployed; no live credit records, schema, roles, generated
services, payroll snapshots or paid conversions changed. Backend release requires
two asynchronous coordination-worker steps and one synchronous employee-transition
step, followed by the matching browser app; exact settings are in PLANS.md.
Real-account isolation, live concurrency, transition image capture and multi-page
async completion/retry remain unverified. Failed or stalled jobs retain progress
and expose retry; actual platform limits must be checked during rollout. Historical
paid probationary usage can leave a negative balance requiring admin review;
unusual manual grants/adjustments are retained for separate review. No unattended
scheduler, prior-year recalculation or bulk balance reset is included.

### 2026-11-24 - Probationary sick-leave eligibility

Phase 3/12, Leave integration: probationary employees receive 0 SL, including
January 1; changing Employment Type to Regular grants the full 5 SL once for the
current year. Updated Leave server accrual, employee sync and balance refresh,
the employee update hook and refresh-dialog explanation. Existing usage and
prior-year history remain intact; automatic grant corrections append audit
movements. Other employment types and VL rules are unchanged.

Verification: signed server build, 307 synthetic server assertions (22 new
sick-eligibility assertions and 29 refresh checks), 15 targeted Vitest tests,
13 Playwright scenarios and production build pass. Lint passes with generated
`artifacts/**` and `scripts/**/.work/**` excluded; unscoped lint was stopped after
stalling. The full Vitest run (`--maxWorkers=2`) recorded 550 passes and 20
failures across five unchanged UI files under resource contention. All five
files pass isolated reruns with one worker and a 15-second timeout (81 tests);
no unrelated application/test changes were made. See
[policy and rollout checklist](docs/leave-sick-eligibility.md). No live data,
schema, role or deployment changes. Live account/security UAT and plugin/app
deployment remain required.

### 2026-11-23 - Sort payroll employees by hidden employee number

Phase 6/12: the payroll period entry table now sorts ascending by the existing
employee number while displaying only the employee name. Numeric segments sort
naturally (2 before 10); missing numbers sort last, with entry ID breaking ties.
The pure helper sorts a copy to preserve TanStack Query's cached data. Changed
`period-utils.ts` and `payroll-entry-table.tsx`; added colocated table regression
tests and `scripts/payroll-entry-order-ui-check.mjs`.

Verification checklist: employee-number order rather than name order; no number
column or visible number values; search/reset and refreshed data preserve order;
editable/read-only row actions target the correct entry; missing/duplicate numbers
are deterministic; source entries are not reordered. No calculation, schema,
security, stored record or export changes. All checklist items passed: 4 targeted
regression tests, 566 full-suite tests (54 files), production build and Playwright
checks at 1280px/390px with synthetic entries. Build retains existing large-chunk
notices. `npm run lint` and `git diff --check` passed.
No deployment or live Dataverse/security checks performed.

### 2026-11-13 - Use the runtime app identity in payslip email links

Fixed the Dev link retained after pipeline promotion. The payslip email service
now reads the current app/environment IDs through `getPowerContext`, validates
them and passes a clean HTTPS play URL into the HTML/plain-text composer.
Unavailable identity stops sending with a reload/retry message rather than
falling back to the bundled Dev configuration. No configuration/schema/security,
financial calculations or payroll lifecycle changes.

Phase 11/12 checklist: verify two runtime identities with the same code; HTML and
plain-text links; no session/query parameters; missing/malformed/rejected identity
sends nothing and permits retry; preserve existing notification behavior; verify
responsive email layout. Updated email composer/service, colocated tests,
fictional preview and [notification documentation](docs/payslip-ready-notifications.md).
Verification: 28 targeted tests, production build and Playwright email checks at
1000/390/320px passed. The full suite finished with 561/562 tests passing using
`--maxWorkers=2 --testTimeout=60000`; the unrelated Leave History partially paid
record test failed at `src/pages/leave-history.test.tsx:48` waiting for the table,
and also failed in an isolated rerun (7/8 passed). The first run with default
five-second timeouts was stopped after payroll UI timeouts; those tests passed
in the longer-timeout full run. Final `npm run lint` passed.
`git diff --check` passed. No deployment or live emails;
hosted Prod identity, delivery and ordinary-user security checks remain unverified.
Publish the corrected build in Dev and promote it through the existing pipeline;
previously delivered emails retain their original links.

### 2026-11-09 - Simplify Ledger view

Owner requested renaming the page/sidebar item to Ledger and hiding filtered-total
cards, the explanatory note, Direction filter and completed historical-posting
indicator. Company balance, all record columns, CRUD, remaining filters, export,
missing-work posting and progress/retry handling remain. Changed Ledger page,
sidebar label, historical success wording and existing tests/browser scenarios.
No backend, calculations, schema, security or data changes. Acceptance verification
and Dev release results are in [the UI checklist](docs/ledger-ui-simplification.md).
Verification: 25 targeted checks, all 552 app tests, lint/build and desktop/mobile
Ledger browser checks passed. Published the verified frontend to the existing Dev
app and solution; Prod unchanged. Hosted-session interaction remains unverified.

### 2026-11-09 - Hide Record and Status in Leave Management

Owner requested removing Record and Status from the admin Leave Management table.
The six visible columns are Employee, Type, Benefit, Dates, Days and Action.
Verification checklist: aligned headers/row cells/empty colspan; View and Delete
remain accessible and identify their records; pagination/details work; employee
Leave History retains its existing columns and read-only actions. Updated shared
`leave-records.tsx` with personal-view conditions and existing page/browser checks.
No schema, status data, query, permission or calculation changes. Verified all
criteria with 34 targeted admin/history tests, 551 full-suite tests / 53 files,
lint/build, 94 admin browser checks, 12 personal-history browser checks and
`git diff --check`. Published the tested frontend to Dev; main bundle SHA256
`F92A6484379320DA2CA709F1D6E3287080673155B52B435FDB07CC6911BC7FA7`.
Existing build chunk notices remain. Production and live records were not changed;
signed-in hosted table UAT remains separate from synthetic browser checks.

### 2026-11-09 - Remove Leave Management page hint boxes

Removed the admin guidance banner and the no-employee balance prompt from the
Leave Management page. Balance cards still load when an employee is selected;
shared personal-history balance behavior remains unchanged. Verification checklist:
both highlighted boxes absent, no balance request without a selection, selected
employee balances visible, existing loading/empty/error/filter flows preserved,
full app checks and Dev publication. Changed `src/pages/leave.tsx` and existing
page/browser scenarios; no backend or data changes. All criteria pass: 26 targeted
Leave page tests, 551 full-suite tests / 53 files, lint/build, 92 Edge checks and
`git diff --check`. Published to the existing Dev app/solution; tested main bundle
SHA256 `4DF811AC262C0774E584EF33A86A7A26CB553C35DC2A286F99F2254DC7589F62`.
Existing build chunk notices remain. Production and live leave data are unchanged;
signed-in hosted page UAT remains separate from synthetic browser verification.

### 2026-11-09 - Remove Add Leave hints and calculated-day display

Owner requested removing the highlighted pending-credit text, benefit/deduction
breakdown, unpaid dates, calculated-days display, note helper and footer guidance.
Updated `add-leave-dialog.tsx` and existing UI/browser scenarios. Verification
checklist: highlighted content absent; balances/loading/errors retained; manual
and automatic split payloads unchanged; note limit retained without a dangling
accessibility description; full app checks and Dev publication. Date prefilling
and half-day locking remain. No backend/calculation/data changes. Verified 26
targeted Leave tests, 551 full-suite tests / 53 files, lint/build, 90 Edge checks
and `git diff --check`. Published the tested frontend to Dev; main bundle SHA256
`86584A85CD1DC7A1B5BC8AA6A25410B2A8AD9E9F16E6DD81647DD371D849F0E4`.
Updated the manual-split documentation to reflect the owner's later presentation
decision. Existing build chunk notices remain. Production and live leave records
were not changed; signed-in hosted form UAT remains separate.

### 2026-11-09 - Prefill Leave End Date from Start Date

Updated `add-leave-dialog.tsx` so changing or clearing Start Date also copies or
clears End Date. Full-day leave retains an editable End Date for multi-day
requests; half-day date locking is preserved. Verification checklist: initial
prefill, subsequent start changes, clearing, manual end-date override, cancellation
and reopening, existing half-day behavior, and saved dates in desktop/mobile
browser flows. Extended existing UI/browser scenarios; no backend, schema,
calculation or data changes. Verified all criteria above with 26 targeted Leave
tests, the full 551-test / 53-file suite, lint/build, 90 Edge checks and
`git diff --check`. Published the tested frontend to the existing Dev app/solution;
main bundle SHA256 `EEC960739190B2503DDABBBED009B4BF44274025851F5B45AE79911E75F36265`.
Build retains its large-chunk notices. No real leave records were created;
signed-in hosted form UAT remains separate. Production is unchanged.

### 2026-11-09 - Specify paid/unpaid Leave split

Owner approved the optional manual split and deployment to Dev. Added Paid days
entry with an unpaid remainder, server validation against workdays/available
credits, and explicit-mode metadata within existing allocation snapshots. A full
day can now be 0.5 paid / 0.5 unpaid even with sufficient credits. Default automatic
treatment, overlap protection, pools, immutable history and payroll formulas are
preserved. Changed Leave form/rules/hook/service, server allocator/retry matching,
integration tests and release tooling. Server 1.0.3.13 and the matching frontend
are deployed to Dev; the read-only 0.5/0.5 preview and native export hashes pass.
Verified 551 app tests, 815 server checks, 88 browser checks, lint/build and diff
checks. No schema, roles or live leave data changed. Production is untouched.
Verification and financial/security UAT limits are tracked in
[the manual split checklist](docs/leave-manual-split.md).

### 2026-11-09 - Simplify Leave success toast

Changed the successful Add Leave toast to exactly **Leave Recorded** in
`src/features/leave/add-leave-dialog.tsx`, as requested. Failed and uncertain email
warnings and the save/notification workflows remain unchanged. Verification
checklist: exact success wording; existing failure/uncertain branches preserved;
Leave UI regressions, app tests, lint/build and browser checks. All pass: 24
targeted Leave UI tests, 537 app tests / 53 files, lint/build, 74 Edge checks and
`git diff --check`. Initial browser checks were interrupted by a page reload;
rerun passed. Build retains its existing large-chunk notices. Local change only;
no deployment or live business data changes during that edit. Subsequently
published to Dev with the manual split release above.

### 2026-11-09 - Deploy Refresh balance backend to Dev

Owner authorized Dev backend deployment and direct future plugin/backend updates
to Dev without repeated permission requests. Updated only the existing Leave
assembly to 1.0.3.10; the release includes the current half-day deletion fix.
Pinned tested DLL SHA256:
`F01D6CE69B0816A7B42F3D2CC747C00158DA84FE7122011C00D1E7BE96534BC6`.

All 663 current synthetic server checks pass. Live read-only refresh preview
passes for six Active employees, with no blocked balances. Downloaded DLL matches
the tested release; transaction context, 20 guards and unchanged credit count are
verified. Added a read-only deployment verifier/evidence and synchronized the
exported native Leave assembly and references. No app publication is needed for
`npm run dev`. No live balance refresh, financial/source write, schema/role change
or email was performed. Real-user/concurrency/rollback UAT remains outstanding.
See [release details](docs/leave-refresh-balance.md) and
[deployment evidence](docs/leave-refresh-deployment.json).


### 2026-11-09 - Fix deletion of half-day Leave

Reproduced the reported allocation-review error: deletion required 1.0 per saved
allocation day although half-day issuance stores 0.5. Updated `DeleteLeave.cs`
to accept the existing one-date, one-entry half-day shape and added deletion
regressions in `PartialPaidLeave.Tests.cs`. Both combined and isolated builds pass
137 synthetic deletion checks, including partial/zero paid credits, audit, retries,
invalid shapes and rollback. No entitlement or payroll calculation change.
The owner approved isolated Dev release 1.0.3.11, excluding unpublished Refresh
balance changes. It was applied, then superseded by a concurrent 1.0.3.10 release
that already includes the same fix. Downloaded current Dev DLL passes all 137
deletion checks and matches the native solution export. Combined local source is
reserved as 1.0.3.12. App tests (537), lint/build and 74 browser checks pass.
Deployment and limits are in [the fix checklist](docs/leave-half-day-deletion.md).

### 2026-11-09 - Refresh leave balances from entitlement and recorded usage

Replaced the fixed remaining-balance reset with Refresh balance for Active
employees. The server previews earned VL / 5 SL minus saved paid leave and paid
VL conversions, then appends audited adjustments that reconcile previous resets
and duplicate grants. Negative targets block confirmation. Existing records,
conversion limits, paid snapshots and payroll remain unchanged. Old reset commands
are retired; stable receipts protect retries and repeated refreshes add no credits.

Changed the Leave page, existing reset-dialog/hook files, posting service/contract,
Leave plugin refresh/guard source, obsolete conversion-reset helper, colocated
client/server tests and browser harness. Details and checklist:
[refresh balance implementation](docs/leave-refresh-balance.md).

Verification: 537 app tests, 570 synthetic server assertions, seven Edge browser
scenarios, lint, build, signed plugin compilation and diff whitespace checks pass.
Existing large-bundle warning remains. Plugin 1.0.3.10 and the client are not
deployed; no live balances or data were changed. Live ordinary-account access,
Dataverse concurrency/rollback and hosted-app UAT remain outstanding.


### 2026-11-09 - Initialize Ledger configuration after solution deployment

Updated `plugins/A365.Ledger.Plugins/LedgerCommand.cs` (1.0.0.4) and its server
tests so Ledger reads work without a seeded coordination row and the first
authorized mutation initializes configuration from the target's published Choice
metadata. Existing configuration, idempotency, transaction rollback, auditing and
Payroll Admin restrictions remain enforced; no payroll calculation changes.
Signed compilation and 113 server contract assertions pass. App lint/build and
desktop/mobile Ledger browser checks pass. Target-environment
first-use/concurrency/security remain unverified. On the owner's subsequent
instruction, updated the existing Dev assembly to 1.0.0.4, verified its exact DLL
hash and solution membership, and passed 38 read-only live checks. No production,
roles or financial records changed; zero ordinary-account identities verified.
The exported/unpacked Dev solution also contains the exact tested 1.0.0.4 DLL.
See [pipeline fix and delivery checklist](docs/ledger-pipeline-initialization.md)
and [release runbook](docs/ledger-release.md). The single-worker app suite passes
537 tests / 53 files after timeouts in the initial parallel run.

### 2026-11-06 - Hide inactive employees from Leave modules

Leave Management now filters inactive employees from pickers and paged lists,
hides stale balances/actions and rejects stale details. Conversion rows are
filtered on the server before paging, including paid years. Inactive employees
cannot save stale conversion edits; confirmed new payments freeze their payable
days/amounts at zero. Previously paid snapshots and stored leave history remain
intact. Employee status updates refresh the affected queries.

Changed Leave services/balance/page UI, employee query invalidation, conversion
server queries/payment validation, tests, browser verification and release tooling.
Verified 535 Vitest tests, lint/build, signed plugin compilation, 80 conversion
server checks, other Leave server regressions and six browser scenarios.
Deployed the tested assembly to authorized Dev; native DLL and solution package
match. Live Support User exclusion is verified without changing employee status,
credits, conversion history, payments or emails. The local app uses the new source;
no hosted-app publish. Ordinary-account security UAT remains unverified. See
[checklist](docs/inactive-leave-visibility.md) and
[release evidence](docs/inactive-leave-deployment.json).

### 2026-11-06 - Correct all existing 2026 Leave period classifications

Owner clarified that April was an error and authorized correcting the full
January-December 2026 cycle in confirmed Dev. Added `CalendarCorrection.cs` and
admin-only reviewed, atomic-per-employee Leave commands with zero-day audit
receipts. Retained original amounts, source links, signed employee totals and
historical operation identities; resolved missing canonical January grant keys
without deleting grants already accounted for by reset adjustments. Added the
repeatable Dev `scripts/leave-schema/correct-2026-period.ps1` operation and tests.
Aligned `conversion-rules.ts` with the Philippine calendar year from 2026.

Deployed signed plugin 1.0.3.9 and verified its downloaded hash; corrected 82
entries for seven employees, appended 82 audit receipts and verified all 2026
period tags, original amounts/links, exact employee totals and no-op retries.
Published the built client to the existing Dev app. All 551 server assertions,
528 Vitest tests (52 files), lint and build pass; existing bundle-size warnings
remain. See `docs/leave-2026-calendar-correction.md` and aggregate verification
JSON. No payroll/leave snapshot recalculation, schema/role changes, deletion,
balance reset or production changes. Real-user UAT remains pending.
All six eligible employee live credit previews return January 1-December 31.
Exported native Dev Leave assembly/registration artifacts into the solution
source and successfully repacked it. `git diff --check` and correction-script
syntax checks pass. No commit or Git push.

### 2026-11-06 - Initialize employee leave and unpaid conversion membership

Fixed the app creation flow to post eligible current-year credits through a
retry-safe admin server operation and add a missing Active employee to the
existing unpaid current-year conversion. Added confirmed Sync leave credits in
Leave Management for existing employees such as Support User. Failed setup
preserves the already-created employee and explains recovery. Paid snapshots,
deductions, manual limits, eligibility and accrual formulas are retained; legacy
period mismatches require review rather than duplicate grants.

Changed employee hooks/form, Leave page, new sync service/dialog and tests,
Leave plugin command/write guards and conversion membership helper, build/test
scripts and [implementation checklist](docs/employee-leave-initialization.md).
Verified 521 app tests, lint/build, signed server compilation, 23 employee-sync
checks, server regressions and six Playwright scenarios. After owner authorization,
deployed the tested assembly to Dev and synced Support 11 User using the
owner-supplied PHP 30,000 salary: 8.33 VL / 5 SL, one unpaid 2026 conversion row,
5 convertible days / PHP 6,818.20. A live retry created no duplicate grants or
conversion rows. The local browser source is updated; no hosted-app publication
or schema/role changes. Ordinary-account security UAT remains pending. See the
implementation checklist and deployment evidence.

### 2026-11-06 - Leave calendar-period Dev deployment preflight

Owner confirmed Dev deployment. Rebuilt the signed plugin and passed 367 server
assertions, preserving the owner's allocation edits. Read-only inspection verified
the Dev connection, backed up the deployed assembly and found 70 April-tagged
credit transactions. After the impact was explained, the owner instructed replacing
the plugin while retaining history without reconciliation. Updated the existing
Dev assembly and verified its downloaded hash plus a read-only preview returning
January 1, 2026. Recorded `docs/leave-calendar-period-deployment.json` and release
notes in `docs/leave-january-reset.md`. No business-data, schema or security writes;
production unchanged. Existing April credits remain excluded from the new period.
Live issuance/security UAT remains unverified.
Exported the actual Dev solution and synchronized its Leave DLL/assembly metadata,
34 existing step registrations and solution assembly root into
`solution/A365_DailyOperations/src`. Native DLL hash matches the tested/deployed
build. Local solution pack and `git diff --check` pass. No commit or Git push.

### 2026-11-06 - Leave balance period uses the 2026 calendar year

Changed `Rules.Period` and `PeriodEnd` in
`plugins/A365.Leave.Plugins/LeaveCommand.cs` to use January 1-December 31 from
2026, separately from the annual allocation effective date. Preserved the owner's
concurrent 0 VL / 5 SL allocation changes and the monthly accrual formula; the
2026 accrual window now starts in January. Updated balance-period regression
checks in `scripts/leave-schema/test-posting-rules.ps1` and release/checklist notes
in `docs/leave-january-reset.md`. Signed server compilation and synthetic period,
issuance, allocation, reset and conversion checks pass (333 assertions). App lint
and build pass, with existing large-chunk build warnings. The full Vitest run
passed 505/508 tests; three Leave dialog cases timed out under concurrent load.
All 24 tests in that file passed on an isolated rerun, including those three.
No Playwright run: no browser UI changed and no repository Playwright suite is
configured; live hosted-app verification remains pending.

No live data, schema, role, historical snapshot or deployment changes. Existing
April-tagged rows require an approved reconciliation before live operations;
the new period excludes those rows and uses new automatic grant keys. Production
preview/issuance and real-user security remain unverified. No browser UI changed.

### 2026-11-03 - App link in payslip-ready notifications

Added an Open The Daily Operation button to new payslip-ready HTML emails and
the same clean HTTPS URL to plain-text drafts. Environment/app IDs come from the
existing power.config.json deployment configuration; TypeScript JSON imports are
enabled. The email retains My Payroll instructions, recipient privacy and the
existing Mark Ready/retry lifecycle. Previously delivered emails are unchanged.

Extended the shared email layout with an optional escaped action link, used only
by the payslip composer. Updated the composer tests, desktop/mobile preview checks
and docs/payslip-ready-notifications.md. Fictional email preview passes at 1000,
390 and 320 pixels with keyboard-accessible links and no horizontal overflow.
No email sending, schema/security changes or business-record writes during testing.
All 502 tests in 48 files, lint, build and email browser checks pass; existing
large-chunk build warnings remain. Published the tested app to the confirmed Dev
app/solution with the installed pa CLI. No commit or Git push. Actual inbox
rendering and signed-in employee link navigation remain unverified; no live email
was sent or retried as part of this change.

### 2026-11-03 - Ledger pages limited to ten records

Changed the Ledger server list query from 50 to 10 rows per page in signed plugin
1.0.0.3 and deployed it to the confirmed existing Dev environment. Cursor paging,
full-result totals, company balance and complete Excel export retain their behavior.
The existing app consumes server pages directly, so no client publication is needed.

Updated the server contract boundary to honor paging and verified 23 rows across
10/10/3 pages without repeats or missing rows, with stable full-result totals.
Extended desktop/mobile browser checks to navigate all six pages of 53 synthetic
records and export every row. Updated PLANS.md and the Ledger release page-size
requirement. All 95 server checks and 502 app tests pass. Read-only live comparison
confirms existing records, totals and balance are unchanged. No schema, security,
business-record writes, historical posting, commit or Git push.
Lint, build and desktop/mobile Playwright pass; existing build chunk warnings
remain. Native solution export contains the tested signed 1.0.0.3 assembly
(hash verified). Evidence: [pagination deployment](docs/ledger-pagination-deployment.json).
The live ledger currently has ten rows; multi-page behavior is verified with
synthetic records. Hosted signed-in browser UAT remains unverified.

### 2026-11-03 - Clickable HTTPS references in Ledger Management

Owner approved rendering valid HTTPS Reference values as links opening in a new
tab. Added LedgerReference with URL validation, underlined text, an external-link
icon, keyboard focus and an accessible new-tab label. Other reference values and
empty placeholders retain text rendering. The optional form field explains both
formats. Existing records, export values and Dataverse schema are unchanged.

Updated PLANS.md, ledger-data-model.md and ledger-verification.md to reflect the
latest owner decision. Added page tests for valid links, keyboard access, blank
references and unsupported/invalid URLs; extended the synthetic desktop/mobile
Ledger browser checks. Final verification and Dev publication are recorded below
when complete.

### 2026-11-03 - Deploy connected VL and conversion balances to Dev

Owner authorized the paired Leave server/app release. Verified the Dev connection,
updated the existing signed Leave plugin to 1.0.3.6 and published the tested app
through the installed pa CLI to the existing app/solution. Live requested-employee
comparison now shows recorded VL 8 / conversion Available VL 8 / conversion days 5,
replacing the old server's independent 10. Reset preview, deployed DLL hash, 20
Leave guards and 14 Conversion guards pass; credit count is unchanged.

Pulled native Leave DLL/metadata and 34 step/assembly references from the actual
solution export. Generalized the read-only reset verifier for an explicit version/
evidence path and saved docs/leave-conversion-balance-deployment.json. No reset,
payment, employee edits, financial migration, emails, schema/role changes, commit
or Git push. Live signed-in security/concurrency/rollback UAT remains open.


### 2026-11-03 - Connect unpaid leave conversion to recorded VL

Implemented the owner's latest rule: unpaid Available VL/payable conversion days
are capped by recorded same-year VL and manual chosen limits, with the existing
5-day maximum. VL 9 permits the default 5; VL 4 permits 4; a manual 3-day limit
stays 3 unless VL is lower. Chosen limits remain editable and persist as ceilings.
Reset restores unpaid current-year limits to 10/5 atomically. Paid/cancelled rows
and saved rate/actor snapshots remain protected. Mark Paid rechecks balances under
employee locks and freezes effective amounts with the year lock.

Added ConversionBalances.cs to signed local plugin 1.0.3.6; extended conversion
commands, ResetBalances and scoped write guards. Updated client contract/types,
inline effective amounts, stale-draft protection, confirmation/banner wording and
the correct conversion query invalidations after leave/reset/deletion. Added a
focused browser script and app/server regressions; documented rules in
[conversion balance connection](docs/leave-conversion-balance-sync.md).

Verification: 487 app tests (48 files), lint/build (existing bundle warning), 224
synthetic server checks and linked-balance browser scenarios at desktop/mobile
pass. No schema/role/generated changes, migration, real financial writes or emails.
No commit/push/deployment. Server/app release and live ordinary-account/concurrency
verification remain pending. Existing ledger functionality was preserved.


### 2026-11-03 - Deploy manual leave reset server to Dev

Owner explicitly confirmed the Leave plugin deployment to
https://org9a7651f0.crm5.dynamics.com. Verified the PAC connection, then updated
only the existing signed Leave assembly to 1.0.3.5. Live resetPreview now returns
7 Active employees with targets 10 VL / 5 SL. Downloaded DLL hash matches the
tested build; transactional diagnostics and 20 synchronous guards pass. Credit
count is unchanged. No actual reset, financial writes, email, role/schema changes
or Code App publication. The existing UI can retry its preview.

Exported/unpacked the Dev solution and synchronized only the native Leave DLL,
assembly metadata, 34 step references and assembly manifest reference. Added
scripts/leave-schema/verify-reset.ps1 and docs/leave-reset-deployment.json.
Existing Ledger work was preserved; no commit or push. Live ordinary-account,
reset rollback/concurrency and January 1 UAT remain unperformed.


### 2026-11-03 - Manual Active-employee leave reset and January 1 annual cycle

Added Reset leave balances beside Add Leave in Leave Management. Payroll Admin
reviews the current year/Active employee count and confirms remaining 10 VL / 5 SL,
even after used leave. Preview/cancel writes nothing; pending and uncertain-result
states prevent duplicate requests and retain the same operation identity for retry.

Extended the existing Leave API with read-only resetPreview and atomic
resetBalances. Signed plugin 1.0.3.5 reuses coordination locks and appends auditable
Grant/Deduction adjustments plus a completion receipt; it preserves leave records,
original credit history, payroll and conversions. Calendar-year cards and current
period previews both reach the targets. Due credits are materialized before the
adjustments. Changed the annual reset to January 1, 2027 and later, superseding
January 5; prior accrual and existing historical tags remain unchanged.

Changed the Leave page, posting service, reset hook/dialog, server partial/dispatcher/
guard, build/test scripts and related tests. Added docs/leave-manual-reset.md and
updated the annual-reset, submission and data-model guidance. Local checks: 483 app
tests (48 files), 277 synthetic server checks and seven Edge reset scenarios pass.
Lint and production build pass with the existing large-chunk warning. No live reset, deployment, schema/role/
generated-source change, emails, commit or push. Existing Ledger work was preserved.

Release/limits: plugin 1.0.3.5 must be deployed before the hosted button can reset.
Ordinary-account security, real concurrency/rollback and hosted boundary checks
remain unverified. Reset is synchronous; platform-limit failures must roll back,
not leave partial employee updates. See [reset details](docs/leave-manual-reset.md).


### 2026-11-03 — Activate Ledger Management in Dev

Owner authorized all previously pending activation steps. Enabled native
organization auditing without changing retention, registered signed Ledger server
1.0.0.2 and 36 steps, applied the 10 planned additive Payroll Admin grants,
generated the Ledger API binding through the CLI and deployed the existing app.
Fixed operation and pagination fingerprints to use a deterministic field order
after a live retry check found a JSON fingerprint mismatch.

Verification: 474 release tests / 47 files, lint/build, desktop/mobile Playwright
and 65 server contract assertions passed. Live controlled CRUD completed 45 checks;
38 final read-only runtime/security-metadata checks passed. Test rows were removed,
original balance/count restored and native deletion audit retained. The exported
deployed app bundle matches the tested build SHA-256 and contains the API binding.

No real payroll or historical posting executed. Employee-role privilege metadata
passes, but impersonated identities could not be verified; signed-in employee A/B
tests remain unavailable. Actual payroll rollback/concurrency and history-worker
execution are not proven by the contract/registration checks. Concurrent Leave-reset
work appearing after the verified Ledger build was preserved and excluded from this
release. No commit or Git push. See [activation evidence](docs/ledger-activation.md).

### 2026-11-03 — Prepare atomic paid-payroll Ledger integration

Added the Accounting Ledger service/server boundary and changed Mark as Paid to
call one transactional command rather than directly updating payment/lock fields.
The server posts every existing employee entry's saved signed net pay, retains
operation receipts, and synchronizes edited/deleted/removed source rows on re-payment.
Unlock retains ledger amounts. Confirmation wording explains resynchronization and
balance effects. Existing calculations and Ready notifications are unchanged.

Changed `src/features/payroll/services/payroll-period-service.ts`, its tests,
`hooks/use-payroll-status.ts`, `src/pages/payroll-period.tsx`, and the new Accounting
Ledger module / `plugins/A365.Ledger.Plugins` server package. Source guards inspect
and lock original/new payroll parents to protect finalized snapshots and prevent
concurrent entry edits from racing payment.

Verification: full suite 474 tests / 47 files passed; targeted Ledger/payment tests
49 passed; lint/build passed with large-bundle warnings; Ledger Playwright checks
passed at 1280px/390px; signed server compiles and 62 contract assertions pass.
Real transaction rollback is not proven by the simulated SDK tests.

The four Ledger tables/choices/source key are created in Dev, with zero financial
rows. No plugins/app deployed, role grants applied, history posted, commit or push.
Organization auditing is disabled: financial commands fail closed until enabled.
API registration/generated binding and live security/concurrency/async testing are
release prerequisites; the changed client must not be deployed before its server.
See [Ledger verification](docs/ledger-implementation.md) and
[release runbook](docs/ledger-release.md).

### 2026-11-03 — Align payroll period row actions

Updated `src/pages/payroll.tsx` so active and archived period tables reserve
three equal icon-button slots for Export, Archive/Unarchive and Delete. When
Delete is unavailable its column stays empty without adding a focusable control.
Existing visibility rules, labels, handlers and confirmation dialogs are preserved.

Verification checklist completed: Export and Archive/Unarchive align across
Processing, Ready and Paid rows; spacing is consistent in both tables; Delete
remains present only for eligible Processing periods; unavailable Delete adds
no keyboard stop. Added `scripts/payroll-actions-ui-check.mjs` to verify actual
rendered coordinates and controls with synthetic data at 1280px and 390px.
All 395 tests (40 files), lint, build and browser checks passed; build retains
the existing large-chunk warning. `git diff --check` passed.

Remaining limits: hosted Power Apps rendering was not checked. No deployment,
live records, schema, security or calculation changes. The owner's existing
`package.json` modification was left untouched.

### 2026-10-28 - Fix Leave deletion guard for merged single/bulk pipelines

Reproduced the owner's `Leave deletion cannot modify these records` error in
Dev using a verified nonexistent source/receipt ID so the request could not
delete an existing leave. The 1.0.3.3 guard rejected the automatically merged
CreateMultiple/UpdateMultiple events triggered by single-record coordination
and ledger SDK writes. Confirmed the registrations and Microsoft's documented
pipeline behavior; no trace-logging or organization settings were changed.

Updated `LeaveCommand.cs` to signed version 1.0.3.4 and permit the paired
single/bulk Create/Update events only inside the admin-validated deletion path
for coordination and ledger tables. Source updates/creates, ledger deletion,
direct bulk calls and preview writes remain blocked. Added failing-first guard
regressions and taught the synthetic deletion service to run both pipeline
guards. Added `verify-deletion-guard.ps1` and before/after evidence, and allowed
the existing read-only preview checker to accept an explicit release version.

The after probe passes the actual Dataverse coordination pipeline and stops at
the intentional missing-record check. Both probes verify unchanged lock token
and Leave/credit counts, proving rollback without deleting real source data.
Read-only deletion preview also passes. All 439 application tests, lint/build,
249 local plugin checks (including 42 guard and 44 deletion checks) and 26 admin
Leave Edge checks pass; the existing bundle warning remains. Updated the Dev
assembly and native source snapshot; local solution packing passes. No financial
records were deleted or restored, no emails sent, and no schema/role changes or
hosted app push occurred. Actual financial deletion/restoration and ordinary-
account/concurrency UAT remain with the owner.

### 2026-10-28 - Add Leave view/trash actions and transactional credit restoration

Replaced Details text with an accessible Eye icon. Added an admin-only Trash
icon and confirmation showing the server-verified credit restoration amount and
original balance period. The owner explicitly chose permanent deletion with
credit restoration, without adding/changing statuses. Personal Leave History
keeps View only. Confirmation supports loading, blocked credit checks, retry,
pending-submit protection and cancellation without writes.

Signed Leave plugin 1.0.3.3 implements `deletePreview` and `delete` in
`plugins/A365.Leave.Plugins/DeleteLeave.cs`. After the existing admin gate and
employee lock, it verifies the source and original ledger, records a Restoration
receipt with the financial snapshot/actors/timestamps, detaches the retained
credit movements and deletes the source atomically. Unpaid/already-restored
records create a zero-day audit receipt. Receipt identity prevents duplicate
restorations on retries. The final validated source delete uses the system
service because the ordinary admin role intentionally has no direct Delete
privilege; guards still reject direct writes and ledger deletion. No role or
schema changes were needed. Inconsistent history blocks deletion for review.

Changed the Leave records component, new delete dialog/hook, existing posting
service, plugin dispatcher/guards, server build and tests, browser scenarios and
native assembly references. Added `docs/leave-record-actions.md`, deletion tests,
read-only live verification and `docs/leave-deletion-verification.json`.
Generalized the existing native-source sync script's input paths/version for the
new verified release, preserving unrelated metadata and UTF-8 text.

Verification: all 439 app tests in 43 files pass, lint/build pass (existing bundle
warning), 233 local plugin checks pass including 44 deletion checks and 26 guard
checks, and 45 synthetic Edge checks pass. Live plugin 1.0.3.3 and the read-only
impact for an existing unpaid record pass; Leave/credit counts are unchanged.
Native exported DLL matches the deployed/local signed hash and solution packing
passes. Existing payroll entries/payslips are not recalculated. No real leave
records were deleted, financial fixtures created or emails sent during checks.
Owner manual UAT, live deletion/rollback/concurrency and ordinary-account access
checks remain pending. No hosted Code App deployment or remote git push.

### 2026-10-28 - Restore Leave records and complete approved split-leave setup

Fixed the Leave Management read failure caused by selecting allocation columns
before they existed. After the owner approved all previously requested setup,
confirmed the Dev connection and `A365_DailyOperations` solution/publisher;
added and published audited optional Paid Days, Unpaid Days and Allocation JSON
fields plus Partially Paid (749910002). Refreshed the Leave data source with the
installed Power Apps CLI; generated model/schema changes were produced by tooling.
Updated the existing signed Leave assembly to 1.0.3.2 without changing its
identity, registrations, roles or ownership/sharing. Native solution export
synced the four affected Leave attribute definitions and Leave assembly/version
references; preserved unrelated source. Local solution packing passes.

Live checks: the exact app-equivalent 2026 list query now returns 22 records;
an existing detail, payroll query, signed-in admin's personal history and a
five-workday allocation preview all pass. The live API remains synchronous with
20 active write guards. No business records were created/changed, no historical
payroll was recalculated and no emails were sent. Evidence is recorded in
`docs/partial-paid-leave-verification.json`; the setup/check/sync scripts are
`partial-paid-schema.ps1`, `verify-partial-paid.ps1` and
`pull-partial-paid-source.ps1` under `scripts/leave-schema/`.

After generation, all 434 tests in 43 files, lint, production build and all 42
synthetic Edge checks pass. Existing bundle-size warning remains. The earlier
pending-schema limitation below is resolved in Dev. Owner manual UAT and live
ordinary-account isolation, concurrency and transaction rollback checks remain
pending; no financial test records were created for them. No hosted Code App
push, remote git push, role changes or data migration were performed.

### 2026-10-28 - Prepare one-record paid/unpaid leave allocation

Implemented an Issued / Partially Paid leave snapshot: available credits cover
the earliest workdays, including fractional credits; remaining portions are
unpaid. Preview and issuance share server allocation rules. Issuance checks the
reviewed counts under the existing employee lock, writes one source and debits
only paid days. Retries return the original snapshot without duplicate debits.
Payroll reads the saved unpaid dates for each cutoff; historical leave and
existing payroll/payslip snapshots are not migrated or recalculated.

Changed `plugins/A365.Leave.Plugins/LeaveCommand.cs` and personal read projection,
the leave types/allocation validator, posting service/hook/form, admin/personal
tables and details, email composition, payroll leave reader, colocated tests and
synthetic browser scripts. Added local issuance checks and
[`docs/partial-paid-leave.md`](docs/partial-paid-leave.md) with the acceptance
checklist and exact proposed schema/manual release steps. PLANS.md links to it.

Verification: 434 application tests in 43 files pass; lint and production build
pass (existing large-chunk warning). Signed plugin 1.0.3.2 compiles; 182 local
plugin checks pass across policy (48), issuance (35), personal reads (24), write
guards (19) and conversions (56). All 42 synthetic Edge checks pass across admin
leave (23), personal history (12) and payroll unpaid leave (7). Updated stale
admin harness mocks/tab assertions after their failures; no application change
was required to resolve those harness failures.

Not enabled in Dataverse yet: live metadata confirms the proposed three columns
and Partially Paid choice do not exist. Schema approval/setup, generated source
refresh and plugin deployment are required before owner testing; new field reads
fail against the unchanged schema. No schema, role, ownership/sharing, historical
record or live financial changes were made. Solution metadata/binaries have not
been exported from a live release. Direct ordinary-account access, actual
transaction rollback and concurrent spending remain unverified live. Owner will
perform manual UAT after setup; no hosted app deployment or remote push occurred.

### 2026-10-27 - Resolve Leave History integration with the latest local app

Completed the interrupted merge of `Payroll-enhancements` into
`feature/Leave-module`, preserving both enhancement histories. Then integrated
fetched `origin/develop` at `7089040`. Its runtime already included Leave History
but its plan and log contained committed conflict markers. Kept the clean Leave
History requirements and the combined history; no application code needed a
manual merge change. Work stayed on the existing feature branch.

Verification: all 412 tests in 42 files pass with
`npm.cmd test -- --maxWorkers=2 --testTimeout=60000`; standard lint and production
build pass (existing large-chunk warning). All 12 synthetic Leave History Edge
checks pass. The first browser attempt timed out during concurrent checks; the
retry after build/lint completed passed. Conflict-marker and whitespace checks
pass. The owner confirmed the target is the local `npm run dev` app; it is
running on localhost:5173. No remote push, hosted deployment, security change or
live business-data write was performed. Ordinary-account security UAT remains
subject to the existing Leave History verification limits below.

### 2026-10-27 - Add personal Leave History under My Portal

Added read-only Leave History for employees and admins linked to an employee
record. The page uses the authenticated employee mapping, year/search and
Status/Type/Benefit filters, existing balance calculation/formatting, paged leave
table and personal details. There is no employee selector, Add Leave or admin
action. Notes and notification internals are excluded from personal responses.

After the owner authorized own-account access, extended the existing Dataverse
Leave API with `myLeaves`, `myLeave` and `myCredits`. Each operation resolves the
initiating user to exactly one employee and scopes every server query to that
employee; foreign employee/detail IDs fail closed. Complete scoped ledger reads
avoid partial balances from sharing gaps. Existing admin commands still require
admin membership. Personal cache keys remain separate but use the existing
leave-list/employee-balance invalidation prefixes.

Changed portal navigation/router, `leave-history.tsx`, shared Leave balance/list
hooks and components, extracted `choice-filter.tsx`, added personal service/detail
components and tests, and added `PersonalLeaveReads.cs` plus server checks and
release/access-verification scripts. Updated the native solution Leave DLL and
35 XML assembly version references from an official solution export. Payroll
calculations, admin leave posting and notifications remain unchanged.

Verification: all 344 application tests pass with
`npm.cmd test -- src --maxWorkers=2 --testTimeout=30000`; 22 personal server security
checks, 56 conversion server checks and 20 existing leave policy checks pass.
All 12 synthetic Edge checks pass, including employee/admin navigation, details,
paging, search, refresh, mobile and failure states. Build passes with the existing
large-chunk warning. Scoped lint passes with
`npx.cmd eslint . --ignore-pattern '.playwright-cli/**'`. Unfiltered `npm test`
collects unrelated imported `.agents` skill tests and was stopped after failures;
unfiltered lint reports 12 errors in pre-existing ignored Playwright/Vite caches.
An existing payroll export test timed out during the initial concurrent run;
its rerun and the final complete application run pass. Documentation paths and
`git diff --check` pass.

Server assembly 1.0.3.1 is deployed and hash-verified in Development. Live schema,
existing API configuration and baseline DLL were checked first. No role, schema,
ownership, sharing, migration or financial-record changes were made. The linked
admin's own live API read passes. Two eligible ordinary accounts exist, but the
CLI returned a different caller identity for both impersonation-header attempts;
ordinary employee A/B access remains unverified. Code App UI deployment and
signed-in employee/admin balance comparison remain outstanding. See the
[verification checklist](docs/leave-history-implementation-checklist.md),
[server deployment evidence](docs/leave-history-access-verification.json) and
[live access evidence](docs/leave-history-effective-access.json).

### 2026-10-26 — Email included employees when payslips become Ready

Implemented on the existing `Payroll-enhancements` branch, without creating or
switching branches. Confirming Mark Ready now completes the existing financial
transition first, then attempts one private Outlook email for each distinct
included employee using their stored Work Email. Cancelled/failed transitions,
Mark as Paid and Unlock do not dispatch a new notification batch. Missing or
uncertain email outcomes do not roll back the confirmed payroll transition.

Added `payslip-ready-email.ts`, `services/payslip-ready-notification-service.ts`
and `payslip-ready-notifications.tsx`, with tests. Updated `use-payroll-status.ts`
and `src/pages/payroll-period.tsx` for confirmation wording, pending state,
duplicate-action guards, results, navigation protection and targeted retries.
Recipient reads page completely before sending and deduplicate employees;
excluded entries are not emailed. The sender checks the caller's admin role,
period visibility/active state and original Ready timestamp on retry.

Extracted the leave email's inline-table layout and stored-address validation
into `src/lib/notification-email.ts`, preserving existing leave content and
reusing the same visual template for payslip notifications. Emails include
period dates and My Payroll instructions, with no financial amounts, bank data,
recipient lists or attachments. Uncertain sends require explicit confirmation
before retry; accepted recipients are excluded from subsequent retries. Results
remain visible after Mark as Paid within the same page session.

Extended `scripts/preview-leave-email.mjs` with `--payslip` and added
`scripts/payroll-ready-email-ui-check.mjs`. Excluded ignored browser-generated
output/cache from ESLint to avoid linting third-party Vite prebundles. Full
scope and verification checklist: [payslip notifications](docs/payslip-ready-notifications.md).

Verification: all 391 app tests passed across 40 files using
`npm.cmd test -- --maxWorkers=2 --testTimeout=60000`; lint and production build
passed (existing large-chunk warning). Five synthetic Edge scenarios passed:
success, missing-email repair, confirmed uncertain retry, failed status update
and mobile; cancellation and no resend on Mark as Paid are also covered.
Email layout passed at 1000px, 390px and 320px. Whitespace/path checks passed.
No calculation, schema, generated-source, security-role, connection or server
assembly changes; no real financial records or emails were created by testing.

Remaining limits: this follows the existing app-side Outlook pattern; keep the
page open until sending finishes. Retry results are session-only, with no durable
queue/notification ledger or exactly-once guarantee. Closing/crashing the browser
can interrupt sending; check the sending account for unknown outcomes. Actual
inbox delivery, Outlook/Gmail client rendering, hosted user access and direct
ordinary-account security require approved live verification. No commit, push
or deployment performed.

### 2026-10-26 — Prepare combined Payroll and email work for develop

Completed verification on the owner's current `Payroll-enhancements` branch.
The email merge was already committed as `421b393`; its manual changelog
resolution had removed four Payroll entries (128 lines). Restored those entries
from the merge's first parent while preserving the complete email history.
Recorded the owner's branch preference in `AGENTS.md`: remain on the current
branch unless explicitly asked to create or switch branches.

Verification: all 364 application tests passed across 36 files with
`npm.cmd test -- --maxWorkers=2 --testTimeout=60000`; lint/build passed (existing
bundle-size warning). Six synthetic Payroll browser scenarios passed, including
the 25,000 gross-pay preview. Email layout checks passed at desktop, 390px and
320px. No conflict markers or whitespace errors remain. Current origin/develop
is included in this branch; the PR adds the email feature, tests, documentation
and branch-workflow instruction without solution/generated/plugin artifacts.

The first Payroll browser runs found missing React prebundles: the standalone
email preview was replacing the running app's Vite cache. Isolated its cache
under the ignored preview output directory in `scripts/preview-leave-email.mjs`
and restarted the temporary dev server before rechecking both browser scripts.

Live email delivery, mail-client dark mode and hosted-account security remain
unverified. No live records or emails were created and no deployment or merge
into develop was performed. Preparation changes documentation and preview-runner
cache isolation; no production application behavior was changed.

### 2026-10-26 — Verify Edit preview against the reported 25,000 example

The workspace was on `Payroll-enhancements` at `5ae345f`, whose engine still
subtracts unpaid leave from gross and whose editor lacks the corrected preview.
Returned to the existing `fix/payroll-gross-and-deductions` branch, preserving
local artifacts. Its shared engine and live preview already implement the
requested formula; no further production formula change was needed.

Added a regression to `src/features/payroll/payroll-entry-dialog.test.tsx` and a
synthetic Edge scenario to `scripts/payroll-unpaid-ui-check.mjs`, starting from
the screenshot's stale saved totals. Basic 25,000, other deductions 3,000 and
one unpaid day show gross 25,000, total deductions 6,872.73 and net 18,127.27.
Changing to two unpaid days keeps gross 25,000 and updates deductions to
9,145.46 and net to 15,854.54, without saving or writing financial records.

Verification: all 22 editor tests and six Edge browser scenarios passed;
lint and production build passed (existing bundle-size warning). Initial full
suite: 354 passed and two unrelated Leave tests timed out at five seconds while
build/browser checks ran concurrently. Full-suite retry passed all 356 tests in
36 files using two workers and the existing 60-second command-line timeout,
without altering test configuration.
The owner confirmed use of `npm run dev`; restarting Vite from the corrected
branch and refreshing the browser is required to verify their actual session.
No deployment, schema/security changes or live data writes were performed.

### 2026-10-26 — Verify merge completion and correct test discovery

Rechecked the requested payroll preview, save, template, leave-day integration,
export, screen and PDF paths. Monetary calculations use the shared engine;
presentation/export paths retain saved snapshots and leave integration supplies
days only. Both owner-specified totals examples already exist and pass. No
additional payroll formula change was required in this completion pass.

Changed only `vite.config.ts` and this log after the staged merge resolution:
exclude imported `.agents/**` tests from the app's Vitest run, preserving default
exclusions. No tests were deleted or application tests skipped. The imported
tools use their own test runners and runtime assumptions.

Verification: `npm.cmd run build` passed (existing large-chunk warning),
`npm.cmd run lint` passed, and `npx.cmd --no-install vitest run` passed all 355
tests across 36 files. Conflict-marker and whitespace checks passed. Pre-commit
HEAD: `26b6ad5222bb131406f9e644dd47a09c7a3e3ec4`. Live Dataverse/security and
deployed-app verification remain unavailable. Commit the staged merge separately
from this test-discovery fix; pushing remains conditional on the owner's PR scope
gate against fetched `origin/develop`.

### 2026-10-26 — Resolve develop integration for payroll totals

Combined this branch's corrected gross/deduction totals, complete preview rows
and Mark Ready reconciliation with develop's automatic unpaid-leave loading,
manual overrides, retries, shared input parser and Processing guards. Kept all
develop dialog tests and added the branch's corrected-preview coverage; existing
loading/error tests cover both sides without duplicate mocks or test names.
Kept this branch's `PLANS.md` and both enhancement histories.

Resolved `payroll-entry-dialog.tsx`, its test, `services/payroll-service.ts`,
`services/payroll-period-service.ts` and this log. Additional files changed:
`payslip-breakdown.tsx` (hide a reason when its deduction is zero even when all
preview rows are shown), `payslip-data.test.ts` (current-formula fixture),
`services/payroll-calculation.test.ts` (both owner-specified numeric examples),
and `scripts/payroll-unpaid-ui-check.mjs` (merged export mocks and explicit gross
and deduction assertions). Keep the script: it verifies leave loading, Save,
Cancel, lookup failure, read-only behavior and mobile layout with synthetic data.

Verification: production build passed (existing large-chunk warning); lint
passed; `npx.cmd --no-install vitest run src --maxWorkers=2 --testTimeout=60000`
passed 355 tests across 36 files; five synthetic Edge browser scenarios passed.
Both requested totals cases pass. Code/formula scans found no remaining runtime
formula subtracting leave from gross or omitting it from total deductions in
the engine, either preview path, persistence, payslip/PDF, exports, period or
dashboard. Existing historical snapshots remain unchanged.

The unrestricted `npx.cmd --no-install vitest run` encountered unrelated imported
skill-source failures under `.agents` (including render-alm-plan, localization
and hook tests). Stopped that run after repeated failures; exit code 1, no final
suite totals. Test discovery configuration and third-party sources were not
changed. Per owner instruction, no merge commit while this check fails.
Live Dataverse, ordinary-account security and deployed-app checks were not run.
No push, deployment or live financial writes. Pending merge parent was restored
to verified develop `46d45aeca36d8f6525ea57ec9ed0eedddf8e9d24` after finding the
incoming conflict index present but `MERGE_HEAD` absent. Pre-merge HEAD remains
`26b6ad5222bb131406f9e644dd47a09c7a3e3ec4`.

### 2026-10-26 — Correct gross pay and unpaid leave deductions

**Request / business outcome**

Execute `PLANS.md`: earnings roll up to gross pay; unpaid leave belongs in total
deductions; net pay, statutory bases, manual tax and leave derivation stay stable.
Work is on `fix/payroll-gross-and-deductions` with existing workspace edits preserved.

**Changes**

- Extended `services/payroll-calculation.ts` with one shared totals function used
  by the engine and the stored-entry reconciliation helper in `period-utils.ts`.
- Extended `services/payroll-service.ts`, the payroll-entry hooks and dialog with
  a read-only live preview using the same inputs/engine as save; all preview lines
  appear while the employee payslip's optional-row/comment rules stay intact.
- Extended `services/payroll-period-service.ts` so Mark Ready corrects stale
  populated totals using saved contributions, leave and manual tax, blocking a
  net-pay mismatch. The confirmation explains the update. No lifecycle, ownership,
  sharing or security changes were made.
- Extended the PDF deductions column with unpaid leave and aligned blank earnings
  cells; normalized negative zero and preserved branding/header/signatures.
- Added/extended engine, persistence, preview, screen/PDF, dashboard and Mark Ready
  regression tests. Corrected earlier formula guidance in Phase 5 docs,
  statutory-contribution docs, the phase checklist and the test plan.

**Verification**

- Lint and production build passed.
- 153 application tests passed with the unchanged Excel-export file excluded.
  Its standalone run has 18 passing tests and one existing B2 pay-date failure
  (`payroll-export.test.ts:279`: Excel serial returned instead of Date).
  Unrestricted test discovery also includes failing upstream skill-source tests.
- Playwright desktop/mobile fixture checks and real PDF generation passed.
  Comparing 10,000 fixtures against the original engine confirmed exactly stable
  net pay, statutory contributions, manual tax, daily rate and leave amounts.
- Changed-file whitespace and obsolete-formula scans passed; the user's existing
  `PLANS.md` EOF blank-line warning was preserved.

**Remaining limitations**

No live data, generated sources, schema or roles were modified. Deployment and
existing-record correction require their respective approvals. Live Test User
screen/PDF verification follows those steps. Mark Ready's per-entry updates are
retryable but are not a multi-record transaction. Full acceptance evidence and
the proposed correction process are in [the verification checklist](docs/payroll-gross-and-deductions.md).


### 2026-10-26 — Style recorded-leave email and include remaining balance

Implemented on `feature/leave-email-template`. The existing notification now
uses a responsive white card, navy heading, readable leave details, highlighted
remaining balance and muted Automations 365 footer. Preserves subject, stored
Work Email, snapshot details and notification-attempt/unknown-outcome safeguards.
The composer escapes dynamic values and uses inline HTML tables without remote
resources. Style settings are centralized in `leaveEmailStyle`.

`posting-service.ts` refreshes the same complete calendar-year ledger balances
as the Leave page after commit and on each actual retry, scoped to the recorded
employee and leave start year. The existing pool mapping handles VL, SL and
Emergency. No entitlement formulas or second leave debit are introduced. A
failed balance read omits it and logs a generic warning; it never blocks email
or rolls back the Leave. Notification-only retry does not recreate the Leave.

Changed the notification template/service and their tests, added
`scripts/preview-leave-email.mjs`, and documented the verification checklist in
`docs/leave-email-notification.md` and the existing Leave implementation checklist.
Generate a fictional local preview with `node scripts/preview-leave-email.mjs`;
HTML/screenshots under `.playwright-cli/leave-email/` remain ignored.

Verification: 33 focused tests passed. Full app suite passed all 335 tests in
35 files with `npm.cmd test -- src --maxWorkers=2 --testTimeout=60000`.
Lint and production build passed (existing bundle-size warning). Edge layout
checks passed at 1000px, 390px and 320px; inspected the mobile screenshot.
Whitespace and documentation paths checked. No new dependencies or generated
source, schema, role, server-assembly, Payroll or financial-record changes.

Remaining: actual Outlook/Gmail/mobile mail light/dark-mode rendering, live
balance/send/retry verification with an approved recipient and deployment.
Browser checks use fictional data, block network requests and send no email.
No commit, push or deployment performed.

### 2026-10-23 - Style new Leave Conversion confirmation and align header action

Replaced new-transaction native confirm with the existing compact in-app Dialog.
It displays the automatic year and Cancel/Add new transaction buttons, blocks
dismissal and repeated submits while creating, keeps failures inline and preserves
the stable retry identity. Moved Add new transaction to the right of the landing
header, matching Payroll's header layout and wrapping responsively. Detail-page
layout and server operations are unchanged.

Changed `conversion-year-list.tsx`, `leave-conversion.tsx`, page tests and the
synthetic browser check. Acceptance checks cover no native creation prompt,
cancel without writes, automatic-year confirmation, failure/retry and header
button positioning. No backend/schema/role or financial records changed. This
UI follow-up is local and not deployed.
Verification passed: all 327 app tests, 12 synthetic Edge checks including right
header placement, lint/build (existing bundle-size warning), documentation links
and `git diff --check`. No real conversion was created during verification.

### 2026-10-23 - Use an in-app Leave Conversion payment confirmation

Replaced the Mark as paid browser confirmation with the existing Radix/shadcn
Dialog style used by Payroll: compact width, title/description, Cancel, close
control and primary Mark as Paid action. Payment starts only from confirmation.
The dialog blocks dismissal and duplicate submits while pending, keeps failures
visible for retry and closes after success. Existing server payment/locking
behavior, Save and new-transaction confirmations are unchanged.

Changed `conversion-employees.tsx`, its page tests and the synthetic browser
check. Verification covers no native payment prompt, cancel without writes,
success, failure/retry and pending dismissal protection. No backend, schema,
roles or live financial records changed; this UI follow-up is not deployed.
All 326 app tests, 12 synthetic Edge checks, lint and build passed (existing
bundle-size warning). Documentation links and `git diff --check` passed.

### 2026-10-23 - Add Mark as paid and lock conversion years

Owner declined extra fields/permissions and confirmed that paid years must lock.
Added only the year-detail payment button and its required client/server support.
The implementation uses the existing annual header Inactive state/status as the
paid lock. Confirmation records an already completed payment; it does not transfer
money or change employee conversion values, credits or payroll. Dirty/active edits
block payment. Success shows Paid (locked), disables editing and removes Save.
Server checks admin, identity and version, serializes payment against Save, rejects
all later saves and makes repeated payment requests no-ops. Guard authorization
for payment is restricted to Update/SetState of the annual header.

Changed conversion types/service/hook/employee section, existing Leave command
and ConversionCommands/guard, plus focused tests/browser check. Local Leave
assembly 1.0.3.0 was subsequently deployed with the Code App after separate explicit
approval. Live DLL hash, 14 active guards and payment-status read verified; native
solution source synchronized and repacked. No actual year marked paid. No schema, role,
generated-source or live financial-record changes. Dedicated Paid By/On tracking
was deliberately excluded; existing normal Modified metadata remains available.

Verification: 325 app tests, 56 conversion server checks, 19 guard checks,
20 policy checks and 12 synthetic Edge checks passed. Lint/build/server compilation
passed (existing bundle-size warning). A browser navigation timeout under parallel
check load cleared on an isolated rerun without code changes. Live paid writes,
concurrent financial operations and ordinary-account access remain unverified.

### 2026-10-23 - Inspect year-level Mark as paid prerequisites

Owner requested recording payment for a whole Leave Conversion year. Verified
live year metadata has no payment fields; existing conversion status only has
Recorded/Cancelled. Prepared a scoped status/actor/time proposal and verification
checklist in [conversion plan](docs/leave-conversion-editing-plan.md). Separate
schema/minimal Append authorization and the paid-year editing decision are
pending. No application, schema, role, deployment or financial-record changes.

### 2026-10-23 - Repair Leave Conversion loading and deploy to Dev

Reproduced `LEAVE: Unknown Leave command.` from live `conversionYears`: Dev's
Leave 1.0.1.0 did not support the new UI commands, so loading failed and creation
stayed disabled. Added a specific compatibility error and safe error details to
year/employee load views; regression tests cover retrying loads, restoring the
button and opening stored-year employees. Changed conversion service, YearList,
ConversionEmployees and related tests.

After separate explicit owner approval, updated only the signed Leave plugin to
1.0.2.0, registered 14 supported conversion guards and published the Code App to
Dev. Verified live DLL hash, enabled synchronous stage-20 guards and successful
year read (`years: []`, next year 2026). Both tables remain empty. Exported native
Leave assembly/guard metadata into solution source; packing passed. Added
read-only release verification and native source-pull scripts/evidence.

Verification: 320 app tests, 10 synthetic Edge checks, 43 conversion server,
14 write-guard and 20 policy checks passed; lint, build and server compilation
passed (existing bundle-size warning). No schema/role changes or financial test
records in this repair. Actual create/save, concurrent rollback, hosted navigation
and ordinary-account effective access still require approved live checks.
See [release details](docs/leave-conversion-editing-plan.md).

### 2026-10-23 - Implement annual Leave Conversion transactions

Implemented automatic next-year creation, paged saved employee rows, 10.00 VL /
5.00 conversion defaults, inline admin editing, live amounts, validation,
Done/Cancel, dirty navigation warnings and retry-safe Save. Removed Refresh
balances per the owner's correction. Saving records conversion snapshots without
deducting credits or making payments.

Changed the Leave Conversion page and conversion components/hook/service/types;
added server `ConversionCommands`, strengthened command-scoped write guards,
and added focused app/server/browser tests. Applied the separately approved Dev
year-parent table, Available VL field, parent lookup, uniqueness keys, zero-day
minimum and four parent-table Payroll Admin privileges. Regenerated data sources
with the CLI and pulled native solution schema/role source from export.
Both uniqueness indexes are Active; live parent/detail record counts remain zero.

Verification: 315 app tests, 10 synthetic Edge checks, 43 conversion server
checks, 14 write-guard checks and 20 policy checks passed. Lint, build, server
compilation and native solution packing passed (existing app bundle-size warning).
See [acceptance checklist](docs/leave-implementation-checklist.md) and
[schema evidence and release details](docs/leave-conversion-editing-plan.md).

Not deployed: local Leave assembly 1.0.2.0, new conversion guard registrations
and Code App. The schema export still contains deployed assembly 1.0.1.0;
re-export/repack after authorized deployment. Live persistence, rollback,
concurrency, ordinary-account effective access and embedded-host navigation
checks remain pending. No financial test records, notifications or payment writes.

### 2026-10-23 - Inspect editable Leave Conversion prerequisites

Inspected existing UI, generated conversion model/service, Leave command and
live Dataverse metadata. Confirmed the conversion table exists, has zero records,
no Available VL field and no uniqueness keys; Days currently has a 0.50 minimum.
Prepared [schema/save-boundary proposal and acceptance checklist](docs/leave-conversion-editing-plan.md).
Required year-parent storage, editable allowance storage, zero-day support and
refresh semantics await owner approval. Changed documentation only; path/link
checks and `git diff --check` passed. No runtime tests, application changes,
metadata/role writes, financial records or deployment for this inspection.

### 2026-10-23 - Remove Credit History module

Owner cancelled Credit History. Removed its page, route, navigation item,
dedicated client/server implementation and dedicated tests/browser script.
Restored shared Leave components/hooks and the original admin-only Leave
command implementation. Removed the obsolete link from Leave Management.
Kept the old Credit History tab removed, retained Leave Management balance
cards and preserved the earlier Leave Conversion UI removals. No records,
roles, schema, generated sources or deployed environment were changed.

Verification: no remaining module routes, navigation or personal-history command
references in application/server code. All 297 app tests, five synthetic Edge
removal checks, server compilation, six write-guard checks and 20 policy checks
passed. Lint and build passed with the existing bundle-size warning. Documentation links
and `git diff --check` passed. No deployment or live business-data writes.

### 2026-10-23 - Lock Credit History to personal records and add balance header

Added a locked employee-name field, year/search filters and matching VL/SL cards
above Credit History. This module now uses the personal API for every role,
including admins. Leave Management admin functionality remains available there.
Changed `credit-history.tsx`, shared balance cards and personal history service;
added `myHistorySummary` to the existing Leave command with full paged, signed
year-ledger totals scoped to the authenticated employee. Search/movement/pool
filters never change those totals. Loading/error/retry states do not show false
zeros. No grants are projected and no financial policy or records changed.

Verification and remaining release checks are in
[the current checklist](docs/employee-credit-history.md). Local server compilation,
54 history-isolation checks, 16 write-guard checks and 20 policy checks passed.
All 310 app tests, 13 synthetic Edge checks, lint and build passed (existing
bundle-size warning). Documentation links and `git diff --check` passed. Updated Leave
assembly and Code App remain undeployed; ordinary-account live access checks
remain pending. No schema, role, ownership or generated-source changes.

### 2026-10-23 - Employee Credit History module

Removed the Credit History tab from Leave Management and added `/credit-history`
below My Payroll, with personal credit movements and leave records for Payroll
Employees and existing employee filtering for admins. Changed Leave pages,
records/detail hooks, navigation/routing, and added a generated-action-backed
personal history service. The signed Leave assembly (`1.0.2.0`) adds read-only
commands with role and initiating-user employee checks, scoped paging/details
and explicit safe field projections. Its write guard permits only existing
admin mutation-command ancestry, rejecting personal-read ancestry.

Verification: all 307 app tests, lint/build and 12 synthetic Edge browser checks passed;
signed server compilation, 39 history-isolation checks, 15 write-guard checks
and 20 existing policy checks passed. The final full run includes UI tests
including navigation, own-record details, no admin collection reads, filter
updates, blocked role-table introspection and loading/error/denied states.
Existing bundle-size warning remains.
See [acceptance and release details](docs/employee-credit-history.md).

Limits: updated assembly and Code App are not deployed. Ordinary-account live
security checks remain pending. No schema, role grants, record ownership,
financial data, notifications, generated files or payroll formulas changed.

### 2026-10-22 - Separate annual Leave Conversion workspace

Removed the Cash Conversions tab from Leave Management. Added the admin-gated
Leave Conversion navigation and year list/detail routes, reusing existing
Dataverse conversion history, pagination and immutable saved rates/amounts.
Changed `leave.tsx`, `_layout.tsx`, `router.tsx`, `leave-service.ts` and added
`leave-conversion.tsx`. Lint and build passed (existing bundle-size warning);
functional testing remains with the owner. No deployment or business writes.

Verification checklist:
- [x] Cash Conversions tab removed; dedicated module and clickable years added.
- [x] Existing admin access gate, loading/error states and saved details reused.
- [x] Year validation, full pagination for year discovery, lint/build checks.
- [x] Employee preview: owner confirmed monthly basic salary / 22 and current
  available balance for the leave year. Round daily rate to cents, cap days by
  available VL and remaining annual allowance (5 minus Recorded conversion days),
  then round payout to cents. Current cycle uses the server Add Leave preview,
  including pending grants; past years use posted ledger balances. Future years
  are unavailable. Salary/balance failures display errors instead of zero.
  Existing saved conversion snapshots remain unchanged. New helpers/components:
  `conversion-rules.ts`, `conversion-employees.tsx`; Leave posting invalidates
  conversion previews. Employee requests are paged with refresh/retry controls.
- [ ] Functional UI/data checks by owner. No conversion posting/payment added.

### 2026-10-22 — Annual Leave reset on January 5 from 2027

Owner corrected the reset to January 5 annually, beginning January 5, 2027:
full 10 VL and 5 SL, replacing monthly accrual from that date. Updated Leave
server period boundaries, transitional period end, annual idempotent grants,
deduction cycle-year tagging and preview wording. Existing balances continue
under old rules until January 5; history and Payroll formulas are unchanged.
Compiled and updated the existing signed Dev Leave assembly; no schema/role
changes or financial transactions. Functional testing remains with the owner.
See [implementation and limits](docs/leave-january-reset.md).

### 2026-10-22 - Reduce Codex context and routine work overhead

**Outcome:** owner-authorized economical development defaults. Condensed root
`AGENTS.md` from 3,190 words to about 1,170 while preserving security,
immutability, architecture and required checks. Detailed Payroll instructions
moved to `docs/payroll-agent-guidance.md`, required for relevant tasks. Added
narrow scope, concise output, no unsolicited delegation, targeted iteration
checks and one final required verification pass.

**Configuration:** `.codex/config.toml` sets project reasoning to Medium instead
of inherited High and restricts Sites, Work Pets and Templates apps. This client
applies skill overrides only from the user config: added 108 exact-path overrides
there; confirmed 103 unrelated imported workflows disabled. Code Apps, Dataverse,
Power Automate and Microsoft Learn remain available. Original user config backup:
`C:/Users/Jomari/.codex/config.before-economy-20261022.toml`. No skill sources removed.

**Verification:** strict-config app-server startup and read-only configuration/
skill-list requests confirmed Medium, three app restrictions, 103 disabled
imports and no skill-loading errors. Documentation links, guidance consistency
and whitespace checked. No application/runtime behavior, business data, schema,
permissions or unrelated work changed. Runtime tests/build not required.

**Limits:** restart Codex and start a new chat for clean context/settings;
explicit thread/model overrides can take precedence. Account plugins remain
installed/enabled; local restrictions do not change account installation. Five
optional cached plugin-skill overrides were absent from the skill listing and
their effect is unverified. Paths are machine-specific and need updating after
moving the repo/plugin cache. No measured credit-saving percentage is claimed.

### 2026-10-22 — Fix shared deletion receipt guard

All three deletion operations were blocked because receipt `CreateMultiple`
was rejected, including Dataverse's merged pipeline for a single `Create`.
`ProtectDeletionWrites.cs` now permits both creation events only under the
matching transactional deletion API ancestor, without requiring a snapshot
stage number. Direct deletion and receipt updates/deletes remain blocked.
Compiled and updated only the existing signed Dev deletion assembly and its
source binary. At the owner's request, no test suite, test deletions or unrelated
checks were run; functional verification is left to the owner.

### 2026-10-22 — Enable confirmed payroll, entry and employee deletion

**Outcome:** completed the owner-authorized Dev setup and expanded deletion to
individual employees' entries in Processing payrolls and unreferenced employee
master records. Confirmations name the employee and/or cutoff, explain impact,
perform no write on Cancel, prevent duplicate/in-flight dismissal, retain errors
and a stable retry identity, and refresh rows/totals after confirmed success.
Edit is icon-only with hover/accessibility labels in both affected tables.

**Changed:** payroll/employee pages and tables; shared confirmation component;
domain deletion dialogs/services; common validated transport; generated Custom
API bindings; signed `A365.Payroll.Deletion` 1.0.1.0; three transactional APIs;
organization-owned deletion receipt; eight synchronous direct-write guards;
existing employee/template Delete reference tightened to Restrict; native source
pulled for the affected metadata and its existing template-table dependencies,
which were absent from the repository snapshot. Provisioning, server tests, preview-only
verification and source-pull scripts are under `scripts/payroll-deletion/`.

**Security:** live export revealed pre-existing Organization Delete grants on
Payroll Admin's period/entry tables, contrary to the documented baseline.
Roles were not changed. Server guards now reject direct deletes irrespective of
existing privileges; finalized periods and entries remain protected. Employees
with payroll, leave, credit, conversion or template references cannot be deleted.
Validated operations record authenticated actor, target, period and count in an
immutable receipt, without copying financial amounts or internal notes.

**Verification:** 297 application tests across 32 files (including targeted
transport checks), 41 server boundary checks, 13 synthetic Edge browser scenarios,
live preview-only authorization/status/history/guard/hash checks, lint and build
pass. The live binary matches the tested assembly; business/receipt counts are
unchanged. Existing large-bundle warning remains. See
[checklist and limits](docs/payroll-deletion-checklist.md) and
[live verification](docs/payroll-deletion-verification.json).

**Limits:** no live deletion/rollback/concurrent-race fixture test; a separate
ordinary admin successful-delete test remains outstanding. No existing employee,
payroll or leave record was deleted during verification. Backend registration is
live in Dev; new UI is ready locally and the hosted Code App was not republished.
No commit or Git push. This supersedes the setup blocker in the earlier
preparation entry below.

### 2026-10-22 — Payroll action icons and Processing deletion preparation

**Request:** use icon-only Archive/Unarchive actions with hover labels and add
Delete with a mandatory confirmation naming the period. Owner clarified that
Processing periods and their entries are the deletion scope.

**Changes:** `src/pages/payroll.tsx` and page tests; new `DeletePeriodDialog`,
deletion transport service and their tests. Both lists offer Delete only for
Processing periods to admins. Cancel performs no write. Confirmation explains
permanent removal of entries, blocks duplicate submits/dismissal while pending,
retains errors and the operation identity for retry, and invalidates payroll
queries on confirmed success. New signed server draft and local build script
prepare transactional deletion with exact-role authorization, current status
validation, row-version checks and a durable receipt. See
[scope, proposed metadata and verification](docs/payroll-deletion-checklist.md).

**Verification:** 282 application tests in 29 files; five synthetic Edge browser
scenarios; lint, build and signed server compilation pass. Existing bundle-size
warning remains. No live deletion, schema/role change, registration, publication,
commit or push performed.

**Remaining:** Delete explicitly stays disabled until separately authorized
Dataverse setup adds the Custom API, receipt table and generated API binding.
Server rollback/concurrency and ordinary-admin direct-access checks remain
pending an isolated approved environment test. Existing role Delete privileges
remain withheld; the server draft is not represented as a deployed feature.

### 2026-10-22 — Reflect issued unpaid Leave in Payroll

**Outcome:** matching Issued Unpaid Leave fills the target cutoff's unpaid days
for Load employees, Copy previous cutoff and Load template. Existing Processing
entry editors load the derived days into the unsaved preview; Save explicitly
persists and recalculates. Admin manual adjustment remains available.

**Files:** `src/features/leave/payroll-unpaid-leave.ts` and tests;
`src/features/payroll/hooks/use-payroll-unpaid-leave.ts`; Payroll entry dialog,
period/template services, page props and regression tests;
`scripts/payroll-unpaid-ui-check.mjs`. The shared allocation service handles
employee/date overlap, approved holidays/weekends, complete paging and failures.
Copied previous/template unpaid days are replaced by the new cutoff's result.

**Verification:** 266 application tests across 27 files, five synthetic Edge
browser scenarios, lint and build passed. Existing large-bundle warning remains.
Source formulas, locked snapshots, generated services, schema and roles unchanged.
No live payroll writes, test email, publication, commit or push.

**Limits:** no background existing-entry sync; the editor persists only on Save.
Incomplete holiday coverage or inconsistent stored Leave days block allocation
for review. See [verification checklist](docs/unpaid-leave-payroll-checklist.md).

### 2026-10-22 — Deploy verified Leave assembly and PreOperation guards

- Owner supplied a detailed audit/reproduction/repair request. Live audit found
  a stale 1.0.0.0 marker-dependent DLL and 20 enabled PreValidation guards.
  Downloaded-DLL replay confirms the stale marker dependency. Runtime traces
  disproved the earlier false-transaction hypothesis for nested stage-10 writes.
- Deployed signed Leave assembly 1.0.1.0 with the requested transaction/API
  ancestry guard and context-only tracing; moved all 20 guards to synchronous
  PreOperation. No bypass flags, role/schema or Payroll changes.
- Readback verifies matching local/live/export hashes, correct API binding and
  diagnostics. Six guard checks, 17 policy checks and live rollback verification
  pass. Native Leave assembly/step source was pulled and successfully repacked.
- Tracing restored to Off. No retained Leave test records or actual email.
  Automatic approval review blocked two lasting own-employee test records and
  an SL debit pending explicit approval. Read-only preflight passed.
- Full evidence and per-test status: [Leave submission fix](docs/leave-submission-fix.md).
  This supersedes the pending deployment status in the preparation entry below.
  No frontend publication, commit or Git push.

### 2026-10-22 — Prepare Leave submission guard fix (deployment pending)

- Request: resolve the Add Leave error rejecting the validated command's writes.
- Changed `plugins/A365.Leave.Plugins/LeaveCommand.cs`: recognize transactional
  Custom API ancestry without depending on a later SharedVariables mutation
  being included in a parent-context snapshot. Direct writes remain rejected.
- Added six executable guard regression cases in `ProtectLeaveWrites.Tests.cs`
  and `scripts/leave-schema/test-write-guard.ps1`. The valid API context without
  the shared marker fails against the old assembly and passes after rebuilding.
- Added `verify-write-guard.ps1` for an intentional rollback probe; it is not
  executed yet. It exercises coordination/credit writes then rejects invalid
  dates before creating Leave or sending email, checking record counts afterward.
- Verification: signed assembly builds; six guard and 17 policy checks pass;
  lint and production build pass (existing chunk-size warning). Initial parallel
  application checks had timeout/UI failures under parallel load. Serial rerun
  with one worker and a 60-second timeout passed all 240 tests in 25 files.
- Limitation: the Dev assembly has NOT been updated. Automatic approval review
  rejected deployment because this changes a write-protection boundary and
  requires explicit approval of the exact guard change. No environment, schema,
  security-role, financial-record or email changes were made. Live parent-context
  behavior and rollback probe remain unverified; source fix is locally tested.

### 2026-10-22 — Resolve Add Leave submission and notification blockers

**Request / outcome**

Execute the owner's recommended policy/setup resolutions and find the 2026
Inquirer holiday list. Admins can preview April-period credits/workdays and issue
Leave with atomic due-credit/debit posting, automatic Unpaid fallback and
post-commit email retry. No approval workflow introduced.

**Files / behavior**

- `src/features/leave`: server preview, stable operation retries, pending-form
  protection, committed-source email and notification-only retry. Pending earned
  credits are labelled; cancelling the form creates no records.
- `plugins/A365.Leave.Plugins`, `scripts/leave-schema/*posting*.ps1`: signed
  synchronous command, direct/team admin checks, caller business privileges,
  per-employee coordination and direct-write guards. Scoped new metadata was
  read back, exported and merged into native solution source.
- CLI-generated Custom API and Outlook sources/configuration; connected sender
  `jomari@automations365.com`. No test email or financial fixture created.
- Versioned 2026 national holiday calendar plus provisional 2027 proclamations;
  2027 filing remains blocked pending the separately declared Eid dates.
- Updated implementation checklist, schema register and requested follow-up.
  Payroll calculations, existing business rows and role grants unchanged.

**Verification**

- 240 application tests in 25 files; 17 local C# policy checks; 22 synthetic Edge
  browser checks; lint and production build passed (existing chunk-size warning).
- Live transaction context and 20 active synchronous write guards verified.
- Live existing-employee preview passed with unchanged ledger count; no employee
  identity or balance is stored in verification evidence.
- Native unmanaged solution source repacks successfully.

**Remaining limits**

- Live concurrent financial posting/rollback, ordinary-account direct access,
  actual email sending and published-host behavior were not exercised.
- Credits catch up automatically on Issue; no unattended monthly scheduler.
- Cancellation, cash conversion and three-path new-entry Payroll filling remain
  documented follow-up work. No historical backfill or app publication performed;
  no commit/push.

### 2026-10-22 — Add the Leave entry modal and safe email composition

**Request / outcome**

Execute the updated Add Leave/modal/email PLANS.md within existing authorization.
Admins can open a concrete entry form and review recorded credits; unavailable
posting and notification prerequisites are visible and remain blocked.

**Files / behavior**

- `src/pages/leave.tsx`, `src/features/leave/add-leave-dialog.tsx`: Add Leave
  action and accessible modal with Employee, VL/SL/Emergency, Paid/Unpaid, separate
  date fields, unavailable-count explanation, optional internal note, Cancel and
  disabled Submit. Reopening resets values; the handler rechecks admin access.
- `employee-picker.tsx`: reusable required-employee mode preserves list-filter
  All employees behavior. `entry-rules.ts`: strict date/choice/note validation,
  approved pool mapping and centralized two-decimal credit formatting.
- `notification-template.ts`: safe composition from the Issued snapshot and
  linked Employee Work Email; exact subject, escaped contents, no internal notes,
  arbitrary recipient, unverified balances or notification status mutation.
- Colocated rules/template tests, expanded page tests and Edge harness cover the
  modal, validation, retained values, reset, credit read errors and late responses.
- Existing checklist/data-model/follow-up documentation records current scope,
  live prerequisite discovery, incomplete criteria and manual setup steps.

**Verification / limitations**

All 229 application tests pass with two workers and the existing export-friendly
timeout; 58 are Leave tests. Lint and production build pass (existing large-chunk
warning); 21 Edge UI checks pass with synthetic responses, including the new
modal and mobile layout. Live read-only discovery found no Outlook connection
or invokable Leave flow; the only matching action was unrelated `LeaveGroup`
bound to `flowmachine`. Leave/Employee field contracts were rechecked live.

Calculated days, current April-period spendable balances, atomic posting,
notification sending/Failed persistence/retry and ordinary-account direct-data
tests remain incomplete. No schema/security/config/generated-source edits,
Payroll/cash-conversion changes, financial test records, emails, deployment,
commit or push were performed. Existing working-tree changes were preserved.

### 2026-10-22 — Add Leave browsing, balances and the follow-up backlog

**Request / business outcome**

Execute the Leave application plan, then incorporate the owner's entitlement,
April-reset, holiday, Unpaid-fallback, conversion, Payroll-input and notification
directions. The owner requested a later follow-up for remaining work.

**Files / behavior**

- `src/features/leave/` and `src/pages/leave.tsx`: distinct Leave types/rules,
  generated-service read layer, TanStack Query hooks, searchable employee picker,
  employee/year balances, cursor-paged filtered history/record tables, and
  historical Leave/Conversion detail dialogs. Complete balance reads reject
  partial/failed/repeated pages and inconsistent scope/precision.
- `src/router.tsx`, `src/pages/_layout.tsx`: admin Leave navigation with successful
  role resolution required; existing Payroll access/formulas remain unchanged.
  Mobile navigation wraps to accommodate the new link.
- Colocated Leave rules/service/page tests and `scripts/leave-ui-check.mjs`:
  automated behavior and synthetic-boundary Edge browser checks. Temporary
  Playwright runner only; no new app dependency or lockfile changes.
- `PLANS.md`, `docs/leave-data-model.md`,
  `docs/leave-implementation-checklist.md`, `Leave-Follow-Up.md`: recorded owner
  decisions, delivered read-only scope, exact verification and pending work.
  Read-only role evidence timestamp refreshed; both named roles still match.

**Verification**

- All 36 new Leave tests pass. Required `npm test -- src` initially encountered
  the known Excel export 5-second timeout under concurrent load (206 passed).
  Rerun with `--maxWorkers=2 --testTimeout=60000`: all 207 tests in 22 files pass.
  No global test configuration change or unrelated skill-source tests collected.
- Lint and production build pass; existing Vite large-chunk warning remains.
- 13 Playwright checks pass in installed Edge with synthetic service/role
  responses: desktop/mobile, navigation, paging, historical date-only details,
  keyboard close, balances, tabs, empty/error/retry controls and employee denial.
- Live three-table metadata agrees with generated contracts; both named role
  matrices have zero differences. Scoped Leave Custom API discovery returned no
  matching operations. No Dataverse business-record writes or role changes.
- Documentation paths reviewed and `git diff --check` passes.

**Remaining limitations**

Posting forms, atomic server commands/concurrency guards, ordinary-account
direct-data tests, automatic accrual/April resets/holiday validation,
new-entry-only unpaid Payroll filling and retryable notifications remain
incomplete. Existing calendar-year ledger history was preserved rather than
reinterpreted as an April entitlement period. Conversion cancellation is
excluded by the latest owner decision; historical cancelled records stay
readable. Follow-up includes rate/counting/allocation/calendar dependencies and
additional metadata authorization. Environment auditing remains unchanged
(last inspected disabled). No deployment, commit, push, sample records,
notifications or payments.

### 2026-10-22 — Prepare the Leave application implementation prompt

Created `docs/leave-implementation-prompt.md` using the structure of `PLANS.md`
and the verified Leave data-model/setup evidence. The prompt reuses the three
existing tables and generated services, defines the admin screens and business
operations, lists unresolved credit/date/conversion policies, and includes
acceptance checks for retries, concurrent changes and direct-data permissions.
Its workflow advances independent read-only work while keeping policy-dependent
financial actions incomplete until their prerequisites are settled.

Verification: relative paths and generated artifact references checked;
requirement/acceptance coverage and scope reviewed; `git diff --check` passed.
Documentation only: no feature, Dataverse, security-role or generated-source
changes; runtime tests were not rerun. This prompt does not start implementation.

### 2026-10-22 — Grant Payroll Admin Leave access and complete Stage 3

**Request / business outcome**

The owner explicitly authorized granting Payroll Admin access to the three
Leave tables, superseding the earlier manual-only role instruction, and
continuing Stage 3 without further scope confirmations.

**Changes**

- Added the 13 planned Organization-scope privileges across Leave, Leave Cash
  Conversion and Leave Credit Transaction, plus the missing System User Append
  To privilege, to the verified existing `A365 - Payroll Admin` role in Dev.
  No Delete, Assign, Share, ledger Write, user-role assignment or administrator
  elevation was added. Preserved unrelated existing privileges and the Employee
  role. Saved exact grant and final role-matrix evidence under `docs/`.
- Used the installed Microsoft Power Apps CLI 1.0.1 to register `leaves`,
  `leavecashconversions` and `leavecredittransactions` in `power.config.json`.
  Generated three `.power/schemas/dataverse/` schemas, three typed models and
  three services; the CLI updated its shared index and registry. No generated
  files were edited by hand, and no Leave feature calls were implemented.
- Added scoped grant, export, role-source pull and artifact verification
  commands under `scripts/leave-schema/`; updated the README and
  `docs/leave-data-model.md` with actual artifacts, authorization and results.
- Exported/unpacked the actual unmanaged solution after the grants. Merged
  only the 14 approved native privilege nodes into the existing Payroll Admin
  source definition, preserving unrelated source differences and concurrent
  Payroll work. No solution import, app deployment, commit or push occurred.

**Verification**

- Role read-back: zero differences for both named Payroll roles against the
  planned Leave matrix; required Employee/User Read and Append To verified.
- Artifact checks passed: three unique source registrations, all 39 specified
  columns, seven numeric choice mappings and nine business lookup bindings.
  All three entity definitions match the fresh native export; 43 pre-existing
  generated files and all existing source registrations were preserved.
- `npm.cmd run lint`: passed. `npm.cmd run build`: passed; existing Vite
  large-chunk warning remains. Local `pac solution pack`: passed.
- Unscoped `npm.cmd test` discovered imported skill tests under `.agents`, with
  unrelated failures and one Payroll export timeout under that broad run; it
  was stopped. `npm.cmd test -- src`: passed all 171 application tests across
  19 files, including all 24 Payroll export tests.
- PowerShell/JSON/XML parsing, generated-source preservation checks,
  documentation links/status scan and `git diff --check`: passed.
- No employee/payroll business records or sample Leave records were written;
  application feature source and unrelated working changes were preserved.

**Remaining limitations**

- Effective access through other user/team roles, ownership and sharing was not
  tested using ordinary accounts; verified named-role configuration alone is
  not a claim that all employee access paths are excluded.
- Environment-wide auditing remains disabled as previously inspected. Leave
  operations, server-side validation/concurrency, screens and notifications are
  future work. The generated CRUD methods do not implement those business rules.
- The existing Dev role contains unrelated privileges absent from the old
  repository definition. Only the approved grant nodes were pulled; full
  solution synchronization/promotion readiness is outside this task.
- Test-discovery configuration was left unchanged. No Playwright run is needed
  for this registration-only change, which adds no screen or user flow.

### 2026-10-21 — Prepare Leave Code App source registration (Stage 3 preflight)

**Request / business outcome**

Resume Stage 3 to register the three verified Leave tables with supported Code
App generation while preserving the existing Payroll work and manual security
configuration policy.

**Changes and verification**

- Switched to `feature/leave-module`, which shared the current base commit;
  retained all existing working-tree changes.
- Read the Code Apps Dataverse skill, current Microsoft Learn instructions and
  installed CLI help. Confirmed local grouped CLI version 1.0.1 and the existing
  cached sign-in for the confirmed Dev environment.
- Added read-only `inspect-stage3-permissions.ps1` and its result at
  `docs/leave-permissions-verification.json`. All 13 required Admin privileges
  on the three new tables are missing, together with System User Append To.
  The named Employee role correctly has no privileges on the new tables;
  effective access through other roles/teams/sharing remains unverified.
- Prepared `register-stage3.ps1` using the supported local CLI. Its inspect-only
  preflight passed. The normal command checks existing registrations before
  retries and saves an ignored local snapshot before generation.
- Added the concrete Stage 3 verification checklist and permission findings to
  `docs/leave-data-model.md` and the command instructions to the scripts README.
- PowerShell parsing, document links and `git diff --check` passed. No generated
  files, application features, records, roles or schema were changed in this
  preflight; lint/build await generation.

**Remaining limitation**

PLANS.md explicitly requires manual permission configuration before Stage 3
registration. Source generation is pending that owner action or an explicit
change to the order. No claim of completed registration or enforced admin-only
access is made, and no deployment, import, commit or push was performed.

### 2026-10-21 — Activate Leave ledger duplicate prevention (Stage 2)

**Request / business outcome**

Complete Stage 2 of the approved Leave schema plan in the existing Dev
environment, preventing duplicate employee credit operations while preserving
the existing data and manually managed permissions.

**Changes**

- Created `a365_EmployeePeriodKey` on Employee + Period Key and
  `a365_EmployeeTransactionKey` on Employee + Transaction Key in
  `a365_leavecredittransaction`, within `A365_DailyOperations`.
- Added scoped CLI key payloads and creation/read-only verification commands
  under `scripts/leave-schema/`. Creation checks first, reuses compatible keys,
  waits for metadata propagation and index activation, and stops without
  deleting or changing records if a conflict or failure occurs.
- Updated `docs/leave-data-model.md` with actual key names, Active statuses,
  null-key limitations and the exact manual role checklist. Saved a separate
  Stage 2 read-back in `docs/leave-schema-stage2-verification.json`, preserving
  the historical Stage 1 evidence.
- Exported/unpacked the official unmanaged solution. Pulled only the generated
  ledger `Entity.xml` after verifying its only changes were the two key
  definitions; preserved unrelated solution files and concurrent Payroll work.

**Verification**

- Initial live preflight: zero ledger records and zero existing alternate keys;
  key column types, lengths, required levels and disabled column security passed.
- Both composite keys read back as Active together in the final snapshot;
  neither text column is globally unique on its own.
- Reverified all nine business lookup targets, their five parent/table GUID
  primary IDs, navigation properties and Restrict Delete behavior.
- All three Leave tables remain empty. No employee/payroll data, business
  records, roles, environment settings or application features were written.
- `complete-stage2.ps1 -VerifyOnly`: passed with no Dataverse writes.
- Official solution export/unpack and local `pac solution pack`: passed.
- PowerShell/JSON/XML parsing, documentation links and contradiction scans,
  and `git diff --check`: passed. No runtime or generated Code App source changed;
  lint/build are required again for Stage 3 generated-code changes.

**Remaining limitations**

- Period Key is optional; null participating values bypass key uniqueness.
  Later operations must validate Employee and Transaction Key and reuse the
  original Transaction Key for retries. ApplicationRequired metadata alone
  does not replace server/service validation.
- Keys do not make multi-record operations atomic or prevent concurrent credit
  overspending; business operations remain future work.
- The owner must configure the documented permissions manually; effective
  Admin/Employee access remains unverified. Environment-wide auditing remains
  disabled as previously inspected and was not changed.
- Stage 2 is complete. Per `PLANS.md`, Stage 3 data-source registration awaits
  confirmation that manual permissions have been configured. No app deployment,
  solution import, commit or push was performed.

### 2026-10-21 — Create Leave Management schema (Stage 1)

**Request / business outcome**

Create the three documented Leave tables directly in the confirmed Daily
Operation Dev environment and verify their links to existing Employee and User
records, including parent primary keys.

**Changes**

- Created `a365_leave`, `a365_leavecashconversion` and
  `a365_leavecredittransaction` in the existing `A365_DailyOperations` unmanaged
  solution under publisher `Automations365` / prefix `a365`.
- Created 39 specified columns and nine business relationships, using the
  existing Employee/User keys and the new Dataverse-generated Leave/Conversion
  keys. All business relationships use Restrict Delete and NoCascade for the
  other checked cascade actions.
- Enabled and verified auditing on the new tables and specified columns;
  preserved the disabled environment-wide auditing setting.
- Let Dataverse allocate local choice integers, then configured and verified
  the Issued, Recorded and Not sent defaults using the returned values.
- Added reviewable schema payloads and CLI completion/verification/pull commands
  under `scripts/leave-schema/`, and updated `docs/leave-data-model.md` with the
  actual schema, keys, relationships, choices and stage limitations.
- Saved live read-back evidence in `docs/leave-schema-verification.json`.
- Exported/unpacked the actual unmanaged solution and pulled only the new
  entity definitions and their generated relationships/manifest entries into
  `solution/A365_DailyOperations/src`. Preserved unrelated working-tree changes,
  Payroll entity definitions and security-role source files.

**Verification**

- Full custom-table inventory: 549 definitions inspected before creation;
  no conflicting Leave candidates or additional metadata page.
- Live verification passed for all three tables, their generated GUID primary
  keys, UserOwned ownership, primary names, all 39 specified column types and
  required levels, lengths/bounds/precision, Date Only behavior/format, local
  choices/defaults and audit flags.
- All nine business lookup targets, parent primary keys, case-sensitive
  navigation properties and cascade settings passed read-back verification.
- All three tables belong to the intended solution and contain zero records.
- `complete-stage1.ps1 -VerifyOnly`: passed without Dataverse writes.
- Official unmanaged export/unpack: passed. Local `pac solution pack` of the
  updated solution source: passed.
- `npm.cmd run lint`: passed. `npm.cmd run build`: passed with the existing
  Vite large-chunk warning. No application source was changed by this schema
  task; unrelated concurrent Payroll work was preserved.
- Documentation field coverage, all 15 acceptance rows, relative links and
  `git diff --check`: passed.
- No employee/payroll record writes, sample records, role changes, app feature
  code changes, generated Code App source edits, commits or deployments.

**Remaining limitations**

- Per `PLANS.md`, stopped after Stage 1. The two composite alternate keys await
  Stage 2; primary GUID keys already exist. No duplicate-prevention claim is
  made before those alternate keys are Active.
- Payroll Admin/Employee privileges require the owner's manual configuration
  and effective-access checks. Admin-only access is not claimed as verified.
- Environment auditing remains disabled; enabled table/column flags alone do
  not capture audit history.
- Code App data-source registration and generated models/services await Stage
  3 after the owner confirms permissions. No Leave screens or operations exist.
- Accrual/conversion policy, atomic multi-record operations, concurrent balance
  protection, immutable snapshot controls, notifications and Payroll integration
  remain future implementation work.

### 2026-10-21 — Show the payslip comment only for positive other deductions

**Request / business outcome**

Show the Comment field in the employee payroll entry editor only when the
current Other Deductions value is greater than zero.

**Changes**

- Updated `src/features/payroll/payroll-entry-dialog.tsx` to conditionally render
  the label and text area from the current form value.
- Preserved the comment value when the field is hidden and retained existing
  save, calculation, and validation behavior.

**Verification checklist**

- [x] Code review: positive amounts, including decimal amounts, show Comment.
- [x] Code review: zero, blank, and negative amounts hide the label and text area.
- [x] Code review: visibility derives directly from editable form state and updates
  on each amount change; hiding the field does not clear its value.
- [x] `npm.cmd run lint`: passed.
- [ ] `npm.cmd test -- src`: 143 passed, one unrelated Excel export test timed
  out. Retried that file with `--testTimeout=60000`: 18 passed, one failed at
  `payroll-export.test.ts:279` because cell B2 returned an Excel serial number
  (`46314.66666666667`) rather than a `Date`. Export code was not changed.
  Tests required execution outside the sandbox because esbuild could not load
  the Vite configuration with sandbox permissions.
- [x] `npm.cmd run build`: passed with existing large-chunk warnings.
- [x] `git diff --check`: passed.

**Remaining limitations**

- Interactive browser verification has not been performed; no Playwright tests
  are configured in this project. The Vercel React best practices skill requested
  by project guidance was not found in the available skill locations.
- Unfiltered `npm.cmd test` discovers 537 test files in the imported `.agents`
  skill sources and encounters unrelated failures (including `render-alm-plan`
  cases). Stopped that run and scoped the application check to `src`.

### 2026-10-19 — Separate payroll period date fields

**Request / business outcome**

Replace the combined payroll period range picker with separate Start date and
End date fields, keep Pay date linked to End date until manually edited, and
prevent selecting an End date earlier than Start.

**Changes**

- Added separate single-date pickers and live period-name preview to the New
  Payroll Period dialog.
- Added pure date-linking and validation helpers, plus unit coverage for date
  changes, disabled dates, and one-day periods.
- Disabled earlier dates in the End calendar and exposed their disabled state
  accessibly.
- Preserved the existing semi-monthly Start and End defaults per the user's
  clarification. Pay date starts equal to End date.
- Kept the existing date-only ISO values and create payload shape.

**Files**

- `src/features/payroll/create-period-dialog.tsx`
- `src/features/payroll/period-utils.ts`
- `src/features/payroll/period-utils.test.ts`
- `src/components/ui/date-picker.tsx`
- `src/components/ui/calendar.tsx`

**Verification**

- Unit tests: 120 passed across 15 files.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reported large-chunk size warnings.
- `git diff --check`: passed.

**Remaining**

- No `pac code push` was run; deployed behavior remains unverified.

---

### 2026-10-19 - Simplify payroll period status flow

**Request / business outcome**

Use Processing -> Ready -> Locked. Keep Unlock. Defer the one-time data
migration as requested.

**Changes**

- Added one payroll period status module for transitions, labels, badge tones,
  editability, finalization, and employee visibility.
- New periods start explicitly in Processing. Old stored pre-flow values are
  normalized to Processing or Locked in the app until the deferred migration;
  no Dataverse rows or choice metadata were changed.
- Ready makes payslips visible in My Payroll, after checking included entries
  have calculation timestamps and all entries are owned by their linked users.
  These checks run before the status update and make no writes on failure.
- Mark as Paid now sends one update setting Locked and both Paid/Locked audit
  stamps. Removed the separate Lock action; Unlock remains available from
  Ready and Locked and hides the payslip from the app list when it returns to
  Processing.
- Updated dashboard cutoff selection, previous-cutoff selection, template
  eligibility, employee visibility, status badges, and empty-state wording.
- Kept Archive behavior and payroll calculations unchanged.

**Files**

- `src/features/payroll/period-status.ts`
- `src/features/payroll/period-status.test.ts`
- `src/features/payroll/types.ts`
- `src/features/payroll/services/payroll-period-service.ts`
- `src/features/payroll/services/payroll-period-service.test.ts`
- `src/features/payroll/services/payroll-service.ts`
- `src/features/payroll/services/my-payroll.ts`
- `src/features/payroll/services/my-payroll.test.ts`
- `src/features/payroll/services/overview-service.ts`
- `src/features/payroll/services/overview-service.test.ts`
- `src/features/payroll/services/payroll-template-service.ts`
- `src/features/payroll/services/payroll-template-service.test.ts`
- `src/features/payroll/period-utils.ts`
- `src/features/payroll/period-utils.test.ts`
- `src/features/payroll/period-audit.test.ts`
- `src/features/payroll/payroll-status-badge.tsx`
- `src/features/payroll/hooks/use-my-payroll.ts`
- `src/features/payroll/hooks/use-payroll-status.ts`
- `src/pages/my-payroll.tsx`
- `src/pages/overview.tsx`
- `src/pages/payroll-period.tsx`
- `src/pages/payroll-templates.tsx`
- `src/pages/payslip.tsx`

**Verification**

- Unit tests: 123 passed across 16 files.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reported large-chunk size warnings.
- `git diff --check`: passed.

**Remaining**

- The migration was deferred and no Dataverse changes were made. Keep old
  choice values available while existing rows still use them; remove unused
  choices and refresh the generated data source after deciding how to handle
  those rows.
- No `pac code push` was run; deployed behavior remains unverified.

---

### 2026-10-19 - Remove Employee link precondition from Mark Ready

**Request / business outcome**

Remove the new validation that blocked Mark Ready when Employee-to-user links
were missing or payroll entry ownership differed.

**Changes**

- Mark Ready still requires all included entries to have calculated results.
- Removed Employee system-user link and Payroll Entry owner matching checks.
- No Dataverse security settings or record ownership were changed.

**Files**

- `src/features/payroll/services/payroll-period-service.ts`
- `src/features/payroll/services/payroll-period-service.test.ts`
- `src/features/payroll/types.ts`

**Verification**

- Targeted service tests: 5 passed.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reported large-chunk size warnings.
- `git diff --check`: passed.

**Remaining**

- Dataverse record ownership and permissions remain responsible for employee
  payslip access.

---

### 2026-10-19 - Display the finalized status as Paid

**Request / business outcome**

Show Paid instead of Locked as the final payroll status.

**Changes**

- Status labels now display Paid for the internally locked/finalized state,
  including existing legacy finalized values.
- Kept the Dataverse status value, lock behavior, and Unlock transition intact;
  no schema change or migration was performed.

**Files**

- `src/features/payroll/period-status.ts`
- `src/features/payroll/period-status.test.ts`
- `src/features/payroll/period-utils.test.ts`
- `src/features/payroll/payroll-status-badge.tsx`

**Verification**

- Targeted status tests: 30 passed across 2 files.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reported large-chunk size warnings.
- `git diff --check`: passed.

**Remaining**

- None.

---

## Future entries

Append one dated section per completed Payroll enhancement using this outline:

```markdown
### YYYY-MM-DD — Short enhancement title

**Request / business outcome**

**Changes**

**Files**

**Verification**

**Remaining**
```

### 2026-10-20 — Export a payroll period to Excel

**Request / business outcome**

Let Payroll Admins download one payroll period's loaded details as a formatted
Excel workbook.

**Changes**

- Added an admin-route-only Export button beside Archive with progress and
  success/error feedback.
- Added a `Details` workbook with the requested 22 columns, real date cells,
  peso-formatted numeric values, filtering, frozen headers, and formula totals.
- Enriched loaded entry rows with employee number and department name; workbook
  totals use included entries to match the page summary cards.
- Pinned ExcelJS to 4.4.0 and kept it in a separately loaded Vite chunk.

**Files**

- `package.json`
- `package-lock.json`
- `src/pages/payroll-period.tsx`
- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export.test.ts`
- `src/features/payroll/types.ts`
- `src/features/payroll/services/payroll-period-service.ts`
- `src/features/payroll/services/payroll-period-service.test.ts`
- `src/features/employees/reference-service.ts`

**Verification**

- Export and payroll-service tests: 12 passed.
- App `src` tests: 131 passed across 17 files.
- `npm run lint`: passed.
- `npm run build`: passed; ExcelJS emitted as its own async chunk. Vite still
  reports large chunks for ExcelJS and the existing PDF assets.
- `git diff --check`: passed.

**Remaining**

- The published Power Apps player download path has not been exercised. Verify
  the download and workbook in the published app before relying on it.
- Deployment was not run; the Code Apps CLI requires separate confirmation.
- npm's post-install audit still reports five advisories, including critical
  findings in the existing Vitest/tinypool toolchain and a moderate finding in
  ExcelJS's uuid dependency. No breaking audit fix was applied.
- A workspace-wide Vitest run discovered unrelated skill-source tests with
  failures. The app's complete `src` test suite passes independently.

### 2026-10-20 — Put requested fields first in Excel export

**Request / business outcome**

Show Period, Start, End, Pay date, Status, and Department as the first six
columns in the payroll workbook, in the requested order.

**Changes**

- Moved Department into the sixth position; remaining payroll columns follow.
- Updated the export test's expected header order.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export.test.ts`

**Verification**

- Focused export tests: 6 passed.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reports existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- The workbook download path in the published Power Apps player remains
  unverified.

### 2026-10-20 — Fix export status filtering and use full detail by default

**Request / business outcome**

Include payroll periods with legacy status values in date-range exports and
remove the detail-level choice so every export uses the established Full
detail column set.

**Changes**

- Normalize period status values before comparing them with the selected
  Processing, Ready, and Paid filters. This includes older Dataverse choice
  values that already display as their current status labels.
- Removed Summary and Custom detail-level controls. The export now always uses
  the existing Full detail columns; optional bank details remain excluded by
  that preset.
- Added regression coverage for a September 30 period with a legacy Processing
  status and for the full-detail-only dialog.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export-dialog.tsx`
- `src/features/payroll/payroll-export.test.ts`
- `src/features/payroll/payroll-export-dialog.test.tsx`

**Verification**

- `npm run lint`: passed.
- `npx tsc -b --pretty false`: passed.
- `git diff --check`: passed.
- Vitest and Vite build could not start because the sandbox denies access to
  the workspace parent directory while Vite resolves its config.

**Remaining**

- A period with no payroll rows matching the selected department remains
  excluded by the existing department filter.

### 2026-10-20 — Simplify payroll export details and add quarter browsing

**Request / business outcome**

Remove duplicate Status and Department detail columns, allow Payroll to be
browsed by quarter, and limit each page to six periods.

**Changes**

- Removed the repeated Status and Department columns from the single-period
  and per-period Details sheets. The report header still shows both values.
- Added a Quarter 1–4 filter based on payroll period start date, with an
  All quarters option. It filters both active and archived period lists.
- Set active and archived period tables to six rows per page and reset their
  page position when the quarter changes.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/period-utils.ts`
- `src/features/payroll/payroll-export.test.ts`
- `src/pages/payroll.tsx`

**Verification**

- `npm run lint`: passed with one existing React hook dependency warning,
  addressed in this change. The final lint run passed without warnings.
- `npx tsc -b --pretty false`: passed.
- `git diff --check`: passed.
- Vite build could not complete because the sandbox denies access to the
  workspace parent directory while Vite resolves its config. Runtime export
  tests were not run.

**Remaining**

- Quarter filtering applies across all years and uses the period start date.

### 2026-10-20 — Configure payroll Excel exports (Phase 2)

**Request / business outcome**

Let payroll admins choose a detail level and column groups, then download a
two-sheet workbook with a period summary and selected payroll details.

**Changes**

- Replaced immediate export with an accessible dialog using the existing
  Radix-backed dialog, button, label, and checkbox components.
- Added Summary, Full detail, and Custom presets, a single column/group
  configuration, a live employee/period/column count, and the filename preview.
- Added the sensitive-data warning when Bank details is selected. Bank name
  and account number are mapped from the employee records already loaded for
  the period.
- Added Summary and Details sheets. The Summary sheet contains period dates,
  status, employee count, included-entry totals, and export actor/time; Details
  reflects the selected columns and retains its totals row and filters.
- Used the signed-in Power Apps host name for “Exported by”.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export.test.ts`
- `src/features/payroll/payroll-export-dialog.tsx`
- `src/features/payroll/payroll-export-dialog.test.tsx`
- `src/features/payroll/services/payroll-period-service.ts`
- `src/features/payroll/services/payroll-period-service.test.ts`
- `src/features/payroll/types.ts`
- `src/pages/payroll-period.tsx`

**Verification**

- App `src` tests: 136 passed across 18 files, including export selection,
  workbook content, dialog interaction, and employee bank-field mapping.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reports large chunks for ExcelJS and PDF assets.
- `git diff --check`: passed.

**Remaining**

- The app has not been pushed to the Power Apps environment. The published
  Power Apps download path remains unverified.

### 2026-10-20 — Extend Excel export to multiple periods and filters

**Request / business outcome**

Continue the staged payroll export with list-page multi-period exports and
filtering while preserving the existing workbook and column-group behavior.

**Changes**

- Added period-batched export entry loading with Dataverse continuation-token
  paging and employee/department enrichment through existing services.
- Added row export buttons for active and archived periods, active-period
  selection, selection export, and an all-period export entry point.
- Added combined and per-period workbook layouts, period sheet-name cleanup,
  multi-period summary rows, and multi-period filename generation.
- Added pay-date, status, archived, department, and currently-visible employee
  filters to the existing dialog. The filters operate on the periods loaded for
  that export and do not mutate saved payroll data.
- Added pure helpers and tests for filtering, sheet names, and period row sets.
- Removed an existing payroll-entry diagnostic log that included comment text.

**Files**

- `src/pages/payroll.tsx`
- `src/pages/payroll-period.tsx`
- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export-dialog.tsx`
- `src/features/payroll/payroll-export.test.ts`
- `src/features/payroll/services/payroll-period-service.ts`
- `src/features/payroll/types.ts`

**Verification**

- `npm run lint`: passed after the latest changes.
- `npx tsc -b --pretty false`: passed.
- Vite build and Vitest could not start because the sandbox denies access to
  the workspace parent directory while Vite resolves its config. No test
  results are available for this change.

**Remaining**

- The existing audit is period lifecycle stamps (Ready/Paid/Locked actor and
  date fields), not an append-only event record. Export event auditing remains
  omitted as requested because there is no suitable data source.
- The list-page export is available through row actions, selected periods, or
  the all-periods action. The dialog's date range filters the periods already
  loaded for that action.
- Power Apps deployment and in-player downloads have not been verified.

### 2026-10-20 — Complete available Stage 5 Excel export safeguards

**Request / business outcome**

Finish Stage 5 where the app has a suitable data source, leaving export audit
records out because no appendable audit source exists.

**Changes**

- Added a Payroll Admin check in the export page handlers and workbook dialog.
- Warned in the dialog and Summary sheet when exported periods are not in the
  final Locked/Paid status; retained a Status column in each Details layout.
- Added a Continue/Cancel warning above 5,000 detail rows and progress feedback.
- Yielded to the browser while writing large detail sets to keep the interface
  responsive and prevented duplicate workbook generation.
- Set workbook title and creator, restored focus after dialog close, and gave
  the notification region an explicit accessible label.
- Added unit coverage for final, mixed, non-final, archived, and 5,000-row
  boundary behavior.
- Left export audit persistence out: the existing period lifecycle stamps
  cannot store repeated export events or employee counts.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export-dialog.tsx`
- `src/features/payroll/payroll-export.test.ts`
- `src/pages/payroll.tsx`
- `src/pages/payroll-period.tsx`
- `src/providers/sonner-provider.tsx`

**Verification**

- `npm run lint`: passed.
- `npx tsc -b --pretty false`: passed.
- `git diff --check`: passed.
- Vitest and Vite build could not start because the sandbox denies access to
  the workspace parent directory while Vite resolves its config.

**Remaining**

- Export auditing requires a confirmed Dataverse event data source and schema.
- Power Apps deployment and in-player download behavior remain unverified.

### 2026-10-20 — Match the payroll workbook report layout

**Request / business outcome**

Adjust the Excel sheet to match the supplied example, with period details above
the employee table.

**Changes**

- Added Period and Status on the first row, then Pay date and Department on the
  second row, followed by a spacer and the employee payroll headers.
- Moved Department out of each detail row and summarized the distinct
  departments represented in the exported entries in the report header.
- Kept filters on the employee table, froze the four header rows, and moved
  totals to the bottom of the new layout.

**Files**

- `src/features/payroll/payroll-export.ts`
- `src/features/payroll/payroll-export.test.ts`
- `src/pages/payroll-period.tsx`

**Verification**

- Focused export tests: 6 passed.
- `npm run lint`: passed.
- `npm run build`: passed; Vite reports large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- The workbook download path in the published Power Apps player remains
  unverified.

### 2026-10-20 — Limit payroll period select-all to the current page

**Request / business outcome**

Make the active-period table's header checkbox select only the periods visible
on the current page, so the selection count matches the user's action.

**Changes**

- Updated the header checkbox to select or clear only the visible active
  periods. Periods selected on other pages remain selected when changing the
  current page.
- Updated the accessible label to describe the current-page behavior.

**Files**

- `src/pages/payroll.tsx`

**Verification**

- `npm.cmd run lint`: passed.
- `npx.cmd tsc -b --pretty false`: passed.
- `npm.cmd run build`: passed; Vite reports existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- None known.

### 2026-10-20 — Add year filtering and remove the all-period export action

**Request / business outcome**

Remove the global Export all periods button and let admins filter payroll
periods by year and quarter together.

**Changes**

- Removed the global all-period export button. Per-row and selected-period
  exports remain available.
- Added a year selector whose options come from the loaded active and archived
  payroll periods. Year and quarter filters work together on both lists.
- Changing either filter clears period selections and returns both tables to
  their first page.

**Files**

- `src/pages/payroll.tsx`
- `src/features/payroll/period-utils.ts`

**Verification**

- `npm.cmd run lint`: passed.
- `npx.cmd tsc -b --pretty false`: passed.
- `npm.cmd run build`: passed; Vite reports existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- Year options reflect periods currently loaded in the app.

### 2026-10-20 — Export selected periods without a configuration modal

**Request / business outcome**

Remove the export configuration modal because periods are already chosen in
the table, while retaining both requested workbook layouts.

**Changes**

- Replaced the modal with direct export actions for one combined Details sheet
  or one Details sheet per selected period.
- Exports use exactly the checked periods and the existing full-detail column
  set. Single-row export actions continue to export that period directly.
- Removed the same configuration modal from the payroll period detail page;
  its Export action now downloads that period's full-detail workbook directly.
- Kept non-final warnings visible beside selected periods and in the workbook
  summary. Single-row exports also show a warning toast before download.
- Kept the 5,000-row safeguard as an inline Continue/Cancel prompt, and kept
  progress, admin, filename, and workbook property behavior in the page handler.
- Removed the unused export dialog component and its tests.

**Files**

- `src/pages/payroll.tsx`
- `src/pages/payroll-period.tsx`
- `src/features/payroll/payroll-export-dialog.tsx` (removed)
- `src/features/payroll/payroll-export-dialog.test.tsx` (removed)

**Verification**

- `npm.cmd run lint`: passed.
- `npx.cmd tsc -b --pretty false`: passed.
- `npm.cmd run build`: passed; Vite reports existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- Export audit entries remain unavailable because there is no confirmed audit
  data source, as documented in the Stage 5 completion entry.

### 2026-10-20 — Include both detail layouts in one Excel export

**Request / business outcome**

Keep one Export to Excel action and include both requested detail layouts in
the downloaded workbook.

**Changes**

- Replaced the two layout-specific export buttons with one Export to Excel
  button for selected periods.
- Every workbook now contains a combined Details sheet and separate
  period-named detail sheets, alongside the Summary sheet. A single-period
  workbook keeps its existing Summary and Details sheets because both layouts
  are equivalent for one period.

**Files**

- `src/pages/payroll.tsx`
- `src/features/payroll/payroll-export.ts`

**Verification**

- `npm.cmd run lint`: passed.
- `npx.cmd tsc -b --pretty false`: passed.
- `npm.cmd run build`: passed; Vite reports existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- None known.

### 2026-10-20 — Align export and clear actions

**Request / business outcome**

Place Export to Excel beside Clear in the selected-period action bar.

**Changes**

- Moved Export to Excel into the right-aligned action row beside Clear.
- Kept the non-final period warning below the action row.

**Files**

- `src/pages/payroll.tsx`

**Verification**

- `npm.cmd run lint`: passed.
- `git diff --check`: passed.

**Remaining**

- None known.

### 2026-10-21 — Preview payroll totals while editing

**Request / business outcome**

Show the effect of unsaved payroll input changes immediately in the entry
editor's earnings, deductions and net pay breakdown.

**Changes**

- Added a live, explicitly unsaved preview driven by the existing calculation
  engine and the current form inputs, including the other-deduction reason.
- Load the linked employee and the statutory configuration effective at the
  cutoff end date through TanStack Query. Typing recalculates locally without
  further requests or writes.
- Share numeric input conversion between the preview and Save. Existing salary
  basis, statutory rules, unpaid-leave calculation and rounding remain intact.
- Show loading, missing-employee, invalid-input and configuration-error states
  instead of stale saved totals; offer retry for failed dependency reads.
- Disable saving until a valid preview is available and prevent input changes
  during a save. Cancel discards edits; failed saves retain them.
- Preserved the existing working-tree change that shows Comment only when
  Other Deductions is greater than zero.

**Files**

- `src/features/payroll/payroll-entry-dialog.tsx`
- `src/features/payroll/payroll-entry-dialog.test.tsx`
- `src/features/payroll/hooks/use-entry-preview.ts`
- `src/features/payroll/hooks/use-statutory-config.ts`
- `src/features/payroll/services/payroll-entry-preview.ts`
- `src/features/payroll/services/payroll-service.ts`

**Verification checklist and results**

- [x] Reproduced the stale deduction/net-pay bug with a failing regression test
  before implementation.
- [x] All six numeric inputs update the breakdown before saving, including
  fractional unpaid-leave days and the existing money-rounding sequence.
- [x] Changing Other Deductions from 5,000 to 2,000 changes net pay from 34,400
  to 37,400 in the screenshot-equivalent test fixture.
- [x] Comments follow the unsaved values and disappear with the zero-deduction
  row; empty numeric inputs follow the existing zero-on-save behavior.
- [x] Typing performs no saves or repeated dependency fetches; closed editors
  do not fetch preview dependencies.
- [x] Save receives the edited inputs; Cancel/reopen restores saved values;
  a failed save retains the draft. Previewing does not mutate the saved entry.
- [x] Loading, retry, missing employee, invalid negative input and entries
  without saved calculations are covered by regression tests.
- [x] All 16 new dialog regression tests pass in the application test run.
- [x] `npm.cmd run lint` and `npm.cmd run build` pass. Vite reports its existing
  large-chunk warnings.
- [x] `git diff --check` passes.
- [ ] Entire test suite green: `npm.cmd test -- src` reports 159 passing tests
  and one unrelated failure in `payroll-export.test.ts:279` (Excel date read
  back as a numeric serial instead of a Date). Unfiltered `npm.cmd test` also
  discovers unrelated failing tests inside imported `.agents` skill sources;
  that unfiltered run was stopped after these failures were established.
- [ ] Browser/Power Apps runtime verification: no application Playwright suite,
  Playwright package or Playwright CLI is installed; the live app was not
  deployed or tested in this task.

**Remaining**

- Resolve the unrelated export/imported-skill test failures separately.
- Verify the editor in the Power Apps host after deployment. Save reloads
  employee/configuration data, so external changes between preview and Save
  can affect the final calculation.

### 2026-10-21 — Select and export archived payroll periods

**Request / business outcome**

Align archived payroll export actions with the active table and allow batch
export of selected archived payrolls.

**Changes**

- Moved each archived period's Export button into the rightmost cell beside
  Unarchive and displayed the requested `Action` header on both tables.
- Added archived row checkboxes and a select-all checkbox for the current page,
  including a mixed state when only some visible periods are selected.
- Added an archived selection count and right-aligned Export to Excel / Clear
  actions matching the active table. Active and archived selections are independent.
- Reused the existing export handler, workbook layouts, progress indicator,
  access checks, non-final warnings and large-export confirmation.
- Preserve selections across pagination; clear them when year/quarter filters
  change, and remove a period from its selection after archive/unarchive succeeds.
- Added accessible table names and an archived-selection region label.

**Files**

- `src/pages/payroll.tsx`
- `src/pages/payroll.test.tsx`

**Verification checklist and results**

- [x] Visible `Action` headers and Export beside Unarchive verified by UI tests.
- [x] Batch export receives exactly the checked archived periods, independently
  of active selections, and uses their stored payroll values.
- [x] Select-all affects only the current page; other-page selections persist.
- [x] Partial selection, independent Clear, individual row export and selection
  cleanup after restoration pass regression tests (6 new tests total).
- [x] Year/quarter handlers inspected: both selection sets and pending export
  confirmation are cleared, and both tables return to their first page.
- [x] `npm.cmd test -- src`: 165 passed, 1 existing unrelated export test failed
  at `src/features/payroll/payroll-export.test.ts:279` (numeric Excel date serial
  read back instead of a Date). All new archived-export tests pass.
- [x] `npm.cmd run lint` and `npm.cmd run build` pass; existing Vite large-chunk
  warnings remain.
- [x] `git diff --check` passes.
- [ ] Browser/Power Apps host verification remains outstanding: no application
  Playwright suite or installed Playwright tooling; no deployment performed.

**Remaining**

- Existing Excel date round-trip test failure remains outside this UI change.
- Verify the layout in the Power Apps host after deployment.

### 2026-10-21 — Align Action headers with their buttons

**Request / business outcome**

Center the Action column headers over the row actions in both payroll tables.

**Files / changes**

- `src/pages/payroll.tsx`: gave both Action columns the same width and centered
  their headers and row buttons on the same axis.

**Verification**

- Confirmed matching header/cell alignment in both active and archived tables.
- Existing payroll page regression tests: all 6 passed.
- `npm.cmd run lint`: passed.
- `npm.cmd run build`: passed with existing large-chunk warnings.
- `git diff --check`: passed.

**Remaining**

- Visual verification in the Power Apps host after deployment; not deployed.

### 2026-10-21 — Correct exported departments, dates and worksheet names

**Request / business outcome**

Put Department in the employee detail table, show the saved Pay Date as a date
matching the app, and include Payroll in worksheet names.

**Files / changes**

- `src/features/payroll/payroll-export.ts`: removed the Department label/value
  from the metadata area and retained Department as a per-employee table column
  in single-period and batch period sheets.
- Named sheets `Payroll Summary`, `Payroll Details`, and `Payroll <period>`;
  retained sheet-name sanitization, the 31-character limit and deduplication.
- Normalize exported calendar dates to UTC midnight so Excel preserves the
  date shown in the app instead of shifting local midnight to the previous day.
- Apply the merged Pay Date cell's date format after amount-column formatting,
  including reduced/custom exports with money columns occupying B/C.
- `src/features/payroll/payroll-export.test.ts`: updated layout expectations and
  added date, batch export, custom column and missing-pay-date regressions.

**Verification checklist and results**

- [x] Reproduced the worksheet/layout mismatch and calendar-date shift before
  implementation.
- [x] Department is absent from the metadata area and correctly populated for
  each employee, including different departments within the same period.
- [x] Exported Pay Date uses `a365_paydate`, including fixtures where it differs
  from the period end, and has the `mmm d, yyyy` date format after XLSX reload.
- [x] Missing Pay Date stays blank; no cutoff-end fallback is invented.
- [x] Summary, combined details and individual period sheets use Payroll names.
- [x] Detail totals, included-row behavior, filters and optional bank columns
  remain covered by workbook tests.
- [x] All 24 workbook tests and all 171 application tests (`npm.cmd test -- src`)
  pass. This also resolves the Excel date round-trip failure reported in earlier
  entries.
- [x] `npm.cmd run lint`: passed.
- [x] `npm.cmd run build`: passed with existing large-chunk warnings.
- [x] `git diff --check`: passed.

**Remaining**

- Visual verification in Excel and the Power Apps host after deployment;
  workbook checks reload actual generated XLSX files through ExcelJS.
- No deployment performed. Unfiltered test discovery of imported skill-source
  tests remains a separate existing limitation; application tests are green.

### 2026-10-26 — General employee payroll comments in the application

**Request / business outcome**

Make Comment optional and always available when editing payroll, independently
of Other Deductions. Show saved comments in a dedicated section below Net Pay
in the application payslip and live preview; hide the section when empty.

**Files / changes**

- `src/features/payroll/payroll-entry-dialog.tsx`: remove the deduction-amount
  visibility condition, describe the field as an optional payroll comment and
  disable it while saving or when the period is read-only.
- `src/features/payroll/payslip-breakdown.tsx`: replace the deduction Reason
  detail with a separate Comments section using the existing `a365_comment`,
  preserving line breaks and safely rendering long text and HTML characters.
- `src/pages/payslip.tsx`: read application comments directly from the saved
  entry through the shared breakdown, independently of PDF document mapping.
- Colocated dialog/breakdown tests cover saving comments without deductions,
  optional comments with or without deductions, read-only behavior, saved legacy
  comments, section placement, empty values and plain-text rendering.
- Reuse existing persistence and formatting; no schema, security, calculations,
  finalized records or PDF generation changes. Existing deduction reasons display
  as general comments without a data migration.

**Verification checklist and results**

- [x] Reproduced the old conditional behavior with regression tests before fixing.
- [x] Comment remains visible and can be saved after deductions are cleared.
- [x] Empty comments are accepted with zero or positive deductions.
- [x] Existing saved comments display below Net Pay even with zero/null deductions.
- [x] No Reason detail remains in the application; blank Comments sections hide.
- [x] Multiline, long and HTML-character comments render safely as text.
- [x] Read-only periods disable the comment input; existing save-error checks pass.
- [x] All 35 targeted dialog/breakdown tests pass.
- [x] `npm.cmd run lint`: passed.
- [x] `npm.cmd run build`: passed with existing large-chunk warnings.
- [x] Playwright with installed Edge: actual editor and shared payslip breakdown
  pass at 1280px and 390px using fictional data in an ignored local harness;
  comments update/hide correctly and neither view has horizontal overflow.
- [x] Full suite coverage: all 395 tests passed across runs. Default `npm.cmd test`
  hit parallel-load timeouts; `npm.cmd test -- --maxWorkers=1` passed 392/395,
  with three Leave modal timeouts. Rerunning `src/pages/leave.test.tsx` alone
  with one worker passed all 17 tests without changing timeout settings.
- [x] `git diff --check`: passed.

**Remaining**

- Live Power Apps host and direct Dataverse security verification require testing
  as the appropriate users. No deployment performed.
- PDF comments retain their existing behavior, per the app-only scope.

### 2026-10-26 — Shared mailbox for Leave and payslip notifications

**Request / business outcome**

Use `thedailyoperation@automations365.com` as the visible sender for both Leave
and payslip-ready notifications. The owner confirmed mailbox permissions were
already granted by the administrator.

**Files / changes**

- `src/lib/notification-email.ts`: one shared sender address.
- `src/features/leave/posting-service.ts` and
  `src/features/payroll/services/payslip-ready-notification-service.ts`: use the
  existing generated `SharedMailboxSendEmailV2` operation with `MailboxAddress`.
- Colocated service tests: verify the exact mailbox for initial sends and manual
  retries, retaining recipient, authorization, commit and uncertain-outcome checks.
- `README.md`: document sender location and Outlook connection permissions.
- Subjects, email bodies, employee Work Email recipients, notification timing,
  failure handling and retry rules remain unchanged. No schema, security role,
  generated file, payroll calculation or UI changes.

**Verification checklist and results**

- [x] Both notification types use the requested shared mailbox.
- [x] Leave Resend and payslip retries use the same sender.
- [x] All 22 targeted service tests pass, including failures and access guards.
- [x] Full suite: 395/395 tests passed using
  `npm.cmd test -- --maxWorkers=1 --testTimeout=15000` (bounded worker count and
  per-test allowance avoid the load-related timeouts observed earlier).
- [x] `npm.cmd run lint`: passed.
- [x] `npm.cmd run build`: passed with existing large-chunk warnings.
- [x] `git diff --check`: passed.

**Remaining**

- No live emails sent and no deployment performed. Verify the visible From
  address and mailbox permissions in the deployed Power Apps host; local mocks
  cannot verify Exchange permission propagation or actual delivery.
- Browser checks are not applicable to this transport-only change; UI and
  templates are unchanged, and their regression tests run in the full suite.
