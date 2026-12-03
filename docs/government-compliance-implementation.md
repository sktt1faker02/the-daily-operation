# Government Compliance implementation and verification

## Status and scope

2026-12-01: application and server implementation is present. The two custom tables,
Ledger lookup, copy key, native Notes relationship, synchronous guards and reviewed
Payroll Admin grants have been provisioned in Dev. **The Code App has not been
deployed, and real payment/document acceptance checks remain pending.** The earlier documentation-only wording in
[PLANS.md](../PLANS.md) describes preparation of that plan. The new request
authorizes implementation work, subject to its explicit schema/security review
and unresolved business decisions.

Use **Government Compliance** as the module name, following the confirmed plan.
The request calls it Government Contribution; its scope includes BIR taxes as
well as SSS, PHIC and HDMF obligations. No statutory calculation is requested.

Read [AGENTS.md](../AGENTS.md), [DESIGN.md](../DESIGN.md), the full plan,
[financial guidance](payroll-agent-guidance.md), [task phases](payroll-task-phases.md),
and the relevant local Code Apps/Dataverse/SharePoint skills. No root SKILLS.md or
DESIGNS.md was found: skill entries are under `.agents/skills/`, and the design
file is `DESIGN.md`. That file currently contains historical Payroll status
requirements, so use the existing module components for UI conventions and the
current Government Compliance plan for business requirements.

Implementation history: [Government-Compliance-Enhancements.md](../Government-Compliance-Enhancements.md).

## Initial read-only discovery

These findings are from this session, not a claim that the proposed schema exists:

| Area | Finding |
| --- | --- |
| Active PAC organization | `The Daily Operation - Dev`, `https://org9a7651f0.crm5.dynamics.com/`; environment `b58b083e-d27d-eabd-a143-2a49dcb9d89a`. Confirmed by `pac org who`; the owner subsequently approved changes here. |
| Code App | `power.config.json` targets the same environment; app ID `d4f0731a-e91a-40d4-ac0b-3f7e2400fa0f`. |
| Compliance discovery | Dataverse MCP search for `compliance` returned no matching business table/API. Verify exact proposed logical names with full metadata before creation; a keyword search alone is insufficient proof of absence. |
| Existing Ledger | MCP described `a365_ledgertransaction`, entity set `a365_ledgertransactions`. No compliance source lookup was returned. Existing payroll period/employee lookups, entry text and source key remain. |
| Ledger categories | Live metadata: Government Contributions `749910002`; Taxes `749910003`. Existing nine categories remain unchanged. Resolve through verified metadata on the server. |
| Ledger numeric contract | Live `a365_amount` metadata confirms decimal precision 2, minimum -1,000,000,000 and maximum 1,000,000,000. Column RequiredLevel is None, but current C# `Rules.Amount` and client `minorUnits` require a numeric value. Signed/zero editing is currently supported only through the linked payroll Debit path. Blank is rejected by the command. |
| Connections | `npx.cmd --no-install pa connection list` returned two connections: Dataverse and Office 365 Outlook. No SharePoint connection was listed. App configuration likewise has no SharePoint binding. |
| Solution/publisher | Live metadata confirms unmanaged `A365_DailyOperations`, ID `498e4ec8-94c6-4e16-82e8-33bb19e8e11d`, publisher prefix `a365`, option prefix `74991`. This verification is not authorization for changes. |
| Source uniqueness | Live `a365_LedgerSourceKey` indexes `a365_sourcekey`; EntityKeyIndexStatus is Active. |

No environment changes were made during that initial discovery phase. The approved
provisioning described below followed it. PAC required access to local settings outside the workspace;
the retried read-only organization check succeeded.
The Dataverse CLI likewise required normal cache access outside the workspace;
its escalated read-only metadata retry succeeded. See
[discovery evidence](government-compliance-discovery.json).

## Approved changes and storage amendment

The complete field inventory remains in [PLANS.md](../PLANS.md#complete-proposed-dataverse-schema).
The owner approved this change scope, then explicitly replaced SharePoint storage
with Dataverse attachments. Actual names are recorded in
[live schema evidence](government-compliance-schema-verification.json); generated
bindings were created with `pa app add data-source`.

1. Create organization-owned `a365_governmentcompliance` with native audit and
   row-version support. Add `a365_name`, `a365_year`, `a365_month`,
   `a365_governmentagency`, owner-configured `a365_paymenttype`, `a365_duedate`,
   nullable decimal `a365_amountdue`, `a365_compliancestatus`,
   `a365_paymentdate`, `a365_paidby`, `a365_paidon`, `a365_unlockedby`,
   `a365_unlockedon`, `a365_copiedfrom`, and `a365_copyoperationid`.
2. Create organization-owned `a365_complianceevidence` with audit, concurrency and
   Notes enabled. Fields are `a365_name`, `a365_complianceitem`,
   `a365_evidencecategory`, `a365_referencetype`, `a365_url` and
   `a365_fileevidence` (self-lookup to original immutable file evidence). Existing
   `annotation` stores `documentbody`, `filename`, `mimetype` and native file-size
   metadata. No SharePoint fields or duplicate custom binary/metadata columns.
3. Add `a365_sourcecompliance` lookup to existing `a365_ledgertransaction`.
   All new relationships use Restrict deletion with no cascading financial/file
   deletion. Reuse the existing source-key uniqueness for `GC/<item GUID>`;
   retain existing payroll source keys unchanged. Verify its active index first.
4. Add an alternate key on compliance `(a365_copyoperationid, a365_copiedfrom)`
   after verifying platform support. Native writes cannot supply/alter provenance;
   only the copy command can. No third business table is proposed.
5. Add the four agency labels, exactly two status labels, three evidence categories
   and two reference kinds specified by the plan. Numeric choice values must be
   returned by provisioning, recorded, then consumed through generated metadata.
   The owner supplies Payment Type labels; no sample form codes are seeded.
6. Extend the existing Ledger synchronous command boundary for atomic compliance
   payment and operation receipts. Add compliance save/unlock/copy/evidence
   operations behind a verified server boundary; final API names must be recorded
   after reviewing registration. No nested ExecuteTransaction or financial flow.
7. Register native create/update/delete/upsert and supported bulk guards on both
   new tables. Paid rows and their evidence cannot change through ordinary writes.
   Block forged lifecycle metadata, payment date, provenance and Ledger identities.
   Native pending backend entry must run equivalent validation. Source status and
   evidence guards must take compatible parent locks to prevent edit/payment races.
8. Applied Payroll Admin grants: compliance and evidence each receive
   Create/Read/Write/Append/AppendTo at Organization scope; existing Notes receives
   Create/Read/Append at User scope. No new Delete/Assign or Notes Write privileges.
   Reference removal deactivates a pending item's evidence row. Existing Ledger,
   user lookup and receipt privileges were sufficient. All 13 additive grants were
   verified after guards were installed; existing privileges were preserved. No
   Employee grants, assignments or elevation. Receipts remain server-controlled.
9. Store attachments using Notes on Compliance Evidence. Native Create/Update/Delete
   guards can enforce the domain rules; live file-column upload/delete message
   filters explicitly disallow custom processing steps, so a file column was not
   used. Saved attachment content/parent/ownership is immutable, even after Unlock.
   Replacement adds a new evidence row. Copies reference the original evidence
   through the Restrict self-lookup; removal does not delete shared content. The
   app first saves an evidence row, then uses the existing secured command API's
   `complianceUpload` operation to create its deterministic Notes record as the
   caller. This avoids native SDK CRUD's rejected `$batch` transport. Upload has
   its own stable operation ID; receipts retain a fingerprint, not file bytes.
   An uncertain upload checks its receipt; the server also checks existing
   bytes/filename before attempting creation. Failed uploads retain the file and
   reference. An incomplete original reference has a Retry upload control after
   reopening the dialog; it uploads to that same reference without creating another.
10. Generate table/API/connector bindings through the installed CLI. Never hand-edit
    generated sources or write solution XML. Export/unpack authorized metadata into
    the repository after provisioning. App/server deployment needs its own confirmed
    environment and reviewed release scope.

The reviewed target/scope is approved. Provisioning and grants are complete; the
SharePoint dependency was removed by the owner's storage decision. Standard Notes
provides native metadata limits; `a365_url` uses the supported 1,048,576-character
Memo capacity, with HTTP/HTTPS validation. The environment's existing 5,242,880-byte
encoded attachment limit and blocked extensions are read and preserved. This means
approximately 3.75 MiB of raw file data at the current setting. Do not advertise an
unverified larger limit or change organization settings implicitly.

## Ledger integration review

- `plugins/A365.Ledger.Plugins/LedgerCommand.cs`: `Save` currently identifies a
  generated row solely by `a365_sourceperiod`; `Row` derives source details and
  reopened state from Payroll. Add an explicit mutually exclusive compliance source
  branch, including signed Debit validation, source projection and reopened state.
- Review `PreviewData`, `Link`, manual-history filters and source guards: a row
  without a payroll period must not become an unlinked manual candidate merely
  because its source is compliance. Payroll history/linking must exclude it.
- `ProtectLedgerWrites` trusts transactional `a365_LedgerCommand` ancestry. Extend
  within that boundary or explicitly validate another registered boundary; do not
  bypass the guard with a client flag or broadly trusted service account.
- Reuse company coordination lock, source row concurrency checks, category
  resolution, revision and durable receipt strategy. Fingerprints must include the
  reviewed compliance ID/version/payment date/inputs. A receipt replay returns its
  previous result without applying financial writes again.
- `src/features/accounting/ledger/types.ts`, `rules.ts`, and `src/pages/ledger.tsx`
  need compliance source details, reopened wording, signed-source editing and
  deletion/recreation impact text. Exports/totals must retain exact entered amounts.
- `src/features/payroll/services/payroll-period-service.ts#copyFromPreviousCutoff`
  is a UX reference only: it selects another cutoff and may update existing entries
  before recalculation. Compliance copies create new identities, keep source dates
  and amounts, reset payment metadata and never overwrite existing target items.
- Routing is in `src/router.tsx`; actual navigation is in `src/pages/_layout.tsx`.
  Add `/government-compliance` and a dedicated section with explicit Payroll Admin
  access, following the fail-closed pattern of `LedgerOnly`. Server role membership
  must also cover team roles; UI routing alone cannot enforce data access.

## Transaction and copy design

Payment commits source Paid metadata, one source-linked Debit, revision and receipt
in the same synchronous Dataverse transaction. Unlock retains payment history and
the existing Ledger row. Pending edits do not synchronize Ledger. Re-payment
updates/recreates the unique row and explains replacement of manual Ledger edits.

Proposed copy design: a bounded atomic server operation reading a stable source
set, with a stable operation GUID and source/target month fingerprint. Lock source
parents in deterministic ID order; evidence mutations must use the same parent
locking contract. Create new target parents/evidence, with deterministic evidence
IDs derived from operation/source evidence identity. Store the result in the
existing operation receipt infrastructure. A retry checks its receipt first and
never overwrites later target edits. Do not silently paginate a browser write loop.
The operation+source alternate key provides a second uniqueness boundary. Choose
and document a measured work ceiling counting both parents and evidence before
release. Above that ceiling, fail before writing; supporting larger copies needs a
separately reviewed durable recovery design, potentially additional technical
persistence. No claim that arbitrary-sized copies are supported.

## Confirmed decisions and remaining setup

- The owner confirmed changes target Dev above, existing solution `A365_DailyOperations`
  and publisher `a365`, and approved the schema/server/role scope. No Production
  deployment, history import or unrelated Leave work is inferred.
- **Blank amount on Mark Paid: resolved by the owner, 2026-12-01.** Pending items
  accept blank; Mark Paid requires an entered amount, including zero or a signed
  value. This supersedes the unresolved case in the original plan. Preserve null
  on pending saves and never coerce blank to zero. Implement numeric validation
  matching the live Ledger decimal(2), +/-1,000,000,000 contract without rounding.
  Client and server must enforce the payment requirement; no global relaxation
  of manual Ledger validation is authorized.
- The owner chose Dataverse attachments; no SharePoint setup is needed. Admin-only
  server reads resolve the original attachment only after checking the requested
  parent/evidence association. Other admins can read authorized module files
  through that command without receiving organization-wide access to unrelated Notes.
- After the Payment Type column exists, the owner opens the target solution in
  Power Apps, edits Government Compliance > Columns > Payment Type, supplies actual
  choices and publishes. **The owner explicitly deferred this until later.** Do
  not seed test choices or business records to bypass the setup state. Refresh the data source using supported CLI tooling and
  record returned labels/values. Empty choices must show setup guidance in the app.
- Backend entry documentation must include actual returned field/choice names,
  pending item/evidence examples and the supported payment/unlock command. Do not
  allow a native Paid update to bypass posting; do not automatically post history.

## Acceptance checks prepared before application editing

The table defines the verification scope prepared before application editing.
Current outcomes and live limits are recorded in the delivery history; automated
checks do not substitute for real financial/concurrency/document checks.

| Plan ID | Concrete checks and required evidence |
| --- | --- |
| GC-01 | Route/sidebar allow Payroll Admin, deny employees and role-load errors; server checks direct/team roles; real employee direct item/evidence/API/file access denied. |
| GC-02 | Manila month boundary default; server month/year filtering and Due Date/ID cursor paging; create/edit pending row; date stays independent of organizational month. |
| GC-03 | Four configured agency labels; read actual Payment Type metadata; empty/missing choices show setup guidance; no hardcoded forms or numeric choice controls. |
| GC-04 | Pending blank stays null; zero and negative remain exact; precision/range endpoints and overflow rejected usefully; owner-approved blank-paid rule tested on client/server. |
| GC-05 | Multiple files/URLs in all three groups; saved email reference; URL validation, inaccessible file, upload failure and reference-save failure recovery; remove only own pending reference. Owner amendment: use Dataverse Notes rather than SharePoint. |
| GC-06 | Only Pending Payment/Paid; confirmation required; cancel writes nothing; paid actor/time/payment date correct; Paid edit/evidence controls and native writes rejected until Unlock. |
| GC-07 | BIR 7,600 becomes Taxes Debit 7,600 on payment date; other agencies use Government Contributions; zero/negative exact; no posting on save/copy/cancel/failure. |
| GC-08 | Fail source/Ledger/receipt/revision writes individually; verify rollback; concurrent payments create one effective expense; lost-success retry and old receipt replay preserve later edits. |
| GC-09 | Unlock 7,600 retains Ledger 7,600; pending edit to 8,000 leaves it; re-payment updates same row to 8,000; deleted linked row recreated once; actor/audit evidence retained. |
| GC-10 | Copy paid February item to March with original date/7,600 and four evidence references; new identities/Pending status, cleared Paid/Unlock/linkage, no Ledger posting; source unchanged. |
| GC-11 | Confirm source/target/count; empty source useful; existing targets unchanged; retry after lost response adds nothing, even after target edit; source/shared physical files unaffected by removal. |
| GC-12 | Native pending entry accepted; direct/bulk/upsert lifecycle/evidence/provenance bypass rejected; backend instructions match generated schema; no excluded imports/automation/integrations. |
| GC-13 | Loading, empty, filtered-empty, error/retry; failed forms retain values; stale edits rejected; double submit prevented; labelled controls/dialog focus/keyboard and desktop/mobile overflow verified. |
| GC-14 | Targeted and full Vitest, lint/build, relevant Playwright and compiled server checks; existing Payroll/Leave/Ledger regressions; separately record real rollback/concurrency/security limits. |
| GC-15 | Verify exactly two business tables plus Ledger lookup; live choices, Restrict relations, active source/copy keys, audit/concurrency and additive role diff; generate bindings, export native solution and document setup. |

## Verification and release status

The initial discovery succeeded, and the approved Dev implementation is provisioned.
Full Vitest: **600 tests / 58 files passed**. Server: **150 contract assertions
passed**, including simulated write-by-write rollback and receipt replay. Browser
checks passed at **1280px and 390px** using real components/hooks/services with a
synthetic SDK boundary, including file upload/download, reference removal, copying,
 signed failed saves and employee route denial. Lint and final production build passed; results and
live checks are recorded in the history. Production builds retain large-chunk warnings.

Live `complianceOptions` returns the four actual agencies, current attachment
settings and **zero Payment Type choices**. Live December list returns a verified
empty page. Do not create placeholder business rows/types to bypass missing setup.
Real create/payment/unlock/copy/upload/download, financial rollback/concurrency,
direct document-ID checks and Power Apps-hosted access remain release requirements.
The module is not claimed complete or deployed merely because local checks pass.

See [schema](government-compliance-schema-verification.json),
[permissions](government-compliance-permissions-verification.json),
[read-only live verification](government-compliance-live-verification.json), and
[browser results](../artifacts/government-compliance.local/checks.json).
The [final release evidence](government-compliance-release-verification.json)
records all check counts, the tested/exported assembly hash and deferred checks.

### Current result by acceptance criterion

| Criteria | Verified now | Still deferred or unverified |
| --- | --- | --- |
| GC-01 | Strict local route/nav gate; live Employee role has no privileges on either new table; server membership checks implemented. | Signed-in/effective employee record and document access; no ordinary account was verified by the live preflight. |
| GC-02 | Monthly list contract succeeds live; UI/RTL/browser validate fields, independent Due Date and server paging transport. | Real creation/editing after owner publishes Payment Type choices. |
| GC-03 | Four actual agencies; live Payment Type list is empty; useful setup state tested. | Owner intentionally adds choices later; then verify their labels and refresh generated metadata. |
| GC-04 | Blank/zero/signed precision and range tests pass; live Ledger numeric storage contract verified. | Real data round-trip and payment with zero/negative values. |
| GC-05 | Dataverse attachment design provisioned; real UI/service with synthetic Notes boundary uploads/downloads and removes references without deleting bytes. Server rejects native saved-file mutation/deletion in contract tests. | Actual file upload/download permissions, partial failures and direct/chunked Notes writes after setup. External URL access is handled by its destination/browser, not claimed preverified by the app. |
| GC-06 | Two statuses; confirmations/cancellation and Paid read-only UI/server contract checks pass. | Real actor/time/audit and transition verification with configured choices. |
| GC-07 | Actual server code tests BIR Taxes and signed/zero Government Contributions Debit posting on payment date. | Live atomic payment and every agency round-trip. |
| GC-08 | Simulated failure at each of six writes rolls back source/Ledger/receipt; replay preserves later edits. Active source uniqueness confirmed. | Real overlapping requests, platform rollback and lost-success timeout tests. |
| GC-09 | Unlock retains Ledger; edit waits for re-payment; same source row updates or is recreated after deletion in contract tests. | Live repeated audit evidence and concurrent corrections. |
| GC-10 | Server tests copy a paid item, exact prior Due Date/amount, two files/two URLs into independent pending rows without Ledger posting. | Real copied item/file access and upload recovery. |
| GC-11 | Copy preview/confirmation UI, empty source, stable operation receipt, target-edit preservation, independent evidence identities and immutable-binary reuse pass local checks. | Actual concurrent/lost-response copy and measured execution limit. |
| GC-12 | Schema and backend entry instructions documented; native Paid creation/edit/delete guards exercised in server tests. No import, seed, reminder or government integration was run. | Real backend pending entry, direct/bulk/upsert and chunked Notes guard checks with controlled test records. |
| GC-13 | Loading/empty/error/retry, form retention, dialog focus, safe links and contained responsive tables pass RTL/browser checks at 1280px and 390px. | Hosted app/browser behavior with real connector permissions. |
| GC-14 | Full 600-test application suite, lint/build, signed server tests and module browser checks pass. | Real financial/security checks and Power Apps-hosted smoke tests remain. |
| GC-15 | Exactly two custom business tables; existing Notes storage; Ledger source lookup; active copy/source keys; audit/concurrency; generated bindings; 13 reviewed grants preserving existing privileges. | Payment Type refresh after owner setup; end-to-end schema/permission behavior before final acceptance. |

### Backend entry and owner setup

Actual tables/entity sets are `a365_governmentcompliance` /
`a365_governmentcompliances` and `a365_complianceevidence` /
`a365_complianceevidences`. The Ledger lookup is `a365_sourcecompliance`.

The owner can create Payment Type options in the existing unmanaged solution at
[Power Apps](https://make.powerapps.com/environments/b58b083e-d27d-eabd-a143-2a49dcb9d89a/solutions/498e4ec8-94c6-4e16-82e8-33bb19e8e11d):
Government Compliance → Columns → Payment Type (`a365_paymenttype`) → add actual
choices → save/publish. No form numbers have been invented. The app's **Refresh
settings** reads current labels immediately; regenerate the binding afterwards
with the installed supported command:

```powershell
npx.cmd --no-install pa app refresh data-source --name a365_governmentcompliances --non-interactive
```

For direct pending item entry, supply `a365_year`, `a365_month`, a configured
`a365_governmentagency`, configured `a365_paymenttype`, and `a365_duedate`. Amount
`a365_amountdue` may be omitted/null or an exact signed decimal(2). The native
guard generates `a365_name` and Pending Payment (`749910000`). Paid is `749910001`,
but **do not write it directly**. Paid/Unlock metadata and copy provenance are
server-controlled; existing historical data is never automatically posted.

Evidence requires its `a365_complianceitem` relationship, `a365_name`, category
(`749910000` Source Document, `749910001` Confirmation Email, `749910002` Payment
Receipt) and reference kind (`749910000` Uploaded File, `749910001` URL). URL rows
use `a365_url`; file rows receive one native Notes document linked through the
verified polymorphic property `objectid_a365_complianceevidence`. App-created Note
IDs equal their original evidence IDs, making uncertain create retries recoverable.
Never forge `a365_fileevidence`; only Copy establishes shared-file provenance.
Source pending evidence can be deactivated to remove a reference. Physical Notes
deletion, mutation and reassignment remain blocked for compliance files.

Supported lifecycle operations use `a365_LedgerCommand` (`Request` JSON string):
`complianceSave`, `compliancePay`, `complianceUnlock`, `complianceCopy`,
`complianceEvidenceAdd` and `complianceEvidenceRemove`. Use the application/business
service to supply the reviewed current version and stable operation GUID; check
`operation` receipts after an uncertain financial/copy result. A repeated deliberate
copy or re-payment uses a new operation identity. Never directly update Ledger or
status fields to imitate these operations.

The primary Name column is optional at the platform/form level so backend entry
can reach the native guard without typing a redundant title. The guard still
generates and validates Name. Live metadata confirmed RequiredLevel `None` after
the final schema update; Evidence labels remain required by their own validation.

Technical references: Microsoft documents the standard
[Notes attachment facility](https://learn.microsoft.com/power-apps/developer/data-platform/attachment-annotation-files)
and [file-column definitions/limits](https://learn.microsoft.com/power-apps/developer/data-platform/file-attributes).
Native file-column commit/delete messages were inspected separately in this Dev
environment; they reported `iscustomprocessingstepallowed: false`. This is why
the implementation uses guardable Notes CRUD rather than inventing file-column
guard registrations. Real chunked Notes paths still require the live release check.

### Release boundary

The Dev backend is active; the Code App push still needs owner confirmation.
The owner has chosen to configure Payment Type later, so deployment can initially
show the setup state. Do not report deferred financial/document/security checks as
passed. Keep controlled acceptance cases separate from actual company payments.
The exported/unpacked Dev solution is retained under
`artifacts/government-compliance.local/`; generated bindings and schema/permission
evidence are in the working tree. No Git commit/push or Production import occurred.
