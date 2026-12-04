# Employee regularization save failure

Owner request, 2026-12-04: fix the employee save rejected with
`Regularization can only be recorded by the employee employment-type transition`.
Also replace the raw Dataverse exception shown in the toast with readable guidance.

## Verification checklist

- [x] Reproduce the reported exception with the prior assembly and a genuine
  transition snapshot lacking `PrimaryEntityId`.
- [x] Accept the matching Update Target identity when the snapshot ID is empty;
  reject a populated ID that identifies another employee.
- [x] Support intermediate snapshots only for the same regularization command
  and employee. Reject unrelated wrappers and mismatched requests.
- [x] Require a synchronous transactional PostOperation employee Update,
  matching Target and before-image, and Probationary-to-Regular values.
- [x] Keep direct client requests, including Payroll Admin requests, blocked.
- [x] Repeated accepted requests produce one regularization marker.
- [x] Keep existing accrual, historical usage and Refresh behavior covered by
  the server suite; no formula, schema, role or generated-source changes.
- [x] Show reviewed error text; unknown save failures advise checking persisted
  state before retrying, and unknown create failures warn against duplicates.
- [x] Browser checks: failed saves retain edits and the dialog; pending requests
  disable submission; raw traces remain hidden; a successful retry closes the
  dialog. Desktop regularization, generic error and mobile scenarios pass.
- [x] Full app tests: 709/709 passed; lint and build passed (existing bundle-size
  warning). `git diff --check` passed.
- [x] Server checks: 54 automatic-credit, 23 employee-sync, 22 sick-eligibility,
  59 annual-allocation, 161 partial-paid, 13 calendar-correction and 255
  write-guard assertions passed.
- [x] Leave assembly 1.0.3.22 deployed to Dev; downloaded DLL SHA256 matched the
  tested local assembly. Existing transition step and before-image verified.
- [x] Code App publication to Dev succeeded.
- [ ] Live regularization under the owner's ordinary Payroll Admin account.
  No real employee or leave-credit records are changed for verification.

## Diagnosis and boundary

The old handler assumed that its immediate parent was the employee Update and
that the parent snapshot always included `PrimaryEntityId`. The regression tests
reproduce the exact rejection against assembly 1.0.3.21. The fix validates the
Target and before-image identities and skips only matching API wrapper contexts.
Assembly 1.0.3.22 passes both supported shapes and negative authorization cases.

Microsoft documents that parent execution contexts can contain nested pipeline
operations and cautions against assuming a fixed execution order:
[execution context reference](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/understand-the-data-context).

The existing Dev step and before-image were read and verified before deployment.
No persisted plugin traces were returned by the connected query, so the precise
parent-context shape from the owner's failed request could not be inspected.
The owner must retry the intended employee save to verify that live request.

Deployment updates the existing signed Leave assembly only, retaining its
identity and all registrations. The script backs up the old DLL, checks the
expected version/ETag and verifies the deployed version and SHA256. It does not
pay/unlock conversions, create sample employees, migrate history or change roles.
