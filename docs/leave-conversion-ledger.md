# Leave Conversion Ledger posting

Related owner update: [roster correction and Unlock](leave-conversion-unlock.md) supersedes the historical no-Unlock/inactive-zero-posting behavior below.

Latest owner update: [automatic paid VL deductions](leave-conversion-vl-deduction.md) supersedes earlier no-credit-change behavior. Unlock retains the deduction; re-payment applies only the difference.

Owner request, 2026-12-04: include paid leave conversions in Ledger using the
Payroll posting pattern. Deployed to The Daily Operation - Dev on 2026-12-04 after explicit owner confirmation.

## Phase 1 — Requirements and verification checklist

- [x] Mark as Paid freezes existing effective VL amounts and posts one Payroll
  Money out / Debit per recorded employee, including zero amounts.
- [x] Use the frozen amount, employee name and conversion year; preserve existing
  rate, balance-cap and inactive-employee rules. Never recalculate paid history.
- [x] Use the Manila payment-action date, with UTC posting/payment snapshot and
  initiating admin metadata. Ledger totals and company balance include the rows.
- [x] Payment confirmation explains category, balance impact and atomic commit;
  cancellation writes nothing, failures retain the unpaid UI and allow retry.
- [x] Leave and Ledger handlers execute together under the existing synchronous
  transaction. Synthetic nested-handler fault tests restore the unpaid header,
  original conversion values, Ledger rows and operation receipt.
- [x] Stable source keys, deterministic record IDs and the existing receipt ensure
  retries cannot duplicate expenses or overwrite later Ledger edits/deletions.
- [x] Server enforces Payroll Admin membership, organization auditing and actual
  Leave-command ancestry. Direct conversion posting is rejected. Existing native
  Leave/Ledger write guards and the conversion's paid lock remain in force.
- [x] Ledger displays the conversion source, supports existing edit/delete actions
  and zero-value edits, and keeps conversion sources out of manual Payroll review.
  Ledger changes never change the conversion's paid snapshot.
- [x] Refresh the Ledger query scope on successful payment; retain ordinary
  loading, empty, error, saving and locked states.
- [x] No schema, security-role, generated-source or calculation changes.
- [ ] Verify real Dataverse transaction rollback, simultaneous payment/retry,
  actor metadata and direct access as ordinary Admin and Employee after deployment.

## Phase 2 — Implementation

The existing Leave `conversionMarkPaid` handler calls Ledger `conversionPay`
through `IOrganizationService.Execute` after freezing all effective values. This
call must enlist in the outer transaction; Ledger fails closed without one.
There is no browser posting loop, background financial flow or nested
ExecuteTransaction request. A posting exception propagates to roll back payment.
This follows Microsoft's [transaction guidance](https://learn.microsoft.com/power-apps/developer/data-platform/scalable-customization-design/database-transactions).

Live MCP metadata was inspected on 2026-12-04 for `a365_ledgertransaction`,
`a365_leavecashconversion`, `a365_leaveconversionyear` and employee name fields.
Reuse the current Ledger fields:

| Field | Conversion use |
| --- | --- |
| `a365_sourcekey` | `LC/<year-header GUID in N format>/<employee GUID in N format>`; 68 characters within the verified 73-character capacity. Reuses existing unique-key enforcement. |
| `a365_sourceemployee` | Actual employee lookup. |
| `a365_sourceentry` | Durable conversion-detail GUID text, within the verified 36-character capacity. |
| `a365_category` | Existing Payroll category, resolved through Ledger's verified category mapping. |
| `a365_paidsnapshot`, `a365_postedon`, `a365_postedby` | Payment timestamp and initiating admin. |

Payroll-period/compliance lookups stay empty on conversion rows. Ledger resolves
the conversion header from the typed `LC/` source key and validates its employee
identity. Existing protected headers cannot be deleted through normal writes.
The operation receipt uses the conversion-header GUID, matching the existing
one-payment lifecycle. Same-source conflicts fail for review rather than silently
changing a previously recorded expense.

The atomic posting limit is 200 conversion-detail rows, consistent with Payroll's
current bound. Oversized or invalid sources fail the entire payment. Cancelled
details are excluded; recorded inactive-employee details retain the existing zero
payout snapshot and post zero, like zero-pay Payroll entries.

Leave Conversion has no existing Unlock/re-payment action. This change preserves
that lifecycle. Ledger edit/delete retains its existing confirmation/audit rules;
a retry of payment does not undo subsequent Ledger changes. No new correction,
unlock or historical migration policy is introduced.

## Phase 3 — Verification and release

- `npm.cmd test -- --maxWorkers=2 --testTimeout=15000`: 64 files, 695 tests passed.
  The initial concurrent targeted run hit the existing Excel test's five-second
  timeout; it passes in the full run with bounded workers.
- `npm.cmd run lint` and `npm.cmd run build`: passed; existing Vite large-chunk
  warnings remain.
- Both signed assemblies compile with warnings treated as errors. Ledger server
  tests: 288 assertions including actual nested Leave/Ledger handlers with
  simulated transaction rollback. Leave conversion tests: 77 core, 15 balance
  and 23 employee-load checks.
- Leave Conversion Playwright: 14 checks passed. Ledger Playwright passed at
  1280px and 390px, including conversion source text, complete Excel export,
  financial UI regressions and Employee denial before data requests. All browser
  checks used synthetic data and blocked external traffic.
- `git diff --check` and local documentation link/path checks passed.
  Live security/transaction checks above remain pending.

The owner explicitly approved the Dev deployment. Both existing assemblies and
the Code App are now deployed; no real payments, historical posting, schema or
role changes were made. The release followed this procedure:

1. Reconfirm the configured Dev environment and inspect the existing registered
   assembly identities/versions. Back up both registered DLLs and verify signing
   identity before replacing their contents.
2. Update the existing Ledger assembly to `1.0.0.6` first, then the existing Leave
   assembly to `1.0.3.18`. Keep current API/plugin registrations and write guards.
   The new Ledger command must be available before Leave calls it. No table,
   column, relationship, permission or data migration steps are required.
3. Publish the built Code App using the installed supported CLI. Verify the
   deployed hashes/versions and pull solution changes using the project workflow.
4. Run real Admin/Employee access and authorized financial smoke checks, including
   a failed posting, simultaneous calls and lost-response retry. Do not mark real
   conversions paid merely to test deployment.

Already-paid years return their existing locked result and are **not backfilled**.
Their header has no reliable original Paid On field. Historical posting requires
a separate reviewed source/payment date and duplicate-expense reconciliation;
neither today's date nor the conversion-record creation time is substituted.

Related references: [Ledger implementation](ledger-implementation.md),
[Ledger release](ledger-release.md), [Payroll enhancement history](../Payroll-Enhancements.md).


## Dev deployment outcome - 2026-12-04

The refreshed production build passed, and `pa app push --non-interactive --json`
reported success for the existing app. Registered Ledger `1.0.0.6` and Leave
`1.0.3.18` were downloaded and their SHA256 hashes match the tested local DLLs.
Both prior DLLs were backed up before either update; optimistic concurrency
protected the assembly replacements. See [deployment evidence](leave-conversion-ledger-deployment.json)
and the [deployed app](https://apps.powerapps.com/play/e/b58b083e-d27d-eabd-a143-2a49dcb9d89a/app/d4f0731a-e91a-40d4-ac0b-3f7e2400fa0f).

Live read-only checks passed: 14 active conversion guards and year-list reads,
38 Ledger runtime assertions, 52 active Ledger steps, category/aggregate/history
read contracts and Employee role privilege inspection. A validation-only direct
`conversionPay` request was rejected by the deployed ancestry guard; no payment
or Ledger rows committed. No eligible ordinary account could be verified, so
actual ordinary Admin/Employee sessions and hosted browser checks remain pending.
No financial smoke payment, rollback or concurrent payment was run on live data.

The native solution was exported and unpacked into the ignored workspace path
`scripts/ledger/.work/conversion-release/native-solution`; both exported DLL hashes
match deployed evidence. The complete native snapshot is retained without replacing
the existing root solution source with unrelated environment changes. No server
registration, table, role or business record was changed during the pull.

## Payment guard correction - 2026-12-04

The owner reported `Use the validated Ledger command for ledger writes and
payroll payment` when marking the 2026 conversion paid. The original nested
handler tests did not execute the actual Ledger write guard at each write.
The guard accepted only a Ledger API ancestor; the originating Leave API context
was insufficient when the nested API snapshot was absent. A regression test
reproduces the exact error with that context shape.

Ledger `1.0.0.7` recognizes the validated `conversionMarkPaid` Leave root only
inside a transaction and only for these exact writes: the singleton coordination
row, a newly created conversion row with matching header/employee source key and
deterministic ID, and that header's `conversionPay` receipt. It does not allow
Leave to update/delete Ledger entries, create manual/unrelated sources, write
another coordination record or receipt, or modify payroll. Direct client writes,
other Leave commands, malformed ancestry and mixed-source bulk requests remain
blocked. Ordinary Ledger behavior and authorization remain unchanged.

The nested integration harness now runs the actual write guard on both single
and paired bulk events. It tests successful capped posting, rollback and retries
with only the originating Leave context visible. The server suite passes 303
assertions; Leave core/balance/load checks pass 81/15/23.

Leave `1.0.3.19` also adds an admin-only `status: verifyLedger` mode to the existing
payment command for deployment verification. It calls the nested Ledger API
before reading or changing a conversion and always throws to prevent commit,
even if Ledger unexpectedly succeeds. Release probes use a fresh nonexistent
header GUID and expect Ledger's missing-record validation after coordination
passes. Normal app payment requests never send this mode. No payment is made by
the probe; ordinary Admin/Employee tests and real payment/concurrency checks
remain separate.


The correction is deployed to Dev: Ledger `1.0.0.7` and Leave `1.0.3.19`, with
both downloaded DLL hashes verified. No UI source changed, so the existing
published app uses the corrected server without a new client publish. All 695
app tests, lint and build pass; the existing large-chunk warnings remain.

A live rollback-only probe through the actual Leave API now passes guarded
Ledger coordination and reaches the expected missing-header validation. Before
and after comparisons confirm unchanged conversion versions/payment states and
Ledger revision/count/balance. The 2026 conversion remains unpaid. A direct
Ledger conversion-post request is still rejected. Fourteen conversion guards
remain active and live year-list reads pass. No real payment was retried; actual
payment execution and ordinary signed-in role checks remain unverified. See the
updated [deployment evidence](leave-conversion-ledger-deployment.json).
