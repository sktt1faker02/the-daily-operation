# Leave Conversion roster and Unlock - 2026-12-04

Latest owner update: [automatic paid VL deductions](leave-conversion-vl-deduction.md) supersedes earlier no-credit-change behavior. Unlock retains the deduction; re-payment applies only the difference.

Owner request: exclude employees absent from the selected conversion from Ledger
posting, and add Unlock to Leave Conversion. This supersedes the earlier
no-Unlock and inactive-zero-posting statements in
[initial integration history](leave-conversion-ledger.md).

## Findings and intended behavior

Live read-only comparison found six visible 2026 conversion employees and eight
linked Ledger entries. The two extra entries belong to inactive employees and
are both zero, so they do not change the recorded company balance. The conversion
grid filters out inactive employees before paging, while payment previously
posted all recorded conversion-detail rows, including hidden inactive zeros.

Posting now applies the grid's existing employment-status rule. Active employees
with zero conversion amounts remain included. No rate, day-limit or VL balance
calculation changes are required.

## Verification checklist

- [x] Initial posting excludes inactive hidden employees but includes active zero
  payouts. It uses the frozen conversion amounts, not current salary calculations.
- [x] Unlock requires Payroll Admin membership, reviewed year/version, employee
  coordination locks and a confirmed dialog. Stale and ordinary-employee requests
  are rejected. Native writes and unrelated Leave commands cannot bypass guards.
- [x] Unlock changes only the header's existing state/status. It preserves detail
  snapshots, leave-credit history and all Ledger amounts. Native auditing and the
  existing Ledger operation receipt record the action's actor/time.
- [x] Re-payment updates matching source rows, recreates deleted rows and removes
  stale/excluded source rows atomically. Optional receipt/reference fields remain.
- [x] Payment receipts are unique per action/header/reviewed source version, so
  Unlock does not reuse the first payment's receipt. Old completed payments and
  stale Unlock attempts cannot overwrite or reopen a later corrected payment.
- [x] The actual financial write guard runs in nested single/bulk regression
  tests, including failed re-payment rollback and matching-source restrictions.
- [x] UI cancellation, failed/pending Unlock, retained values, duplicate-submit
  prevention and Ledger invalidation pass targeted tests.
- [x] Desktop/mobile browser checks, lint and production build pass. All 698 app tests are covered: 696 passed in the full run, with two half-day Leave timeouts passing on isolated rerun.
- [x] Deploy and verify server hashes, guards and read-only APIs. Do not unlock or
  repay the real 2026 conversion as a deployment test.

## Correction workflow

The paid year shows **Unlock** alongside its paid state. Confirmation explains
that Ledger amounts remain until the next Mark as Paid. The unlocked grid allows
the existing input edits and employee loading; Ledger labels the source Reopened.
Pending saves do not resynchronize expenses. Mark as Paid explains replacement,
recreation and removal, then commits source locking and Ledger changes together.

The existing 2026 extra rows are corrected through that confirmed Unlock /
re-payment workflow. No direct deletion of live financial records or automatic
unlock/payment is performed by the implementation/deployment agent.

## Technical boundaries

Uses the existing `conversionUnlock` operation within the Leave API and nested
Ledger receipt/revision mechanism. No schema, generated-source or role change.
The existing state/status choices reopen to Active (0)/Active (1); Paid remains
Inactive (1)/Inactive (2). Payment and Unlock lock the same employee coordination
rows and check source versions before writes. The Ledger source key remains
`LC/<header N GUID>/<employee N GUID>`; operation receipts additionally incorporate
the reviewed source version. Readable actor/time and source snapshots are retained.

Files: Leave conversion handlers/guards, Ledger conversion synchronization and
guards, conversion service/hook/dialog, Ledger reopened/edit/delete descriptions,
server tests and conversion browser checks. Server release versions are Ledger
`1.0.0.8` and Leave `1.0.3.20`.

Live ordinary-role sessions, real financial failure/concurrency scenarios and
post-payment business verification remain separate from synthetic tests and
read-only deployment checks.


## Deployment verification

Ledger `1.0.0.8`, Leave `1.0.3.20` and the Code App are deployed to Dev. Both
registered DLL hashes match the tested local builds, and all 14 conversion guards
remain active. A validation-only Unlock request reaches its valid-year check.

A diagnostic call exercised the real paid-2026 reconciliation within the outer
Leave transaction, then deliberately threw to force rollback. It reached the
expected completion exception; before/after comparison confirms identical
conversion state/version, Ledger rows/versions, revision, totals and balance.
No Unlock, new payment or cleanup was committed. Six visible employees and eight
existing Ledger rows remain until the owner confirms Unlock and re-payment.

Verification: 30 targeted Unlock UI/service tests; 315 Ledger server assertions;
89 core, 15 balance, 23 load and 255 write-guard checks; 14 conversion browser
checks including Unlock/cancel; Ledger desktop/mobile and Excel checks; lint,
production build and documentation checks. The full app run passed 696/698 with
two unrelated half-day Leave timing failures; all three half-day cases passed
when rerun in isolation. The Ledger browser's first local navigation timed out
under parallel load and passed on retry. No unrelated code was changed for these.

See [deployment evidence](leave-conversion-ledger-deployment.json). The correction
workflow retains the existing VL/rate/cap rules and performs no automatic
leave-credit reversal on Unlock. Ordinary-role UAT and real concurrent financial
operations remain unverified.
