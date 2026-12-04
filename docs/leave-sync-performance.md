# Leave sync performance and load guard repair — December 3, 2026

Owner authorized the proposed performance improvements and repair of the
conversion-load error shown in the confirmation dialog.

## Acceptance checklist

- [x] A completed current-Manila-day admin job with unchanged employee inputs
  and policy is reused rather than requeued. Date/input/policy changes invalidate it.
- [x] Personal/worker accrual checks reuse a server-controlled employee checkpoint;
  financial locks, employee changes, policy changes and a new day invalidate it.
  Checkpoints hold technical fingerprints, not stored business balances.
- [x] Cached personal responses preserve identity checks and return actual scoped
  balances. First/stale checks preserve existing accrual and audit behavior.
- [x] Navigation reuses verified per-scope client results for one minute. Failed
  work remains retryable, queued work polls, and app employee edits invalidate reuse.
- [x] Share policy reads within a worker page; do not change entitlement rules,
  source allocations, payments, schema or roles.
- [x] Conversion loading permits the corresponding single/bulk pipeline messages
  for coordination, new detail creation and the existing header gate only.
  Existing detail updates/deletes and credit writes remain blocked.
- [x] Synthetic service/component/server/browser regressions and final full tests,
  lint/build and diff checks pass; record actual deployment and performance evidence.

Server freshness is intentionally conservative: at most once per Manila day for
unchanged inputs, with eligibility/policy fingerprints rechecked on server entry.
The one-minute browser reuse is scoped to each employee/admin query and is
invalidated by application employee changes. Other-session changes are detected
on the next server check; financial operations retain authoritative server checks.
No background scheduler or accrual/business policy change is introduced.

## Verification and live result

All 688 app tests across 63 files, 533 synthetic server checks, five automatic
Leave browser scenarios, source lint (generated artifacts/work directories
excluded), TypeScript/production build and diff checks pass. Build retains the
existing large-chunk warnings. Synthetic conversion writes now exercise both
single and paired bulk guard events, including rejection of existing detail
updates and credit creation under the load command.

Signed Leave backend `1.0.3.17` is deployed to the confirmed Dev environment.
The downloaded DLL matches SHA256
`07F07B198F7AE1FA3EEF766C35C6B3AACA9F6F1E90693BD754007BC80F0B7C10`;
the prior `1.0.3.16` DLL is backed up under
`scripts/leave-schema/.work/sync-performance-release/`. No registration, schema
or role changes were made. See [deployment evidence](leave-sync-performance-deployment.json).

The live accrual job completed for eight employees. An unchanged admin repeat
returned completed in 480 ms with the same job attempt token. The signed-in
owner's repeated personal check returned in 312 ms, with the same balances and
checkpoint token. These single observed API timings do not guarantee page-load
latency or the duration of a genuinely necessary background update.

The screenshot's 2026 year had six rows and one missing Active employee. The
owner-authorized retry succeeded, adding that employee; all six prior response
rows were unchanged and the year remained unpaid. Repeating the original request
added zero. No payment or historical leave reclassification was performed.

Client navigation reuse changes are local and have not been published to the
hosted app. Ordinary Employee-role live isolation, multi-session stress and
forced live rollback remain unverified. Existing server authorization, complete
history checks when processing is due, locks and transactional writes are retained.
