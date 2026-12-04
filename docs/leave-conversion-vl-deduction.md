# Paid conversion VL deductions - 2026-12-04

Owner request: Mark as Paid must automatically deduct converted days from
available VL. Confirmed owner decision: Unlock retains that deduction; a corrected
re-payment applies only the difference. This supersedes earlier no-credit-change
statements in [conversion history](leave-conversion-unlock.md).

## Verification checklist

- [x] Payment appends an auditable, conversion-linked VL movement and posts cash
  Ledger/paid snapshot in the same server transaction. Failure rolls back all.
- [x] Deduct exactly the accepted converted days. Zero/inactive payouts deduct
  zero; SL and other employees/years remain unchanged. Retries deduct once.
- [x] Unlock retains the linked deduction. The editable conversion includes its
  own retained days in capacity; re-payment neither shrinks nor deducts twice.
- [x] Lower corrected days append a restoration; higher days append only the
  added deduction after available-VL checks. History is never overwritten/deleted.
- [x] Balance Refresh uses the retained linked consumption even while unlocked,
  and does not subtract the same conversion a second time.
- [x] Admin/personal balances, history and leave-allocation previews reflect the
  credit movements. Paid rows preserve original payout values and show remaining
  VL separately. Client invalidation is scoped to affected balance year/history.
- [x] Direct credit writes, unrelated commands and malformed conversion movements
  remain blocked. Only validated payment can append these movements.
- [x] Legacy re-payment cannot silently deduct again if Refresh may already have
  included that unlinked conversion; ambiguous legacy history requires review.
- [x] Targeted/full tests, server/guard/Refresh checks, relevant browser checks,
  lint and build pass. Record deployment and live verification limits.

## Data and integration

Live metadata confirms existing `a365_leavecredittransaction` supports signed
`a365_days`, VL pool (749910000), Cash conversion (749910004), Restoration
(749910003), and `a365_cashconversion` lookup to the conversion detail. No schema,
generated-source, security-role or alternative database change is needed.

Append-only movements have deterministic IDs and transaction keys containing
header GUID, reviewed payment version and detail GUID. The linked signed sum is
the retained consumption. Payment uses current VL plus this conversion's retained
consumption as its available capacity, then appends only prior-consumed minus
new-converted days. Native Created actor/time and descriptive notes retain audit.

Refresh preserves its existing earned-VL/paid-leave rules. For newly tracked
conversions it uses retained movement consumption, independent of the editable
header's current Paid state or pending day edits. Legacy conversions keep their
existing Refresh treatment. Legacy history with a Refresh at/after its last
payment snapshot is blocked from blind first-time deduction on re-payment.

Read-only inspection found no conversion-linked credit movements in Dev. Recent
credit Refresh records predate the shown payment, but this release does not
retroactively change already-paid records or run a data migration. New confirmed
payments/re-payments apply the new behavior; real reconciliation requires its
normal explicit confirmation. No real conversion is paid/unlocked for testing.


## Verification

All 700 app tests and lint pass. The production build passes with the existing
large-chunk warnings. Server suites pass: 325 Ledger/nested integration assertions,
91 conversion core, 16 balance, 23 employee load, 23 Refresh, 9 conversion/Refresh,
255 write guards and 24 personal security checks. Coverage includes initial and
corrected-payment rollback, unchanged/lower/higher re-payment, retries, retained
Unlock consumption, Refresh, SL/year isolation and ambiguous legacy Refresh.

Read-only inspection confirmed the 2026 conversion is currently unlocked. No
linked conversion credit movements exist yet. Its next confirmed Mark as Paid
will apply the feature; the agent does not pay, unlock or backfill live records.
Existing Payroll Admin Append/AppendTo privileges for credit/conversion linking
were verified in the exported role metadata; no privileges were changed.


## Dev release

Leave `1.0.3.21` and the updated Code App are deployed. Accounting Ledger remains
at `1.0.0.8`. The registered Leave DLL SHA256 matches the tested file; all 14
conversion guards are active, and live reads return remaining/retained VL for
all six employees. The 2026 conversion stays unlocked with the same version;
conversion-linked credit movement count remains zero. No real payment or credit
reconciliation was committed. Its next confirmed Mark as Paid performs the new
deduction. Historical paid records are not silently migrated.

All 700 app tests, lint and build pass. Fourteen browser checks cover payment,
remaining VL and Unlock with synthetic data. Server verification totals are
listed above. Native solution export/unpack and hashes are retained with the
[deployment evidence](leave-conversion-ledger-deployment.json). Real financial
payment/concurrency and ordinary signed-in role checks remain unverified; no
business payment was made merely to test deployment.
