# Government Compliance UI update

Owner decisions: 2026-12-02. This updates the existing module described in
[PLANS.md](../PLANS.md) and the [implementation runbook](government-compliance-implementation.md).

## Local Word content preview, 2026-12-03

**Cause:** the preview renderer handled PDFs and images only. A successfully
retrieved .docx therefore reached the unsupported-type message shown by the owner.

**Correction:** .docx files now open a read-only content preview. It displays
headings, paragraphs, lists, tables and supported embedded raster images, with
basic formatting. DOCX filename detection handles generic or legacy MIME metadata.
The original download remains available, including after a conversion failure.
This is a content preview, not Word's exact print layout; .doc, Excel, CSV, email
and other unsupported formats retain their download fallback.

The DOCX converter and sanitizer are loaded only when Word content is requested.
The production converter chunk is about 338 KB (105 KB gzip), separate from the
main app bundle. Added pinned dependencies are Mammoth 1.13.0 and DOMPurify 3.5.1:
existing ExcelJS/pdfmake do not read Word documents. Mammoth's browser bundle
converts the downloaded ArrayBuffer with external file access and embedded style
maps disabled. DOMPurify then restricts markup to content tags, table spans and
embedded raster data images. Scripts, links, styles, forms, frames, SVG and external
resource URLs are removed. Conversion never uploads files to an external viewer
or writes converted HTML back to Dataverse. Converted content uses an ephemeral
query cache and is released when the preview closes; the original file is unchanged.

References: [Mammoth browser API and security](https://github.com/mwilliamson/mammoth.js),
[DOMPurify configuration](https://github.com/cure53/DOMPurify).

| Criterion | Verification |
| --- | --- |
| Word headings, paragraphs, basic formatting and tables render | Real synthetic DOCX converter tests and desktop/mobile browser content assertions. |
| Generic/legacy MIME types still detect .docx | Preview tests for official DOCX, application/octet-stream and application/msword. |
| Active HTML and external resources are not embedded | Actual unsafe DOCX hyperlink fixture and sanitizer script/style/frame/image URL tests. |
| Original attachment/download stays unchanged | Browser byte-for-byte comparison of the downloaded DOCX against the uploaded fixture. |
| Conversion failure retains Download/retry | Corrupt-file service and preview component tests. |
| Existing PDF/image/unsupported-type and Edit-only controls remain | Existing preview cases and complete desktop/mobile regression checks. |

No schema, roles, records or deployment changes. Hosted player/CSP and the owner's
actual private document have not been inspected. Dependency audit reports 17
existing findings in unchanged framework/tooling packages; neither added helper
is listed. No unrelated dependency upgrades or audit fixes were applied.

## Filename columns and Edit-only file management, 2026-12-03

The three evidence columns show actual saved filenames, with an underlined button
opening a read-only preview. Existing URL evidence keeps its readable link label.
Empty fields show a dash; incomplete uploads point to Edit. Failed metadata reads
show an unavailable state and retry, never a false empty field. Legacy references
remain individually visible. No column opens an upload/edit/remove dialog.

Each visible paged row uses one cached detail query shared by its three cells and
Edit. These existing metadata reads exclude document bodies. A file body is loaded
through the authorized parent/reference download command only after selection.
PDF, DOCX and raster images render inside a read-only dialog. Other Office, CSV, email and
unsupported formats offer Download file; HTML/SVG are not embedded. Preview object
URLs are revoked on close, and body queries are discarded when unused.

Uploading, changing, recovering and removing references are now available in the
Add/Edit dialog. Remove is staged until Save item, has Keep current to undo the
selection and uses stable per-reference retry operations. It never deletes Notes
or shared source bytes. Paid View shows the same details without upload pickers;
Paid filename links still open read-only previews. The old evidence dialog module
and its separate forms have been removed. No new backend/schema/role change is
needed for this follow-up; the prior atomic replacement plugin is still awaiting
deployment. Hosted player preview/CSP and real-user permissions remain unverified.

| Criterion | Verification |
| --- | --- |
| Actual filenames, empty/incomplete states and safe legacy links in each column | RTL and desktop/mobile browser checks. |
| One metadata query per visible row; no file body prefetch | RTL counts and browser download-command counts. |
| Read-only PDF/image preview and Office/email download fallback | Preview RTL and real browser PDF/image/download flows. |
| No uploads or reference changes from filename clicks | Preview has no file inputs/actions; browser and RTL assert it. |
| File management only through Add/Edit; removals retain saved bytes | Staged-removal service/RTL and browser post-save filename/Notes checks. |
| Error/retry, Paid/unauthorized access and resource cleanup | RTL; existing server access boundary reused; live security checks unavailable. |

## Replacement controls and readable layout, 2026-12-03

The dialog uses two panels on desktop: Compliance details and Attachments. Mobile
stacks the panels. The header and action footer stay visible while the body
scrolls. Shorter instructions and attachment cards show each filename once, a
saved/incomplete/replacing status, and an accessible download icon.

Change attachment reveals the replacement picker in the same card. Keep current
undoes the selection. Neither action writes records. Save item first saves details,
then runs `complianceEvidenceReplace` for each changed field. Replacing a legacy
field with multiple references explicitly replaces all those references with one
file. Existing ordinary/incomplete upload and retry flows remain supported.

The new command checks admin access, active/Pending status, parent version, exact
reviewed evidence IDs/versions, and existing file/work limits. Under the existing
transaction/coordination lock it deactivates old references and creates the new
reference/immutable Note together. A failed file or injected write rolls back that
replacement, keeping old references active. Prior bytes, copied source references
and audited operation receipts are preserved. An older receipt never restores a
file over a later replacement. The item save and different fields remain separate
operations; partial success is shown and unfinished work remains retryable.

This requires deploying the updated Ledger plugin before a connected app can save
replacements. No schema, security role, generated source or live record changes
are part of local implementation.

| Criterion | Verification |
| --- | --- |
| Change/Keep current available within Edit; cancellation writes nothing | RTL and desktop/mobile browser cases. |
| Filename shown once, two desktop panels, stacked mobile, fixed header/footer | Browser layout assertions and stable screenshots at 1280px/390px. |
| Replacement failures keep the old attachment active and preserve bytes | Server tests including rollback at every write, copied provenance and validation failure. |
| Stale evidence, Paid state and unauthorized callers rejected | Server contracts; live role/concurrency checks remain unverified. |
| Retries skip saved details/completed files and never restore older evidence | Service/RTL, server receipt and browser partial-failure recovery checks. |

## Attachments in Add/Edit, 2026-12-03

The Add/Edit item dialog now includes Source Document, Confirmation Email Link
and Payment Receipt file pickers below Amount Due. Each accepts one optional
file using the established file restrictions; the filename supplies the evidence
label. Existing completed evidence is shown with download/open controls and is
never replaced by an empty picker. Change attachment handles replacement directly in Edit as described above;
reference removal is staged in Edit as described above. A single incomplete original file can be retried
from Edit by selecting its original file. Copied evidence is never overwritten.

Save item saves the entered details first, then uploads files in category order.
The dialog closes only after all selected files finish. A partial failure clearly
states that the item is saved, preserves the selections, freezes the reviewed
inputs and offers Retry unfinished attachments. Retries skip the item save and
completed files, preserving reference/upload operation identities. Each new
reference uses a fresh parent version; uncertain reference results replay the
same reviewed values. Closing after partial success leaves saved evidence intact;
the user must reselect unfinished files after reopening. No cross-operation
atomicity, automatic rollback of saved details or persistent browser file storage
is claimed. Existing server commands/security/storage and schema are reused.

### Verification checklist for inline attachments

| Criterion | Verification |
| --- | --- |
| Add and Edit show three single-file pickers, with no URL entry | RTL new-item upload and category controls; desktop/mobile browser checks. |
| Existing files/legacy references remain visible, unchanged and downloadable | RTL existing-file cases and browser reopening/download. |
| All selected files validate before saving; cancel writes nothing | Service and RTL validation/cancel tests; browser cancellation. |
| Saving details precedes uploads; each category uses a fresh parent version | Service tests and browser fixture with version checks. |
| Partial failure retains selected files and retries only unfinished work | Service/RTL and desktop/mobile browser tests, including a failed second attachment. |
| Incomplete originals recover without another reference | Service/RTL tests; existing standalone recovery browser checks. |
| Loading/error/retry and Paid protection block unavailable saves | RTL tests and existing server protections; real-user direct access remains unverified. |
| No schema/role/live data/deployment changes | Local source change only. |

## Single attachment update, 2026-12-03

Each of the three evidence fields accepts one optional file. URL entry and the
evidence type selector are removed. Office documents, CSV, Excel, PDF, saved
emails (.eml) and images (including JPG/PNG) use the same upload flow, subject to
Dataverse size and blocked-extension settings. No app extension allowlist is added.

An active reference reserves its category even before upload completes; retry
uses the original reference/operation. Occupied fields block direct Add; use
Change attachment in Edit to replace a file as described above. The server command and native-write guard enforce this under the
existing transaction lock. Paid protection and immutable stored bytes remain.
Legacy links/multiple references, including copied history, remain visible and
removable without migration or physical deletion. New links are not accepted.
No schema, roles or live data changes are needed. Updated server enforcement
requires deploying the compiled plugin; local source changes alone do not update Dev.

### Verification checklist for this update

| Criterion | Result |
| --- | --- |
| File-only entry in each of the three fields; no URL/type selector | Category-specific RTL and desktop/mobile Playwright pass. |
| One active reference per field, including incomplete uploads | RTL and command/native-write server contracts pass; live lock contention remains unverified. |
| .eml, Office, CSV, Excel, PDF and JPG/PNG support under configured restrictions | Parameterized validation tests cover allowed and blocked extensions; RTL uploads .eml and browser tests upload/download PDF. Real-file hosted uploads remain unverified. |
| Retry after upload failure and after reopening the dialog | RTL and desktop/mobile Playwright pass without adding another reference. |
| Paid read-only state and preserved legacy evidence | RTL, existing server protection/copy contracts and browser payment/Unlock flows pass. No data migration performed. |
| Replacement after removing references, without deleting stored files | RTL, server contracts and browser checks pass. |

## Behavior

- The landing screen follows Payroll: icon/title, New compliance month,
  Year/Quarter filters, six months per page, row selection and Excel export.
  Clicking a month opens `/government-compliance/:year/:month`.
- The detail screen follows Payroll's period layout: back navigation, month
  title, search, obligation table, Add item, Copy month and Export. All eight
  existing business columns remain. The owner subsequently removed the summary
  cards, totals error/retry and informational notice section. Monthly details no
  longer request the month-summary query; overview and workbook totals remain.
- Pending items offer Edit, Mark as Paid and Delete. Paid items offer View and
  Unlock. Row actions are icon-only, with row-specific accessible labels and
  title hover hints. Unlock is the existing confirmed undo-paid path: the Ledger expense
  remains while editing; re-payment updates/recreates the linked expense.
- Delete requires confirmation and removes pending items from active lists using
  the existing native Inactive state/status. The row, audit history, payment
  metadata, evidence and linked expense remain. The confirmation explains that
  deletion does not reverse payments or remove Ledger expenses. Paid deletion,
  stale versions and later edits/payments/uploads against removed parents fail.
  There is no Archive/Restore feature, as explicitly requested by the owner.
- The overview also offers an icon-only Delete month action beside Export. Its
  confirmation reads a fresh count and requires every active item to be Pending
  Payment. A changed item/version set requires review again. Removal is atomic;
  retained financial/evidence records and other months remain intact. The same
  receipt can recover an uncertain response without removing later-added items.
  The existing 200-item work ceiling bounds this synchronous operation; larger
  work is rejected before any removal. No real company items are deleted merely
  to verify the feature.
- Opening an empty month writes no record. It appears in the overview after an
  item is saved/copied; there is no month-header table or placeholder record.
- Evidence dialogs take their category from the clicked column. The category
  appears in the dialog title; there is no category selector. Viewing and adding
  evidence use that same category for all three columns.
  Evidence dialogs omit the bottom payment/unlock/retained-Ledger metadata footer.
- Excel export supports a whole month or selected months, reading every server
  page. Failed pages, repeated cursors and duplicate identities abort the export.
  The workbook preserves actual choice labels, independent due/payment dates,
  signed numeric values, blank amounts and lifecycle information, plus a summary
  sheet. Attachment binaries are excluded. Pending values can change; exports
  spanning multiple requests are not frozen snapshots of concurrent edits.

## Architecture and release

The existing Component -> Hook -> Service -> Dataverse command boundary remains.
`complianceMonths` uses FetchXML grouped aggregates over active items, avoiding
loading item history into the browser. Platform aggregation limits fail visibly
instead of truncating totals. The monthly table retains server paging and adds
server-side name search with search-scoped cursors.

`complianceDelete` uses the existing admin-checked transaction, version check,
coordination lock, auditing and operation receipt. An uncertain successful delete
can replay its receipt. It uses existing Write privilege and native state choices;
no Delete privilege is added. Native guards still reject direct lifecycle/state
writes and protect inactive parents.

Changed files/features: the overview and new monthly detail page, module action
and export utilities/tests, service/hooks/types/rules, `src/router.tsx`, the existing
Ledger/compliance server assembly and server/browser tests. Payroll, Leave,
financial calculations and generated sources are unchanged.

The local implementation changed no schema, roles, connections, live records or
imports. The UI requires the updated existing server assembly for `complianceMonths`,
search and `complianceDelete`. The owner approved that backend deployment on
2026-12-02 after the live older assembly rejected `complianceMonths`. The exact
tested binary is now deployed in Dev: live month and December-item reads succeed,
and the existing Ledger list remains available. No new tables/plugin steps or
Code App push were included in that server update. See the enhancement history
for the read-back hash, retained rollback assembly and live smoke evidence.

The later whole-month deletion addition is implemented and tested locally, and its
server commands are now installed in Dev. Automatic approval review initially
rejected deployment; the owner then explicitly approved this capability. The
deployed bytes match the tested candidate. Live deletion preview, month/item reads
and existing Ledger reads succeed, and December's saved item is unchanged. No real
month deletion was executed to test the feature, and no Code App push was included.

## Verification checklist

The upload recovery fix uses `complianceUpload` through the existing secured API,
avoiding native SDK Notes CRUD's batch-header rejection. A saved incomplete original
file reference offers Retry upload after reopening; it reuses the same reference.
Paid/copied/inactive references cannot receive new attachments. Existing file
content remains immutable and the environment's attachment limits still apply.
The tested upload recovery assembly is installed in Dev; read-back bytes match
the candidate. The original incomplete reference is unchanged. Actual upload of
the owner's document still requires reselecting that original file.

| Criterion | Verification |
| --- | --- |
| Month list/navigation/back link and direct URLs | RTL and desktop/mobile Playwright; invalid month URLs issue no data request. |
| Year/Quarter filters, paging and selection | RTL filters and page selection; browser selected-month export/download. |
| Complete totals, signed/zero/blank distinctions | Server aggregate contracts; Excel workbook round-trip and integer-centavo tests. |
| Add/Edit and failed-save retention | Existing RTL flows and browser signed-save failure/retry. |
| Server search and filtered-empty state | Server contract, RTL cursor reset, browser search/clear. |
| Evidence, copy, payment and Unlock | RTL and browser upload/download/reference removal, confirmed copy, cancellation and transitions. |
| Pending Delete, Paid protection and retry | RTL confirmation/failure/retry; browser pay/unlock/delete; server stale/Paid/employee rejection, receipt replay and rollback at five writes. |
| Preserve financial history and evidence | Server retains payment metadata and linked expense; deletion performs no physical deletes. |
| Access, loading/empty/error/retry and responsive layout | RTL role gates; synthetic admin/employee browser checks at 1280px and 390px. |
| No Archive/Restore | Explicit owner decision; browser verifies no Archive action. |
| Regression checks | Upload recovery release: all 621 application tests in 60 files, 227 server assertions, source lint, build and desktop/mobile Playwright pass. Commands and lint exclusions are in the module enhancement history. |

The Dev server deployment and live month/item/Ledger reads are verified. Platform
financial rollback/concurrency/audit checks, real-user direct record/document
security and hosted browser behavior remain unverified. Synthetic browser/server
contracts do not replace those checks. No live payment or test record was created.
