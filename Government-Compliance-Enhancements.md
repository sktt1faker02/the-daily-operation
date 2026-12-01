# Government Compliance enhancement history

Record each delivery with date, outcome, affected files/features, verification and
remaining limits, following the existing Payroll/Leave/Ledger documentation pattern.

## 2026-12-01 - Module implementation and authorized Dev provisioning

**Outcome:** implemented Government Compliance as a separate admin module with
monthly server paging, pending add/edit, exact blank/zero/signed amount handling,
three multiple-evidence groups, confirmed payment/unlock and confirmed month copy.
Dev tables, relationships, active copy/source keys, auditing/concurrency, server
commands/guards and additive Payroll Admin grants are provisioned. **The Code App
has not been deployed. Real financial/document acceptance checks remain open.**

**Owner decisions:** approved Dev (`org9a7651f0.crm5.dynamics.com`), existing
`A365_DailyOperations` / `a365` and the reviewed schema/server/permission scope.
Paid requires an entered amount; pending may remain blank. Later replaced
SharePoint with **Dataverse attachments** and explicitly deferred Payment Type
choices until later. The app shows setup guidance and disables new entry while
those choices are absent; no placeholder options or sample business rows were seeded.

**Files/features:** `src/features/government-compliance/`, the routed
`src/pages/government-compliance.tsx`, navigation and colocated tests; Ledger source
details/edit/delete wording; generated table/Notes bindings and platform metadata;
`plugins/A365.Ledger.Plugins/ComplianceCommand.cs`, `ProtectComplianceWrites.cs` and
the extended Ledger command/tests; schema/security/verification scripts under
`scripts/government-compliance/` and the browser check script. The current server
assembly is `1.0.0.5`. Existing Payroll/Leave formulas and history are unchanged.

**Financial behavior:** the synchronous command records Paid metadata and one
unique `GC/<item GUID>` Debit in the same Dataverse transaction as the operation
receipt/revision. BIR uses Taxes; other confirmed agencies use Government
Contributions. Unlock retains Ledger; re-payment updates/recreates that source row.
Copy preserves dates/amounts/evidence but creates new identities, resets lifecycle
metadata and creates no expense. Replays return receipts without overwriting edits.

**Attachment amendment:** reuse native `annotation` on the Evidence table, not a
new business table or SharePoint connection. Native Notes guards reject modifying,
moving, assigning or deleting saved compliance binaries; removal deactivates only
an evidence reference. Copied rows independently reference immutable original
evidence. Existing encoded-size/blocked-extension settings are preserved. A failed
upload retains the pending reference/file selection for retry and checks existing
content before another create. Backend file-name/MIME/size metadata is native Notes
data, so no guessed SharePoint identifiers or duplicate custom columns were added.

**Verification:** full Vitest **600 tests / 58 files passed**; targeted module
**23 tests passed**; signed server compiles and **150 contract assertions pass**;
lint and production build pass (existing large-chunk warnings). Playwright passes
at **1280px and 390px** with synthetic SDK data: responsive layout, retained failed
signed save, cancelled payment, upload/download/reference removal, confirmed copy,
empty month and employee route/navigation denial. Source-specific checks in
the server suite cover all four copied evidence references, re-creation of a deleted
linked Ledger row, and immutable-binary
reuse without reading file bodies during copy. Script syntax checks pass.

**Live evidence:** options/month/Ledger reads succeed; exactly four agencies and
zero Payment Types are returned. Twelve read-only Dev checks passed: active copy
key, audit/concurrency, synchronous guards and no Employee role privileges on the
new tables. Thirteen additive admin grants were applied after guard checks, with
all existing privileges preserved. No role assignments, employee grants, elevation,
business imports or financial/document test records were created.

**Remaining limits:** owner intentionally deferred Payment Type setup. Real
create/pay/unlock/re-payment/copy/file flows, rollback/concurrency/timeout behavior,
direct file-ID and chunked Notes write protection, signed-in Admin/Employee access
and hosted app smoke tests remain unverified. No ordinary employee account passed
the live impersonation preflight, so role inspection and synthetic denial are
reported separately from real account security. The atomic copy ceiling is 200
combined items/evidence references; larger work fails rather than partially copying.
That ceiling still needs live load validation. The module is not marked fully
accepted by GC-01 through GC-15 merely because local checks pass.

Evidence: [implementation/runbook](docs/government-compliance-implementation.md),
[schema](docs/government-compliance-schema-verification.json),
[permissions](docs/government-compliance-permissions-verification.json),
[live checks](docs/government-compliance-live-verification.json),
[final release verification](docs/government-compliance-release-verification.json),
[browser checks](artifacts/government-compliance.local/checks.json).

## 2026-12-01 - Implementation discovery and review

Historical review snapshot, superseded by the implementation entry above.

**Outcome:** read the requirements and related project/financial/platform guidance;
prepared a concrete schema/server/access review and GC-01 through GC-15 verification
checklist. The Government Compliance module is not yet implemented or released.

**Files:** added [implementation review](docs/government-compliance-implementation.md)
and this history. Preserved the owner's existing PLANS.md modification. No application,
generated source, financial record, schema, role, connection or deployment changes.

**Discovery:** active PAC organization is The Daily Operation - Dev. Live MCP Ledger
metadata confirms Taxes and Government Contributions category values and existing
payroll-only source relationships. Code Apps connection listing returned Dataverse
and Outlook, without SharePoint. Current Ledger code requires a numeric amount and
restricts signed/zero editing to its payroll source path; it needs an explicit
compliance branch rather than general validation relaxation.

**Verification:** read-only organization/schema/connection checks succeeded.
Live numeric metadata confirms decimal precision 2 and +/-1,000,000,000; source key
is Active; existing solution is unmanaged with the expected publisher. See
[discovery evidence](docs/government-compliance-discovery.json). Documentation
link/path checks, contradiction review and `git diff --check` passed. Runtime tests,
lint and app build are not applicable to these documentation-only additions.

**Owner decision:** pending saves accept a blank amount. Mark as Paid requires an
entered amount; zero and signed amounts remain allowed. Recorded on 2026-12-01 and
supersedes the unresolved Paid-with-blank question in PLANS.md.

**Remaining limits:** owner confirmation of target environment/solution and exact
schema/security scope; SharePoint destination, connection and capacities; Payment
Type choices. Application/server implementation and every acceptance check remain
pending until their evidence is recorded. Historical runbooks do not prove today's
registration, privileges, auditing or concurrency behavior.
