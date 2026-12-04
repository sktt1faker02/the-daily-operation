# New-environment deployment audit

2026-12-04. Read-only review of the current application, backend sources, Dev
solution 1.14, active Leave policy and a fresh managed export. No target
environment was supplied or imported into; no business records, settings,
connections, roles or registrations were changed.

**Result:** the solution is packaged for promotion, but a solution import alone
does not complete the target's configuration. The findings below must be handled
before calling the target ready.

**2026-12-04 follow-up:** the owner approved a 2027-only exception while Eid
declarations are pending. Leave 1.0.3.23 and the updated app are now in Dev; its
active policy has `allowRequests: true` for incomplete 2027. The target must
receive the same policy flag after pipeline promotion. See the
[calendar release/configuration instructions](leave-holiday-calendar.md).
The export inventory below records the earlier audit snapshot, before this fix.

## Confirmed prerequisites and risks

| Area | Current dependency / possible failure | Required target action |
|---|---|---|
| Outlook | `power.config.json` and exported app metadata contain the current Outlook binding key `f5d148b2-d287-436f-bbaf-3e710a934152`. No separate solution Connection Reference component or environment-variable definition was found. Email authorization cannot be assumed to transfer. | Authorize/rebind Outlook in the target. For automated promotion, use a solution Connection Reference supported by the installed platform tooling and supply its target connection. Verify Leave and payslip sending/retry. Do not hand-edit generated sources. |
| Shared sender | `src/lib/notification-email.ts` fixes the sender to `thedailyoperation@automations365.com`. | Confirm that the mailbox exists and the connecting identity has the required shared-mailbox send permission. This is especially relevant for another tenant. A new environment in the same tenant still needs valid connection authorization. |
| Leave configuration data | The server looks up `a365_leavepolicy` by `a365_name = active` and requires JSON version `2026-10-22.1`. The solution contains its schema, not its row. Missing/unsupported policy blocks posting and credit processing. | Migrate or explicitly configure the approved active policy in the target, preserving the server-supported version. |
| Calendar coverage | The live active policy declares 2026 complete and **2027 incomplete**. `Rules.Days` rejects dates in an incomplete year. | Complete and approve the calendar for the deployment/use year. Moving the same policy to another environment does not resolve missing coverage. This is a date dependency, rather than a Dev connection. |
| Payroll configuration data | Calculations read SSS, PhilHealth, HDMF and tax-bracket rows from Dataverse. Rows and effective dates are not included just because their tables are in a solution. | Migrate the approved applicable configuration and verify effective dates. Do not treat the historical 2025 seed script as automatic approval of rates for a new go-live date. |
| Organization auditing | `LedgerCommand.Execute` rejects financial writes when organization auditing is off. This also affects payment operations routed through Ledger. | Enable/verify organization auditing in the target and verify relevant table/column auditing under the approved policy. Do not invent or change retention periods as part of import. |
| Users and security | Authorization checks the exact `A365 - Payroll Admin` role name. The two role definitions are packaged; user/team assignments, employee-to-systemuser links, ownership and app sharing are environment-specific. | Assign the shipped roles, link employees to target systemusers, verify ownership and share the app. Do not copy Dev systemuser GUIDs into another environment. Test own-record isolation with ordinary accounts. |
| Server registrations | Leave, conversions, payments and deletion depend on Custom APIs, synchronous write guards, asynchronous workers and registered images. Publishing frontend files alone cannot supply them. | Import the complete managed solution. Verify API bindings, enabled step states, filters, stage/mode and images after import; exercise automatic-credit processing. |
| Deployment tooling | `power.config.json`, `package.json`'s export command and release PowerShell scripts target Dev. Several scripts also reference this machine's CLI/SDK paths and previous release versions. | Use a target-specific release configuration and explicit target authentication. Do not reuse Dev patch/registration scripts unchanged; their checks may reject the target, and their explicit Dev URL can still direct operations to Dev. Prefer solution promotion for the new target. |
| Environment readiness | Code Apps enablement, user licensing, connector policies and app access are target settings. | Enable Code Apps, confirm appropriate licenses/access and permitted connector use. Check target CSP/document preview behavior if policies differ. |
| Documentation / old artifact | `docs/deployment.md` still contains historical claims of 10 tables, no Outlook connection and an absent Code App. `solutions/A365_DailyOperations.zip` predates the recent modules and fixes. | Use the current audit and a fresh release export. Do not use the old archive or assume the historical no-remapping instructions are current. |

## Items that already support environment changes

- Dataverse services use the platform client; exported database metadata uses
  `default.cds` with an **Environmental** reference. No Dev org URL was found in
  the application Dataverse runtime seam. Verify actual binding after import.
- Payslip email links use `getContext()` app/environment identity through
  `payslipAppUrl`; they do not read the checked-in Dev IDs. The current production
  JavaScript bundle scan found none of the Dev org/environment/app/connection ID
  substrings checked.
- The generated Outlook schema cache includes Dev runtime URLs. The generated
  service executes through the platform client rather than directly fetching
  those URLs. Treat this as generated binding metadata to verify through
  supported tooling in the target, not a reason to hand-edit generated files.
- Ledger category values are read from the target's published Choice metadata.
  Its company coordination row initializes on first authorized mutation; no Dev
  coordination row needs to be migrated. All nine expected English labels must
  remain present.
- The fixed Ledger company, Leave job and mutex GUIDs are intentional local
  singleton identities. The implementation initializes those records when
  needed; they are not references to a Dev organization or user.
- Business source links and operation identities derive from the actual target
  records. If historical business data is migrated, its relationships still need
  a consistent migration plan; that is separate from solution promotion.
- No SharePoint connector/site/library dependency is configured in this app.
  Government Compliance currently uses Dataverse Notes/annotations for file
  storage. Migrating existing records/attachments requires a separate data plan.

## Export verification

Fresh managed archive:
`solutions/A365_DailyOperations_portability_audit_managed.zip` (local, ignored by Git).

SHA256: `70BB2B2AA6177EDA02928ADB0548594CB51BB831AC33E3ACC7DC8866B672B385`.

Both live solution membership and the exported package were inspected:

- Code App included, with the latest published package timestamp
  `2026-12-04T11:04:24Z`.
- 25 tables, 5 global Choices and 2 security roles.
- 3 assemblies: Leave **1.0.3.22**, Ledger **1.0.0.8**, Payroll Deletion **1.0.1.0**.
- 5 Custom APIs: LeaveCommand, LedgerCommand and the three validated deletion
  operations.
- 97 message-processing steps and 3 exported step images.
- The regularization Update step includes its `EmploymentBefore` image,
  synchronous PostOperation configuration and employment-type filter.
- No explicit missing dependencies in the solution manifest. This does **not**
  validate target connection consent, configuration rows or environment settings.
- No separate solution Connection Reference components or environment-variable
  definitions were listed. The Code App itself does include Outlook connector
  binding metadata; these are distinct observations.

## Target acceptance checklist

- [ ] Enable Code Apps; verify target identity and user access/licensing.
- [ ] Import a fresh managed solution and confirm all APIs, steps, images and
  alternate keys are active/ready.
- [ ] Authorize Outlook and verify shared-mailbox permissions.
- [ ] Load approved statutory configuration and the active Leave policy; verify
  calendar coverage for intended dates.
- [ ] Verify organization/table auditing without changing retention policy.
- [ ] Assign roles, link employees to target systemusers and confirm ownership.
- [ ] Verify a normal employee cannot access another employee's data.
- [ ] Verify admin save/regularization, automatic credit worker and Leave flows
  using approved test records.
- [ ] Verify payroll/conversion/compliance payment-to-Ledger integration,
  correction behavior and VL deductions with explicitly authorized test actions.
- [ ] Verify notification links open the target app and emails use the intended
  sender. Test document preview/download and export under target policies.

## References

- [Microsoft Code Apps ALM](https://learn.microsoft.com/en-us/power-apps/developer/code-apps/how-to/alm)
- [Microsoft connection reference configuration](https://learn.microsoft.com/en-us/power-apps/developer/code-apps/how-to/connect-to-data#add-a-connection-to-a-code-app)
- [Microsoft target environment prerequisites](https://learn.microsoft.com/en-us/power-apps/developer/code-apps/overview#prerequisites)
- [Microsoft configuration-data migration](https://learn.microsoft.com/en-us/power-platform/admin/manage-configuration-data)

This audit changes documentation only. Runtime tests/build were not repeated;
validation consisted of source/configuration inspection, live read queries,
fresh managed export/package inspection, documentation path checks and
`git diff --check`. Import and ordinary-account tests in a new environment remain
unverified until a target is available.
