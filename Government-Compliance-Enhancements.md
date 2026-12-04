# Government Compliance enhancement history

Record each delivery with date, outcome, affected files/features, verification and
remaining limits, following the existing Payroll/Leave/Ledger documentation pattern.

## 2026-12-03 - Make month-copy preview optional

Owner requested direct copying without first viewing or previewing the source
month. Confirm copy is now available immediately for distinct months. The action
checks source metadata/revision internally; Preview copy remains an optional
count/work-limit review. Empty or oversized sources still fail without copying.

Frozen source, destination, revision and operation identity are retained for an
uncertain retry. Known failures permit fresh validation; stale-source guidance
offers direct confirmation again. Duplicate submits and input changes are blocked
while copying, and existing server/receipt/evidence safeguards are preserved.

Changed copy-dialog and its new regression tests, the page copy test, browser
checks and PLANS.md. Six focused tests and desktop/mobile browser checks pass;
source lint passes. Full verification is recorded in
[optional-preview requirements](docs/government-compliance-copy-optional.md).
Final checks: all 694 tests, source lint, production build and diff checks pass;
build retains existing large-chunk warnings. Local client change only; no hosted
publication, backend/schema/security deployment or live copy.

## 2026-12-03 - Preview Word DOCX attachments inside the app

**Cause/outcome:** Word files were reaching the intentionally unsupported-format
branch of the PDF/image-only viewer. Added a local read-only DOCX content renderer
for headings, text, basic formatting, tables and supported embedded raster images.
Filename detection also handles generic/legacy MIME types. Conversion failures
keep Download and retry; the original Word layout remains available by download.

**Files/features:** attachment preview, Word preview component/conversion service,
Mammoth browser types, pinned mammoth/dompurify dependencies and lockfile, synthetic
DOCX fixture/generator, converter/component tests, browser checks and plan/UI notes.
Converter/sanitizer code loads only when Word is opened (separate ~338 KB chunk).
External file access/embedded style maps are disabled; generated HTML is sanitized
to content tags with no scripts, CSS, active links or external image/frame resources.
No document upload to an external viewer, stored-file modification or backend change.

**Verification:** real-DOCX conversion, formatting/table, sanitizer and error-fallback
targeted cases pass. Source lint and production build pass with existing bundle
warnings. Desktop/mobile Playwright passes actual DOCX heading/table rendering,
unsafe-link removal and byte-identical original download, alongside existing flows.
All 678 tests in 64 files pass using
`npm.cmd test -- --maxWorkers=2 --testTimeout=15000`. Source lint used the
documented generated-folder exclusions. Link/path and diff checks pass.
npm audit reports 17 findings in unchanged existing
framework/toolchain packages; added helpers are not listed. No blind audit fixes.
No live record/schema/role changes or deployment. Hosted/CSP checks and the owner's
actual private Word document remain unverified.

## 2026-12-03 - Filename links and read-only attachment previews

**Outcome:** replaced attachment-column Open buttons with saved filenames. Clicking
loads a read-only PDF/image preview; unsupported Office/CSV/email types offer a
download. Empty/incomplete/error states are explicit. All upload/change/retry/remove
controls now belong to Add/Edit. Removed the old column evidence dialog; removal
is staged in Edit until Save with Keep current and stable retry operations.

**Files/features:** month page, attachment cells/preview, file service and query
hooks, item form/save composition, focused tests and desktop/mobile checks,
plan/UI notes. Shared visible-row metadata avoids one request per column; bodies
load only after selection. Blob URLs/body cache are released on close. Existing
backend commands, authorization and immutable Notes storage are reused.

**Verification:** all 670 application tests in 63 files pass using
`npm.cmd test -- --maxWorkers=2 --testTimeout=15000`. Source lint passes with the
documented generated-artifact exclusions; production build passes with existing
chunk warnings. Desktop/mobile Playwright at 1280x1000 and 390x844 passes filename
links (including long Word filenames wrapping without hiding row actions),
read-only PDF/image views, email download, exact selected-file read counts,
no column upload actions and staged removal while Notes remain. Stable screenshots
were inspected. The first overlapping run hit Vite startup and DOM-query timeouts;
checks were separated, with a longer cold-start wait. The final long-filename
run also required a warmed-server retry after navigation timeout, then passed at
both viewport sizes. Link and diff checks pass.
No live data, schema, role or deployment changes. Prior replacement server update
remains pending; hosted preview/CSP and live access/concurrency are unverified.

## 2026-12-03 - Change attachments in Edit and simplify the dialog

**Outcome:** added Change attachment / Keep current controls to saved attachment
cards. Replacements are staged until Save item. The wider dialog shows details
and attachment panels side by side on desktop and stacked on mobile, with a fixed
header/footer, concise help, download icons and filenames shown once.

`complianceEvidenceReplace` validates the reviewed references and atomically saves
a new file while deactivating the old references. Failed replacements preserve the
active original, copied sources and all historical bytes. Existing upload retries,
Paid protection and partial-save messages remain. No new schema or role changes.

**Files/features:** item form, save/upload composition, compliance service and server
command, focused service/form/server tests, desktop/mobile checks, plan/UI notes.
Local plugin is compiled; deployment to Dev has not been performed. The Change
control needs this server update before replacement saves work against Dataverse.

**Verification:** all 662 application tests in 62 files pass with
`npm.cmd test -- --maxWorkers=2 --testTimeout=15000`; the final form/status check
also passes all 12 cases. Signed plugin compilation and 267 Ledger/compliance
server assertions pass, including rollback at every replacement write, stale
reference detection, legacy multi-reference replacement, copied source preservation,
blocked/oversized files, Paid/employee rejection and durable receipt replay.
Source lint passes with documented generated-folder exclusions; production build
passes with existing chunk-size warnings. Playwright passes at 1280x1000 and
390x844, including Change/Keep current/Cancel, failure/retry with the original
kept, filenames shown once, two desktop panels, no horizontal overflow and visible
header/footer. Stable screenshots were inspected. Link/path and diff checks pass.
Live role isolation, audit, lock contention and hosted behavior remain unverified.
App/server deployment has not been performed; replacement requires the plugin
update in the confirmed target environment.

## 2026-12-03 - Attach files from the Add/Edit item dialog

**Outcome:** added one optional file picker for each evidence field below Amount
Due in Add/Edit. The filename supplies its evidence label. Existing evidence stays
visible and downloadable; unfinished originals can be retried here. Completed or
legacy references are preserved and use the existing column dialog for removal.

Saving writes item details first, then the selected files; it closes only after
all files finish. A partial failure states that the item is saved, keeps selected
files and reviewed values, and retries only unfinished work with stable operation
identities. No item or completed file is saved again during recovery. Closing
preserves saved work but requires reselecting unfinished files after reopening.

**Files/features:** item form, optional-ID detail hook, focused save/upload service,
service/form tests, combined desktop/mobile browser flows, plan and UI notes.
Existing backend commands, schema, roles, storage and financial behavior are reused.
No new server, schema, permissions, live data or deployment changes.

**Verification:** all 654 application tests in 62 files pass using
`npm.cmd test -- --maxWorkers=2 --testTimeout=15000`, including 45 focused form,
recovery and module UI cases. The final regression includes a failed upload whose
following detail refresh also fails; recovery remains available and retains the
selected file. Source lint passes with documented generated-folder exclusions
(`npm.cmd run lint -- --ignore-pattern "artifacts/**" --ignore-pattern "**/.work/**"`).
Production build passes with existing large-chunk warnings. Desktop/mobile
Playwright at 1280px/390px passes cancellation, all three files in Edit, a failed
second upload with no duplicate save/first file, reopening and email download.
Stable dialog screenshots were inspected; local links and `git diff --check` pass.
Real-user upload permissions and hosted runtime remain unverified. No deployment.

## 2026-12-03 - One uploaded attachment per evidence field

**Outcome:** removed URL entry and the File/URL selector. Source Document,
Confirmation Email Link and Payment Receipt each accept one optional file, up to
three per compliance item. Office, Excel, CSV, PDF, saved email (.eml) and images
such as JPG/PNG use the existing environment size/blocked-extension rules.
Incomplete references reserve their field and preserve upload recovery. Existing
links and multiple references remain accessible/removable, including copied
history. Replacement requires reference removal; stored bytes are not deleted.
Paid protection, copy provenance and payment/Ledger behavior are preserved.

**Files/features:** evidence dialog/service, command and native-write guard,
server/UI/rules tests, desktop/mobile browser checks, PLANS and UI notes.
The server uses existing transaction locking and schema. No schema, role, live
record changes, migration, plugin deployment or hosted Code App push performed.

**Verification:** all 638 application tests in 60 files pass using
`npm.cmd test -- --maxWorkers=2 --testTimeout=15000`. The first overlapping run
hit cold-start/default-timeout failures, including unrelated Leave tests; the
complete rerun passes. Source lint passes with the documented generated-folder
exclusions (`npm.cmd run lint -- --ignore-pattern "artifacts/**" --ignore-pattern
"**/.work/**"`); plain artifact traversal was stopped. Production build passes
with existing large-chunk warnings. Desktop/mobile Playwright at 1280px/390px
passes, including file-only/single-file controls and upload retry/reopening;
the first concurrent run timed out fetching a Vite module. Signed plugin
compilation and 235 Ledger/compliance server contract assertions pass. Local
Markdown link targets and `git diff --check` pass.
Contract rollback is simulated; live concurrency, direct-user permissions,
real-file upload/download and hosted runtime remain unverified. Server enforcement
requires deployment of the compiled plugin to the confirmed target environment.

## 2026-12-02 - Remove the evidence dialog footer

**Outcome:** removed the bottom Paid on, Unlocked on and retained Ledger details
from evidence dialogs. Evidence viewing, uploads and payment/Unlock behavior stay
available through their existing controls.

**Files/features:** evidence dialog, existing browser checks, plan and UI notes.
No backend, schema, permissions or live record changes.

**Verification:** all 624 application tests in 60 files, source lint and production
build pass. Playwright at 1280px/390px confirms footer absence in all three evidence
categories and exercises existing evidence/payment/copy/delete flows with synthetic
data. Existing large-chunk build warnings remain. No hosted Code App push; refresh
the local app to see the update.

## 2026-12-02 - Derive evidence category from the clicked column

**Outcome:** removed the evidence category selector. Source Document,
Confirmation Email Link and Payment Receipt open dialogs titled for that category;
existing evidence filtering and new evidence creation use the clicked column's
category directly. File/URL selection and upload recovery remain available.

**Files/features:** evidence dialog, category-specific UI tests, synthetic browser
checks, plan and UI notes. No backend, schema, permissions or live record changes.

**Verification:** all 624 tests in 60 files, source lint and production build pass.
Three focused cases verify category-specific filtering and save payloads without
a selector. Desktop/mobile Playwright at 1280px/390px verifies each column's dialog
title and absence of the selector, plus existing evidence/payment/copy/delete
flows using synthetic data. Existing large-chunk build warnings remain. No hosted
Code App push was performed; the change is available through the local app.

## 2026-12-02 - Recover evidence uploads rejected by the native batch transport

**Outcome:** route attachment creation through `complianceUpload` on the existing
secured Ledger API instead of native Notes SDK CRUD. The player's failed request
reported a missing batch Content-Type header. Read-only inspection confirmed the
existing `test` reference has no attachment; the file extension is permitted.
No organization setting or permission is weakened to work around that error.

Uploads use a separate stable operation ID, deterministic Note identity, existing
admin/caller authorization, transaction/audit checks and environment file limits.
Retries compare saved filename/content and never replace stored bytes. Older
compliance receipt fingerprints are preserved so existing evidence creation can
replay. Public errors retain the selected file and reference. Reopening an
incomplete original reference offers Retry upload without creating another row.

**Files/features:** compliance service, evidence dialog, existing server command,
server contracts, new transport tests, UI recovery test, synthetic browser checks
and module documentation. No schema, generated binding, role or Code App push.

**Verification:** all 621 application tests in 60 files, 227 server assertions,
source lint and production build pass.
Playwright passes at 1280px and 390px, including upload failure/retry and reopening
an incomplete reference for recovery without a second evidence-add call. Browser
records/files are synthetic. Release evidence is retained in
`artifacts/government-compliance.local/upload-recovery-release/`. Existing large-chunk build
warnings remain. Actual company-file upload requires the owner to reselect the
original file; the agent has not uploaded substitute content to that reference.

**Dev release:** updated only the existing signed `A365.Ledger.Plugins` assembly
in the already approved environment/solution, version `1.0.0.5`. Read-back SHA256
`6A9EE7717D254B80DE628D609322190B102492D07DBB303AD7AD99FBDED2C726`
matches the tested candidate. The previous assembly is retained for rollback.
Live month/detail/Ledger reads pass and the original item/reference are unchanged.
Actual file upload/download and real-user document authorization remain unverified
until the owner retries with the original document. No Code App push was performed.

## 2026-12-02 - Delete a whole compliance month from the overview

**Outcome:** add an icon-only Delete month action beside Export on the overview.
The confirmation loads a fresh item count and blocks Paid items until unlocked.
The server validates the reviewed item/version set, removes all active items in
one transaction and preserves financial/evidence history. Replays use a durable
operation receipt and cannot delete items added after the original operation.
No Archive/Restore, schema, role or physical-delete change is introduced.

**Files/features:** month overview, new confirmation dialog, module service/types/
hook, existing server command, server/UI/browser tests and implementation notes.
The existing 200-item transaction work ceiling is enforced before any deletion;
larger month deletion requires individual-item removal or a reviewed larger-work
design.

**Verification:** all 615 application tests in 59 files pass with two workers and
a 30-second per-test allowance; 205 server contract assertions pass, including
rollback at every write, stale/new-item preview rejection, Paid/employee guards,
other-month isolation, retained Ledger history and old-receipt replay after a
later item is added. All 22 targeted UI tests pass. Source lint (excluding generated
artifact/work folders), production build and Playwright at 1280px/390px pass.
Browser checks cover overview icon, cancellation, fresh Paid blocking and confirmed
whole-month removal using synthetic records only. Build retains its existing
large-chunk warning. Script syntax and `git diff --check` pass.

**Release limit:** the new backend deployment was rejected by automatic approval
review before execution: the earlier owner approval covered the previous assembly,
not the expanded whole-month destructive capability. This update now needs explicit
deployment approval. The prior month-list/individual-delete server remains active;
the new commands are not installed. No company record was deleted or changed.
The tested candidate hash, unchanged installed assembly and rollback copy are under
`artifacts/government-compliance.local/delete-month-release/`. No Code App push.

**Subsequent owner approval and deployment, 2026-12-02:** the owner explicitly
approved the whole-month deletion deployment after the review rejection. Updated
the existing Dev assembly; read-back SHA-256 matches the tested candidate
`1F64B9D32920832E91EAEDF134304E55A9A673EC086FBCEC43C1FE49B9385DC9`.
Live `complianceDeleteMonthPreview` succeeds for December 2026 (one item, no Paid
blockers, supported). Month and item reads still return the one pending PHP 2,000
record. Its ID/version/business/payment fields match the pre-deployment read.
Existing Ledger reads return all nine categories. Deployment/read evidence is in
the release directory's `deployment.json` and `live-checks.json`; the previous
assembly is retained for rollback. No company record was deleted, no security or
schema changed, and no Code App push was performed. Hosted UI publication and
live deletion/concurrency/security execution remain separate from these read-only
smoke checks; browser removal was verified against synthetic records.

## 2026-12-02 - Diagnose saved December month not loading

**Finding:** live Dataverse confirms one active December 2026 compliance item.
The live `complianceMonths` API request reproduces `LEDGER: Select a valid record.`
The registered shared Ledger/compliance assembly was last modified December 1 and
does not contain the new month-list command; the local tested candidate does.
Both identify as version 1.0.0.5 with the same signing identity, but their binary
hashes differ. This is a frontend/backend deployment mismatch, not missing data.

**Prepared correction:** update only the existing signed `A365.Ledger.Plugins`
assembly in The Daily Operation - Dev using the reviewed existing assembly update
script. No new record, schema, role, status or API registration is required.
The registered assembly was saved locally for rollback; hashes and read-only live
evidence are in `artifacts/government-compliance.local/month-list-backend/preflight.json`.
All 173 local server assertions pass. Deployment has not been performed and
requires owner approval because this changes the live shared financial backend.
After an authorized update, verify `complianceMonths` and the December list using
read commands, without creating or changing compliance/payment records.

**Approved deployment and result, 2026-12-02:** the owner explicitly approved the
Dev backend update. Updated only the existing assembly with the reviewed script;
read-back SHA-256 exactly matches the approved candidate
`0117AB1022CF2FD206F8953873DC2F4122BC7A49225FC26F3FEC212A151EE76C`.
Live `complianceMonths` now returns December 2026 with one pending item totaling
PHP 2,000.00; `complianceList` independently returns that one pending item and the
same amount. Existing Ledger reads succeed with all nine categories. Deployment
and live evidence are in the same local artifact directory (`deployment.json`,
`live-checks.json`); the prior assembly is retained for rollback. No business
records, roles, schema or API registrations changed, and no Code App push was
performed. Real payment/delete/concurrency/security workflows were not exercised
against company records as part of this read-only smoke verification.

## 2026-12-02 - Simplify monthly detail and icon actions

**Outcome:** removed the monthly summary cards, totals error/retry, amount notice
and read-only notice, including the detail screen's unnecessary summary query.
Converted Edit/Mark as Paid/View/Unlock/Delete row actions to compact icons with
row-specific accessible labels and hover hints. Header actions, overview/export
totals and financial confirmations retain their existing behavior.

**Files:** monthly detail page, existing UI tests/browser checks, PLANS.md and
the UI implementation notes. No server, schema, role or deployment changes for
this refinement. Long table headings wrap so row-action icons fit at 1280px.

**Verification:** all 18 focused compliance UI tests passed. Final source lint
passed with generated `artifacts/**` and `**/.work/**` bundles excluded; production
build passed with the existing large-chunk warning. Playwright passed at 1280px
and 390px, including absent summary/notice UI, icon-only buttons with accessible
labels/hover hints, desktop action-column visibility and the existing workflows.
The full regression suite passed 610/611 tests; the unchanged Leave half-day VL
entry test timed out at 20 seconds, then passed on isolated retry with the same
allowance (1 passed, 25 unselected cases skipped). No Leave code was changed.
Browser navigation uses a 60-second allowance after a cold-start timeout on this
host. Script syntax and `git diff --check` passed. Live hosted checks and deployment
remain outside this local refinement.

## 2026-12-02 - Payroll-style monthly UI and item actions

**Outcome:** added a month overview with Year/Quarter filters, paging, selection
and Excel exports; clicking a month opens Payroll-style summary cards and its
obligation table. Retained add/edit/evidence/copy/payment/Unlock; added server
search and confirmed pending-item deletion. The owner explicitly excluded Archive.
Delete removes active work while retaining financial history, evidence and any
Ledger expense, including after Unlock. Empty months become listed after saving
their first item; no month-header table or placeholder records were introduced.

**Files/features:** overview and new monthly detail page; module actions, exports,
service/hooks/types/rules; routing; existing compliance/Ledger server and native
guard files; unit/server/browser tests. See the
[implementation and checklist](docs/government-compliance-ui-update.md).

**Verification:** all 611 application tests in 59 files passed using
`npm.cmd test -- --maxWorkers=2 --testTimeout=20000`; 173 server assertions passed,
including simulated deletion rollback at each write. Final Playwright checks at
1280px/390px passed, including month/detail navigation, selected/month Excel
downloads, search, payment/Unlock/Delete, evidence, copying and employee denial.
Production build passed with the existing large-chunk warning. Source lint passed
using `npm.cmd run lint -- --ignore-pattern "artifacts/**" --ignore-pattern "**/.work/**"`.
Plain lint traversed old exported/minified deployment bundles; those generated
folders were excluded for this check without changing repository lint config.
Initial concurrent runs hit host resource/time limits; the final full suite passed
with the limited-worker/20-second allowance above and unchanged assertions.
Documentation paths, browser-script syntax and `git diff --check` passed.

**Remaining limits:** no deployment, schema/security change, live records or real
payments. The existing server assembly must be updated before deploying the new
UI. Live Dataverse concurrency, audit, rollback and effective employee/document
security still require authorized real-user verification. Multi-request exports
are not transactionally frozen snapshots of concurrent edits.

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
