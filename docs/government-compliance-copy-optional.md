# Optional compliance copy preview — December 3, 2026

Latest owner decision: Preview copy is optional. Selecting valid distinct source
and target months is enough to use Confirm copy; the user must not open the
source month or click Preview first.

## Verification checklist

- [x] Confirm is available immediately for valid distinct months. No reads or
  writes occur merely from opening the dialog.
- [x] Direct confirmation performs the required source/revision validation
  internally and copies without displaying a mandatory preview step.
- [x] Optional preview still shows counts, empty sources and server work limits.
  Known empty/unsupported sources cannot be copied; read failures remain retryable.
- [x] Pending copy blocks duplicate clicks and input changes. Uncertain writes
  retry the exact original source, target, revision and operation identity.
- [x] Known failed writes allow fresh source validation on retry. Changing months
  cannot reuse a stale source revision.
- [x] Preserve existing target rows, Pending copies, independent evidence, cleared
  payment/Ledger metadata, server validation, authorization and idempotency.
- [x] Relevant targeted/full tests, lint/build and browser checks pass.

Implement using existing preview/copy services and the existing backend revision
contract. This changes the user interaction; it does not remove server checks or
require a backend/schema/security change. No live copies are run as diagnostics.

Verification: all 694 tests across 64 files, source lint excluding generated
artifacts/work directories, TypeScript/production build and diff checks pass.
Desktop browser checks confirm directly without preview; mobile checks retain
optional preview. Six focused regressions cover direct confirmation, empty/
oversized sources, source-read errors, frozen uncertain retries, known stale
sources and changing months. Build retains existing large-chunk warnings.

This UI change is local and has not been published. Existing backend copy and
revision contracts are unchanged. No live copy or data/security change ran.
