# Leave data loading investigation — 2026-12-03

Scope: restore access to existing Leave Management and personal Leave History
records when automatic credit synchronization cannot complete. Preserve the
confirmed credit rules, identity scoping, historical data and server authorization.

## December 3 follow-up: syncing loader

Owner requested that ordinary accrual synchronization look like loading rather
than an error. Verification checklist:

- [x] Initial/pending updates use a spinner, polite busy status and clear syncing text.
- [x] Zero processed records are omitted; positive progress remains visible.
- [x] Normal queued work polls automatically without an immediate retry button.
- [x] One minute without progress offers retry in the loading panel; progress
  changes restart that timer and completed work removes the panel.
- [x] Actual failures retain a separate alert/retry state; saved history stays readable.
- [x] Balances and credit changes remain gated until verified completion.
- [x] Final full tests, lint/build and desktop/mobile verification pass.

Loader verification: 681 tests across 64 files, five desktop/mobile browser
scenarios, source lint (generated artifacts/work directories excluded), production
build and diff checks pass. Build retains existing large-chunk warnings. The
loader UI is local and has not been published to the hosted app.

The loader uses an existing Lucide spinner, responsive layout and reduced-motion
support. This UI follow-up changes no accrual rules or backend behavior.

## Evidence

Read-only Dev inspection (`https://org9a7651f0.crm5.dynamics.com`) found Leave
assembly `1.0.3.13`, last modified November 9, and no automatic-credit job at the
dedicated job identity. The December 1 release log explicitly records that the
new automatic commands/worker registrations have not been deployed. Both pages
currently gate the entire workspace on those new commands, so an update failure
prevents existing record queries from mounting. No live credit commands were
executed to diagnose this; trace queries returned no Leave traces.

## Verification checklist

- [x] Admin: existing records, filters and details load despite a failed update.
- [x] Personal: existing records use only authenticated employee-scoped reads.
- [x] Pending, queued and failed updates never expose balances as confirmed.
- [x] Add, refresh and delete credit-changing controls stay blocked until success.
- [x] Retry preserves record access and unlocks verified balances after completion.
- [x] Errors remain useful without exposing private platform details.
- [x] Targeted/full tests, source lint, build and desktop/mobile browser checks pass.

The local recovery uses the existing read services, a scoped readiness context,
and independently gated balance queries and admin controls. Other independent
Leave screens retain their existing validation. No schema, role, backend,
calculation, stored record or deployment changes are included.

Verification: 40 focused tests; full Vitest 680 tests across 64 files; five
synthetic Playwright/Edge desktop/mobile scenarios; source lint excluding
`artifacts/**` and `**/.work/**`; TypeScript/production build; `git diff --check`.
All pass. Build retains the existing large-chunk warnings. Browser checks block
external traffic and do not establish live role isolation or backend completion.

## Original recovery scope

This restores saved history locally; it does not make the undeployed automatic
credit backend available. Automatic credits still require a separately reviewed
Leave plugin/worker release and matching app deployment to the confirmed target.
Do not run resets or migrations to work around the mismatch. Real-account
isolation and live worker completion/retry remain unverified.

The matching automatic-credit backend was subsequently deployed with owner
authorization. See [deployment and live verification](leave-automatic-credit-release.md).
The December 3 job completed for all eight employee records; personal update
and scoped reads passed for the signed-in owner.
