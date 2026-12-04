# Refresh preview eligibility fix — December 3, 2026

## Findings and scope

Read-only Dev `refreshPreview` succeeds for six active employees, but the client
rejects the response because it requires every SL balance to equal 5 minus paid
SL used. Two active employees have the approved probationary entitlement of 0.
The server already applies the correct employment eligibility. The client must
accept both approved SL entitlements while retaining response validation.

The owner's 2026 preview independently agrees with the recorded ledger:
earned VL 10, paid VL used 1, paid conversions 0, remaining VL 9; SL entitlement
5, paid SL used 3.5, remaining SL 1.5. Paid VL consists of November 3 (0.5 day)
and the paid portion of November 10 (0.5 day). October 26–28 VL entries and the
other half of November 10 are saved as unpaid, so they do not consume credits.
Deleted/cancelled records are not reintroduced. No historical allocation or
stored balance correction is warranted by these reads.

## Verification checklist

- [x] Mixed regular/probationary previews pass the generated-service boundary.
- [x] Zero-SL employees with previously paid usage remain visible as negative
  and cannot be applied, rather than becoming an invalid-response error.
- [x] Unsupported SL entitlement, inconsistent VL, duplicate employees and
  negative results presented as applicable still fail validation.
- [x] Refresh confirmation/retry retains the reviewed version and operation ID;
  preview/cancel do not write financial records or send email.
- [x] Targeted/full tests, source lint, build, relevant browser checks and diff
  checks pass; record live verification limits.

This is a local client validation fix. No backend, schema, role, accrual rule,
source allocation or financial record changes are required. Do not invoke the
bulk refresh as a diagnostic: its reviewed impact must be confirmed by the owner
through the existing dialog.

Verification: 53 targeted checks, all 683 tests across 64 files, seven synthetic
Playwright/Edge scenarios (mixed eligibility, confirmation/cancel, success,
preview failure, uncertain retry, empty, mobile and employee denial), source
lint excluding generated artifacts/work directories, TypeScript/production build
and diff checks pass. Build retains existing large-chunk warnings. Browser checks
block external traffic and never apply a live refresh.

Limits: the live read-only preview was inspected; the user must review and confirm
the financial refresh through the app. No live bulk refresh, role-isolation test,
backend deployment or hosted client publication was performed in this follow-up.
