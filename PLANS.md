# Planned: Government Compliance Module

Owner-confirmed requirements, 2026-12-01.

> **Word preview correction, 2026-12-03:** the owner reported the download-only
> fallback for a .docx attachment. Add a local read-only DOCX content preview with
> headings, paragraphs, tables and supported embedded raster images. Keep original
> download and existing PDF/image previews. Recognize DOCX by filename as well as
> MIME type, including generic/legacy metadata. Convert inside the browser only;
> block external file access and sanitize generated HTML before displaying it.
> No scripts, external resources or active document links. Show preparing, error,
> retry and empty-content states, retaining Download if conversion fails. Explain
> that this is a content preview and original Word layout may differ. Do not change
> stored attachments, upload rules, schema, roles or payment behavior.

> **Filename columns / Edit-only attachments, 2026-12-03:** show actual saved
> filenames as clickable links in the three attachment columns, like the owner's
> Excel example. Replace generic Open buttons with read-only file previews. Empty
> fields show a dash; incomplete or failed metadata states must be explicit.
> PDF, DOCX and supported raster images preview in the app. Other Office, CSV, email and
> unsupported types offer a download for opening in their usual app; never embed
> executable HTML/SVG. Retrieve file bodies only after selection, release preview
> URLs on close and reuse the visible rows' cached detail metadata.
> Upload, change and reference removal belong in Add/Edit only. Remove the old
> column evidence dialogs and their upload/retry/remove forms. Reference removal
> is staged until Save with retry identities, preserving stored bytes and history.
> Paid items remain read-only; their filename links and View action may show files
> and details without upload controls. This supersedes earlier column-dialog UX.

> **Attachment replacement and layout, 2026-12-03:** add Change attachment and
> Keep current controls directly in Add/Edit. Selecting/cancelling replacements
> writes nothing; Save item applies them. Each field may replace its existing
> active references with one file, including legacy/copy references. Preserve all
> prior binaries, source copies and evidence history. A failed replacement must
> keep the old references active; atomically create the new file and deactivate
> the reviewed old references under existing admin/Pending/concurrency guards.
> Preserve stable retry receipts and reject changed evidence. This supersedes
> earlier instructions to leave Edit and remove references before replacement.
> Use a wider dialog with details and attachment panels side by side on desktop,
> stacked on mobile, shorter help text, filenames shown once, and visible header
> and save/cancel footer while only the body scrolls. No schema/role changes.

> **Attachments in Add/Edit, 2026-12-03:** place the three single-file pickers in
> the Add/Edit compliance item dialog, below Amount Due. Save item saves details
> first, then uploads selected files using their filenames as evidence labels.
> Existing attachments remain visible and are preserved when omitted. Recover
> incomplete original uploads here; use Change attachment for completed/legacy
> references as specified in the later replacement update above.
> Keep the dialog and selections on failure, distinguish a saved item from failed
> attachments, and retry only unfinished work using stable operation identities.
> Do not claim item-save/file-upload atomicity. Columns now provide read-only
> previews; use Edit for management. Preserve Paid protection; no schema change.

> **Single attachment update, 2026-12-03:** each field (Source Document,
> Confirmation Email Link and Payment Receipt) accepts one optional uploaded file,
> up to three per compliance item. Remove URL entry and the File/URL selector.
> Support .eml, Office files, CSV, PDF and images such as JPG/PNG, subject to the
> environment's existing blocked extensions and size limits. Enforce one active
> reference per category on new app/command/native writes. An incomplete upload
> reserves its field and remains retryable. Existing URLs and multiple references
> remain accessible/removable, including on copied historical items; do not delete
> or migrate saved evidence. Direct Add rejects occupied fields; use the later
> Change attachment workflow when replacing a saved file.
> Paid evidence remains read-only until Unlock. This supersedes multiple-entry
> and new-URL requirements below; Dataverse Notes storage remains approved.

> **UI/UX update, 2026-12-02:** the owner requested Payroll-style navigation:
> a year/quarter-filtered list of compliance months, opening a monthly detail
> screen with totals and obligation rows. Include add, edit, delete, Excel export,
> copy, payment and undo-paid (Unlock). Delete is available for Pending Payment,
> including after Unlock; Paid items must be unlocked first. Preserve financial
> history and the existing retained-Ledger behavior. The owner explicitly excluded
> Archive/Restore. See [UI implementation and verification](docs/government-compliance-ui-update.md).

> **Monthly detail refinement, 2026-12-02:** remove the summary cards, totals
> error/retry and informational notice section from the monthly detail screen.
> Use icon-only row actions with accessible labels and hover hints. Overview and
> Excel totals remain available; payment/Unlock/Delete behavior is unchanged.

> **Whole-month deletion, 2026-12-02:** the owner clarified that Delete is also
> required on the month overview. Add an icon beside Export that confirms removal
> of all active items in that month together. Existing Paid protection applies:
> unlock every Paid item first. Preserve audit/evidence/Ledger history, reject a
> changed preview and prevent partial deletion or duplicate retries. No Archive.

> **Upload recovery correction, 2026-12-02:** the player's native Notes batch
> transport rejects uploads for a missing Content-Type header. Use the existing
> secured command API for attachment creation, preserve retries and saved evidence
> references, and offer Retry upload for incomplete original file references after
> reopening the dialog. Retain the approved Dataverse storage and access rules.

> **Evidence category refinement, 2026-12-02:** remove the category selector from
> the evidence dialog. The clicked Source Document, Confirmation Email Link or
> Payment Receipt column determines the category shown and used for new evidence.

> **Evidence footer refinement, 2026-12-02:** remove the bottom Paid on,
> Unlocked on and retained Ledger details from evidence dialogs.

> **Later implementation decisions, 2026-12-01:** the owner requested implementation
> and approved the reviewed Dev schema, server and additive Payroll Admin permission
> scope in `A365_DailyOperations` (`a365`). Pending amounts may be blank; Mark as Paid
> requires an entered amount, including zero or signed values. The owner subsequently
> chose **Dataverse attachments instead of SharePoint**. These decisions supersede
> the original documentation-only boundary, unresolved blank-paid question and
> SharePoint-specific requirements below. Use the existing Dataverse Notes attachment
> facility on Compliance Evidence, with immutable stored binaries and independent
> copied references; no SharePoint site/connection or third custom business table.
> The owner will add Payment Type choices later; retain the useful setup state
> and do not seed temporary options or records for testing.
> See [implementation and verification](docs/government-compliance-implementation.md)
> and [module history](Government-Compliance-Enhancements.md) for actual delivery status.

This plan replaces the previous contents of PLANS.md. The current task is
**documentation only**: no application code, schema, roles, connections, flows,
records, imports or deployments are changed. Existing Payroll, Leave and Ledger
implementations remain outside this documentation change.

## Purpose and scope

Add a separate **Government Compliance** module to The Daily Operation. It replaces
the manually maintained Excel checklist described in `Daily Ops - Government
Compliance Reqs 1.docx`, using the owner's subsequent answers as the latest rules.

The module organizes monthly lists of government filing/payment obligations and
supporting evidence for BIR, SSS, PhilHealth (PHIC) and Pag-IBIG (HDMF). It can hold
monthly, quarterly or annual obligations without calculating statutory schedules.
The admin manually enters the details and records payments made outside the app.
No government submission, payment execution or government-system API integration
is included. The internal Ledger integration below is required.

## Instructions for the implementing AI

This document is the implementation handoff. Do not rely on an earlier chat or
access to the original Word document; its requirements and the owner's later
decisions are reproduced here. Read this entire file and the repository's
AGENTS.md, DESIGN.md and relevant local skills before implementation.

- Table creation is part of the future implementation, not something already
  completed. Expect **two new business tables**, plus a relationship/column on
  the existing Ledger table. The complete proposed field inventory is below.
- Separate owner-confirmed behavior from proposed technical names and limits.
  Discover live metadata before creating/reusing anything; do not assume a display
  name is a logical name or that an old release document proves today's schema.
- The current request authorizes writing this plan. A later implementation request
  and applicable repository instructions determine authorized environment changes;
  this document alone is not permission to deploy, modify roles or import data.
- Do not resume or deploy the earlier Leave work as part of this module.
- Do not mark the module complete merely because React screens build. It requires
  actual tables, generated data sources, server protections, Ledger integration,
  SharePoint setup and successful acceptance checks in the authorized environment.
- The unresolved-dependencies section is mandatory. In particular, Paid with a
  blank amount is not an established business rule; do not invent its treatment.

## Complete proposed Dataverse schema

The following are **proposed new names**, not claims of existing metadata. Use the
existing solution/publisher after verifying them. If an equivalent table or column
already exists, inspect it and report a compatible reuse rather than creating a
duplicate. Record actual logical/schema/entity-set names and choice values after
provisioning; regenerate services with supported platform tooling.

Historical project references identify solution `A365_DailyOperations`, publisher
prefix `a365`, and Dev `https://org9a7651f0.crm5.dynamics.com` (environment
`b58b083e-d27d-eabd-a143-2a49dcb9d89a`). Reconfirm these against the selected target;
do not use these historical identifiers to infer deployment authorization.

### Table 1: Government Compliance

Proposed logical name: `a365_governmentcompliance`. Organization-owned: these are
company obligations managed by Payroll Admin, not employee-owned personal records.
Enable supported auditing and optimistic concurrency. Names/types below are the
intended creation specification, subject to metadata validation and authorization.

| Display column | Proposed logical name | Type | Rules and copy behavior |
| --- | --- | --- | --- |
| Compliance ID | Platform primary ID | GUID | New identity for every created/copied item. Discover its generated logical name. |
| Name | `a365_name` | Primary name, text | Server generates a readable title from the agency/type/list month; no additional mandatory free-text business input. Use a verified text length sufficient for configured labels. |
| Year | `a365_year` | Whole Number | Required organizational list year, valid for the supported date range; use the target year when copied. |
| Month | `a365_month` | Whole Number | Required organizational list month, 1-12; use the target month when copied. Not a statutory period-covered field. |
| Government Agency | `a365_governmentagency` | Single-select Choice | BIR, SSS, PHIC / PhilHealth, HDMF / Pag-IBIG. Resolve actual numeric values from metadata. Copy unchanged. |
| Payment Type | `a365_paymenttype` | Single-select Choice | Owner supplies options manually in Dataverse. No seeded form codes, hardcoded option values or in-app option editor. Copy unchanged. |
| Due Date | `a365_duedate` | Date Only | Admin-entered single date. Copy the exact date; no automatic month shifting. |
| Amount Due | `a365_amountdue` | Nullable Decimal | Optional; zero and signed values supported. Match verified Ledger numeric precision/range for exact posting; historical Ledger specification is two decimals and +/-1,000,000,000. Verify before setting metadata limits. Do not silently round or coerce null. Copy exactly. |
| Status | `a365_compliancestatus` | Single-select Choice | Exactly Pending Payment and Paid. Explicitly set Pending Payment for new/copied items, regardless of metadata default. Server controls transitions. |
| Payment Date | `a365_paymentdate` | Date Only | Actual payment date supplied/reviewed in Mark Paid confirmation, separate from Due Date and action timestamp. Clear on copy. |
| Paid By | `a365_paidby` | Lookup to `systemuser` | Server sets the initiating admin on confirmed payment. Clear on copy. |
| Paid On | `a365_paidon` | UTC Date/Time | Server sets when Mark Paid succeeds. Clear on copy. |
| Unlocked By | `a365_unlockedby` | Lookup to `systemuser` | Server sets on confirmed Unlock. Clear on copy. |
| Unlocked On | `a365_unlockedon` | UTC Date/Time | Server sets on confirmed Unlock. Clear on copy. |
| Copied From | `a365_copiedfrom` | Lookup to this table | Null for ordinary manual creation; points to the source item for a copied item. Restrict source deletion, with no cascading deletion of financial records. |
| Copy Operation ID | `a365_copyoperationid` | Text, 36 characters | Technical field: stable GUID for one confirmed copy attempt, retained across uncertain retries. Not an editable business field. New operation for a deliberate additional copy. |

Use native Created On/By, Modified On/By and row version; do not add duplicate
custom creation/modification columns. Record repeated payment/unlock history in
supported Dataverse auditing and durable operation evidence, not only the latest
Paid/Unlocked fields. Do not add an Is Locked column or third status: Paid determines
read-only behavior. Preserve last-payment evidence on Unlock; replace current
Paid fields only after re-payment commits. New copies clear all payment evidence
fields above even though their uploaded/URL evidence references are copied.

The app supplies Year, Month, Name and Pending Payment on ordinary creation.
Amount and attachments are not required for saving a pending item. Agency, Payment
Type and Due Date are normal business-entry fields; explain missing setup/values
clearly. Agency must be known before posting to determine the Ledger category.
Do not add a separate approval, filing-frequency or period-covered column.

### Table 2: Compliance Evidence

Proposed logical name: `a365_complianceevidence`. Organization-owned, with the same
admin access boundary. One row represents one file reference or one URL, never a
binary embedded in Dataverse. Enable supported auditing/concurrency.

| Display column | Proposed logical name | Type | Rules and copy behavior |
| --- | --- | --- | --- |
| Evidence ID | Platform primary ID | GUID | New identity per evidence record, including a copied reference. Discover its generated logical name. |
| Name | `a365_name` | Primary name, text | Human-readable file/link label. Copy the label. |
| Compliance Item | `a365_complianceitem` | Required lookup to Government Compliance | Parent item. A copied evidence row links to the new target item, not the original. Restrict deletion; no automatic physical-file deletion. |
| Evidence Category | `a365_evidencecategory` | Single-select Choice | Exactly Source Document, Confirmation Email, Payment Receipt. All categories accept both supported reference types. |
| Reference Type | `a365_referencetype` | Single-select Choice | Uploaded File or URL. One reference kind per row. |
| URL | `a365_url` | URL/text reference | External URL for URL rows; supported SharePoint open link for uploaded files. Preserve full supported URLs and validate format. Never store an expiring upload token as the permanent reference. |
| File Name | `a365_filename` | Text | Original filename for uploads; nullable for URL-only references. |
| File Type | `a365_filetype` | Text | MIME/content type for uploads; nullable for URL-only references. |
| File Size | `a365_filesize` | Numeric whole-byte count | Nullable for URLs. Select a platform-supported numeric representation matching verified upload limits; do not introduce an arbitrary business file-size policy. |
| SharePoint Site ID | `a365_sharepointsiteid` | Text | Verified site identifier for uploaded files; nullable for URL-only references. |
| SharePoint Library ID | `a365_sharepointlibraryid` | Text | Verified library identifier for uploaded files; nullable for URL-only references. |
| SharePoint File ID | `a365_sharepointfileid` | Text | Stable connector-supported file identifier. Do not assume it is an integer or reuse a display filename as identity. Nullable for URL-only references. |

Use native Created/Modified actor/time columns and row version. Discover appropriate
string capacities from actual connector identifiers and supported URL lengths before
provisioning; never truncate a saved identifier. URL-only references need no upload
and leave file-specific metadata null. Uploaded-file references require sufficient
verified SharePoint identifiers to reopen the saved file reliably.

The copied parent item's Copied From relationship establishes provenance for its
carried-over evidence. Copy reference records and their values; reuse the same
SharePoint file where permitted. Renaming/removing one reference must not rename,
delete or change another item's physical evidence. There is no Dataverse File
column or separate attachment table in this two-table design.

### Existing Ledger: relationship and reused columns

Do not create a new Ledger table. Historical implementation identifies the existing
table as `a365_ledgertransaction`; verify its actual schema and protections first.

| Change | Specification |
| --- | --- |
| Compliance Item lookup | Proposed new logical name `a365_sourcecompliance`, referencing Government Compliance. Null on existing manual/payroll Ledger rows; populated on compliance-generated rows. Restrict source deletion and disable cascading financial deletion. |
| Existing source key | Reuse the existing `a365_sourcekey` and its verified active uniqueness enforcement. Proposed compliance key: `GC/<compliance GUID>`, distinct from existing payroll `periodGUID/employeeGUID` keys and within the historically documented 73-character capacity. Preserve existing keys. |
| Existing financial columns | Reuse Date, direction, amount, category, description, optional receipt/reference and supported posted actor/time fields. Compliance direction is Debit; preserve signed amount. No invented receipt number. |
| Existing financial operation infrastructure | Reuse/extend supported Ledger transaction, revision, coordination and operation-receipt mechanisms through a business boundary. Do not bypass direct-write guards or mislabel compliance as payroll. Review the actual contracts before extending them. |

Audit every Ledger assumption that a linked source must be payroll: source-key
parsing, selected/projected columns, manual edit validation, source details/links,
guards, operation fingerprints, deletion/recreation, exports and totals. Add an
explicit compliance-source branch. A compliance lookup does not imply a payroll
period/employee/entry. Preserve existing manual-entry rules and existing payroll
keys/behavior; allow compliance zero/signed postings through their validated source
path rather than weakening all manual Ledger validation.

Relationship cardinalities:

- Government Compliance **1 -> many** Compliance Evidence rows.
- Government Compliance **1 -> zero or one effective linked Ledger row**, enforced
  by source uniqueness on the server; a lookup alone is not a one-to-one constraint.
- Government Compliance **1 -> many copied items** through the optional self-lookup.
- No separate agency, payment-type, month-header or status table is requested.
  No new payment-history table is required when existing audited operation evidence
  meets the requirements. If additional technical tables are actually necessary,
  explain why and obtain applicable authorization before increasing the count.

Allow non-admin users no new-table access. Define exact Payroll Admin privileges
and server impersonation against actual metadata during security design. The role
does not receive permission to bypass financial guards or gain System Administrator
capabilities. Do not add app deletion of paid/source financial records.

## Confirmed behavior

### 1. Navigation and access

- Add a dedicated **Government Compliance** sidebar section and module page.
- Use the existing **Payroll Admin** role. One admin is the intended operator;
  no employee view, additional approver role or approval queue is required.
- Enforce access on routes, server commands, direct Dataverse requests and
  SharePoint documents. Sidebar hiding alone does not enforce authorization.
- Keep the module separate from Payroll, Leave and Ledger; communicate with Ledger
  through a business service/server command boundary.

### 2. Monthly lists and fields

The admin selects a year/month, views its list, adds items and edits pending items.
The year/month identifies the organizational list, not an additional statutory
period-covered field. Each item has one Due Date; deadline ranges and automatic
quarter/year coverage calculations are excluded.

| Field | Required behavior |
| --- | --- |
| Government Agency | Choice: BIR, SSS, PHIC / PhilHealth, HDMF / Pag-IBIG. |
| Payment Type | Dataverse Choice. The owner manually creates the options in the backend. Read the actual configured labels/values; do not seed or hardcode a list of forms or build a choice-maintenance screen. |
| Due Date | One date entered by the admin. No statutory deadline calculation. |
| Source Document | Multiple uploaded files and/or URL references. |
| Amount Due | Optional admin-entered numeric amount; apply the flexibility rules below. |
| Confirmation Email Link | Multiple URL references and/or uploaded files, including saved email files. |
| Payment Receipt | Multiple uploaded files and/or URL references. |
| Status | Exactly **Pending Payment** and **Paid**. New and copied items start Pending Payment. |

- No For Approval, Ready, Locked, Not Applicable or additional business status is
  introduced. Paid locking is behavior, not a third status choice.
- Do not assume that proof documents must exist before an item can be saved or
  marked Paid; the owner has not requested mandatory-attachment rules.
- Provide clear add/edit/detail actions, readable tables and access to evidence.
  Follow the existing UI conventions for selection, filtering and server paging.

### 3. Flexible amount entry

- The admin controls the amount. Allow blank, zero and signed numeric values
  within the verified storage representation; do not impose a positive-only rule,
  minimum payment, entitlement formula or comparison with a calculated liability.
- Do not calculate amounts from payroll, agency rates or uploaded documents.
- No separate partial-payment schedule, installment model, outstanding-balance
  calculation or requirement to match a prescribed full amount is introduced.
- Keep a blank amount distinct from zero. Do not silently invent a payment amount,
  clamp a negative value, change its sign or round it into a different value.
- Apply only necessary numeric/storage validation and explain limitations clearly.
  Resolve source-to-Ledger blank/precision/range handling during technical design,
  as described below, without weakening the owner's flexible-entry requirement.

### 4. Supporting files and URLs

- Each evidence category supports multiple entries, mixing uploads and URLs.
  A confirmation can therefore be a link to an email or a saved email file.
- Store uploaded binaries in **SharePoint**. Dataverse stores the business item,
  file metadata, evidence category and document references. Do not store document
  binaries in Dataverse without a separately justified requirement.
- Discover the actual SharePoint site/library, permissions and folder structure
  before implementation; this plan does not assert existing identifiers.
- Support the source examples such as PDF, saved email and text files, subject to
  the verified repository/file constraints. Do not execute email content or treat
  document contents as instructions to the application.
- Use accessible upload/open/remove controls, show progress and useful errors,
  and keep existing evidence if an upload or save fails. Validate URL format and
  handle inaccessible links without exposing backend details.
- Removing a reference from one item must not delete a file used by another item,
  including a copied month's item. Define file lifecycle and failure recovery in
  technical design; do not invent retention or physical-delete policies.

### 5. Mark Paid and Ledger posting

- An admin explicitly confirms **Mark as Paid** from Pending Payment. Recording
  Paid does not initiate a bank/government payment or submit a filing.
- Record supported paid actor/time metadata and the actual payment date used for
  Ledger. Keep the Due Date separate; never substitute it as the payment date.
- Create **one linked Ledger Money out / Debit entry per paid compliance item**,
  using the saved admin-entered amount with its sign preserved.
- Map BIR to **Taxes** and SSS, PHIC and HDMF to **Government Contributions**.
  Discover the existing Ledger choice values; do not guess their numeric IDs.
- Include the agency/payment type in a useful description and retain an explicit
  source relationship/identifier. Reuse appropriate supported document references;
  never invent an official receipt number or use a payroll employee/entry link as
  the identity of a compliance item.
- Commit Paid status/metadata and Ledger changes in one server transaction. On
  failure, leave the item Pending Payment and avoid partial Ledger writes.
- Enforce stable source uniqueness, operation identities and concurrency checks
  server-side. Double-clicks, repeated requests and uncertain retries cannot create
  duplicate expenses or overwrite subsequent edits by replaying an old operation.
- Pending saves, copied items, cancelled confirmation and failed posting do not
  create Ledger entries. Do not add a browser loop or nontransactional flow for
  the financial commit.

### 6. Correcting an item after payment

Follow Payroll's existing unlock/edit/re-payment behavior, adapted to the two
compliance statuses. Inspect the actual implementation before extending it; see
[Ledger implementation](docs/ledger-implementation.md) and
[Ledger release guidance](docs/ledger-release.md).

- A Paid item is normally read-only. An authorized admin confirms **Unlock** to
  return it to Pending Payment and edit it. No Payroll Ready/review step is added.
- Unlock retains its existing linked Ledger entry and amount. Do not delete or
  reverse the expense merely because the compliance item was reopened.
- Show that the linked source has been reopened so the retained Ledger amount is
  understandable while the admin is editing.
- Saving edits while pending does not yet resynchronize the retained Ledger row.
- Marking the corrected item Paid again updates the same linked Ledger row from
  the saved compliance values, or recreates it if it was deleted, using the new
  actual paid date and appropriate agency category.
- As in Payroll re-payment, explain in the Mark Paid confirmation that linked
  Ledger values can replace manual Ledger edits; retain audit history and avoid
  creating an additional expense for the same compliance item.
- Preserve supported original/change/paid/unlock actor/time metadata. This does
  not authorize deleting financial history or changing Payroll's own lifecycle.

### 7. Copy from a previous month

Use the same user-facing pattern as copying an employee payroll period: select
an existing source year/month and a target year/month, then load the prior items
for review and minor modification.

- Copy all source compliance items, including their agency, payment type, Due
  Date, amount (including blank/zero), document/file references and URLs.
- Preserve copied values as entered; do not automatically recalculate amounts or
  shift Due Dates. The admin reviews and edits the target month's values.
- **Always reset Status to Pending Payment**, even if the source item was Paid.
- Create independent item identities and new creation metadata. Do not copy the
  source's Ledger linkage, operation receipts or Paid/Unlock metadata. This is the
  deliberate exception to copying the prior item's entered business data.
- Copied receipts and confirmation evidence remain available because the owner
  requested all prior data. They are carried-over evidence, not proof that the
  target month's obligation has been paid; make their source provenance clear.
- Copying creates no Ledger entry. Only an explicit subsequent Mark Paid records
  a new expense for a target item.
- Editing a copied item or its evidence references must not alter the source
  month. Do not duplicate physical files unnecessarily when safe independent
  references to the same SharePoint file satisfy the copy.
- Confirm source and destination; item-count preview is optional and the source
  is validated internally on direct confirmation. Preserve existing target items;
  do not silently overwrite them. Prevent double-submit/retry duplication, and
  make deliberate additional copies explicit and reviewable.

### 8. Backend entry and exclusions

- No Excel/history import feature or import run is requested. The owner will enter
  or load records directly in Dataverse when needed.
- Discover/configure and document the fields, relationships and choices needed
  for backend entry. Backend access must preserve the same Paid/Ledger invariants;
  direct entry must not bypass source uniqueness or create a Paid record without
  its required posting. Reconcile separately any existing Paid records that were
  loaded before those protections were active; do not auto-post history now.
- No reminder/notification automation, government API, automatic filing calendar,
  email sending, approval workflow or separate payment gateway is in this scope.
- No unrelated Payroll, Leave, Ledger category or calculation changes are included.

## Technical design and implementation boundaries

Before implementation, inspect the affected routing, UI, services, server guards,
actual metadata and existing Payroll copy/paid-correction paths. Translate every
criterion below into targeted UI/server/security checks before editing app code.

- Follow [AGENTS.md](AGENTS.md), [DESIGN.md](DESIGN.md) and the project architecture.
  Use Component -> Hook -> Service -> Dataverse, existing clients/generated
  services and TanStack Query for server state. Do not hand-edit generated files
  or introduce another database.
- Discover actual schema/logical names, choices, relationships and privileges.
  New compliance/evidence schema and a supported Ledger source link are expected
  design work, not assertions that those structures already exist. Present the
  exact changes for authorization before changing schema or security roles.
- The owner creates Payment Type choices manually. Document the steps and refresh
  data-source metadata with supported tooling once those choices exist.
- Confirm SharePoint destination and connector availability. Document operations
  may use Power Automate where justified, with failure handling, but do not add
  government integrations or place the financial Ledger commit in a flow.
- **Amount interoperability:** existing Ledger code validates numeric amounts,
  precision and range and rejects missing values. Determine the compatible design
  for optional compliance amounts, including Paid items, before implementing that
  path. Do not silently turn blank into zero, omit a required posting, impose
  positive-only entry or claim the existing Ledger already supports every case.
  Report any remaining business decision needed after the actual design review.
- Keep evidence operations recoverable across Dataverse/SharePoint failures;
  do not claim cross-service atomicity. Keep financial posting atomic in Dataverse.
- Discover supported auditing and the direct-write protection needed for backend
  entry, Mark Paid and Unlock. Do not weaken existing Payroll/Ledger guards or
  grant ordinary admins System Administrator privileges.
- Preserve form values on failure, prevent duplicate submits and show saving,
  loading, success, empty, filtered-empty, error and retry states. Use labelled
  fields, keyboard-accessible dialogs and textual statuses on desktop/mobile.
- Implementation/release require targeted tests, full npm test, npm run lint,
  npm run build, relevant Playwright checks and supported server checks. Report
  live security/concurrency checks that cannot be performed.

## Concrete implementation handoff

### Repository entry points to inspect

These paths are known repository references, not permission to replace their
architecture. Recheck the current checkout before editing:

- `src/router.tsx`: routes and access wrappers. Locate the actual sidebar/navigation
  configuration from its imports before adding the dedicated section.
- `src/lib/power/data-client.ts`: existing platform client boundary.
- `src/features/payroll/services/payroll-period-service.ts`, especially
  `copyFromPreviousCutoff`: reference for the user-facing copy pattern. Compliance
  copies its own fields/evidence and resets Paid; do not copy Payroll calculations,
  eligibility filters or its overwrite-existing-entry behavior into this module.
- `src/features/payroll/period-status.ts` and
  `src/features/payroll/hooks/use-payroll-status.ts`: existing lifecycle/access
  patterns. Compliance still has only its two confirmed statuses.
- `src/features/accounting/ledger/ledger-service.ts` and
  `plugins/A365.Ledger.Plugins/LedgerCommand.cs`: actual Ledger operations,
  source-identity assumptions, operation fingerprints, category resolution,
  revision/locking and source/direct-write guards.
- `docs/ledger-release.md` and `docs/ledger-implementation.md`: background and
  earlier metadata evidence, to verify against the target environment.
- Follow the relevant entries under `.agents/skills/` for Code Apps data sources,
  Dataverse schema/security/solutions and SharePoint connector setup. Discover
  callable tools rather than assuming a skill provides an authenticated connector.

Suggested module boundary: `src/features/government-compliance/`, with a routed
page in `src/pages/`, functional React components, TanStack Query hooks, a business
service and generated data services. Names of new source files may follow current
repository conventions; business rules belong outside presentation components.

### Page, actions and states

1. Open Government Compliance as an authorized admin. Default the organizational
   Year/Month selector to the current Asia/Manila month; load saved items using
   server filters and deterministic Due Date/ID ordering with bounded paging.
2. Render the eight specified business columns and an Action column. Evidence
   cells open their category's files/URLs rather than displaying binary data in
   the grid. Large histories must not be loaded into browser state in full.
3. Add/Edit uses labelled agency/type/date/amount controls and the three evidence
   groups. Amount can remain blank. Preserve values on errors. Do not expose raw
   numeric choice codes or technical IDs as product controls.
4. Pending items offer Edit and Mark as Paid. Paid items offer View and Unlock;
   data/evidence changes require reopening first. Read-only evidence links can be
   opened while Paid. No separate Ready/approval action is introduced.
5. Mark Paid confirmation displays the source, entered amount including a clear
   blank/zero distinction, agency category, payment date and Ledger impact. It
   explains replacement/recreation on re-payment. No new payment is executed.
6. Unlock confirmation explains that the existing Ledger amount remains while
   edits are pending. Show the reopened condition in item/Ledger source details
   without introducing another compliance status.
7. Copy dialog chooses source and target Year/Month. Preview is optional; the
   user may confirm directly without opening the source month. Confirmation
   validates the source internally and carries data/evidence over as Pending Payment.
   Empty source produces a useful empty state, not an invented blank item.
8. Missing Payment Type options or missing document setup produces useful setup
   guidance. Never invent options, silently drop attachments, show an unverified
   empty list as success or let repeated clicks submit the same operation twice.

### Server workflows and durable retry

The following are required operation contracts, not assertions that these API
commands already exist. Choose actual command names after inspecting the existing
server boundaries and generate any required Custom API services with platform tools.

**Save pending item/evidence:** authenticate and authorize the admin, check current
row version and Pending Payment status on the server, validate supplied choice
values/references and persist the change. Native/bulk/upsert requests cannot change
a Paid item or its evidence without the authorized Unlock path. A standard business
save cannot forge Paid/Unlocked metadata or a Ledger source identity.

**Mark Paid:** use a stable operation GUID, selected item/version/payment date and
a fingerprint of the reviewed inputs. Verify the admin and current source state,
then participate in the existing Ledger lock/revision/operation-receipt strategy.
Resolve category from verified agency metadata, create/update the unique compliance
Ledger row and set Paid metadata atomically. Return the committed source/Ledger IDs
and versions. On uncertain response, check the receipt/state before retrying with
the same operation identity. Re-payment after edits is a new operation; replay of
an earlier receipt must return its prior result without overwriting later changes.
Do not perform a nested ExecuteTransaction request inside a synchronous plugin.

**Unlock:** verify current Paid status/version/admin, confirm impact, record the
unlock actor/time and move to Pending Payment. Leave the linked Ledger row and its
amount intact. Preserve supported prior paid evidence in the record/audit history.

**Copy month:** use a stable operation GUID plus source/target Year/Month. Read all
source items/evidence with server paging; create new target item/evidence identities
and the required field resets. Use Copy Operation ID and Copied From to find the
result of a retry rather than copying it again. Define and verify an alternate key
or equivalent transactional uniqueness for operation + source item. A deliberate
new copy uses a new operation ID. Use deterministic evidence identities or an
equivalent idempotent reference-creation strategy. Never overwrite a target's later
manual edits during a retry. Enforce a verified transaction/work limit and either
commit the defined copy atomically or design durable, visible recovery before
claiming larger copies are supported; no silent partial success or browser-only
work queue. Explain any additional technical persistence needed before adding tables.

**Evidence upload/reference lifecycle:** upload through the configured SharePoint
connector, then save a verified Dataverse reference. If either side fails, report
the actual result and permit recovery; do not pretend both services rolled back
together. Never re-upload on an uncertain retry without checking the existing file
identity. Removing a reference does not authorize physical deletion of a shared
file. In-app choice changes or a second document storage system are out of scope.

After successful mutations, invalidate only affected item/month, evidence and Ledger
queries/totals. Do not duplicate fetched collections in Zustand or call UI components
across Payroll/Compliance/Ledger domains to share business operations.

### Setup dependencies and remaining decisions

These must be resolved by evidence or explicit owner input. Do not bury them as
implementation assumptions or mark affected acceptance criteria complete early.

| Dependency | Required action / completion evidence |
| --- | --- |
| Target environment and authorization | Read current platform configuration/auth profiles and verify the intended solution/publisher/environment. Record what changes the owner authorized; do not deploy to Production by inference. |
| Actual tables/columns/choices | Inspect metadata, compare the proposed inventory, provision authorized missing schema in the verified solution and record exact returned names/values. No hand-edited generated files or invented solution XML. |
| Payment Type choices | Give the owner the precise column/setup steps after discovery. The owner supplies the actual options; then refresh generated metadata and verify configured labels in the UI. Do not seed screenshot form numbers. |
| SharePoint destination | Discover/confirm site, library and folder convention; verify connector connection and actual admin access. Do not invent IDs or claim uploading works before an authorized end-to-end check. |
| Paid with blank amount: unresolved business case | Pending rows must accept blank. Existing Ledger code requires a numeric amount. Before implementing this particular Paid transition, obtain the owner's rule for a blank amount. Do not silently use zero, skip the Ledger entry, relax all Ledger validation or require an amount as an unapproved business rule. Continue independent schema/UI work, but report this transition blocked until resolved. |
| Numeric and reference limits | Verify current Ledger precision/range, SharePoint identifier formats and supported URL/upload limits, then set compatible column capacities. Report conflicts instead of silently truncating/rounding or inventing statutory rules. |
| Audit/security/server registrations | Document the actual role privileges, auditing, native-write/bulk guards, API contracts and registration settings. Verify direct/team role access, source immutability and SharePoint document isolation with real accounts when available. |
| Owner backend entry | Document how to create pending items/evidence directly and how supported payment transitions are invoked. Do not let native Paid writes bypass transactional Ledger posting or automatically import/post existing history. |

### Minimum verification examples

- A new December item has Pending Payment status, no Paid fields and no linked
  Ledger row. Saving blank/zero/signed amounts does not calculate another amount.
- Paying BIR for 7,600 produces one Taxes Debit of 7,600 on the actual payment
  date. SSS/PHIC/HDMF payments map to Government Contributions. A supported zero
  or negative amount is preserved exactly under the reviewed numeric contract.
- Fail each financial write in turn: source status/metadata, Ledger row and receipt
  all remain consistent. Two concurrent payment attempts produce at most one
  effective linked expense. Receipt replay after a later manual Ledger edit does
  not overwrite that edit.
- Unlock the 7,600 item, edit it to 8,000 and save: Ledger stays 7,600 while pending.
  Mark Paid again: the same source-linked row becomes 8,000. If the admin deleted
  that row, re-payment recreates one row, not two.
- Copy a paid February item with amount 7,600, a February Due Date, one source PDF,
  two email references and one receipt into March. March receives a new pending
  item, the same entered amount/date and four independent evidence references;
  it has no February Paid metadata or Ledger linkage. February is unchanged.
- Edit March's amount/date and remove one reference: February's values and
  physical SharePoint files are unchanged. A copy retry with the same operation
  ID does not add items or evidence, including after a lost successful response.
- Ordinary employees cannot open this module, retrieve item/evidence records,
  open restricted SharePoint documents, invoke payment/unlock/copy commands or
  bypass status protection with direct/bulk/upsert requests.
- Verify empty month, no configured payment types, inaccessible URL/file, upload
  failure, stale edit, cancelled confirmation and failed/retried posting on desktop
  and mobile. Failed operations retain entered values and expose useful errors.

## Acceptance and verification checklist

All items are future implementation checks; none is claimed complete by this plan.

- [ ] GC-01: Payroll Admin can open the new Government Compliance section; employees and unauthorized direct requests cannot access items or documents.
- [ ] GC-02: Admin can select a year/month, add/edit pending rows and view all specified fields. Due Date is a single date, independent of the organizational month; no additional period-covered or deadline formula is introduced.
- [ ] GC-03: Government Agency has the four agencies; Payment Type displays the owner's actual backend-created choices without a hardcoded list or app choice editor. Empty/missing choice configuration has a useful setup state.
- [ ] GC-04: Amount entry accepts blank, zero and signed numeric values within the agreed representation without invented positive/full-payment rules. Blank remains distinct from zero; the reviewed Ledger interoperability design is tested.
- [ ] GC-05: Each evidence field accepts one optional uploaded file and no new URLs, with Office/CSV/PDF/email/image support subject to environment restrictions. App and server reject additional active references per category; incomplete uploads remain retryable. Legacy evidence stays accessible and is not migrated/deleted. Verify upload/download/removal and Paid protection; binaries use approved Dataverse Notes storage.
- [ ] GC-06: Status choices are exactly Pending Payment and Paid. New/copied items are pending; marking Paid requires confirmation, records supported payment metadata and makes the item read-only until authorized Unlock.
- [ ] GC-07: Mark Paid atomically creates one linked Debit entry using the entered amount and actual payment date, with BIR mapped to Taxes and other agencies to Government Contributions. Pending/cancelled/failed actions create none; no real payment or government filing is executed.
- [ ] GC-08: Posting failure rolls back both status/metadata and Ledger writes. Concurrent requests, double-submit and timeout-after-commit retry cannot duplicate expenses or replay over subsequent manual edits.
- [ ] GC-09: Unlock returns Paid to Pending Payment while preserving the Ledger amount. Editing does not resynchronize until Mark Paid again; re-payment updates/recreates the linked row rather than adding another expense, with confirmation and audit history.
- [ ] GC-10: Copy loads all prior business values and evidence into the target month, preserving original dates/amounts while resetting status and payment/linkage metadata. Source items remain unchanged; copied items post nothing until explicitly marked Paid.
- [ ] GC-11: Copy confirmation identifies source/target; count preview is optional and direct confirmation validates the source internally; existing target items are preserved and uncertain retries do not duplicate the copy. Copied file references remain independent and cannot delete source/shared evidence.
- [ ] GC-12: Direct backend entry follows documented schema/choice requirements and cannot bypass Paid/Ledger protections. No import, historical posting, reminders, approval queue or government integration is introduced.
- [ ] GC-13: Loading/empty/error/retry states, accessible forms/dialogs, responsive tables and readable numeric/status formatting pass relevant desktop/mobile browser checks.
- [ ] GC-14: Payroll, Leave and existing Ledger financial behavior remain correct; targeted/full tests, lint, production build and relevant server/Playwright checks pass. Record release evidence and all unresolved live verification limits.
- [ ] GC-15: Provision the two authorized business tables and the Ledger source lookup from the inventory, verify actual relationships/choice metadata/concurrency/auditing, regenerate data sources and document the owner's Payment Type/backend-entry setup. No supporting table or schema difference is introduced without explanation and applicable authorization.

## Delivery sequence

1. **Design review:** Discover schema, document storage and existing Ledger/payroll
   behavior. Resolve the optional-amount posting representation and report exact
   metadata, privileges and manual setup steps before dependent implementation.
2. **Implementation:** After authorization, extend existing module boundaries,
   implement server financial/access protections and execute GC-01 through GC-15.
3. **Release:** Deploy only within the authorized environment/scope, refresh
   generated metadata using supported tools and verify real Admin/Employee access,
   SharePoint permissions, financial rollback/retry and Paid correction behavior.

This document does not deploy or change the previously implemented Leave update.
