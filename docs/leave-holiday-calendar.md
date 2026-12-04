# Philippine Leave holiday calendar follow-up

Owner request, 2026-12-04: enable **2027 only**, using confirmed Philippine
holidays with a visible pending-Eid warning. Use the existing Dataverse active
policy; no new table, security change or historical-record migration is needed.

## Verified findings

- Proclamation 1427, signed September 8, 2026, declares the 2027 annual list.
  The current JSON's 18 non-working dates for 2027 match that list.
- February 25, 2027 is a **special working day** and must count as a normal
  weekday for this Monday-Friday Leave calendar.
- Eid'l Fitr and Eid'l Adha dates for 2027 await separate proclamations. Their
  dates must not be fabricated from third-party estimates.
- No official 2028 annual proclamation was found in the official-source search
  on December 4, 2026. Later years cannot be certified complete in advance.
- The existing whole-year `complete` guard blocks all 2027 leave because Eid
  declarations are outstanding. A new annual list alone does not resolve that.
- Both server Leave allocation and the legacy Payroll unpaid-leave fallback
  enforce calendar coverage. Persisted per-date allocations must remain
  immutable when a holiday calendar is updated.
- The active Dataverse policy row is configuration data. A managed solution
  pipeline does not automatically migrate its JSON contents.

Sources:

- [Presidential Communications Office: 2027 annual list](https://pco.gov.ph/news_releases/pbbm-declares-2027-regular-and-special-holidays/)
- [Supreme Court E-Library: Proclamation 1427](https://elibrary.judiciary.gov.ph/thebookshelf/showdocs/7/102791)
- [DOLE: 2027 holiday classifications](https://dole.gov.ph/news/dole-sets-guidelines-for-holiday-pay-rules-in-2027/)

## Confirmed behavior

The owner authorized requests in 2027 while Eid declarations are pending and
will update those dates once announced. The 2027 coverage entry retains
`complete: false` and gains `allowRequests: true`. This exception is limited to
2027 in both the server and legacy Payroll fallback. Unknown/incomplete 2028
and later years remain blocked, even if someone sets that flag on them.

The preview returns a warning from the active Dataverse policy state, and Add
Leave displays it without blocking submission. Marking the 2027 calendar
complete clears the warning. Existing current-balance-period, employee dates,
authorization, weekend and confirmed-holiday checks remain in force. This does
not allow advance use of another year's leave credits during the current year.

## Verification checklist

- [x] Verify 2027 dates against official proclamations and distinguish special
  working days from non-working holidays.
- [x] Search official sources for 2028 and later annual declarations; record
  missing declarations as pending, not confirmed dates.
- [x] Record the owner's decision for incomplete-calendar requests.
- [x] Implement the confirmed behavior consistently in Leave allocation and
  the Payroll fallback without recalculating saved allocations.
- [x] Explain pending declarations in affected UI and error states.
- [x] Verify confirmed holidays, working holidays, weekends, multi-day requests,
  half-days, unknown years and immutable historical allocations.
- [x] Run required server/app/browser checks and verify deployment/configuration
  steps for pipeline promotion.

Verification: 713 app tests, 68 server policy checks, 587 additional Leave/server
regression assertions, 104 Edge browser checks, lint, build and diff checks pass.
Build retains its existing bundle-size warning. Both deployment scripts parse,
and the policy updater's live Dev preview and apply succeeded.

Released Leave **1.0.3.23** and the Code App to Dev. The downloaded DLL hash
matches the tested assembly. Dev's active policy now has 2027
`allowRequests: true`, `complete: false`, with existing dates and other years
preserved. The owner's pipeline target was not accessed or changed. Real future
2027 issuance was not performed; its existing current-balance-period restriction
still applies.

## One-time configuration in the pipeline target

Promote the Leave assembly **1.0.3.23** and updated Code App through the normal
solution pipeline. Then, in the target's existing `a365_leavepolicy` row named
`active`, add `allowRequests: true` to the existing 2027 calendar entry:

```json
{ "year": 2027, "complete": false, "allowRequests": true }
```

Preserve the existing policy version, all holiday dates and other years. The
target's Dataverse policy row is not moved automatically by the solution import.
The app's bundled policy changes also align the legacy Payroll fallback.

Alternatively, the included `scripts/leave-schema/update-2027-calendar.ps1`
accepts an explicit `-Environment <target-org-URL>` and `-DataverseCli <CLI-path>`.
It previews by default. `-Apply` backs up and changes only that permission flag,
using an ETag to reject concurrent edits. It checks the existing schema, policy
version, all confirmed 2027 dates and February 25's working-day treatment. It
never creates a policy, replaces holiday dates or changes other years.

When Eid dates are officially announced, add their confirmed dates/names to the
active policy's `holidays` array. Keep `complete: false` while a declaration is
still outstanding. Once both dates and the full calendar are verified, set the
2027 entry's `complete` to `true`; the warning then clears. Review affected saved
requests explicitly: calendar updates do not rewrite their saved allocations.

## Related deployment test feedback

Owner reports tests 2, 3, 5, 7 and 8 complete in the target environment. Auditing
has been enabled there; a successful Ledger financial write has not separately
been reported. Deployment uses a pipeline, so Dev patch scripts are not part of
the normal target promotion workflow.

The Entra picker deliberately queries enabled target-environment `systemuser`
records. An employee may be created without linking a user; self-service access
requires provisioning/linking that user in the target and granting appropriate
access. Tenant directory lookup/provisioning is outside this holiday-calendar
change.
