using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using A365.Leave.Plugins;

public static class PartialPaidLeaveTests
{
    private static int checks;
    public static int RunCalendarCorrection()
    {
        checks = 0;
        var fake = new Fake();
        var old = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        old["a365_employee"] = new EntityReference("a365_employee", fake.Employee);
        old["a365_creditperiod"] = "2026-04-01"; old["a365_year"] = 2026;
        old["a365_days"] = 5m; old["a365_creditpool"] = new OptionSetValue(749910001); old["a365_transactiontype"] = new OptionSetValue(749910001);
        old["a365_transactionkey"] = "AUTO-2026-04-01-SL-2026-04-01"; old["a365_periodkey"] = old["a365_transactionkey"]; fake.Rows.Add(old);
        var request = new Request { command = "correct2026Preview", employeeId = fake.Employee.ToString("D"), year = 2026 };
        var preview = fake.Send(request); int before = fake.Rows.Count;
        Check(Convert.ToInt32(preview["affected"]) == 1 && old.GetAttributeValue<string>("a365_creditperiod") == "2026-04-01", "Correction preview never writes");
        request.command = "correct2026"; request.version = "stale";
        bool rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected && fake.Rows.Count == before, "Stale correction rolls back lock and all writes");
        request.version = (string)preview["version"]; fake.FailResetEmployee = fake.Employee;
        rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected && fake.Rows.Single(row => row.Id == old.Id).GetAttributeValue<string>("a365_creditperiod") == "2026-04-01", "Receipt failure rolls back period and key updates");
        fake.FailResetEmployee = Guid.Empty;
        fake.Send(request); old = fake.Rows.Single(row => row.Id == old.Id);
        Check(old.GetAttributeValue<string>("a365_creditperiod") == "2026-01-01" && old.GetAttributeValue<decimal>("a365_days") == 5m, "Correction preserves amount and source identity");
        Check(old.GetAttributeValue<string>("a365_transactionkey") == "AUTO-2026-01-01-SL-2026-01-01" && old.GetAttributeValue<string>("a365_periodkey") == old.GetAttributeValue<string>("a365_transactionkey"), "Missing canonical automatic grant is renamed for idempotency");
        var receipt = fake.Rows.Single(row => row.GetAttributeValue<string>("a365_transactionkey") == "CALENDAR2026-" + old.Id.ToString("D"));
        Check(receipt.GetAttributeValue<decimal>("a365_days") == 0m && receipt.GetAttributeValue<string>("a365_note").Contains("AUTO-2026-04-01-SL-2026-04-01"), "Zero-value receipt retains before identity and audit trail");
        int completed = fake.Rows.Count;
        Check(Convert.ToInt32(fake.Send(request)["affected"]) == 0 && fake.Rows.Count == completed, "Retry does not add credits or receipts");
        var duplicate = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        foreach (var field in old.Attributes) duplicate[field.Key] = field.Value;
        duplicate["a365_creditperiod"] = "2026-04-01"; duplicate["a365_transactionkey"] = "AUTO-2026-04-01-SL-2026-04-01"; duplicate["a365_periodkey"] = duplicate["a365_transactionkey"]; fake.Rows.Add(duplicate);
        request.command = "correct2026Preview"; preview = fake.Send(request); request.version = (string)preview["version"]; request.command = "correct2026"; fake.Send(request);
        Check(duplicate.GetAttributeValue<string>("a365_transactionkey") == "AUTO-2026-04-01-SL-2026-04-01" && duplicate.GetAttributeValue<string>("a365_creditperiod") == "2026-01-01", "Existing canonical grant is reused without key collision or deleting historical grants");
        Check(fake.Rows.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 10m, "Signed calendar-year totals remain unchanged");
        request.year = 2025; rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected, "Correction cannot target another year");
        var linked = new Fake();
        var source = new Entity("a365_leave", Guid.NewGuid()); source["a365_employee"] = new EntityReference("a365_employee", linked.Employee);
        source["a365_startdate"] = new DateTime(2026, 10, 15); source["a365_enddate"] = new DateTime(2026, 10, 15); source["a365_paiddays"] = 0.5m; linked.Rows.Add(source);
        var debit = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        foreach (var field in old.Attributes) debit[field.Key] = field.Value;
        debit["a365_employee"] = new EntityReference("a365_employee", linked.Employee); debit["a365_leave"] = source.ToEntityReference();
        debit["a365_creditperiod"] = "2026-04-01"; debit["a365_days"] = -0.5m; debit["a365_transactiontype"] = new OptionSetValue(749910002);
        debit["a365_transactionkey"] = "LEAVE-" + source.Id.ToString("D") + "-DEDUCTION"; debit["a365_periodkey"] = null; linked.Rows.Add(debit);
        var linkedRequest = new Request { command = "correct2026Preview", employeeId = linked.Employee.ToString("D"), year = 2026 };
        var linkedPreview = linked.Send(linkedRequest); linkedRequest.command = "correct2026"; linkedRequest.version = (string)linkedPreview["version"]; linked.Send(linkedRequest);
        Check(debit.GetAttributeValue<decimal>("a365_days") == -0.5m && debit.GetAttributeValue<EntityReference>("a365_leave").Id == source.Id && source.GetAttributeValue<decimal>("a365_paiddays") == 0.5m, "Linked leave snapshots and negative deductions remain unchanged");
        var conflict = new Fake();
        var conflictingOld = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        foreach (var field in duplicate.Attributes) conflictingOld[field.Key] = field.Value;
        conflictingOld["a365_employee"] = new EntityReference("a365_employee", conflict.Employee); conflictingOld["a365_creditperiod"] = "2026-04-01"; conflict.Rows.Add(conflictingOld);
        var conflictingNew = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        foreach (var field in conflictingOld.Attributes) conflictingNew[field.Key] = field.Value;
        conflictingNew["a365_creditperiod"] = "2026-01-01"; conflictingNew["a365_transactionkey"] = "AUTO-2026-01-01-SL-2026-01-01"; conflictingNew["a365_days"] = 4m; conflict.Rows.Add(conflictingNew);
        rejected = false; try { conflict.Send(new Request { command = "correct2026Preview", employeeId = conflict.Employee.ToString("D"), year = 2026 }); } catch { rejected = true; }
        Check(rejected, "Conflicting canonical grant amounts block correction");
        fake.IsAdmin = false; request.year = 2026; rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected, "Ordinary users cannot invoke the correction");
        return checks;
    }
    public static int RunAnnualAllocation()
    {
        checks = 0;
        var ensure = typeof(LeaveCommand).GetMethod("EnsureCredits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        foreach (var year in new[] { 2027, 2028 })
        {
            var rows = new List<Entity>();
            var employee = Guid.NewGuid();
            var period = new DateTime(year, 1, 1);
            var dates = new[] { period, period.AddMonths(1).AddDays(-1), period.AddMonths(1), period.AddMonths(2), period.AddMonths(6), period.AddMonths(12).AddDays(-1), period.AddMonths(12) };
            var expectedVL = new[] { 0.83m, 0.83m, 1.67m, 2.5m, 5.83m, 10m, 10m };
            for (int index = 0; index < dates.Length; index++)
            {
                ensure.Invoke(null, new object[] { null, rows, employee, new DateTime(2020, 1, 1), period, dates[index], false, 749910100 });
                Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == expectedVL[index], "VL is available at month start with exact annual rounding");
                Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910001).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 5m, "Annual SL remains five days");
                Check(rows.All(row => row.GetAttributeValue<string>("a365_creditperiod") == year + "-01-01"), "Credits stay in their earned cycle without carryover");
                int count = rows.Count;
                ensure.Invoke(null, new object[] { null, rows, employee, new DateTime(2020, 1, 1), period, dates[index], false, 749910100 });
                Check(rows.Count == count, "Repeated previews cannot duplicate credits");
            }
            var newHire = new List<Entity>();
            ensure.Invoke(null, new object[] { null, newHire, employee, period.AddDays(14), period, period.AddMonths(2), false, 749910100 });
            Check(newHire.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 1.67m, "Existing Regular mid-January hire excludes the partial month and has February/March by March 1");
        }
        var legacy = new List<Entity>();
        ensure.Invoke(null, new object[] { null, legacy, Guid.NewGuid(), new DateTime(2020, 1, 1), new DateTime(2026, 4, 1), new DateTime(2026, 12, 31), false, 749910100 });
        Check(legacy.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 7.5m, "Start-of-month credits retain the supplied period boundary");
        return checks;
    }
    public static int RunSickEligibility()
    {
        checks = 0;
        var ensure = typeof(LeaveCommand).GetMethod("EnsureCredits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        foreach (int year in new[] { 2026, 2027, 2028 })
        {
            var period = new DateTime(year, 1, 1); var rows = new List<Entity>(); var id = Guid.NewGuid();
            ensure.Invoke(null, new object[] { null, rows, id, period.AddYears(-1), period, period, false, 749910101 });
            Check(rows.Count == 0, "January 1 never grants probationary SL");
            ensure.Invoke(null, new object[] { null, rows, id, period.AddYears(-1), period, period.AddMonths(6), false, 749910101 });
            Check(!rows.Any(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910001), "Probationary monthly accrual excludes SL");
            ensure.Invoke(null, new object[] { null, rows, id, period.AddYears(-1), period, period.AddMonths(6), false, 749910100 });
            Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910001).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 5m, "Midyear regularization grants full five SL");
            int count = rows.Count;
            ensure.Invoke(null, new object[] { null, rows, id, period.AddYears(-1), period, period.AddMonths(6), false, 749910100 });
            Check(rows.Count == count, "Regularization retry never duplicates grant");
        }
        var fake = new Fake(); var person = fake.Rows.Single(row => row.LogicalName == "a365_employee" && row.Id == fake.Employee);
        person["a365_employmenttype"] = new OptionSetValue(749910101);
        var request = new Request { command = "syncEmployee", employeeId = fake.Employee.ToString("D"), year = DateTime.UtcNow.AddHours(8).Year };
        Check(Convert.ToDecimal(fake.Send(request)["SL"]) == 0m, "Probationary sync saves no SL");
        Check(Convert.ToDecimal(RefreshRow(fake.Send(new Request { command = "refreshPreview" }))["SL"]) == 0m, "Refresh preview uses probationary entitlement");
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910001) == 0m, "Refresh cannot grant probationary SL");
        var stale = ResetRequest(fake);
        person["a365_employmenttype"] = new OptionSetValue(749910100);
        bool rejected = false;
        try { fake.Send(stale); } catch { rejected = true; }
        Check(rejected, "Employment type change invalidates refresh preview");
        person = fake.Rows.Single(row => row.LogicalName == "a365_employee" && row.Id == fake.Employee);
        Check(Convert.ToDecimal(fake.Send(request)["SL"]) == 5m, "Regularization persists five SL");
        int saved = fake.Rows.Count;
        fake.Send(request);
        Check(fake.Rows.Count == saved, "Persisted regularization is idempotent");
        person["a365_employmenttype"] = new OptionSetValue(749910101);
        Check(Convert.ToDecimal(fake.Send(request)["SL"]) == 0m, "Existing automatic grant is offset for probationary employee");
        saved = fake.Rows.Count; fake.Send(request);
        Check(fake.Rows.Count == saved, "Eligibility adjustment is idempotent");
        person["a365_employmenttype"] = new OptionSetValue(749910100);
        Check(Convert.ToDecimal(fake.Send(request)["SL"]) == 5m, "Regularization restores entitlement once without rewriting grant");
        ResetCredit(fake, fake.Employee, 749910001, -1m, Rules.Period(DateTime.UtcNow.AddHours(8).Date), request.year);
        Check(Convert.ToDecimal(fake.Send(request)["SL"]) == 4m, "Sync preserves used SL");
        return checks;
    }
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    public static int RunEmployeeSync()
    {
        checks = 0;
        var today = DateTime.UtcNow.AddHours(8).Date;
        decimal earned = Decimal.Round(10m * today.Month / 12m, 2, MidpointRounding.AwayFromZero);
        var fake = new Fake();
        var employee = fake.Rows.Single(row => row.LogicalName == "a365_employee");
        employee["a365_datehired"] = today.AddYears(-1); employee["a365_basicmonthlysalary"] = new Money(22000m);
        var header = new Entity("a365_leaveconversionyear", Guid.NewGuid());
        header["a365_year"] = today.Year; header["a365_name"] = "Sync test"; header["versionnumber"] = 1L; header["statecode"] = new OptionSetValue(0); fake.Rows.Add(header);
        var request = new Request { command = "syncEmployee", employeeId = fake.Employee.ToString("D"), year = today.Year };
        var result = fake.Send(request);
        Check(Convert.ToDecimal(result["VL"]) == earned, "Backdated hire receives due current-year months including this month");
        Check(Convert.ToDecimal(result["SL"]) == 5m && (bool)result["conversionAdded"], "Sync initializes SL and conversion row");
        var detail = fake.Rows.Single(row => row.LogicalName == "a365_leavecashconversion");
        Check(detail.GetAttributeValue<Money>("a365_dailyrateused").Value == 1000m, "Conversion snapshots salary-derived rate");
        detail["a365_availablevl"] = 2m; detail["a365_days"] = 1m;
        int count = fake.Rows.Count; result = fake.Send(request);
        Check(fake.Rows.Count == count && !(bool)result["conversionAdded"], "Retry cannot duplicate credits or rows");
        Check(detail.GetAttributeValue<decimal>("a365_days") == 1m, "Sync preserves manual limits");
        var deduction = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        deduction["a365_employee"] = employee.ToEntityReference(); deduction["a365_creditperiod"] = Rules.Iso(Rules.Period(today));
        deduction["a365_year"] = today.Year; deduction["a365_creditpool"] = new OptionSetValue(749910000); deduction["a365_days"] = -0.5m; fake.Rows.Add(deduction);
        result = fake.Send(request);
        Check(Convert.ToDecimal(result["VL"]) == earned - 0.5m, "Sync preserves deductions instead of resetting");
        Check(!fake.Rows.Any(row => row.LogicalName == "a365_leave"), "No dummy leave or email");
        fake.IsAdmin = false; count = fake.Rows.Count; bool rejected = false;
        try { fake.Send(request); } catch { rejected = true; }
        Check(rejected && fake.Rows.Count == count, "Non-admin cannot sync"); fake.IsAdmin = true;
        request.year--; rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected, "Historical writes rejected"); request.year++;
        var noHeader = new Fake();
        result = noHeader.Send(new Request { command = "syncEmployee", employeeId = noHeader.Employee.ToString("D"), year = today.Year });
        Check(!(bool)result["conversionAdded"] && !noHeader.Rows.Any(row => row.LogicalName == "a365_leaveconversionyear"), "No unsolicited conversion year");
        var paid = new Fake();
        var paidHeader = new Entity("a365_leaveconversionyear", Guid.NewGuid()); paidHeader["a365_year"] = today.Year; paidHeader["statecode"] = new OptionSetValue(1); paid.Rows.Add(paidHeader);
        result = paid.Send(new Request { command = "syncEmployee", employeeId = paid.Employee.ToString("D"), year = today.Year });
        Check(!(bool)result["conversionAdded"] && !paid.Rows.Any(row => row.LogicalName == "a365_leavecashconversion"), "Paid roster remains frozen");
        var failed = new Fake();
        var failedHeader = new Entity("a365_leaveconversionyear", Guid.NewGuid()); failedHeader["a365_year"] = today.Year; failedHeader["versionnumber"] = 1L; failedHeader["statecode"] = new OptionSetValue(0); failed.Rows.Add(failedHeader);
        // Missing salary fails conversion setup after the grants have been planned/posted.
        count = failed.Rows.Count; rejected = false;
        var failedRequest = new Request { command = "syncEmployee", employeeId = failed.Employee.ToString("D"), year = today.Year };
        try { failed.Send(failedRequest); } catch { rejected = true; }
        Check(rejected && failed.Rows.Count == count, "Conversion failure rolls back credits and locks");
        failed.Rows.Single(row => row.LogicalName == "a365_employee")["a365_basicmonthlysalary"] = new Money(22000m);
        failed.Send(failedRequest);
        Check(failed.Rows.Count(row => row.LogicalName == "a365_leavecashconversion") == 1, "Failed setup is retryable");
        foreach (var mode in new[] { "future", "inactive", "ended", "legacy", "missing-hire" })
        {
            var invalid = new Fake(); var person = invalid.Rows.Single(row => row.LogicalName == "a365_employee");
            if (mode == "future") person["a365_datehired"] = today.AddDays(1);
            if (mode == "inactive") person["a365_employmentstatus"] = new OptionSetValue(749910001);
            if (mode == "ended") person["a365_enddate"] = today.AddDays(-1);
            if (mode == "missing-hire") person.Attributes.Remove("a365_datehired");
            if (mode == "legacy") {
                var old = new Entity("a365_leavecredittransaction", Guid.NewGuid()); old["a365_employee"] = person.ToEntityReference(); old["a365_year"] = today.Year;
                old["a365_creditperiod"] = (today.Year - 1) + "-04-01"; invalid.Rows.Add(old);
            }
            rejected = false;
            try { result = invalid.Send(new Request { command = "syncEmployee", employeeId = invalid.Employee.ToString("D"), year = today.Year }); } catch { rejected = true; }
            Check(mode == "legacy" || mode == "missing-hire" ? rejected : !(bool)result["eligible"], "Eligibility/history: " + mode);
            Check(!invalid.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction" && row.Contains("a365_transactionkey")), "Invalid sync posts no grants: " + mode);
        }
        return checks;
    }
    public static int RunAutomaticCredits()
    {
        checks = 0;
        var ensure = typeof(LeaveCommand).GetMethod("EnsureCredits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var employee = Guid.NewGuid(); var rows = new List<Entity>(); var period = new DateTime(2026, 1, 1);
        ensure.Invoke(null, new object[] { null, rows, employee, period.AddYears(-1), period, new DateTime(2026, 10, 1), false, 749910100 });
        var before = rows.ToDictionary(row => row.GetAttributeValue<string>("a365_transactionkey"), row => row.GetAttributeValue<decimal>("a365_days"));
        var usage = new Entity("a365_leavecredittransaction", Guid.NewGuid()); usage["a365_creditpool"] = new OptionSetValue(749910000); usage["a365_days"] = -6m; rows.Add(usage);
        Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 2.33m, "October example starts at 2.33 after six used days");
        ensure.Invoke(null, new object[] { null, rows, employee, period.AddYears(-1), period, new DateTime(2026, 12, 1), false, 749910100 });
        Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 4m, "December adds 0.84 November plus 0.83 December, leaving four");
        Check(before.All(pair => rows.Single(row => row.GetAttributeValue<string>("a365_transactionkey") == pair.Key).GetAttributeValue<decimal>("a365_days") == pair.Value), "Original automatic credits are unchanged");
        int count = rows.Count;
        ensure.Invoke(null, new object[] { null, rows, employee, period.AddYears(-1), period, new DateTime(2026, 12, 1), false, 749910100 });
        Check(rows.Count == count, "Repeated December checks cannot add another increment");
        ensure.Invoke(null, new object[] { null, rows, employee, period.AddYears(-1), period, new DateTime(2026, 12, 1), false, 749910101 });
        Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == -6m, "Probationary entitlement is offset; historical paid usage remains for review");
        Check(rows.Contains(usage) && usage.GetAttributeValue<decimal>("a365_days") == -6m, "Eligibility corrections never rewrite usage");
        var marker = new Entity("a365_leavecredittransaction", Guid.NewGuid()); marker["a365_transactionkey"] = "REGULARIZATION-2026-11-15";
        marker["a365_note"] = "2026-11-15"; marker["a365_creditpool"] = new OptionSetValue(749910000); rows.Add(marker);
        ensure.Invoke(null, new object[] { null, rows, employee, period.AddYears(-1), period, new DateTime(2026, 12, 1), false, 749910100 });
        Check(rows.Where(row => row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 1.67m - 6m, "Regularization in November grants two months, without probationary back-credit");

        var fake = new Fake();
        var own = fake.Rows.Single(row => row.Id == fake.Employee); own["a365_systemuser"] = new EntityReference("systemuser", fake.User);
        var pastPeriod = Rules.Period(DateTime.UtcNow.AddHours(8).Date).AddYears(-1);
        var pastCredit = ResetCredit(fake, fake.Employee, 749910000, 12m, pastPeriod, pastPeriod.Year);
        var other = new Entity("a365_employee", Guid.NewGuid()); other["a365_name"] = "Other"; other["a365_datehired"] = period.AddYears(-1); other["a365_employmentstatus"] = new OptionSetValue(749910000); fake.Rows.Add(other);
        fake.IsAdmin = false;
        var personal = new Request { command = "autoPersonal", employeeId = fake.Employee.ToString("D") };
        Check((bool)fake.Send(personal)["eligible"], "Employee can trigger own server-controlled credit posting");
        Check(!fake.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_employee").Id == other.Id), "Personal posting leaves B untouched");
        count = fake.Rows.Count; fake.Send(personal); Check(fake.Rows.Count == count, "Employee-first repeat is idempotent");
        personal.employeeId = other.Id.ToString("D"); bool rejected = false;
        try { fake.Send(personal); } catch { rejected = true; }
        Check(rejected && fake.Rows.Count == count, "Employee cannot target B");
        rejected = false; try { fake.Send(new Request { command = "autoAll" }); } catch { rejected = true; }
        Check(rejected && fake.Rows.Count == count, "Employee cannot start all-employee job");
        rejected = false; try { fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") }); } catch { rejected = true; }
        Check(rejected, "Employee cannot choose regularization eligibility");

        fake.IsAdmin = true;
        rejected = false; try { fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") }); } catch { rejected = true; }
        Check(rejected, "Even an admin cannot forge a regularization without the employee transition");
        var transition = new RemoteExecutionContext { MessageName = "Update", PrimaryEntityName = "a365_employee", PrimaryEntityId = fake.Employee, Stage = 40, Mode = 0, IsInTransaction = true };
        var pre = new Entity("a365_employee", fake.Employee); pre["a365_employmenttype"] = new OptionSetValue(749910101); transition.PreEntityImages["EmploymentBefore"] = pre;
        var target = new Entity("a365_employee", fake.Employee); target["a365_employmenttype"] = new OptionSetValue(749910100); transition.InputParameters["Target"] = target;
        fake.Context.ParentContext = transition;
        fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        Check(fake.Rows.Count(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REGULARIZATION-")) == 1, "Real transition records one server date marker");
        fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        Check(fake.Rows.Count(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REGULARIZATION-")) == 1, "Repeated transition marker cannot duplicate");
        transition.PrimaryEntityId = Guid.Empty;
        fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        Check(fake.Rows.Count(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REGULARIZATION-")) == 1, "Snapshot without primary identity uses the matching Target and stays idempotent");
        var apiSnapshot = new RemoteExecutionContext { MessageName = "a365_LeaveCommand", IsInTransaction = true, ParentContext = transition };
        apiSnapshot.InputParameters["Request"] = new JavaScriptSerializer().Serialize(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        fake.Context.ParentContext = apiSnapshot;
        fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        Check(fake.Rows.Count(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REGULARIZATION-")) == 1, "Matching API wrapper preserves the genuine transition without duplicate markers");
        foreach (var invalid in new[] { "employee", "target", "image", "missingImage", "type", "stage", "mode", "transaction", "wrapper", "wrapperRequest" })
        {
            var beforeCount = fake.Rows.Count;
            if (invalid == "employee") transition.PrimaryEntityId = Guid.NewGuid();
            if (invalid == "target") target.Id = Guid.NewGuid();
            if (invalid == "image") pre.Id = Guid.NewGuid();
            if (invalid == "missingImage") transition.PreEntityImages.Clear();
            if (invalid == "type") pre["a365_employmenttype"] = new OptionSetValue(749910100);
            if (invalid == "stage") transition.Stage = 20;
            if (invalid == "mode") transition.Mode = 1;
            if (invalid == "transaction") transition.IsInTransaction = false;
            if (invalid == "wrapper") apiSnapshot.MessageName = "OtherApi";
            if (invalid == "wrapperRequest") apiSnapshot.InputParameters["Request"] = "{\"command\":\"autoPersonal\"}";
            rejected = false;
            try { fake.Send(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") }); } catch { rejected = true; }
            Check(rejected && fake.Rows.Count == beforeCount, "Invalid regularization " + invalid + " is rejected before any write");
            transition.PrimaryEntityId = Guid.Empty; target.Id = fake.Employee; pre.Id = fake.Employee;
            pre["a365_employmenttype"] = new OptionSetValue(749910101);
            transition.Stage = 40; transition.Mode = 0; transition.IsInTransaction = true; apiSnapshot.MessageName = "a365_LeaveCommand";
            transition.PreEntityImages["EmploymentBefore"] = pre;
            apiSnapshot.InputParameters["Request"] = new JavaScriptSerializer().Serialize(new Request { command = "recordRegularization", employeeId = fake.Employee.ToString("D") });
        }
        fake.Context.ParentContext = null;
        own = fake.Rows.Single(row => row.LogicalName == "a365_employee" && row.Id == fake.Employee);
        own["a365_employmenttype"] = new OptionSetValue(749910100);
        personal.employeeId = fake.Employee.ToString("D");
        Check(Convert.ToDecimal(fake.Send(personal)["VL"]) == 0.83m, "Newly Regular employee receives only the regularization month's VL");
        var regularizedPreview = fake.Send(new Request { command = "refreshPreview" });
        var regularizedRow = ((System.Collections.ArrayList)regularizedPreview["employees"]).Cast<Dictionary<string, object>>().Single(row => (string)row["employeeId"] == fake.Employee.ToString("D"));
        Check(Convert.ToDecimal(regularizedRow["earnedVL"]) == 0.83m, "Refresh projection retains regularization evidence; actual " + regularizedRow["earnedVL"]);

        fake.PageEmployees = true;
        var jobId = Guid.Parse("0e3ce7dc-c2d5-41fb-9b1d-0d361bf66b3e");
        var status = fake.Send(new Request { command = "autoAll" });
        Check((string)status["status"] == "queued", "Admin queues durable server job");
        var oldAttempt = fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        fake.Send(new Request { command = "autoStep", version = oldAttempt });
        count = fake.Rows.Count;
        fake.Send(new Request { command = "autoStep", version = oldAttempt });
        Check(fake.Rows.Count == count, "Old async delivery cannot repeat a committed page");
        var attempt = fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        fake.Send(new Request { command = "autoFail", version = oldAttempt });
        Check((string)fake.Send(new Request { command = "autoStatus" })["status"] == "queued", "Uncertain successful page cannot be downgraded by a late failure");
        fake.Send(new Request { command = "autoFail", version = attempt });
        Check((string)fake.Send(new Request { command = "autoStatus" })["status"] == "failed", "Current failed attempt is visible");
        fake.Send(new Request { command = "autoRetry" });
        attempt = fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        status = fake.Send(new Request { command = "autoStep", version = attempt });
        Check((string)status["status"] == "completed" && Convert.ToInt32(status["processed"]) == 2, "Retry resumes saved paging and completes everyone");
        Check(fake.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_employee").Id == other.Id), "Admin job posts B as well as A");
        personal.employeeId = fake.Employee.ToString("D"); count = fake.Rows.Count; fake.IsAdmin = false;
        int cachedWrites = fake.CoordinationWrites; fake.Send(personal);
        Check(fake.CoordinationWrites == cachedWrites, "Verified personal revisit performs no coordination writes or accrual posting");
        Check(fake.Rows.Count == count, "Admin-first then employee visit adds nothing twice");
        fake.IsAdmin = true;
        int cachedReads = fake.LedgerReads;
        Check((string)fake.Send(new Request { command = "autoAll" })["status"] == "completed", "A later unchanged admin visit reuses successful processing");
        Check(fake.LedgerReads == cachedReads && fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token") == attempt, "Admin reuse avoids ledger scans and does not enqueue another attempt");
        fake.Rows.Single(row => row.LogicalName == "a365_employee" && row.Id == other.Id)["versionnumber"] = 1L;
        Check((string)fake.Send(new Request { command = "autoAll" })["status"] == "queued", "Employee input revision invalidates successful admin processing");
        var beforePolicyAttempt = fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        var policyRow = fake.Rows.Single(row => row.LogicalName == "a365_leavepolicy");
        policyRow["a365_policyjson"] = policyRow.GetAttributeValue<string>("a365_policyjson") + " ";
        fake.Send(new Request { command = "autoAll" });
        Check(fake.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token") != beforePolicyAttempt, "Policy inputs invalidate the saved job revision");
        var job = fake.Rows.Single(row => row.Id == jobId);
        var oldDayState = Json.Deserialize<Dictionary<string, object>>(job.GetAttributeValue<string>("a365_name").Substring("AUTO-CREDITS:".Length));
        oldDayState["day"] = DateTime.UtcNow.AddHours(8).Date.AddDays(-1).ToString("yyyy-MM-dd");
        job["a365_name"] = "AUTO-CREDITS:" + Json.Serialize(oldDayState);
        Check((string)fake.Send(new Request { command = "autoAll" })["day"] == DateTime.UtcNow.AddHours(8).ToString("yyyy-MM-dd"), "New Manila day cannot reuse the prior-day job");
        fake.Send(new Request { command = "syncEmployee", employeeId = fake.Employee.ToString("D"), year = DateTime.UtcNow.AddHours(8).Year });
        cachedWrites = fake.CoordinationWrites;
        fake.Send(personal);
        Check(fake.CoordinationWrites > cachedWrites, "A normal financial lock invalidates the personal checkpoint");
        Check(!fake.Rows.Any(row => row.LogicalName == "a365_leavecashconversion" || row.LogicalName == "a365_leave"), "Automatic sync creates neither conversion nor dummy leave");
        Check(fake.Rows.Single(row => row.Id == pastCredit.Id).GetAttributeValue<decimal>("a365_days") == 12m, "Automatic catch-up and eligibility corrections preserve prior-year records");
        var unauthorizedWorker = new Fake(); unauthorizedWorker.Send(new Request { command = "autoAll" });
        var unauthorizedJob = unauthorizedWorker.Rows.Single(row => row.Id == jobId);
        var unauthorizedStep = new Request { command = "autoStep", version = unauthorizedJob.GetAttributeValue<string>("a365_token") };
        unauthorizedWorker.Context.UserId = Guid.NewGuid();
        rejected = false; try { unauthorizedWorker.Send(unauthorizedStep); } catch { rejected = true; }
        Check(rejected && !unauthorizedWorker.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction"), "An initiating admin cannot authorize a non-admin effective worker caller");
        unauthorizedWorker.Context.UserId = unauthorizedWorker.User;
        var mismatchedState = Json.Deserialize<Dictionary<string, object>>(unauthorizedJob.GetAttributeValue<string>("a365_name").Substring("AUTO-CREDITS:".Length));
        mismatchedState["requestedBy"] = Guid.NewGuid().ToString("D");
        unauthorizedWorker.Rows.Single(row => row.Id == jobId)["a365_name"] = "AUTO-CREDITS:" + Json.Serialize(mismatchedState);
        rejected = false; try { unauthorizedWorker.Send(unauthorizedStep); } catch { rejected = true; }
        Check(rejected && !unauthorizedWorker.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction"), "A worker caller must match the saved requesting admin");
        var worker = new Fake(); worker.Send(new Request { command = "autoAll" });
        var image = new Entity("a365_leavecoordination", jobId);
        foreach (var field in worker.Rows.Single(row => row.Id == jobId).Attributes) image[field.Key] = field.Value;
        var asyncContext = new RemoteExecutionContext { MessageName = "Create", PrimaryEntityName = "a365_leavecoordination", PrimaryEntityId = jobId, Mode = 1, Stage = 40, InitiatingUserId = Guid.NewGuid() };
        asyncContext.PostEntityImages["CreditJob"] = image;
        worker.Context.InitiatingUserId = Guid.NewGuid(); // system-originated async job
        new AutomaticCreditWorker().Execute(new WorkerServices(worker, asyncContext));
        worker.Context.InitiatingUserId = worker.User; // status read by the admin
        Check((string)worker.Send(new Request { command = "autoStatus" })["status"] == "completed", "Asynchronous worker completes without a browser polling loop");
        count = worker.Rows.Count; new AutomaticCreditWorker().Execute(new WorkerServices(worker, asyncContext));
        Check(worker.Rows.Count == count, "Re-delivered async worker event is harmless");
        var failedWorker = new Fake(); failedWorker.Send(new Request { command = "autoAll" });
        failedWorker.FailResetEmployee = failedWorker.Employee;
        image = new Entity("a365_leavecoordination", jobId);
        foreach (var field in failedWorker.Rows.Single(row => row.Id == jobId).Attributes) image[field.Key] = field.Value;
        asyncContext.InitiatingUserId = failedWorker.User; asyncContext.PostEntityImages["CreditJob"] = image;
        new AutomaticCreditWorker().Execute(new WorkerServices(failedWorker, asyncContext));
        Check((string)failedWorker.Send(new Request { command = "autoStatus" })["status"] == "failed" && !failedWorker.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction"), "Worker failure records failed progress after rolling back its page");
        failedWorker.FailResetEmployee = Guid.Empty; failedWorker.Send(new Request { command = "autoRetry" });
        image = new Entity("a365_leavecoordination", jobId);
        foreach (var field in failedWorker.Rows.Single(row => row.Id == jobId).Attributes) image[field.Key] = field.Value;
        asyncContext.PostEntityImages["CreditJob"] = image;
        new AutomaticCreditWorker().Execute(new WorkerServices(failedWorker, asyncContext));
        Check((string)failedWorker.Send(new Request { command = "autoStatus" })["status"] == "completed", "Failed worker resumes safely after fixing the setup issue");
        var changedWorker = new Fake(); changedWorker.Send(new Request { command = "autoAll" });
        var changedAttempt = changedWorker.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        changedWorker.Rows.Single(row => row.LogicalName == "a365_employee")["versionnumber"] = 2L;
        var changedResult = changedWorker.Send(new Request { command = "autoStep", version = changedAttempt });
        Check((string)changedResult["status"] == "queued", "Inputs changed while queued require revalidation before completion");
        count = changedWorker.Rows.Count(row => row.LogicalName == "a365_leavecredittransaction");
        changedAttempt = changedWorker.Rows.Single(row => row.Id == jobId).GetAttributeValue<string>("a365_token");
        changedResult = changedWorker.Send(new Request { command = "autoStep", version = changedAttempt });
        Check((string)changedResult["status"] == "completed" && changedWorker.Rows.Count(row => row.LogicalName == "a365_leavecredittransaction") == count, "Revision recheck completes without posting duplicate credits");
        return checks;
    }
    private sealed class WorkerServices : IServiceProvider, IOrganizationServiceFactory
    {
        private readonly Fake fake;
        private readonly RemoteExecutionContext context;
        public WorkerServices(Fake service, RemoteExecutionContext execution) { fake = service; context = execution; }
        public object GetService(Type type) { return type == typeof(IPluginExecutionContext) ? (object)context : type == typeof(IOrganizationServiceFactory) ? this : null; }
        public IOrganizationService CreateOrganizationService(Guid? user) { fake.WorkerUser = user; return fake; }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    private sealed class Fake : IOrganizationService, IOrganizationServiceFactory, IServiceProvider
    {
        private sealed class GuardServices : IServiceProvider
        {
            private readonly RemoteExecutionContext context;
            public GuardServices(RemoteExecutionContext value) { context = value; }
            public object GetService(Type type) { return type == typeof(IPluginExecutionContext) ? context : null; }
        }
        private void GuardMutation(string message, Entity row)
        {
            var single = new RemoteExecutionContext { MessageName = message, PrimaryEntityName = row.LogicalName, PrimaryEntityId = row.Id, IsInTransaction = true, ParentContext = Context };
            new ProtectLeaveWrites().Execute(new GuardServices(single));
            // Dataverse merges single and bulk Create/Update pipelines, even
            // when the application calls the single-record SDK operation.
            if (message == "Create" || message == "Update") {
                var bulk = new RemoteExecutionContext { MessageName = message + "Multiple", PrimaryEntityName = row.LogicalName, IsInTransaction = true, ParentContext = single };
                bulk.InputParameters["Targets"] = new EntityCollection(new List<Entity> { row });
                new ProtectLeaveWrites().Execute(new GuardServices(bulk));
            }
        }
        public readonly List<Entity> Rows = new List<Entity>();
        public readonly Guid User = Guid.NewGuid(), Employee = Guid.NewGuid();
        public bool IsAdmin = true, FailDelete, PageEmployees, PageSources, FailConversion;
        public Guid FailResetEmployee;
        public Guid? WorkerUser;
        public int CoordinationWrites, LedgerReads;
        public readonly RemoteExecutionContext Context;
        public Fake()
        {
            Context = new RemoteExecutionContext { MessageName = "a365_LeaveCommand", IsInTransaction = true, InitiatingUserId = User, UserId = User };
            var today = DateTime.UtcNow.AddHours(8).Date;
            var employee = new Entity("a365_employee", Employee);
            employee["a365_name"] = "Synthetic employee"; employee["a365_datehired"] = today.AddYears(-2);
            employee["a365_employmentstatus"] = new OptionSetValue(749910000); Rows.Add(employee);
            var policy = new Entity("a365_leavepolicy", Guid.NewGuid()); policy["a365_name"] = "active";
            policy["a365_policyjson"] = Json.Serialize(new Policy { version = "2026-10-22.1", holidays = new Holiday[0],
                calendars = Enumerable.Range(today.Year - 1, 3).Select(year => new Coverage { year = year, complete = true }).ToArray() });
            Rows.Add(policy);
        }
        public object GetService(Type type) { return type == typeof(IPluginExecutionContext) ? (object)Context : type == typeof(IOrganizationServiceFactory) ? this : null; }
        public IOrganizationService CreateOrganizationService(Guid? id) { return this; }
        public EntityCollection RetrieveMultiple(QueryBase input)
        {
            var query = (QueryExpression)input;
            if (query.EntityName == "a365_leavecredittransaction") LedgerReads++;
            if (query.EntityName == "role") return new EntityCollection(IsAdmin && RoleLinks(query.LinkEntities).Any(condition => condition.AttributeName == "systemuserid" && Object.Equals(condition.Values[0], User)) ? new List<Entity> { new Entity("role", Guid.NewGuid()) } : new List<Entity>());
            IEnumerable<Entity> rows = Rows.Where(row => row.LogicalName == query.EntityName);
            foreach (var condition in query.Criteria.Conditions)
                rows = rows.Where(row => {
                    object value = condition.AttributeName == row.LogicalName + "id" ? (object)row.Id : row.Contains(condition.AttributeName) ? row[condition.AttributeName] : null;
                    if (value is EntityReference) value = ((EntityReference)value).Id;
                    if (value is OptionSetValue) value = ((OptionSetValue)value).Value;
                    if (condition.Operator == ConditionOperator.Equal) return Object.Equals(value, condition.Values[0]);
                    if (condition.Operator == ConditionOperator.OnOrBefore) return value != null && (DateTime)value <= (DateTime)condition.Values[0];
                    if (condition.Operator == ConditionOperator.OnOrAfter) return value != null && (DateTime)value >= (DateTime)condition.Values[0];
                    throw new Exception("Unexpected condition");
                });
            if ((PageEmployees && query.EntityName == "a365_employee") || (PageSources && query.EntityName == "a365_leave")) { var all = rows.OrderBy(row => row.Id).ToList(); int page = query.PageInfo.PageNumber; return new EntityCollection(all.Skip(page - 1).Take(1).ToList()) { MoreRecords = all.Count > page, PagingCookie = "page-" + page }; }
            return new EntityCollection(rows.Take(query.TopCount ?? 5000).ToList());
        }
        public Entity Retrieve(string table, Guid id, ColumnSet columns) { return Rows.Single(row => row.LogicalName == table && row.Id == id); }
        private static IEnumerable<ConditionExpression> RoleLinks(IEnumerable<LinkEntity> links) {
            foreach (var link in links) {
                foreach (var condition in link.LinkCriteria.Conditions) yield return condition;
                foreach (var condition in RoleLinks(link.LinkEntities)) yield return condition;
            }
        }
        public Guid Create(Entity row) { if (row.LogicalName == "a365_leavecoordination") CoordinationWrites++; if (row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_employee") != null && row.GetAttributeValue<EntityReference>("a365_employee").Id == FailResetEmployee) throw new InvalidPluginExecutionException("Synthetic reset write failure"); GuardMutation("Create", row); if (row.Id == Guid.Empty) row.Id = Guid.NewGuid(); Rows.Add(row); return row.Id; }
        public void Update(Entity row) { if (row.LogicalName == "a365_leavecoordination") CoordinationWrites++; GuardMutation("Update", row); if (FailConversion && row.LogicalName == "a365_leavecashconversion") throw new InvalidPluginExecutionException("Synthetic conversion reset failure"); var saved = Retrieve(row.LogicalName, row.Id, null); foreach (var field in row.Attributes) saved[field.Key] = field.Value; if (row.LogicalName == "a365_leaveconversionyear") saved["versionnumber"] = saved.GetAttributeValue<long>("versionnumber") + 1; }
        public void Delete(string table, Guid id)
        {
            if (table != "a365_leave") throw new Exception("Unexpected delete");
            GuardMutation("Delete", new Entity(table, id));
            if (FailDelete) throw new InvalidPluginExecutionException("Synthetic delete failure");
            if (Rows.Any(row => row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_leave") != null && row.GetAttributeValue<EntityReference>("a365_leave").Id == id)) throw new Exception("Leave relationship still restricts deletion");
            Rows.RemoveAll(row => row.LogicalName == table && row.Id == id);
        }
        public OrganizationResponse Execute(OrganizationRequest request) {
            if (request.RequestName == "a365_LeaveCommand") {
                var effectiveBefore = Context.UserId;
                try {
                    if (WorkerUser.HasValue) Context.UserId = WorkerUser.Value;
                    var response = new OrganizationResponse(); response.Results["Response"] = Json.Serialize(Send(Json.Deserialize<Request>((string)request["Request"]))); return response;
                } finally { Context.UserId = effectiveBefore; }
            }
            var update = request as Microsoft.Xrm.Sdk.Messages.UpdateRequest; if (update == null) throw new Exception("Unexpected action"); var current = Retrieve(update.Target.LogicalName, update.Target.Id, null); if (update.Target.RowVersion != current.GetAttributeValue<long>("versionnumber").ToString()) throw new InvalidPluginExecutionException("Synthetic concurrent header change"); Update(update.Target); return new Microsoft.Xrm.Sdk.Messages.UpdateResponse(); }
        public void Associate(string table, Guid id, Relationship r, EntityReferenceCollection e) { throw new Exception("Unexpected associate"); }
        public void Disassociate(string table, Guid id, Relationship r, EntityReferenceCollection e) { throw new Exception("Unexpected disassociate"); }
        public Dictionary<string, object> Send(Request request)
        {
            Context.InputParameters["Request"] = Json.Serialize(request);
            var before = Rows.Select(row => { var copy = new Entity(row.LogicalName, row.Id); foreach (var field in row.Attributes) copy[field.Key] = field.Value; return copy; }).ToList();
            try { new LeaveCommand().Execute(this); }
            catch { Rows.Clear(); Rows.AddRange(before); throw; }
            return Json.Deserialize<Dictionary<string, object>>((string)Context.OutputParameters["Response"]);
        }
    }
    private static Request Prepare(Fake fake, int type, int requested)
    {
        var today = DateTime.UtcNow.AddHours(8).Date;
        // A full Monday-Friday week inside the active credit period, independent
        // of the machine's current weekday. Test policy has no holidays.
        var start = Rules.Period(today);
        while (start.DayOfWeek != DayOfWeek.Monday) start = start.AddDays(1);
        var request = new Request { command = "preview", employeeId = fake.Employee.ToString("D"), operationId = Guid.NewGuid().ToString("D"),
            leaveType = type, benefit = requested, startDate = Rules.Iso(start), endDate = Rules.Iso(start.AddDays(4)), allocationVersion = 1, note = "Synthetic" };
        var preview = fake.Send(request);
        int pool = type == 749910001 ? 749910001 : 749910000;
        decimal balance = Convert.ToDecimal(preview[pool == 749910000 ? "VL" : "SL"]);
        var adjustment = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        adjustment["a365_employee"] = new EntityReference("a365_employee", fake.Employee);
        adjustment["a365_creditperiod"] = Rules.Iso(Rules.Period(today)); adjustment["a365_creditpool"] = new OptionSetValue(pool);
        adjustment["a365_days"] = 4m - balance; fake.Rows.Add(adjustment);
        preview = fake.Send(request);
        Check(Convert.ToDecimal(preview["paidDays"]) == (requested == 749910000 ? 4m : 0m), "preview paid count");
        request.command = "issue"; request.expectedPaidDays = requested == 749910000 ? 4m : 0m; request.expectedUnpaidDays = 5m - request.expectedPaidDays;
        return request;
    }
    public static int Run()
    {
        foreach (int halfType in new[] { 749910000, 749910001, 749910002 })
        foreach (int halfBenefit in new[] { 749910000, 749910001 })
        foreach (decimal balance in new[] { 4m, 0.25m, 0m })
        {
            int halfPool = halfType == 749910001 ? 749910001 : 749910000;
            var halfFake = new Fake(); var halfRequest = Prepare(halfFake, halfType, halfBenefit);
            var adjustment = new Entity("a365_leavecredittransaction", Guid.NewGuid());
            adjustment["a365_employee"] = new EntityReference("a365_employee", halfFake.Employee);
            adjustment["a365_creditperiod"] = Rules.Iso(Rules.Period(DateTime.UtcNow.AddHours(8).Date));
            adjustment["a365_creditpool"] = new OptionSetValue(halfPool); adjustment["a365_days"] = balance - 4m;
            halfFake.Rows.Add(adjustment);
            halfRequest.command = "preview"; halfRequest.halfDay = true; halfRequest.endDate = halfRequest.startDate;
            var halfPreview = halfFake.Send(halfRequest);
            decimal paid = halfBenefit == 749910000 ? Math.Min(balance, 0.5m) : 0m;
            Check(Convert.ToDecimal(halfPreview["days"]) == 0.5m && Convert.ToDecimal(halfPreview["paidDays"]) == paid, "half-day preview");
            halfRequest.command = "issue"; halfRequest.expectedPaidDays = paid; halfRequest.expectedUnpaidDays = 0.5m - paid;
            halfFake.Send(halfRequest);
            var halfSource = halfFake.Rows.Single(row => row.LogicalName == "a365_leave");
            Check(halfSource.GetAttributeValue<decimal>("a365_days") == 0.5m && halfSource.GetAttributeValue<decimal>("a365_unpaiddays") == 0.5m - paid, "half-day stored snapshot");
            var debits = halfFake.Rows.Where(row => row.LogicalName == "a365_leavecredittransaction" && row.Contains("a365_leave")).ToList();
            Check(paid == 0 ? debits.Count == 0 : debits.Count == 1 && debits[0].GetAttributeValue<decimal>("a365_days") == -paid && debits[0].GetAttributeValue<OptionSetValue>("a365_creditpool").Value == halfPool, "half-day exact deduction from correct pool");
            int count = halfFake.Rows.Count; halfFake.Send(halfRequest); Check(halfFake.Rows.Count == count, "half-day retry is idempotent");
            halfRequest.halfDay = false;
            bool mismatch = false; try { halfFake.Send(halfRequest); } catch (InvalidPluginExecutionException) { mismatch = true; }
            Check(mismatch, "retry cannot change half-day duration");
            halfRequest.halfDay = true; halfRequest.command = "preview";
            halfRequest.endDate = Rules.Iso(Rules.Day(halfRequest.startDate).AddDays(1));
            bool multiple = false; try { halfFake.Send(halfRequest); } catch (InvalidPluginExecutionException) { multiple = true; }
            Check(multiple, "half-day cannot span dates");
        }
        foreach (int type in new[] { 749910000, 749910001, 749910002 })
        {
            var fake = new Fake(); var request = Prepare(fake, type, 749910000);
            var result = fake.Send(request);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            Check(fake.Rows.Count(row => row.LogicalName == "a365_leave") == 1, "one source record");
            Check(source.GetAttributeValue<OptionSetValue>("a365_leavestatus").Value == 749910000, "Issued status unchanged");
            Check(Convert.ToInt32(result["a365_benefit"]) == 749910002, "Partially Paid benefit");
            Check(source.GetAttributeValue<decimal>("a365_paiddays") == 4m && source.GetAttributeValue<decimal>("a365_unpaiddays") == 1m, "stored split counts");
            var allocation = Json.Deserialize<LeaveAllocation>(source.GetAttributeValue<string>("a365_allocationjson"));
            Check(allocation.days.Length == 5 && allocation.days[4].unpaidDays == 1m, "stored dated allocation");
            var debit = fake.Rows.Single(row => row.LogicalName == "a365_leavecredittransaction" && row.Contains("a365_leave"));
            Check(debit.GetAttributeValue<decimal>("a365_days") == -4m, "only paid credits debited");
            Check(debit.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == (type == 749910001 ? 749910001 : 749910000), "correct credit pool");
            var count = fake.Rows.Count;
            fake.Send(request);
            Check(fake.Rows.Count == count, "retry creates no source or credit duplicates");
            request.expectedPaidDays = 0m; request.expectedUnpaidDays = 5m;
            var retry = fake.Send(request);
            Check(Convert.ToDecimal(retry["a365_paiddays"]) == 4m, "retry preserves original snapshot");
        }
        var unpaidFake = new Fake(); var unpaidRequest = Prepare(unpaidFake, 749910000, 749910001); unpaidFake.Send(unpaidRequest);
        Check(!unpaidFake.Rows.Any(row => row.LogicalName == "a365_leavecredittransaction" && row.Contains("a365_leave")), "explicit unpaid creates no debit");
        var changedFake = new Fake(); var changedRequest = Prepare(changedFake, 749910000, 749910000);
        changedRequest.expectedPaidDays = 5m; changedRequest.expectedUnpaidDays = 0m;
        bool rejected = false; try { changedFake.Send(changedRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && !changedFake.Rows.Any(row => row.LogicalName == "a365_leave"), "changed preview cannot save leave");
        changedRequest.allocationVersion = 0; rejected = false;
        try { changedFake.Send(changedRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected, "old client cannot issue an unreviewed allocation");
        return checks;
    }
    public static int RunManualSplit()
    {
        foreach (int type in new[] { 749910000, 749910001, 749910002 })
        foreach (decimal paid in new[] { 0m, 0.25m, 0.5m, 1m })
        {
            var fake = new Fake(); var issue = Prepare(fake, type, 749910000);
            issue.endDate = issue.startDate; issue.manualPaidDays = paid;
            issue.command = "preview"; int before = fake.Rows.Count;
            var preview = fake.Send(issue);
            Check(Convert.ToDecimal(preview["paidDays"]) == paid && Convert.ToDecimal(preview["unpaidDays"]) == 1m - paid && Convert.ToDecimal(preview["manualPaidDays"]) == paid && fake.Rows.Count == before, "Manual preview preserves exact paid request despite sufficient credits");
            issue.command = "issue"; issue.expectedPaidDays = paid; issue.expectedUnpaidDays = 1m - paid;
            fake.Send(issue);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            var allocation = Json.Deserialize<LeaveAllocation>(source.GetAttributeValue<string>("a365_allocationjson"));
            Check(source.GetAttributeValue<decimal>("a365_days") == 1m && allocation.manualPaidDays == paid && allocation.days.Length == 1 && allocation.PaidDays == paid && allocation.UnpaidDays == 1m - paid, "One source retains full-day manual split and explicit retry identity");
            Check(source.GetAttributeValue<OptionSetValue>("a365_benefit").Value == (paid == 0 ? 749910001 : paid == 1 ? 749910000 : 749910002), "Manual split derives Paid/Unpaid/Partially Paid benefit");
            var debits = fake.Rows.Where(row => row.GetAttributeValue<EntityReference>("a365_leave") != null).ToList();
            Check(paid == 0 ? debits.Count == 0 : debits.Count == 1 && debits[0].GetAttributeValue<decimal>("a365_days") == -paid, "Only specified paid portion is deducted");
            before = fake.Rows.Count; fake.Send(issue); Check(fake.Rows.Count == before, "Manual save retry creates no duplicate source/deduction");
            issue.manualPaidDays = null; bool changed = false;
            try { fake.Send(issue); } catch (InvalidPluginExecutionException) { changed = true; }
            Check(changed && fake.Rows.Count == before, "Retry cannot silently switch manual split to automatic");
            issue.manualPaidDays = paid == 0.5m ? 0.25m : 0.5m; changed = false;
            try { fake.Send(issue); } catch (InvalidPluginExecutionException) { changed = true; }
            Check(changed && fake.Rows.Count == before, "Retry cannot change requested paid amount");
            var overlap = new Request { command = "issue", employeeId = issue.employeeId, operationId = Guid.NewGuid().ToString("D"), leaveType = type, benefit = 749910000, startDate = issue.startDate, endDate = issue.endDate, manualPaidDays = 0.5m, expectedPaidDays = 0.5m, expectedUnpaidDays = 0.5m, allocationVersion = 1 };
            bool rejectedOverlap = false; try { fake.Send(overlap); } catch (InvalidPluginExecutionException error) { rejectedOverlap = error.Message.Contains("overlap"); }
            Check(rejectedOverlap, "Manual split preserves overlap protection");
            var deletion = new Request { command = "delete", employeeId = issue.employeeId, operationId = issue.operationId, expectedRestoredDays = paid };
            Check(Convert.ToDecimal(fake.Send(deletion)["restoredDays"]) == paid, "Deleting manual split restores only verified paid portion");
            before = fake.Rows.Count; fake.Send(deletion); Check(fake.Rows.Count == before, "Manual split deletion cannot restore twice");
        }
        foreach (decimal invalid in new[] { -0.5m, 0.001m, 1.01m, 5m })
        {
            var fake = new Fake(); var issue = Prepare(fake, 749910000, 749910000); issue.endDate = issue.startDate; issue.manualPaidDays = invalid;
            int before = fake.Rows.Count; bool rejected = false;
            try { fake.Send(issue); } catch (InvalidPluginExecutionException error) { rejected = error.Message.Contains("Paid days must"); }
            Check(rejected && fake.Rows.Count == before, "Invalid manual split rejected atomically: " + invalid);
        }
        var stale = new Fake(); var request = Prepare(stale, 749910000, 749910000); request.endDate = request.startDate; request.manualPaidDays = 0.5m; request.command = "preview"; stale.Send(request);
        var grant = stale.Rows.Single(row => row.LogicalName == "a365_leavecredittransaction" && !row.Contains("a365_transactionkey")); grant["a365_days"] = grant.GetAttributeValue<decimal>("a365_days") - 3.75m;
        request.command = "issue"; request.expectedPaidDays = 0.5m; request.expectedUnpaidDays = 0.5m; bool blocked = false;
        try { stale.Send(request); } catch (InvalidPluginExecutionException error) { blocked = error.Message.Contains("Paid days must"); }
        Check(blocked && !stale.Rows.Any(row => row.LogicalName == "a365_leave"), "Changed credits block manual split instead of silently reducing paid days");
        var unpaid = new Fake(); var unpaidRequest = Prepare(unpaid, 749910000, 749910001); unpaidRequest.manualPaidDays = 0.5m; blocked = false;
        try { unpaid.Send(unpaidRequest); } catch (InvalidPluginExecutionException error) { blocked = error.Message.Contains("Select Paid"); }
        Check(blocked, "Unpaid benefit cannot carry manual paid request");
        var half = new Fake(); var halfRequest = Prepare(half, 749910000, 749910000); halfRequest.halfDay = true; halfRequest.endDate = halfRequest.startDate; halfRequest.manualPaidDays = 0.25m; halfRequest.expectedPaidDays = 0.25m; halfRequest.expectedUnpaidDays = 0.25m;
        half.Send(halfRequest); Check(half.Rows.Single(row => row.LogicalName == "a365_leave").GetAttributeValue<decimal>("a365_unpaiddays") == 0.25m, "Manual split respects a half-day total");
        var auto = new Fake(); var autoRequest = Prepare(auto, 749910000, 749910000); auto.Send(autoRequest); autoRequest.manualPaidDays = 4m; blocked = false;
        try { auto.Send(autoRequest); } catch (InvalidPluginExecutionException) { blocked = true; }
        Check(blocked, "Automatic retry cannot change to manual even when paid total matches");
        var multiple = new Fake(); var multipleRequest = Prepare(multiple, 749910000, 749910000); multipleRequest.manualPaidDays = 1.25m; multipleRequest.expectedPaidDays = 1.25m; multipleRequest.expectedUnpaidDays = 3.75m; multiple.Send(multipleRequest);
        var dated = Json.Deserialize<LeaveAllocation>(multiple.Rows.Single(row => row.LogicalName == "a365_leave").GetAttributeValue<string>("a365_allocationjson"));
        Check(dated.days[0].paidDays == 1m && dated.days[1].paidDays == 0.25m && dated.days.Skip(2).All(day => day.paidDays == 0m) && dated.UnpaidDays == 3.75m, "Manual total retains earliest-paid dated allocation across workdays");
        var failing = new Fake(); var failingRequest = Prepare(failing, 749910000, 749910000); failingRequest.endDate = failingRequest.startDate; failingRequest.manualPaidDays = 0.5m; failingRequest.expectedPaidDays = 0.5m; failingRequest.expectedUnpaidDays = 0.5m;
        failing.FailResetEmployee = failing.Employee; int original = failing.Rows.Count; blocked = false;
        try { failing.Send(failingRequest); } catch (InvalidPluginExecutionException) { blocked = true; }
        Check(blocked && failing.Rows.Count == original && !failing.Rows.Any(row => row.LogicalName == "a365_leave"), "Manual credit write failure rolls back the source and all financial writes");
        return checks;
    }
    public static int RunDeletion()
    {
        foreach (string scenario in new[] { "spanning", "quarter-day", "rollback" })
        {
            var fake = new Fake(); var issue = Prepare(fake, 749910000, 749910000);
            issue.halfDay = true; issue.endDate = issue.startDate; issue.expectedPaidDays = 0.5m; issue.expectedUnpaidDays = 0m; fake.Send(issue);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            var debit = fake.Rows.Single(row => row.GetAttributeValue<EntityReference>("a365_leave") != null);
            decimal paid = 0.5m;
            if (scenario == "spanning") source["a365_enddate"] = ((DateTime)source["a365_startdate"]).AddDays(1);
            if (scenario == "quarter-day") {
                paid = 0.25m; source["a365_days"] = paid; source["a365_paiddays"] = paid; debit["a365_days"] = -paid;
                source["a365_allocationjson"] = Json.Serialize(new LeaveAllocation { version = 1, days = new[] { new AllocatedDay { date = issue.startDate, paidDays = paid, unpaidDays = 0m } } });
            }
            fake.FailDelete = scenario == "rollback";
            int count = fake.Rows.Count; bool halfRejected = false;
            try { fake.Send(new Request { command = "delete", employeeId = issue.employeeId, operationId = issue.operationId, expectedRestoredDays = paid }); }
            catch (InvalidPluginExecutionException error) { halfRejected = error.Message.Contains(scenario == "rollback" ? "Synthetic delete failure" : "The saved leave allocation needs review."); }
            Check(halfRejected && fake.Rows.Count == count && fake.Rows.Any(row => row.LogicalName == "a365_leave"), "Half-day invalid shape/delete failure preserves source and writes no receipt: " + scenario);
            Check(fake.Rows.Single(row => row.Id == debit.Id).GetAttributeValue<decimal>("a365_days") == -paid && fake.Rows.Single(row => row.Id == debit.Id).GetAttributeValue<EntityReference>("a365_leave") != null, "Half-day rejection/rollback preserves original debit and source link: " + scenario);
        }
        foreach (int halfType in new[] { 749910000, 749910001, 749910002 })
        foreach (decimal available in new[] { 4m, 0.25m, 0m, -1m })
        {
            // -1 selects explicit Unpaid with sufficient credits; the other
            // cases cover fully paid, partially paid and exhausted credits.
            var fake = new Fake(); var issue = Prepare(fake, halfType, available == -1m ? 749910001 : 749910000);
            var adjustment = fake.Rows.Single(row => row.LogicalName == "a365_leavecredittransaction" && !row.Contains("a365_transactionkey"));
            adjustment["a365_days"] = adjustment.GetAttributeValue<decimal>("a365_days") + (available == -1m ? 4m : available) - 4m;
            decimal paid = available == -1m ? 0m : Math.Min(0.5m, available);
            issue.halfDay = true; issue.endDate = issue.startDate; issue.expectedPaidDays = paid; issue.expectedUnpaidDays = 0.5m - paid;
            fake.Send(issue);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            var request = new Request { command = "deletePreview", employeeId = issue.employeeId, operationId = issue.operationId };
            int before = fake.Rows.Count;
            Check(Convert.ToDecimal(fake.Send(request)["restoredDays"]) == paid && fake.Rows.Count == before, "Half-day preview reports exact restoration without writes");
            request.command = "delete"; request.expectedRestoredDays = paid;
            Check((bool)fake.Send(request)["deleted"] && !fake.Rows.Any(row => row.Id == source.Id), "Half-day deletion accepts persisted issuance allocation");
            var receipt = fake.Rows.Single(row => row.GetAttributeValue<string>("a365_transactionkey") == "LEAVE-" + issue.operationId + "-DELETE");
            Check(receipt.GetAttributeValue<decimal>("a365_days") == paid && receipt.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == (halfType == 749910001 ? 749910001 : 749910000), "Half-day restores only deducted credits to original pool");
            var audit = Json.Deserialize<Dictionary<string, object>>(receipt.GetAttributeValue<string>("a365_note"));
            Check(Convert.ToDecimal(audit["days"]) == 0.5m && Convert.ToDecimal(audit["paidDays"]) == paid && Convert.ToDecimal(audit["unpaidDays"]) == 0.5m - paid && (string)audit["deletedBy"] == fake.User.ToString("D") && audit["workdayGaps"] != null, "Half-day audit preserves saved split, dates and actor");
            Check(!fake.Rows.Any(row => row.GetAttributeValue<EntityReference>("a365_leave") != null), "Half-day debit history is detached before source removal");
            before = fake.Rows.Count; fake.Send(request);
            Check(fake.Rows.Count == before, "Half-day retry does not restore credits twice");
        }
        foreach (int type in new[] { 749910000, 749910001, 749910002 })
        {
            var fake = new Fake(); var issue = Prepare(fake, type, 749910000); fake.Send(issue);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            var debit = fake.Rows.Single(row => row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_leave") != null);
            var query = new Request { command = "deletePreview", employeeId = issue.employeeId, operationId = issue.operationId };
            int before = fake.Rows.Count;
            Check(Convert.ToDecimal(fake.Send(query)["restoredDays"]) == 4m && fake.Rows.Count == before, "read-only deletion impact");
            query.command = "delete"; query.expectedRestoredDays = 4m;
            var deleted = fake.Send(query);
            Check((bool)deleted["deleted"] && !fake.Rows.Any(row => row.LogicalName == "a365_leave"), "physical leave deletion");
            Check(debit.GetAttributeValue<decimal>("a365_days") == -4m && debit.GetAttributeValue<EntityReference>("a365_leave") == null, "preserve original debit and detach source");
            var receipt = fake.Rows.Single(row => row.GetAttributeValue<string>("a365_transactionkey") == "LEAVE-" + issue.operationId + "-DELETE");
            Check(receipt.GetAttributeValue<decimal>("a365_days") == 4m && receipt.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == (type == 749910001 ? 749910001 : 749910000), "restore paid portion to correct pool");
            Check(receipt.GetAttributeValue<string>("a365_creditperiod") == debit.GetAttributeValue<string>("a365_creditperiod") && receipt.GetAttributeValue<int>("a365_year") == debit.GetAttributeValue<int>("a365_year"), "restore original period/year");
            var audit = Json.Deserialize<Dictionary<string, object>>(receipt.GetAttributeValue<string>("a365_note"));
            Check((string)audit["recordId"] == source.Id.ToString("D") && (string)audit["deletedBy"] == fake.User.ToString("D") && Convert.ToDecimal(audit["paidDays"]) == 4m && Convert.ToDecimal(audit["unpaidDays"]) == 1m, "preserve financial snapshot and actor");
            before = fake.Rows.Count; fake.Send(query);
            Check(fake.Rows.Count == before, "retry does not duplicate restoration/audit");
        }
        foreach (bool legacy in new[] { false, true })
        {
            var fake = new Fake(); var issue = Prepare(fake, 749910000, 749910001); fake.Send(issue);
            var source = fake.Rows.Single(row => row.LogicalName == "a365_leave");
            if (legacy) { source.Attributes.Remove("a365_paiddays"); source.Attributes.Remove("a365_unpaiddays"); source.Attributes.Remove("a365_allocationjson"); }
            var request = new Request { command = "delete", employeeId = issue.employeeId, operationId = issue.operationId, expectedRestoredDays = 0m };
            fake.Send(request);
            Check(!fake.Rows.Any(row => row.LogicalName == "a365_leave"), "unpaid source removed");
            Check(fake.Rows.Where(row => row.GetAttributeValue<string>("a365_transactionkey") == "LEAVE-" + issue.operationId + "-DELETE").Single().GetAttributeValue<decimal>("a365_days") == 0m, "unpaid deletion audits without granting credits");
        }
        foreach (decimal available in new[] { 5m, 2.37m })
        {
            var fake = new Fake(); var issue = Prepare(fake, 749910000, 749910000);
            var adjustment = fake.Rows.Single(row => row.LogicalName == "a365_leavecredittransaction" && !row.Contains("a365_transactionkey"));
            adjustment["a365_days"] = adjustment.GetAttributeValue<decimal>("a365_days") + available - 4m;
            issue.expectedPaidDays = available; issue.expectedUnpaidDays = 5m - available; fake.Send(issue);
            var request = new Request { command = "delete", employeeId = issue.employeeId, operationId = issue.operationId, expectedRestoredDays = available };
            Check(Convert.ToDecimal(fake.Send(request)["restoredDays"]) == available, "full/fractional paid credits restored exactly");
            var receipt = fake.Rows.Single(row => row.GetAttributeValue<string>("a365_transactionkey") == "LEAVE-" + issue.operationId + "-DELETE");
            var audit = Json.Deserialize<Dictionary<string, object>>(receipt.GetAttributeValue<string>("a365_note"));
            Check(Convert.ToDecimal(audit["paidDays"]) == available && audit["workdayGaps"] != null, "fractional financial allocation retained in receipt");
        }
        var restoredFake = new Fake(); var restoredIssue = Prepare(restoredFake, 749910000, 749910000); restoredFake.Send(restoredIssue);
        var originalDebit = restoredFake.Rows.Single(row => row.GetAttributeValue<EntityReference>("a365_leave") != null);
        var priorRestoration = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        foreach (var field in originalDebit.Attributes) priorRestoration[field.Key] = field.Value;
        priorRestoration["a365_days"] = 4m; priorRestoration["a365_transactiontype"] = new OptionSetValue(749910003); priorRestoration["a365_transactionkey"] = "prior-restoration";
        restoredFake.Rows.Add(priorRestoration);
        restoredFake.Rows.Single(row => row.LogicalName == "a365_leave")["a365_leavestatus"] = new OptionSetValue(749910001);
        var restoredRequest = new Request { command = "delete", employeeId = restoredIssue.employeeId, operationId = restoredIssue.operationId, expectedRestoredDays = 0m };
        Check(Convert.ToDecimal(restoredFake.Send(restoredRequest)["restoredDays"]) == 0m, "already-restored cancellation does not restore twice");
        var failureFake = new Fake(); var failureIssue = Prepare(failureFake, 749910000, 749910000); failureFake.Send(failureIssue);
        var failureRequest = new Request { command = "delete", employeeId = failureIssue.employeeId, operationId = failureIssue.operationId, expectedRestoredDays = 4m };
        failureFake.FailDelete = true;
        int oldCount = failureFake.Rows.Count; bool rejected = false;
        try { failureFake.Send(failureRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && failureFake.Rows.Count == oldCount && failureFake.Rows.Any(row => row.GetAttributeValue<EntityReference>("a365_leave") != null), "transaction rollback retains source/links and removes restoration on delete failure");
        failureFake.FailDelete = false; failureRequest.expectedRestoredDays = 5m; rejected = false;
        try { failureFake.Send(failureRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && failureFake.Rows.Count == oldCount, "changed impact blocks deletion");
        failureFake.IsAdmin = false; failureRequest.expectedRestoredDays = 4m; rejected = false;
        try { failureFake.Send(failureRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && failureFake.Rows.Count == oldCount, "employee cannot delete or restore credits");
        failureFake.IsAdmin = true; failureRequest.employeeId = Guid.NewGuid().ToString("D"); rejected = false;
        try { failureFake.Send(failureRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && failureFake.Rows.Count == oldCount, "spoofed employee cannot restore another employee's credits");
        failureRequest.employeeId = failureIssue.employeeId;
        var damaged = failureFake.Rows.Single(row => row.GetAttributeValue<EntityReference>("a365_leave") != null);
        damaged["a365_days"] = -3m; rejected = false;
        try { failureFake.Send(failureRequest); } catch (InvalidPluginExecutionException) { rejected = true; }
        Check(rejected && failureFake.Rows.Count == oldCount, "inconsistent deduction blocks deletion rather than inventing credits");
        return checks;
    }

    private static Entity ResetCredit(Fake fake, Guid employee, int pool, decimal days, DateTime period, int year)
    {
        var row = new Entity("a365_leavecredittransaction", Guid.NewGuid());
        row["a365_employee"] = new EntityReference("a365_employee", employee);
        row["a365_creditpool"] = new OptionSetValue(pool); row["a365_days"] = days;
        row["a365_creditperiod"] = Rules.Iso(period); row["a365_year"] = year;
        row["a365_transactionkey"] = Guid.NewGuid().ToString("D");
        row["a365_transactiontype"] = new OptionSetValue(days < 0 ? 749910002 : 749910001);
        fake.Rows.Add(row); return row;
    }
    private static Request ResetRequest(Fake fake)
    {
        var preview = fake.Send(new Request { command = "refreshPreview" });
        return new Request { command = "refreshBalances", operationId = Guid.NewGuid().ToString("D"), year = Convert.ToInt32(preview["year"]), version = (string)preview["version"] };
    }
    private static Entity RefreshSource(Fake fake, int type, decimal days, int benefit, int status = 749910000)
    {
        var row = new Entity("a365_leave", Guid.NewGuid());
        row["a365_employee"] = new EntityReference("a365_employee", fake.Employee);
        row["a365_startdate"] = Rules.Period(DateTime.UtcNow.AddHours(8).Date).AddDays(5);
        row["a365_enddate"] = row["a365_startdate"];
        row["a365_days"] = days; row["a365_leavetype"] = new OptionSetValue(type);
        row["a365_benefit"] = new OptionSetValue(benefit); row["a365_leavestatus"] = new OptionSetValue(status);
        fake.Rows.Add(row); return row;
    }
    private static decimal RefreshBalance(Fake fake, int pool)
    {
        int year = DateTime.UtcNow.AddHours(8).Year;
        return fake.Rows.Where(row => row.LogicalName == "a365_leavecredittransaction" && row.GetAttributeValue<EntityReference>("a365_employee").Id == fake.Employee && row.GetAttributeValue<int>("a365_year") == year && row.GetAttributeValue<OptionSetValue>("a365_creditpool").Value == pool).Sum(row => row.GetAttributeValue<decimal>("a365_days"));
    }
    private static Dictionary<string, object> RefreshRow(Dictionary<string, object> preview)
    {
        return (Dictionary<string, object>)((System.Collections.ArrayList)preview["employees"])[0];
    }
    public static int RunReset()
    {
        checks = 0; var fake = new Fake(); var today = DateTime.UtcNow.AddHours(8).Date; var period = Rules.Period(today);
        var old = ResetCredit(fake, fake.Employee, 749910000, 17.83m, period, today.Year);
        ResetCredit(fake, fake.Employee, 749910001, 9m, period, today.Year);
        var source = RefreshSource(fake, 749910001, 1m, 749910000);
        RefreshSource(fake, 749910001, 3m, 749910001); // Unpaid consumes no credits.
        RefreshSource(fake, 749910001, 4m, 749910000, 749910001); // Cancelled consumes none.
        var partial = RefreshSource(fake, 749910001, 0.5m, 749910002);
        partial["a365_paiddays"] = 0.25m; partial["a365_unpaiddays"] = 0.25m;
        partial["a365_allocationjson"] = Json.Serialize(new LeaveAllocation { version = 1, days = new[] { new AllocatedDay { date = Rules.Iso(period.AddDays(5)), paidDays = 0.25m, unpaidDays = 0.25m } } });
        var inactive = new Entity("a365_employee", Guid.NewGuid()); inactive["a365_employmentstatus"] = new OptionSetValue(749910001); fake.Rows.Add(inactive);
        var onLeave = new Entity("a365_employee", Guid.NewGuid()); onLeave["a365_employmentstatus"] = new OptionSetValue(749910002); fake.Rows.Add(onLeave);
        int before = fake.Rows.Count;
        var preview = fake.Send(new Request { command = "refreshPreview" }); var row = RefreshRow(preview);
        decimal earned = Convert.ToDecimal(row["earnedVL"]);
        Check(fake.Rows.Count == before, "Refresh preview never writes credits or locks");
        fake.PageSources = true;
        Check(Convert.ToDecimal(RefreshRow(fake.Send(new Request { command = "refreshPreview" }))["SL"]) == 3.75m, "All current-period source pages included");
        decimal vlUsed = Math.Min(0.5m, Math.Floor(earned * 100m / 2m) / 100m);
        RefreshSource(fake, 749910000, vlUsed > 0 ? vlUsed : 0.5m, vlUsed > 0 ? 749910000 : 749910001);
        RefreshSource(fake, 749910002, vlUsed > 0 ? vlUsed : 0.5m, vlUsed > 0 ? 749910000 : 749910001);
        decimal expectedVL = earned - 2m * vlUsed;
        Check(Convert.ToInt32(preview["employeeCount"]) == 1 && (bool)preview["canApply"], "Only active employees included");
        Check(Convert.ToDecimal(row["beforeVL"]) == 17.83m && Convert.ToDecimal(row["beforeSL"]) == 9m, "Preview shows incorrect recorded balances");
        Check(Convert.ToDecimal(row["SL"]) == 3.75m && earned >= 0 && earned <= 10, "Saved partial paid portions, unpaid and cancelled sources handled");
        var request = ResetRequest(fake); fake.Send(request);
        Check(RefreshBalance(fake, 749910000) == expectedVL && RefreshBalance(fake, 749910001) == 3.75m, "Refresh neutralizes old resets and duplicate grants without double deduction");
        Check(old.GetAttributeValue<decimal>("a365_days") == 17.83m && fake.Rows.Any(r => r.Id == old.Id), "Original signed history retained");
        var projected = fake.Send(new Request { command = "preview", employeeId = fake.Employee.ToString("D") });
        Check(Convert.ToDecimal(projected["VL"]) == expectedVL && Convert.ToDecimal(projected["SL"]) == 3.75m, "Due grants cannot be added again after refresh");
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910000) == expectedVL && RefreshBalance(fake, 749910001) == 3.75m, "Fresh repeated refresh does not add spendable credits");
        ResetCredit(fake, fake.Employee, 749910001, -1m, period, today.Year);
        before = fake.Rows.Count; fake.Send(request);
        Check(fake.Rows.Count == before && RefreshBalance(fake, 749910001) == 2.75m, "Uncertain retry returns receipt without undoing subsequent deduction");
        var stale = ResetRequest(fake); source["a365_days"] = 2m;
        before = fake.Rows.Count; bool rejected = false; try { fake.Send(stale); } catch { rejected = true; }
        Check(rejected && fake.Rows.Count == before, "Changed source rejects stale preview without writes");
        source = fake.Rows.Single(r => r.Id == source.Id);
        source["a365_days"] = 6m;
        preview = fake.Send(new Request { command = "refreshPreview" });
        Check(!(bool)preview["canApply"] && RefreshRow(preview)["issue"] != null, "Overused SL is flagged instead of clamped");
        rejected = false; try { fake.Send(ResetRequest(fake)); } catch { rejected = true; }
        Check(rejected, "Overuse blocks refresh atomically");
        source = fake.Rows.Single(r => r.Id == source.Id);
        source["a365_days"] = 1m;
        fake.IsAdmin = false; rejected = false; try { fake.Send(new Request { command = "refreshPreview" }); } catch { rejected = true; }
        Check(rejected, "Employee cannot preview refresh");
        rejected = false; try { fake.Send(request); } catch { rejected = true; }
        Check(rejected, "Employee cannot retry completed refresh");
        fake.IsAdmin = true;
        foreach (string command in new[] { "resetPreview", "resetBalances" }) {
            rejected = false; try { fake.Send(new Request { command = command }); } catch { rejected = true; }
            Check(rejected, "Stale clients cannot restore fixed balances");
        }
        var bulk = new Fake(); bulk.PageEmployees = true;
        var second = new Entity("a365_employee", Guid.NewGuid()); second["a365_employmentstatus"] = new OptionSetValue(749910000); second["a365_datehired"] = today.AddYears(-2); bulk.Rows.Add(second);
        var bulkRequest = ResetRequest(bulk); before = bulk.Rows.Count;
        bulk.FailResetEmployee = bulk.Rows.Where(r => r.LogicalName == "a365_employee").OrderBy(r => r.Id).Last().Id;
        rejected = false; try { bulk.Send(bulkRequest); } catch { rejected = true; }
        Check(rejected && bulk.Rows.Count == before, "Later employee write failure rolls back all refresh writes");
        bulk.FailResetEmployee = Guid.Empty;
        Check(Convert.ToInt32(bulk.Send(bulkRequest)["employeeCount"]) == 2, "All active employee pages refreshed on retry");
        var empty = new Fake(); empty.Rows.RemoveAll(r => r.LogicalName == "a365_employee");
        preview = empty.Send(new Request { command = "refreshPreview" });
        Check(Convert.ToInt32(preview["employeeCount"]) == 0 && !(bool)preview["canApply"], "Empty scope cannot apply");
        var newHire = new Fake(); newHire.Rows.Single(r => r.Id == newHire.Employee)["a365_datehired"] = today;
        Check(Convert.ToDecimal(RefreshRow(newHire.Send(new Request { command = "refreshPreview" }))["earnedVL"]) == (today.Day == 1 ? 0.83m : 0m), "Existing Regular hire month follows the partial-month boundary");
        var deleted = new Fake(); RefreshSource(deleted, 749910001, 2m, 749910000); deleted.Rows.RemoveAll(r => r.LogicalName == "a365_leave");
        Check(Convert.ToDecimal(RefreshRow(deleted.Send(new Request { command = "refreshPreview" }))["SL"]) == 5m, "Deleted sources are not deducted again");
        var longHistory = new Fake();
        for (int index = 0; index < 60; index++) ResetCredit(longHistory, longHistory.Employee, 749910000, 0m, period, today.Year)["a365_note"] = new string('a', 2000);
        Check((bool)longHistory.Send(new Request { command = "refreshPreview" })["canApply"], "Retained audit history exceeding 100 KB can be previewed");
        return checks;
    }
    public static int RunResetConversion()
    {
        checks = 0; var fake = new Fake(); int year = DateTime.UtcNow.AddHours(8).Year;
        var header = new Entity("a365_leaveconversionyear", Guid.NewGuid()); header["a365_year"] = year; header["versionnumber"] = 1L; header["statecode"] = new OptionSetValue(0); fake.Rows.Add(header);
        var row = new Entity("a365_leavecashconversion", Guid.NewGuid()); row["a365_employee"] = new EntityReference("a365_employee", fake.Employee); row["a365_conversionyear"] = header.ToEntityReference(); row["a365_year"] = year;
        row["a365_availablevl"] = 2m; row["a365_days"] = 1m; row["a365_dailyrateused"] = new Money(100m); row["a365_amount"] = new Money(100m); row["a365_conversionstatus"] = new OptionSetValue(749910000); fake.Rows.Add(row);
        var preview = fake.Send(new Request { command = "refreshPreview" }); decimal earned = Convert.ToDecimal(RefreshRow(preview)["earnedVL"]);
        Check(Convert.ToDecimal(RefreshRow(preview)["convertedVL"]) == 0m, "Unpaid conversions do not reduce entitlement");
        fake.FailConversion = true; fake.Send(ResetRequest(fake));
        Check(row.GetAttributeValue<decimal>("a365_availablevl") == 2m && row.GetAttributeValue<decimal>("a365_days") == 1m && row.GetAttributeValue<Money>("a365_amount").Value == 100m, "Refresh never edits unpaid limits, amount or rate");
        var stale = ResetRequest(fake); header["statecode"] = new OptionSetValue(1);
        bool rejected = false; try { fake.Send(stale); } catch { rejected = true; }
        Check(rejected, "Conversion payment after preview invalidates confirmation");
        // Failed synthetic transaction reloads entity instances.
        row = fake.Rows.Single(r => r.LogicalName == "a365_leavecashconversion"); header = fake.Rows.Single(r => r.LogicalName == "a365_leaveconversionyear");
        decimal converted = Math.Min(1m, earned); row["a365_days"] = converted;
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910000) == earned - converted, "Paid conversion reduces VL exactly once");
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910000) == earned - converted, "Repeated refresh cannot double subtract paid conversion");
        Check(row.GetAttributeValue<decimal>("a365_availablevl") == 2m && row.GetAttributeValue<Money>("a365_amount").Value == 100m && row.GetAttributeValue<Money>("a365_dailyrateused").Value == 100m, "Paid financial snapshot preserved");
        var deduction = new Entity("a365_leavecredittransaction", Guid.NewGuid()); deduction["a365_employee"] = new EntityReference("a365_employee", fake.Employee); deduction["a365_year"] = year;
        deduction["a365_creditperiod"] = Rules.Iso(Rules.Period(DateTime.UtcNow.AddHours(8).Date)); deduction["a365_creditpool"] = new OptionSetValue(749910000);
        deduction["a365_transactiontype"] = new OptionSetValue(749910004); deduction["a365_days"] = -converted; deduction["a365_transactionkey"] = "synthetic-linked-conversion"; deduction["a365_cashconversion"] = row.ToEntityReference(); fake.Rows.Add(deduction);
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910000) == earned - converted, "Refresh counts a linked paid conversion once rather than subtracting snapshot plus movement");
        header["statecode"] = new OptionSetValue(0); row["a365_days"] = 0m;
        var retainedPreview = fake.Send(new Request { command = "refreshPreview" });
        Check(Convert.ToDecimal(RefreshRow(retainedPreview)["convertedVL"]) == converted, "Refresh retains the committed deduction while conversion edits are pending");
        fake.Send(ResetRequest(fake));
        Check(RefreshBalance(fake, 749910000) == earned - converted, "Refresh cannot restore an unlocked conversion's retained days");
        return checks;
    }
}
