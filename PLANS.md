# Planned: Start-of-Month Leave Credits and Automatic Balance Updates

Owner-confirmed requirements, 2026-12-01.

This plan replaces the previous contents of PLANS.md. The owner authorized
implementation on 2026-12-01 and confirmed the eligibility decisions below.
Deployment and live verification must be reported separately. No schema or
security-role changes are required by the implementation described here.

## Goal

Make earned leave balances current when employees open Leave History or Payroll
Admins open Leave Management. Keep the annual VL entitlement at **10 days** and
make each eligible month's VL available on the **first day of that month**.

## Confirmed behavior

### 1. Vacation leave timing and amount

- Replace completed-month accrual with start-of-month credit availability.
  January's credit is due January 1, February's February 1, and so on, using the
  Asia/Manila business date.
- Keep **10 VL days per year**, not 12. Retain cumulative two-decimal rounding:
  total earned VL = round(10 x eligible months / 12, 2), with midpoint rounding
  away from zero. Each monthly movement is the difference between consecutive
  cumulative totals. Monthly increments are 0.83 or 0.84; do not add a fixed
  rounded 0.83 or 0.84 twelve times.
- For an employee eligible for the entire calendar year, January 1 makes 0.83 VL
  available, February 1 makes 1.67 cumulative VL available, and December 1 makes
  the full 10.00 available, before deductions.
- Credit only months that are due; never grant a future month's credit early.
- Preserve existing employment-status/date eligibility and the calendar-year
  balance period. Preserve no carryover into the next year.
- Probationary employees earn **no VL and no SL**. On a future admin change from
  Probationary to Regular, record the effective Manila date on the server in the
  same transaction. VL starts in that regularization month, including a mid-month
  change; earlier probationary months receive no VL back-credit. For example,
  regularization on November 15 makes November's 0.83 available then and a
  cumulative 1.67 available December 1.
- Owner confirmed that employees already Regular before rollout retain their
  existing year-to-date eligibility from the period start or eligible hire month.
  For that existing-hire boundary, preserve exclusion of a partial hire month.
  No regularization date is inferred from Modified On or invented for them.
- Offset previously posted current-year automatic probationary VL/SL entitlement
  through signed, append-only eligibility adjustments. Preserve original credits,
  prior years and paid usage. Negative balances caused by historical paid usage
  need admin review; do not erase usage or automatically forgive it. Unusual
  manual grants/adjustments require separate review and are not silently removed.

Example for an employee eligible throughout 2026, with six VL days already used:

| Calculation on December 1 | VL days |
| --- | ---: |
| Saved remaining balance through October | 2.33 |
| Missing November credit | +0.84 |
| Missing December credit | +0.83 |
| Updated remaining balance | **4.00** |

The example assumes no other adjustments or paid VL conversions. The missing
credits total 1.67, not 0.84 x 2.

### 2. Employee Leave History

- Opening Leave History automatically invokes a protected server operation to
  save any missing due credits for the signed-in employee, then reads their
  updated balance and history.
- Resolve the employee from the authenticated identity on the server. Reject
  attempts to target another employee or supply credit amounts or eligibility.
- Update only that employee. An employee opening Leave History does not trigger
  company-wide updates and cannot see other employees' records.
- If the admin already updated this employee, the visit adds no duplicate credits.

### 3. Admin Leave Management

- Opening Leave Management automatically checks and saves missing due credits
  for **all eligible employees**, not only the selected employee or visible page.
- Restrict this operation and company-wide visibility to Payroll Admin. Do not
  grant ordinary employees company-wide processing or access privileges.
- After processing, load or refresh affected balances. Employees subsequently
  opening Leave History read the same updated Dataverse records.
- Use bounded server paging/batches and safe retry/progress handling appropriate
  to the employee count. Do not fetch every employee's complete leave history
  into the browser or depend on an untracked browser loop for completion.
- Queue the admin work in Dataverse's asynchronous plugin service. Each page is
  atomic and saves progress before queuing the next page. UI polling reads status
  only. A failed page rolls back; completed pages survive navigation and retries.
  Show progress, failure and a retry action for stalled/failed platform jobs.

### 4. Shared server rules and duplicate prevention

- Both views use the same server entitlement/posting rules and the same saved
  Dataverse credit records; do not maintain separate employee/admin balances.
- Reuse existing employee/period/month credit identifiers where compatible.
  Enforce uniqueness and concurrency protection server-side so repeated visits,
  concurrent admin/employee visits and retries add each month's credit once.
- Catch up all missing eligible months through the current month. Preserve
  existing monthly movements already posted; do not recreate them under new keys.
- Keep credits, leave deductions, restorations, paid VL conversions, manual
  adjustments and supported audit metadata. This is not a balance reset.
- Finalized leave/payroll snapshots and paid conversion snapshots remain unchanged.
- No Power Automate flow or other unattended scheduler is included. Credits are
  due on the first day but are saved when a supported operation runs. If nobody
  opens either view, the saved balance may remain behind until the next trigger.
- A page already open must refetch before it shows changes made in another
  session. Do not claim instant cross-session updates without implementing them.

### 5. Sick leave

- Keep the SL entitlement rules: Probationary receives zero SL; Regular
  receives five SL for the year without midyear proration on regularization.
- Preserve existing behavior for other employment types. SL does not accumulate
  monthly. Existing SL usage remains deducted and grants cannot be duplicated.
- Reuse the shared eligibility logic for automatic synchronization. See
  [current SL requirements](docs/leave-sick-eligibility.md).

### 6. Loading, failures and access

- Show a clear updating/loading state while synchronizing, followed by the
  refreshed balance. Preserve meaningful empty and ineligible states.
- If synchronization fails, explain that the balance could not be updated and
  offer retry. If an older balance is shown, identify it as not confirmed current.
- Admin batch failures must report incomplete processing and permit safe retry;
  never report everyone updated when some employees failed.
- Keep calculations and writes on the server. A page-opening trigger authorizes
  only the defined automatic credit operation, not arbitrary financial edits.
- Employees retain read-only access to their own business records. Do not grant
  direct credit-write privileges or weaken Dataverse access controls.

## Implementation boundaries and rollout checks

- Follow AGENTS.md and DESIGN.md. Preserve Power Apps integration and the
  Component -> Hook -> Service -> Dataverse boundary. TanStack Query owns server
  state and targeted cache invalidation; do not duplicate balances in Zustand.
- Reuse existing data clients, generated services and server command boundaries.
  Do not hand-edit generated files or introduce another database.
- Inspect actual command authorization and employee identity mapping before
  designing the employee-triggered server write. Discover actual metadata if
  needed; do not guess logical names or broaden privileges to bypass restrictions.
- Apply the timing rule consistently to preview, issuance, employee synchronization
  and balance refresh paths; none may restore the old completed-month calculation.
- Rollout applies to current-year catch-up when the new server is deployed,
  including the confirmed December example. Future regularization dates are
  captured from the admin's employment-type transition; no new employee date
  column or form input is needed. Prior-year records and finalized snapshots are
  not recalculated. Conflicting historical movements require review.
- Review existing posted monthly credits and manual adjustments for conflicts.
  Present any needed reconciliation separately; do not silently migrate, reset,
  delete or reinterpret financial history.
- Schema/security changes or historical data corrections require separate explicit
  authorization. Identify required manual/release steps before environment changes.
- Release requires the matching server and browser changes. Source changes alone
  do not update the hosted app. Report deployment and live verification separately.

## Acceptance and verification checklist

Checked items have local synthetic verification (see Payroll-Enhancements.md).
Source tests do not substitute for deployment, live concurrency tests or
ordinary-account security checks. Existing live movement reconciliation and
release verification remain pending under LC-07.

- [x] LC-01: A full-year eligible employee earns 0.83 on January 1, 1.67 cumulatively on February 1 and exactly 10.00 on December 1. Check Asia/Manila date boundaries and no future-month grants.
- [x] LC-02: The December example changes 2.33 to 4.00 by adding November 0.84 and December 0.83, with the six used VL days preserved.
- [x] LC-03: Employee A opening Leave History updates only A; B remains untouched by that visit. Each employee sees only their own updated balance/history.
- [x] LC-04: Admin opening Leave Management updates all eligible employees across server pages/batches. Subsequent employee visits display the saved results without additional grants.
- [ ] LC-05: Repeated visits, employee-first/admin-first ordering, simultaneous requests and timeout retries cannot duplicate a monthly credit or erase subsequent usage.
- [x] LC-06: Missing eligible months are caught up once; future hires, ended/inactive employment and On Leave status behave correctly. Probationary receives no VL/SL; a new regularization starts VL in its month, without probationary back-credit. Existing Regular year-to-date eligibility is preserved.
- [ ] LC-07: Calendar-year boundaries and no carryover remain correct; prior-year records and finalized/paid snapshots remain unchanged. Verify the approved rollout against existing monthly movements and adjustments. Local preservation checks pass; live rollout verification is pending.
- [x] LC-08: SL remains zero for Probationary and five for Regular, including midyear regularization, without duplicate grants or lost deductions.
- [x] LC-09: Deductions, restorations, paid VL conversions and manual adjustments survive synchronization; preview, issuance and refresh agree with the new timing.
- [x] LC-10: Loading, success, empty/ineligible, stale-balance error and retry states work. Partial admin failures are visible and safely resumable; affected query caches refresh.
- [ ] LC-11: Direct requests cannot access another employee, invoke admin batch processing as an employee, choose credit amounts or write credits directly. Verify real Employee/Admin accounts; report unavailable live security checks.
- [x] LC-12: Targeted tests, npm test, npm run lint, npm run build and relevant Playwright checks pass. Record changes, verification and limits in Payroll-Enhancements.md during implementation; report server/app deployment status separately. Final lint excludes generated artifacts and temporary work as recorded in the enhancement log; not deployed.

## Server release steps

After review of the tested source and target environment, deploy the signed Leave
assembly and register these steps in the existing solution. Use actual discovered
plugin/message/filter identifiers; do not change existing direct-write guards,
roles, table schema or the Custom API's disabled custom-processing setting.

| Plugin class | Message/table | Stage/mode | Configuration |
| --- | --- | --- | --- |
| `A365.Leave.Plugins.AutomaticCreditWorker` | Create / `a365_leavecoordination` | PostOperation (40), asynchronous (1) | PostImage alias `CreditJob`, Name and Token columns; MessagePropertyName `Target`. |
| `A365.Leave.Plugins.AutomaticCreditWorker` | Update / `a365_leavecoordination` | PostOperation (40), asynchronous (1) | Filter only `a365_name`; same `CreditJob` PostImage. Normal employee locks update only Token, so they do not enqueue no-op workers. |
| `A365.Leave.Plugins.RecordEmployeeRegularization` | Update / `a365_employee` | PostOperation (40), synchronous (0) | Filter only `a365_employmenttype`; PreImage alias `EmploymentBefore`, employment type column; MessagePropertyName `Target`. |

Use Calling User context so the server verifies the initiating admin. The worker
ignores coordination rows other than its dedicated job. Its progress uses existing
`a365_name` (verified live length 850) and `a365_token` (36); no new columns.
Keep failed System Jobs available for diagnosis. Export/unpack actual registrations
into solution source after deployment; do not invent solution XML by hand.

Register the transition recorder before enabling new regularization edits, then
publish the matching browser app. Verify real employee isolation, concurrent
employee/admin requests, regularization capture, multi-page background completion,
failed-job retry and balances against reviewed current-year movements. No live
reset or prior-year migration is part of this release.
