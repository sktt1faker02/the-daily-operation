using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

[assembly: System.Reflection.AssemblyVersion("1.0.3.23")]

namespace A365.Leave.Plugins
{
    public sealed class Request
    {
        public string command { get; set; }
        public string employeeId { get; set; }
        public string operationId { get; set; }
        public int leaveType { get; set; }
        public bool halfDay { get; set; }
        public int benefit { get; set; }
        public int allocationVersion { get; set; }
        public decimal? expectedPaidDays { get; set; }
        public decimal? manualPaidDays { get; set; }
        public decimal? expectedUnpaidDays { get; set; }
        public decimal? expectedRestoredDays { get; set; }
        public string startDate { get; set; }
        public string endDate { get; set; }
        public string note { get; set; }
        public string attempt { get; set; }
        public string outcome { get; set; }
        public bool reviewedUnknown { get; set; }
        public int year { get; set; }
        public string cursor { get; set; }
        public string search { get; set; }
        public string status { get; set; }
        public string version { get; set; }
        public ConversionChange[] changes { get; set; }
    }
    public sealed class Holiday { public string date { get; set; } public string name { get; set; } }
    public sealed class Coverage { public int year { get; set; } public bool complete { get; set; } public bool allowRequests { get; set; } }
    public sealed class AllocatedDay
    {
        public string date { get; set; }
        public decimal paidDays { get; set; }
        public decimal unpaidDays { get; set; }
    }
    public sealed class LeaveAllocation
    {
        public int version { get; set; }
        public decimal? manualPaidDays { get; set; }
        public AllocatedDay[] days { get; set; }
        public decimal PaidDays { get { return days.Sum(day => day.paidDays); } }
        public decimal UnpaidDays { get { return days.Sum(day => day.unpaidDays); } }
        public int Benefit { get { return PaidDays == 0 ? 749910001 : UnpaidDays == 0 ? 749910000 : 749910002; } }
    }
    public sealed class Policy
    {
        public string version { get; set; }
        public Holiday[] holidays { get; set; }
        public Coverage[] calendars { get; set; }
    }
    public static class Rules
    {
        public static DateTime Day(string value)
        {
            DateTime date;
            if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) Fail("Enter valid start and end dates.");
            return date;
        }
        public static string Iso(DateTime value) { return value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static readonly DateTime JanuaryResetEffective = new DateTime(2027, 1, 1);
        public static readonly DateTime CalendarPeriodEffective = new DateTime(2026, 1, 1);
        public static DateTime Period(DateTime day)
        {
            // Calendar-year boundaries are independent of the annual allocation policy.
            if (day < CalendarPeriodEffective) return new DateTime(day.Month < 4 ? day.Year - 1 : day.Year, 4, 1);
            return new DateTime(day.Year, 1, 1);
        }
        public static DateTime PeriodEnd(DateTime period)
        {
            var end = period.AddYears(1).AddDays(-1);
            return period < CalendarPeriodEffective && end >= CalendarPeriodEffective
                ? CalendarPeriodEffective.AddDays(-1) : end;
        }
        public static decimal Accrual(int number) { return Math.Round(10m * number / 12m, 2, MidpointRounding.AwayFromZero) - Math.Round(10m * (number - 1) / 12m, 2, MidpointRounding.AwayFromZero); }
        public static bool CalendarAllowsRequests(Coverage calendar)
        {
            return calendar != null && (calendar.complete || (calendar.year == 2027 && calendar.allowRequests));
        }
        public static string CalendarWarning(DateTime start, DateTime end, Policy policy)
        {
            return policy.calendars.Any(calendar => calendar.year >= start.Year && calendar.year <= end.Year &&
                !calendar.complete && CalendarAllowsRequests(calendar))
                ? "The 2027 Philippine holiday calendar is awaiting Eid'l Fitr and Eid'l Adha proclamations. Leave uses currently confirmed holidays. Review affected requests after the dates are announced."
                : null;
        }
        public static decimal Days(DateTime start, DateTime end, Policy policy, bool halfDay = false)
        {
            if (halfDay && start != end) Rules.Fail("Half-day leave must start and end on the same date.");
            if (end < start) Fail("End Date cannot precede Start Date.");
            if (Period(start) != Period(end)) Fail("Split leave at the balance-period reset boundary.");
            var holidays = policy.holidays.ToDictionary(h => h.date, h => h.name);
            if (holidays.ContainsKey(Iso(start)) || holidays.ContainsKey(Iso(end))) Fail("Leave cannot start or end on a Philippine holiday.");
            if (Weekend(start) || Weekend(end)) Fail("Start and end dates must be Monday–Friday workdays.");
            decimal total = 0;
            for (var day = start; day <= end; day = day.AddDays(1))
            {
                if (!policy.calendars.Any(c => c.year == day.Year && CalendarAllowsRequests(c))) Fail("The holiday calendar for this year is incomplete; pending declarations must be verified first.");
                if (!Weekend(day) && !holidays.ContainsKey(Iso(day))) total++;
            }
            if (total <= 0) Fail("Select at least one workday.");
            return halfDay ? 0.5m : total;
        }
        private static bool Weekend(DateTime day) { return day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday; }
        public static int Benefit(int requested, decimal balance, decimal days)
        {
            return requested != 749910000 || balance <= 0 ? 749910001 : balance >= days ? 749910000 : 749910002;
        }
        public static LeaveAllocation Allocate(int requested, decimal balance, DateTime start, DateTime end, Policy policy, bool halfDay = false, decimal? manualPaidDays = null)
        {
            var total = Days(start, end, policy, halfDay);
            if (requested != 749910000 && requested != 749910001) Fail("Select Paid or Unpaid.");
            if (balance != Math.Round(balance, 2)) Fail("The credit balance precision needs review.");
            if (manualPaidDays.HasValue && (requested != 749910000 || manualPaidDays.Value < 0 || manualPaidDays.Value != Math.Round(manualPaidDays.Value, 2) || manualPaidDays.Value > total || manualPaidDays.Value > Math.Max(0, balance))) Fail("Paid days must be non-negative, have at most two decimal places, and not exceed the leave workdays or available credits. Select Paid to specify a split.");
            decimal remaining = manualPaidDays ?? (requested == 749910000 ? Math.Max(0, balance) : 0);
            var holidays = new HashSet<string>(policy.holidays.Select(day => day.date));
            var allocated = new List<AllocatedDay>();
            for (var day = start; day <= end; day = day.AddDays(1))
            {
                if (Weekend(day) || holidays.Contains(Iso(day))) continue;
                decimal portion = halfDay ? 0.5m : 1m;
                decimal paid = Math.Min(portion, remaining);
                allocated.Add(new AllocatedDay { date = Iso(day), paidDays = paid, unpaidDays = portion - paid });
                remaining -= paid;
            }
            return new LeaveAllocation { version = 1, manualPaidDays = manualPaidDays, days = allocated.ToArray() };
        }
        public static void Fail(string message) { throw new InvalidPluginExecutionException("LEAVE: " + message); }
    }

    /// <summary>Unbound synchronous Custom API action. All writes use this
    /// database transaction; never execute ExecuteTransaction here.</summary>
    public sealed partial class LeaveCommand : IPlugin
    {
        internal const string Api = "a365_LeaveCommand";
        private const string Ledger = "a365_leavecredittransaction";
        private const string Source = "a365_leave";
        private static JavaScriptSerializer Json { get { return new JavaScriptSerializer { MaxJsonLength = 100000 }; } }

        public void Execute(IServiceProvider services)
        {
            var context = (IPluginExecutionContext)services.GetService(typeof(IPluginExecutionContext));
            var tracing = (ITracingService)services.GetService(typeof(ITracingService));
            if (tracing != null) tracing.Trace("LeaveCommand message={0} stage={1} depth={2} transaction={3}", context.MessageName, context.Stage, context.Depth, context.IsInTransaction);
            if (context.MessageName != Api || !context.IsInTransaction) Rules.Fail("The Leave command requires a synchronous database transaction.");
            var factory = (IOrganizationServiceFactory)services.GetService(typeof(IOrganizationServiceFactory));
            var system = factory.CreateOrganizationService(null);
            var caller = factory.CreateOrganizationService(context.InitiatingUserId);
            Request request;
            try { request = new JavaScriptSerializer { MaxJsonLength = 2000000 }.Deserialize<Request>((string)context.InputParameters["Request"]); }
            catch { Rules.Fail("The Leave request is invalid."); return; }
            if (request == null) Rules.Fail("The Leave request is missing.");
            if (request.command == "autoPersonal")
            {
                context.OutputParameters["Response"] = Json.Serialize(AutomaticPersonal(request, context, system));
                return;
            }
            if (request.command == "myLeaves" || request.command == "myLeave" || request.command == "myCredits")
            {
                context.OutputParameters["Response"] = new JavaScriptSerializer { MaxJsonLength = 2000000 }.Serialize(PersonalLeaveReads.Execute(request, context.InitiatingUserId, system));
                return;
            }
            // Async jobs originate from server-owned coordination writes. For
            // internal work, authorize the effective caller restored by the
            // worker, then bind it to the saved requesting admin in AutomaticAll.
            var creditActor = request.command == "autoStep" || request.command == "autoFail" ? context.UserId : context.InitiatingUserId;
            RequireAdmin(system, creditActor);
            if (request.command == "conversionYears" || request.command == "conversionRows" || request.command == "conversionLoadActive" || request.command == "conversionCreate" || request.command == "conversionSave" || request.command == "conversionMarkPaid" || request.command == "conversionUnlock")
            {
                context.OutputParameters["Response"] = Json.Serialize(ConversionCommands.Execute(request, context, caller, system));
                return;
            }
            object response;
            if (request.command == "autoAll" || request.command == "autoRetry" || request.command == "autoStatus" || request.command == "autoStep" || request.command == "autoFail") response = AutomaticAll(request, system, creditActor);
            else if (request.command == "diagnostics") response = new { policyVersion = "2026-10-22.1", isInTransaction = context.IsInTransaction, serverValidation = true };
            else if (request.command == "prepareEmail" || request.command == "completeEmail") response = Email(request, system, caller);
            else if (request.command == "deletePreview" || request.command == "delete") response = DeleteLeave(request, context, system, caller);
            else if (request.command == "refreshPreview" || request.command == "refreshBalances") response = RefreshBalances(request, context, system, caller);
            else if (request.command == "correct2026Preview" || request.command == "correct2026") response = Correct2026(request, context, system, caller);
            else if (request.command == "syncEmployee") response = SyncEmployee(request, system, caller, context.InitiatingUserId);
            else if (request.command == "recordRegularization") response = RecordRegularization(request, context, system);
            else if (request.command == "preview" || request.command == "issue") response = Post(request, context, system, caller);
            else { Rules.Fail("Unknown Leave command."); return; }
            context.OutputParameters["Response"] = Json.Serialize(response);
        }

        private object Post(Request request, IPluginExecutionContext context, IOrganizationService system, IOrganizationService caller)
        {
            Guid employeeId;
            if (!Guid.TryParse(request.employeeId, out employeeId)) { Rules.Fail("Select an employee."); return null; }
            // Preview must not post credits or change records when the admin
            // later cancels the form. Only Issue takes the posting lock.
            if (request.command == "issue") Lock(system, employeeId);
            // Read current eligibility after taking the posting lock.
            var employee = caller.Retrieve("a365_employee", employeeId, new ColumnSet("a365_name", "a365_employmentstatus", "a365_employmenttype", "a365_datehired", "a365_enddate", "a365_workemail"));
            Guid operationId;
            if (request.command == "issue")
            {
                if (!Guid.TryParse(request.operationId, out operationId)) { Rules.Fail("A stable operation identity is required."); return null; }
                var prior = Find(caller, Source, "a365_leaveid", operationId);
                if (prior != null)
                {
                    Match(prior, request, employeeId);
                    return Result(prior);
                }
            }
            else operationId = Guid.Empty;

            if (request.command == "issue" && request.allocationVersion != 1)
                Rules.Fail("Refresh the application to review the paid and unpaid breakdown before submitting.");

            var status = employee.GetAttributeValue<OptionSetValue>("a365_employmentstatus");
            if (status == null || (status.Value != 749910000 && status.Value != 749910002)) Rules.Fail("Only Active or On Leave employees can receive leave.");
            var today = DateTime.UtcNow.AddHours(8).Date;
            var period = Rules.Period(today);
            if (!employee.Contains("a365_datehired")) Rules.Fail("The employee hire date is required for eligibility and credit accrual.");
            var hired = employee.GetAttributeValue<DateTime>("a365_datehired").Date;
            var ended = employee.Contains("a365_enddate") ? employee.GetAttributeValue<DateTime>("a365_enddate").Date : DateTime.MaxValue.Date;
            if (hired > today || ended < today) Rules.Fail("The employee is outside their employment dates.");
            var policyRow = Find(system, "a365_leavepolicy", "a365_name", "active");
            if (policyRow == null) Rules.Fail("Leave policy has not been configured.");
            var policy = Json.Deserialize<Policy>(policyRow.GetAttributeValue<string>("a365_policyjson"));
            if (policy == null || policy.version != "2026-10-22.1") Rules.Fail("The Leave policy version is unsupported.");

            var rows = Read(caller, Ledger, "a365_employee", employeeId);
            if (rows.Any(r => String.IsNullOrEmpty(r.GetAttributeValue<string>("a365_creditperiod")))) Rules.Fail("Existing unallocated credit history needs review before posting; no historical data has been changed.");
            var recorded = rows.Where(r => r.GetAttributeValue<string>("a365_creditperiod") == Rules.Iso(period));
            decimal postedVL = recorded.Where(r => Choice(r, "a365_creditpool") == 749910000).Sum(r => r.GetAttributeValue<decimal>("a365_days"));
            decimal postedSL = recorded.Where(r => Choice(r, "a365_creditpool") == 749910001).Sum(r => r.GetAttributeValue<decimal>("a365_days"));
            EnsureCredits(caller, rows, employeeId, hired, period, today, request.command == "issue", Choice(employee, "a365_employmenttype"));
            var current = rows.Where(r => r.GetAttributeValue<string>("a365_creditperiod") == Rules.Iso(period));
            decimal vl = current.Where(r => Choice(r, "a365_creditpool") == 749910000).Sum(r => r.GetAttributeValue<decimal>("a365_days"));
            decimal sl = current.Where(r => Choice(r, "a365_creditpool") == 749910001).Sum(r => r.GetAttributeValue<decimal>("a365_days"));
            if (String.IsNullOrEmpty(request.startDate) && String.IsNullOrEmpty(request.endDate) && request.command == "preview")
                return new { policyVersion = policy.version, periodStart = Rules.Iso(period), periodEnd = Rules.Iso(Rules.PeriodEnd(period)), VL = vl, SL = sl, pendingVL = vl-postedVL, pendingSL = sl-postedSL, days = (decimal?)null, benefit = (int?)null, pool = (string)null, allocationVersion = 1, paidDays = (decimal?)null, unpaidDays = (decimal?)null, allocation = (AllocatedDay[])null };

            var start = Rules.Day(request.startDate);
            var end = Rules.Day(request.endDate);
            if (Rules.Period(start) != period || Rules.Period(end) != period) Rules.Fail("Leave must be within the current balance period shown in the credit preview.");
            if (start < hired || end > ended) Rules.Fail("Leave dates must fall within the employee's employment dates.");
            var days = Rules.Days(start, end, policy, request.halfDay);
            if (request.leaveType < 749910000 || request.leaveType > 749910002 || (request.benefit != 749910000 && request.benefit != 749910001)) Rules.Fail("Select a valid leave type and benefit.");
            if ((request.note ?? "").Length > 2000) Rules.Fail("Note must be 2,000 characters or fewer.");
            var overlap = new QueryExpression(Source) { ColumnSet = new ColumnSet("a365_leaveid"), TopCount = 1 };
            overlap.Criteria.AddCondition("a365_employee", ConditionOperator.Equal, employeeId);
            overlap.Criteria.AddCondition("a365_leavestatus", ConditionOperator.Equal, 749910000);
            overlap.Criteria.AddCondition("a365_startdate", ConditionOperator.OnOrBefore, end);
            overlap.Criteria.AddCondition("a365_enddate", ConditionOperator.OnOrAfter, start);
            if (caller.RetrieveMultiple(overlap).Entities.Count != 0) Rules.Fail("These dates overlap an Issued leave record.");
            int pool = request.leaveType == 749910001 ? 749910001 : 749910000;
            var allocation = Rules.Allocate(request.benefit, pool == 749910000 ? vl : sl, start, end, policy, request.halfDay, request.manualPaidDays);
            int benefit = allocation.Benefit;
            if (request.command == "preview") return new { policyVersion = policy.version, periodStart = Rules.Iso(period), periodEnd = Rules.Iso(Rules.PeriodEnd(period)), VL = vl, SL = sl, pendingVL = vl-postedVL, pendingSL = sl-postedSL, days = (decimal?)days, benefit = (int?)benefit, pool = pool == 749910000 ? "VL" : "SL", allocationVersion = 1, paidDays = (decimal?)allocation.PaidDays, unpaidDays = (decimal?)allocation.UnpaidDays, manualPaidDays = request.manualPaidDays, allocation = allocation.days, calendarWarning = Rules.CalendarWarning(start, end, policy) };
            if (request.expectedPaidDays != allocation.PaidDays || request.expectedUnpaidDays != allocation.UnpaidDays)
                Rules.Fail("The paid/unpaid breakdown changed. Refresh the credit preview and review it before submitting again.");

            var leave = new Entity(Source, operationId);
            leave["a365_name"] = "Leave " + Rules.Iso(start) + " to " + Rules.Iso(end);
            leave["a365_employee"] = new EntityReference("a365_employee", employeeId);
            leave["a365_leavetype"] = new OptionSetValue(request.leaveType);
            leave["a365_benefit"] = new OptionSetValue(benefit);
            leave["a365_requestedbenefit"] = request.benefit;
            leave["a365_startdate"] = start; leave["a365_enddate"] = end;
            leave["a365_days"] = days; leave["a365_note"] = request.note ?? "";
            leave["a365_paiddays"] = allocation.PaidDays;
            leave["a365_unpaiddays"] = allocation.UnpaidDays;
            // Only serialize the versioned per-date contract, not computed properties.
            leave["a365_allocationjson"] = Json.Serialize(new { version = 1, days = allocation.days, manualPaidDays = request.manualPaidDays });
            leave["a365_issuedby"] = new EntityReference("systemuser", context.InitiatingUserId);
            leave["a365_issuedon"] = DateTime.UtcNow;
            leave["a365_leavestatus"] = new OptionSetValue(749910000);
            leave["a365_notificationstatus"] = new OptionSetValue(749910000);
            caller.Create(leave);
            if (allocation.PaidDays > 0)
            {
                var deduction = Movement(employeeId, period, period >= Rules.JanuaryResetEffective ? period.Year : start.Year, pool, 749910002, -allocation.PaidDays, "LEAVE-" + operationId.ToString("D") + "-DEDUCTION", null);
                deduction["a365_leave"] = leave.ToEntityReference();
                caller.Create(deduction);
            }
            return Result(leave);
        }

        private static decimal SickEntitlement(int employmentType)
        {
            // Preserve other employment types' existing policy.
            return employmentType == 749910101 ? 0m : 5m;
        }
        private static void EnsureCredits(IOrganizationService caller, List<Entity> rows, Guid employee, DateTime hired, DateTime period, DateTime today, bool persist, int employmentType)
        {
            // Do not create a zero grant: regularization must still grant five once.
            decimal entitlement = SickEntitlement(employmentType);
            if (entitlement > 0)
                Grant(caller, rows, employee, period, period.Year, 749910001, 749910001, 5m, "SL-" + Rules.Iso(period), persist);
            string grantKey = "AUTO-" + Rules.Iso(period) + "-SL-" + Rules.Iso(period);
            string adjustmentPrefix = grantKey + "-ELIGIBILITY-";
            var grants = rows.Where(row => row.GetAttributeValue<string>("a365_creditperiod") == Rules.Iso(period) &&
                (row.GetAttributeValue<string>("a365_transactionkey") == grantKey || (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith(adjustmentPrefix, StringComparison.Ordinal))).ToList();
            decimal adjustment = entitlement - grants.Sum(row => row.GetAttributeValue<decimal>("a365_days"));
            if (adjustment != 0)
            {
                // Append audit movements; never rewrite grants, usage or past years.
                string key = adjustmentPrefix + grants.Count.ToString(CultureInfo.InvariantCulture);
                var row = Movement(employee, period, period.Year, 749910001, adjustment < 0 ? 749910002 : 749910001, adjustment, key, key);
                row["a365_note"] = "SL employment eligibility: probationary 0 days; regular 5 days. Existing leave usage retained.";
                if (persist) row.Id = caller.Create(row);
                rows.Add(row);
            }
            int earned = 0;
            DateTime firstEligibleMonth = hired.Day == 1 ? hired : new DateTime(hired.Year, hired.Month, 1).AddMonths(1);
            var regularizations = rows.Where(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REGULARIZATION-", StringComparison.Ordinal))
                .Select(row => Rules.Day(row.GetAttributeValue<string>("a365_note"))).Where(day => day <= today).ToList();
            if (employmentType == 749910100 && regularizations.Count > 0)
            {
                var regularized = regularizations.Max();
                firstEligibleMonth = new DateTime(regularized.Year, regularized.Month, 1);
            }
            for (int month = 0; month < 12; month++)
            {
                var first = period.AddMonths(month); var last = first.AddMonths(1).AddDays(-1);
                if (first > today) continue;
                decimal due = employmentType != 749910101 && first >= firstEligibleMonth ? Rules.Accrual(++earned) : 0m;
                string key = "VL-" + first.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                string grantKeyVL = "AUTO-" + Rules.Iso(period) + "-" + key;
                var original = rows.FirstOrDefault(row => row.GetAttributeValue<string>("a365_transactionkey") == grantKeyVL);
                if (original == null && due > 0) Grant(caller, rows, employee, period, last.Year, 749910000, 749910000, due, key, persist);
                else if (original != null && (Choice(original, "a365_creditpool") != 749910000 || Choice(original, "a365_transactiontype") != 749910000 || original.GetAttributeValue<string>("a365_creditperiod") != Rules.Iso(period)))
                    Rules.Fail("An existing automatic VL movement needs review.");
                string prefix = grantKeyVL + "-ELIGIBILITY-";
                var movements = rows.Where(row => row.GetAttributeValue<string>("a365_transactionkey") == grantKeyVL || (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith(prefix, StringComparison.Ordinal)).ToList();
                decimal difference = due - movements.Sum(row => row.GetAttributeValue<decimal>("a365_days"));
                if (difference == 0) continue;
                string adjustmentKey = prefix + movements.Count.ToString(CultureInfo.InvariantCulture);
                var adjustmentRow = Movement(employee, period, period.Year, 749910000, difference < 0 ? 749910002 : 749910001, difference, adjustmentKey, adjustmentKey);
                adjustmentRow["a365_note"] = "VL employment eligibility adjustment. Probationary: zero; Regular: from recorded regularization month. Original credits and paid usage retained.";
                if (persist) adjustmentRow.Id = caller.Create(adjustmentRow);
                rows.Add(adjustmentRow);
            }
        }
        private static void Grant(IOrganizationService service, List<Entity> rows, Guid employee, DateTime period, int year, int pool, int type, decimal days, string key, bool persist)
        {
            key = "AUTO-" + Rules.Iso(period) + "-" + key;
            var old = rows.FirstOrDefault(r => r.GetAttributeValue<string>("a365_transactionkey") == key);
            if (old != null)
            {
                if (old.GetAttributeValue<decimal>("a365_days") != days || Choice(old, "a365_creditpool") != pool || Choice(old, "a365_transactiontype") != type || old.GetAttributeValue<string>("a365_creditperiod") != Rules.Iso(period)) Rules.Fail("An existing automatic credit conflicts with this policy; review is required.");
                return;
            }
            var row = Movement(employee, period, year, pool, type, days, key, key);
            row["a365_note"] = period >= Rules.JanuaryResetEffective
                ? "January cycle: monthly VL available at month start toward 10 days; SL follows employment eligibility; no carryover."
                : "Automatic credit under policy 2026-10-22.1. Monthly VL is available at month start; SL is granted for the balance period.";
            if (persist) row.Id = service.Create(row);
            rows.Add(row);
        }
        private static Entity Movement(Guid employee, DateTime period, int year, int pool, int type, decimal days, string key, string periodKey)
        {
            var row = new Entity(Ledger);
            row["a365_name"] = key; row["a365_employee"] = new EntityReference("a365_employee", employee);
            row["a365_year"] = year; row["a365_creditperiod"] = Rules.Iso(period);
            row["a365_creditpool"] = new OptionSetValue(pool); row["a365_transactiontype"] = new OptionSetValue(type);
            row["a365_days"] = days; row["a365_transactionkey"] = key;
            if (periodKey != null) row["a365_periodkey"] = periodKey;
            return row;
        }

        private object Email(Request request, IOrganizationService system, IOrganizationService caller)
        {
            Guid id;
            if (!Guid.TryParse(request.operationId, out id)) { Rules.Fail("Select an existing Leave record."); return null; }
            var source = caller.Retrieve(Source, id, new ColumnSet(true));
            var employee = source.GetAttributeValue<EntityReference>("a365_employee");
            if (employee == null || Choice(source, "a365_leavestatus") != 749910000) Rules.Fail("Email requires an existing Issued leave.");
            Lock(system, employee.Id);
            source = caller.Retrieve(Source, id, new ColumnSet(true));
            var change = new Entity(Source, id);
            if (request.command == "completeEmail")
            {
                if (source.GetAttributeValue<string>("a365_emailattempt") != request.attempt || source.GetAttributeValue<string>("a365_emailoutcome") != "sending") Rules.Fail("This email attempt is no longer current. Do not resend automatically.");
                if (request.outcome != "accepted" && request.outcome != "failed" && request.outcome != "unknown") Rules.Fail("Invalid email outcome.");
                change["a365_emailoutcome"] = request.outcome;
                change["a365_notificationstatus"] = new OptionSetValue(request.outcome == "accepted" ? 749910001 : 749910002);
                if (request.outcome == "accepted") change["a365_notifiedon"] = DateTime.UtcNow;
                caller.Update(change);
                return new { outcome = request.outcome };
            }
            if (Choice(source, "a365_notificationstatus") == 749910001) return new { outcome = "accepted", alreadySent = true };
            var previous = source.GetAttributeValue<string>("a365_emailoutcome");
            if (previous == "sending" || previous == "unknown")
            {
                if (!request.reviewedUnknown) Rules.Fail("The previous email outcome is uncertain. Review it before confirming another attempt; duplicate email is possible.");
                if (previous == "sending" && source.GetAttributeValue<DateTime>("a365_emailstartedon") > DateTime.UtcNow.AddMinutes(-5)) Rules.Fail("An email attempt is still in progress. Wait before retrying.");
            }
            var person = caller.Retrieve("a365_employee", employee.Id, new ColumnSet("a365_name", "a365_workemail"));
            var attempt = Guid.NewGuid().ToString("D");
            change["a365_emailattempt"] = attempt; change["a365_emailoutcome"] = "sending"; change["a365_emailstartedon"] = DateTime.UtcNow;
            caller.Update(change);
            return new {
                outcome = "ready", attempt = attempt,
                employee = new { a365_employeeid = employee.Id, a365_name = person.GetAttributeValue<string>("a365_name"), a365_workemail = person.GetAttributeValue<string>("a365_workemail") },
                record = Result(source)
            };
        }
        private static object Result(Entity row)
        {
            return new {
                a365_leaveid = row.Id, a365_name = row.GetAttributeValue<string>("a365_name"),
                _a365_employee_value = row.GetAttributeValue<EntityReference>("a365_employee").Id,
                a365_leavetype = Choice(row, "a365_leavetype"), a365_benefit = Choice(row, "a365_benefit"),
                a365_startdate = Rules.Iso(row.GetAttributeValue<DateTime>("a365_startdate")), a365_enddate = Rules.Iso(row.GetAttributeValue<DateTime>("a365_enddate")),
                a365_days = row.GetAttributeValue<decimal>("a365_days"), a365_leavestatus = Choice(row, "a365_leavestatus"),
                a365_paiddays = row.Contains("a365_paiddays") ? (decimal?)row.GetAttributeValue<decimal>("a365_paiddays") : null,
                a365_unpaiddays = row.Contains("a365_unpaiddays") ? (decimal?)row.GetAttributeValue<decimal>("a365_unpaiddays") : null,
                a365_allocationjson = row.GetAttributeValue<string>("a365_allocationjson"),
                a365_issuedon = row.GetAttributeValue<DateTime>("a365_issuedon").ToUniversalTime().ToString("o"),
                a365_notificationstatus = Choice(row, "a365_notificationstatus")
            };
        }
        private static void Match(Entity source, Request request, Guid employee)
        {
            var raw = source.GetAttributeValue<string>("a365_allocationjson");
            var snapshot = String.IsNullOrEmpty(raw) ? null : Json.Deserialize<LeaveAllocation>(raw);
            if ((snapshot == null ? null : snapshot.manualPaidDays) != request.manualPaidDays) Rules.Fail("This operation identity belongs to a different paid/unpaid split. Review the existing leave instead of retrying changed values.");
            if ((source.GetAttributeValue<decimal>("a365_days") == 0.5m) != request.halfDay || source.GetAttributeValue<EntityReference>("a365_employee").Id != employee || Choice(source, "a365_leavetype") != request.leaveType ||
                source.GetAttributeValue<int>("a365_requestedbenefit") != request.benefit || Rules.Iso(source.GetAttributeValue<DateTime>("a365_startdate")) != request.startDate ||
                Rules.Iso(source.GetAttributeValue<DateTime>("a365_enddate")) != request.endDate || (source.GetAttributeValue<string>("a365_note") ?? "") != (request.note ?? "")) Rules.Fail("This operation identity belongs to a different request. Review the existing leave instead of retrying changed values.");
        }
        private static int Choice(Entity row, string attribute) { var value = row.GetAttributeValue<OptionSetValue>(attribute); return value == null ? -1 : value.Value; }
        internal static void Lock(IOrganizationService service, Guid employee)
        {
            var record = Find(service, "a365_leavecoordination", "a365_leavecoordinationid", employee);
            var lockRow = new Entity("a365_leavecoordination", employee);
            lockRow["a365_token"] = Guid.NewGuid().ToString("D");
            if (record == null) { lockRow["a365_name"] = employee.ToString("D"); service.Create(lockRow); }
            else service.Update(lockRow);
            // Dataverse holds this dedicated row's write lock until the parent
            // transaction commits/rolls back. Concurrent first-create collision
            // aborts safely and the client retries using the same operation ID.
        }
        private static Entity Find(IOrganizationService service, string table, string column, object value)
        {
            var query = new QueryExpression(table) { ColumnSet = new ColumnSet(true), TopCount = 1 };
            query.Criteria.AddCondition(column, ConditionOperator.Equal, value);
            return service.RetrieveMultiple(query).Entities.FirstOrDefault();
        }
        private static List<Entity> Read(IOrganizationService service, string table, string column, Guid value)
        {
            var query = new QueryExpression(table) { ColumnSet = new ColumnSet(true), PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 } };
            query.Criteria.AddCondition(column, ConditionOperator.Equal, value);
            query.AddOrder(table + "id", OrderType.Ascending);
            var rows = new List<Entity>();
            while (true) {
                var page = service.RetrieveMultiple(query); rows.AddRange(page.Entities);
                if (!page.MoreRecords) return rows;
                if (++query.PageInfo.PageNumber > 1000) Rules.Fail("The complete credit history could not be read.");
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
        }
        private static void RequireAdmin(IOrganizationService system, Guid user)
        {
            var direct = new QueryExpression("role") { ColumnSet = new ColumnSet("roleid"), TopCount = 1 };
            direct.Criteria.AddCondition("name", ConditionOperator.Equal, "A365 - Payroll Admin");
            direct.AddLink("systemuserroles", "roleid", "roleid").LinkCriteria.AddCondition("systemuserid", ConditionOperator.Equal, user);
            if (system.RetrieveMultiple(direct).Entities.Count > 0) return;
            var team = new QueryExpression("role") { ColumnSet = new ColumnSet("roleid"), TopCount = 1 };
            team.Criteria.AddCondition("name", ConditionOperator.Equal, "A365 - Payroll Admin");
            team.AddLink("teamroles", "roleid", "roleid").AddLink("teammembership", "teamid", "teamid").LinkCriteria.AddCondition("systemuserid", ConditionOperator.Equal, user);
            if (system.RetrieveMultiple(team).Entities.Count == 0) Rules.Fail("Payroll Admin access is required.");
        }
    }

    /// <summary>Register synchronously on Create/Update/Delete/Upsert and bulk
    /// variants of Leave and its ledger. No client flag authorizes bypass.</summary>
    public sealed class ProtectLeaveWrites : IPlugin
    {
        public void Execute(IServiceProvider services)
        {
            var context = (IPluginExecutionContext)services.GetService(typeof(IPluginExecutionContext));
            var tracing = (ITracingService)services.GetService(typeof(ITracingService));
            if (tracing != null)
                for (var item = context; item != null; item = item.ParentContext)
                    tracing.Trace("LeaveGuard message={0} entity={1} stage={2} depth={3} transaction={4}", item.MessageName, item.PrimaryEntityName, item.Stage, item.Depth, item.IsInTransaction);
            // ParentContext is a platform-provided snapshot. Do not require a
            // SharedVariables mutation made later by the Custom API handler to
            // appear in that snapshot. The synchronous API ancestry is the
            // trust boundary: its handler checks the initiating identity before
            // performing any writes, and custom processing steps are disabled.
            // A direct caller cannot manufacture this parent execution chain.
            if (context.IsInTransaction)
                for (var parent = context.ParentContext; parent != null; parent = parent.ParentContext)
                    if (parent.MessageName == LeaveCommand.Api && parent.IsInTransaction)
                    {
                        Request request = null;
                        try { if (parent.InputParameters.Contains("Request")) request = new JavaScriptSerializer().Deserialize<Request>((string)parent.InputParameters["Request"]); } catch { }
                        bool conversion = context.PrimaryEntityName == "a365_leavecashconversion" || context.PrimaryEntityName == "a365_leaveconversionyear";
                        if (request != null && request.command == "conversionMarkPaid" && context.PrimaryEntityName == "a365_leavecredittransaction")
                        {
                            if (ConversionCommands.IsPaymentCreditWrite(context, request)) return;
                            Rules.Fail("Conversion payment can only append its validated VL deduction or compensating restoration.");
                        }
                        if (request != null && (request.command == "autoPersonal" || request.command == "autoAll" || request.command == "autoRetry" || request.command == "autoStep" || request.command == "autoFail" || request.command == "recordRegularization"))
                        {
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && (context.MessageName == "Create" || context.MessageName == "Update" || context.MessageName == "CreateMultiple" || context.MessageName == "UpdateMultiple");
                            bool credit = context.PrimaryEntityName == "a365_leavecredittransaction" && (context.MessageName == "Create" || context.MessageName == "CreateMultiple") && (request.command == "autoPersonal" || request.command == "autoStep" || request.command == "recordRegularization");
                            if (coordination || credit) return;
                            Rules.Fail("Automatic leave updates can only append due credits and coordinate processing.");
                        }
                        if (request != null && request.command == "correct2026")
                        {
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && (context.MessageName == "Create" || context.MessageName == "Update" || context.MessageName == "CreateMultiple" || context.MessageName == "UpdateMultiple");
                            bool ledger = context.PrimaryEntityName == "a365_leavecredittransaction" && (context.MessageName == "Create" || context.MessageName == "Update" || context.MessageName == "CreateMultiple" || context.MessageName == "UpdateMultiple");
                            if (coordination || ledger) return;
                            Rules.Fail("The 2026 correction can only reclassify credits and append audit receipts.");
                        }
                        if (request != null && request.command == "syncEmployee")
                        {
                            bool create = context.MessageName == "Create" || context.MessageName == "CreateMultiple";
                            bool update = context.MessageName == "Update" || context.MessageName == "UpdateMultiple";
                            if ((context.PrimaryEntityName == "a365_leavecoordination" && (create || update)) ||
                                (context.PrimaryEntityName == "a365_leavecredittransaction" && create) ||
                                (context.PrimaryEntityName == "a365_leavecashconversion" && create) ||
                                (context.PrimaryEntityName == "a365_leaveconversionyear" && update)) return;
                            Rules.Fail("Employee leave sync can only append credits and a missing unpaid conversion row.");
                        }
                        if (request != null && request.command == "refreshBalances")
                        {
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && (context.MessageName == "Create" || context.MessageName == "CreateMultiple" || context.MessageName == "Update" || context.MessageName == "UpdateMultiple");
                            bool credit = context.PrimaryEntityName == "a365_leavecredittransaction" && (context.MessageName == "Create" || context.MessageName == "CreateMultiple");
                            if (coordination || credit) return;
                            Rules.Fail("Leave refresh can only append credit adjustments and coordinate employees.");
                        }
                        if (request != null && request.command == "delete")
                        {
                            bool sourceDelete = context.PrimaryEntityName == "a365_leave" && context.MessageName == "Delete";
                            // Dataverse merges single-record Create/Update
                            // pipelines with their bulk equivalents. These
                            // paired events inherit the same trusted API gate.
                            bool createOrUpdate = context.MessageName == "Create" || context.MessageName == "CreateMultiple" || context.MessageName == "Update" || context.MessageName == "UpdateMultiple";
                            bool ledgerWrite = context.PrimaryEntityName == "a365_leavecredittransaction" && createOrUpdate;
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && createOrUpdate;
                            if (sourceDelete || ledgerWrite || coordination) return;
                            Rules.Fail("Leave deletion cannot modify these records.");
                        }
                        if (request != null && request.command == "conversionLoadActive")
                        {
                            bool create = context.MessageName == "Create" || context.MessageName == "CreateMultiple";
                            bool update = context.MessageName == "Update" || context.MessageName == "UpdateMultiple";
                            bool add = context.PrimaryEntityName == "a365_leavecashconversion" && create;
                            bool headerGate = context.PrimaryEntityName == "a365_leaveconversionyear" && update;
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && (create || update);
                            if (add || headerGate || coordination) return;
                            Rules.Fail("Loading employees cannot modify existing conversion rows or credits.");
                        }
                        if (request != null && request.command == "conversionUnlock")
                        {
                            bool header = context.PrimaryEntityName == "a365_leaveconversionyear" && (context.MessageName == "Update" || context.MessageName == "UpdateMultiple" || context.MessageName == "SetState");
                            bool coordination = context.PrimaryEntityName == "a365_leavecoordination" && (context.MessageName == "Create" || context.MessageName == "CreateMultiple" || context.MessageName == "Update" || context.MessageName == "UpdateMultiple");
                            if (header || coordination) return;
                            Rules.Fail("Unlock can only reopen the conversion year and coordinate employees.");
                        }
                        if (request != null && (conversion ? request.command == "conversionCreate" || request.command == "conversionSave" || (request.command == "conversionMarkPaid" && (context.MessageName == "Update" || context.MessageName == "UpdateMultiple" || (context.PrimaryEntityName == "a365_leaveconversionyear" && context.MessageName == "SetState"))) : request.command == "issue" || request.command == "prepareEmail" || request.command == "completeEmail" || ((request.command == "conversionSave" || request.command == "conversionMarkPaid") && context.PrimaryEntityName == "a365_leavecoordination" && (context.MessageName == "Create" || context.MessageName == "CreateMultiple" || context.MessageName == "Update" || context.MessageName == "UpdateMultiple")))) return;
                        Rules.Fail("This Leave command cannot modify these records.");
                    }
            Rules.Fail("Use the validated Leave command. Direct changes to Leave or credit history are not permitted.");
        }
    }
}
