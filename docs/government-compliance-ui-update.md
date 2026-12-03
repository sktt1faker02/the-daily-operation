# Government Compliance UI update

Owner decisions: 2026-12-02. This updates the existing module described in
[PLANS.md](../PLANS.md) and the [implementation runbook](government-compliance-implementation.md).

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
