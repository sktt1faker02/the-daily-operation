# Load active employees — December 3, 2026

Owner requested moving the manual employee-loading action to Leave Conversion,
labelled **Load active employees**, and removing both **Sync leave credits** and
the recorded-movement explanation from Leave Management/balance cards.

## Acceptance checklist

- [x] No Sync leave credits button or movement-count explanation on balance cards.
  Keep balance read/retry controls and automatic accrual updates.
- [x] Load active employees is available inside a saved unpaid conversion year;
  confirmation describes adding missing currently Active employees only.
- [x] Preserve existing rows, manual limits, saved rates, paid snapshots and credits.
  Missing rows use the existing new-conversion defaults and salary/rate validation.
- [x] Server admin authorization, active-status recheck, complete roster paging,
  ordered employee locks and header concurrency prevent duplicate/partial loads.
  Repeat or uncertain retries do not overwrite later edits or duplicate rows.
- [x] Block loading for paid/unknown payment state, unsaved edits, active editing,
  saving or payment/loading in progress; retain useful errors and retry behavior.
- [x] Refresh only affected conversion year rows/list after success.
- [x] Relevant service/UI/server/browser tests and full tests, lint/build and diff
  checks pass. Document backend release dependencies and live verification limits.

Use the existing Leave API, conversion tables and server transaction. Add the
`conversionLoadActive` operation; do not create schema/roles or run a live load
as a diagnostic. Limit one transaction to 250 missing rows; larger rosters fail
with an explicit message before any conversion writes. This is a technical
execution bound, not a change to leave or conversion eligibility.

This task changes the manual UI entry point. Automatic accrual and existing
employee create/update integrations remain as implemented. No accrual formulas,
payment, conversion limit or historical correction rules are changed.

## Verification and release

All 685 app tests across 63 files, 523 synthetic server checks, 14 conversion
browser checks and three balance-card removal scenarios pass. Source lint
excludes generated artifacts/work directories; TypeScript/production build and
diff checks pass. Build retains existing large-chunk warnings. The load tests
cover paged active selection, preserved limits, repeat/stale retry, paid/admin
rejection, invalid salaries, header conflicts, legacy annual records and the
250-addition execution bound. Browser checks use synthetic data and block
external traffic.

Leave backend `1.0.3.16` is deployed to the previously confirmed Dev environment,
using the existing assembly and unchanged registrations/schema/roles. Downloaded
DLL SHA256 matches `DF78C60C5ACF2EFD7D1DF95EC8BC53F139F1357FC4CFBFEEBED54EF8DED665E8`.
The prior `1.0.3.15` DLL is backed up under
`scripts/leave-schema/.work/conversion-load-release/`. See
[deployment evidence](leave-conversion-load-deployment.json). A validation-only
invalid-year probe reaches the new command's year check before any locking or
financial writes; existing conversion-year reads also succeed.

The matching UI is implemented locally and has not been published to the hosted
app. No real conversion year was loaded or paid. Live transaction rollback,
concurrent sessions and ordinary Employee-role access remain unverified. Real
loading stays behind the selected year's confirmation dialog.

December 3 follow-up: a live paired-pipeline guard failure was repaired in
`1.0.3.17`. The confirmed 2026 load added one missing Active employee, preserved
its six existing rows and added zero on retry. See
[sync/guard repair and live verification](leave-sync-performance.md).
