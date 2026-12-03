using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Leave.Plugins
{
    public sealed partial class LeaveCommand
    {
        // Existing coordination storage; no employee or financial snapshot is
        // repurposed. Token is the queue attempt, Name is bounded durable state.
        internal static readonly Guid CreditJob = new Guid("0e3ce7dc-c2d5-41fb-9b1d-0d361bf66b3e");
        private static readonly Guid CreditJobMutex = new Guid("8770c2c8-95ee-42e4-8e12-c26620235875");
        internal const string CreditJobPrefix = "AUTO-CREDITS:";
        public sealed class CreditProgress
        {
            public string day { get; set; }
            public string status { get; set; }
            public int page { get; set; }
            public int processed { get; set; }
            public string cookie { get; set; }
            public string requestedBy { get; set; }
            public string revision { get; set; }
        }

        private static readonly string[] CreditInputColumns = { "a365_employeeid", "a365_employmentstatus", "a365_employmenttype", "a365_datehired", "a365_enddate", "versionnumber" };
        private static List<Entity> CreditPages(IOrganizationService system, QueryExpression query)
        {
            query.PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 };
            query.AddOrder(query.EntityName + "id", OrderType.Ascending);
            var rows = new List<Entity>(); var cookies = new HashSet<string>();
            while (true) {
                var page = system.RetrieveMultiple(query); rows.AddRange(page.Entities);
                if (!page.MoreRecords) return rows;
                if (String.IsNullOrEmpty(page.PagingCookie) || !cookies.Add(page.PagingCookie) || ++query.PageInfo.PageNumber > 1000) Rules.Fail("Complete accrual inputs could not be verified.");
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
        }
        private static string CreditRevision(IEnumerable<Entity> employees, Entity policy)
        {
            var value = new StringBuilder("accrual-check-v1|").Append(Rules.Iso(DateTime.UtcNow.AddHours(8).Date)).Append('|')
                .Append(policy == null ? "missing-policy" : policy.GetAttributeValue<string>("a365_policyjson"));
            foreach (var employee in employees.OrderBy(row => row.Id)) {
                value.Append('|').Append(employee.Id).Append('|').Append(employee.GetAttributeValue<long>("versionnumber"))
                    .Append('|').Append(Choice(employee, "a365_employmentstatus")).Append('|').Append(Choice(employee, "a365_employmenttype"))
                    .Append('|').Append(employee.GetAttributeValue<DateTime>("a365_datehired").ToString("o", CultureInfo.InvariantCulture))
                    .Append('|').Append(employee.GetAttributeValue<DateTime>("a365_enddate").ToString("o", CultureInfo.InvariantCulture));
            }
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToString()))).Replace("-", "").ToLowerInvariant();
        }
        private object SyncAutomaticCredits(Guid employeeId, IOrganizationService system, Entity policy)
        {
            var employee = system.Retrieve("a365_employee", employeeId, new ColumnSet(CreditInputColumns));
            var revision = CreditRevision(new[] { employee }, policy).Substring(0, 32);
            var checkpoint = Find(system, "a365_leavecoordination", "a365_leavecoordinationid", employeeId);
            var token = checkpoint == null ? null : checkpoint.GetAttributeValue<string>("a365_token");
            if (token == "AC1:" + revision || token == "AC0:" + revision) {
                bool eligible = token.StartsWith("AC1:", StringComparison.Ordinal);
                var rows = new List<Entity>();
                if (eligible) {
                    var query = new QueryExpression(Ledger) { ColumnSet = new ColumnSet("a365_creditpool", "a365_days") };
                    query.Criteria.AddCondition("a365_employee", ConditionOperator.Equal, employeeId);
                    query.Criteria.AddCondition("a365_creditperiod", ConditionOperator.Equal, Rules.Iso(Rules.Period(DateTime.UtcNow.AddHours(8).Date)));
                    rows = CreditPages(system, query);
                    if (rows.Any(row => !row.Contains("a365_days") || row.GetAttributeValue<decimal>("a365_days") != Math.Round(row.GetAttributeValue<decimal>("a365_days"), 2) || (Choice(row, "a365_creditpool") != 749910000 && Choice(row, "a365_creditpool") != 749910001))) Rules.Fail("Current credit history could not be verified.");
                }
                return new { employeeId = employeeId.ToString("D"), year = DateTime.UtcNow.AddHours(8).Year, eligible = eligible,
                    VL = rows.Where(row => Choice(row, "a365_creditpool") == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")),
                    SL = rows.Where(row => Choice(row, "a365_creditpool") == 749910001).Sum(row => row.GetAttributeValue<decimal>("a365_days")) };
            }
            var result = SyncCredits(employeeId, system, system, loadedPolicy: policy);
            var verified = Json.Deserialize<Dictionary<string, object>>(Json.Serialize(result));
            var marker = new Entity("a365_leavecoordination", employeeId);
            // 36-character technical fingerprint only. Any normal employee
            // financial lock replaces this token, invalidating the checkpoint.
            marker["a365_token"] = ((bool)verified["eligible"] ? "AC1:" : "AC0:") + revision;
            system.Update(marker);
            return result;
        }

        private object AutomaticPersonal(Request request, IPluginExecutionContext context, IOrganizationService system)
        {
            var employee = PersonalLeaveReads.ResolveEmployee(request, context.InitiatingUserId, system);
            return SyncAutomaticCredits(employee.Id, system, Find(system, "a365_leavepolicy", "a365_name", "active"));
        }

        private object AutomaticAll(Request request, IOrganizationService system, Guid actor)
        {
            var today = DateTime.UtcNow.AddHours(8).Date;
            if (request.command == "autoAll" || request.command == "autoRetry")
            {
                // Serialize starts/retries without touching the queued attempt.
                Lock(system, CreditJobMutex);
                var existing = Find(system, "a365_leavecoordination", "a365_leavecoordinationid", CreditJob);
                var progress = existing == null ? null : CreditState(existing);
                var policy = Find(system, "a365_leavepolicy", "a365_name", "active");
                var revision = CreditRevision(CreditPages(system, new QueryExpression("a365_employee") { ColumnSet = new ColumnSet(CreditInputColumns) }), policy);
                if (progress == null || progress.day != Rules.Iso(today) || progress.revision != revision)
                {
                    progress = new CreditProgress { day = Rules.Iso(today), status = "queued", page = 1, requestedBy = actor.ToString("D"), revision = revision };
                    SaveCreditJob(system, existing, progress, true);
                }
                else if (request.command == "autoRetry" && progress.status != "completed")
                {
                    progress.status = "queued";
                    progress.requestedBy = actor.ToString("D");
                    SaveCreditJob(system, existing, progress, true);
                }
                return progress;
            }

            // Lock the job independently of employee locks. Re-delivery of an old
            // async event cannot advance a newer attempt or repeat a committed page.
            if (request.command != "autoStatus") Lock(system, CreditJobMutex);
            var work = Find(system, "a365_leavecoordination", "a365_leavecoordinationid", CreditJob);
            if (work == null) Rules.Fail("The automatic credit update has not started.");
            if (request.command == "autoStatus") return CreditState(work);
            var state = CreditState(work);
            if (work.GetAttributeValue<string>("a365_token") != request.version || state.status != "queued") return state;
            Guid requestedBy;
            if (!Guid.TryParse(state.requestedBy, out requestedBy) || requestedBy != actor) Rules.Fail("The automatic credit requesting administrator could not be verified. Retry the update.");
            if (request.command == "autoFail")
            {
                state.status = "failed";
                SaveCreditJob(system, work, state, false);
                return state;
            }
            if (request.command != "autoStep") Rules.Fail("Unknown automatic credit command.");
            if (state.day != Rules.Iso(today)) Rules.Fail("The credit update crossed a business-date boundary. Start a current update.");

            var query = new QueryExpression("a365_employee") { ColumnSet = new ColumnSet("a365_employeeid"),
                PageInfo = new PagingInfo { Count = 10, PageNumber = state.page, PagingCookie = state.cookie } };
            // Keep the roster stable when status changes. Eligibility is rechecked
            // after each employee lock, rather than filtering mutable status here.
            query.AddOrder("a365_employeeid", OrderType.Ascending);
            var page = system.RetrieveMultiple(query);
            var batchPolicy = Find(system, "a365_leavepolicy", "a365_name", "active");
            foreach (var employee in page.Entities) SyncAutomaticCredits(employee.Id, system, batchPolicy);
            state.processed += page.Entities.Count;
            state.status = page.MoreRecords ? "queued" : "completed";
            if (page.MoreRecords)
            {
                if (String.IsNullOrEmpty(page.PagingCookie)) Rules.Fail("Employee paging could not be verified. No partial page was committed.");
                state.page++;
                state.cookie = page.PagingCookie;
            }
            else
            {
                // A job queued before an eligibility/policy edit must not be
                // marked current using its old input snapshot.
                var currentPolicy = Find(system, "a365_leavepolicy", "a365_name", "active");
                var currentRevision = CreditRevision(CreditPages(system, new QueryExpression("a365_employee") { ColumnSet = new ColumnSet(CreditInputColumns) }), currentPolicy);
                if (state.revision != currentRevision) {
                    state.revision = currentRevision; state.status = "queued"; state.page = 1; state.processed = 0; state.cookie = null;
                    SaveCreditJob(system, work, state, true);
                    return state;
                }
            }
            SaveCreditJob(system, work, state, page.MoreRecords);
            return state;
        }

        internal static CreditProgress CreditState(Entity row)
        {
            var name = row.GetAttributeValue<string>("a365_name") ?? "";
            if (!name.StartsWith(CreditJobPrefix, StringComparison.Ordinal)) Rules.Fail("The automatic credit coordination record needs review.");
            var state = new JavaScriptSerializer().Deserialize<CreditProgress>(name.Substring(CreditJobPrefix.Length));
            if (state == null || state.page < 1 || state.processed < 0 ||
                (state.status != "queued" && state.status != "completed" && state.status != "failed")) Rules.Fail("The credit update progress needs review.");
            Rules.Day(state.day);
            return state;
        }

        private static void SaveCreditJob(IOrganizationService system, Entity existing, CreditProgress progress, bool enqueue)
        {
            var name = CreditJobPrefix + new JavaScriptSerializer().Serialize(progress);
            if (name.Length > 850) Rules.Fail("Automatic credit progress exceeds the verified storage limit. Contact your administrator.");
            var row = new Entity("a365_leavecoordination", CreditJob);
            row["a365_name"] = name;
            if (enqueue) row["a365_token"] = Guid.NewGuid().ToString("D");
            if (existing == null) system.Create(row); else system.Update(row);
        }
    }

    /// <summary>Async PostOperation on coordination Create / Name Update.
    /// Only the dedicated credit job is processed; ordinary posting locks are ignored.
    /// Register with a PostImage containing Name and Token. Each page is one
    /// synchronous transaction; committed pages survive closing the browser.</summary>
    public sealed class AutomaticCreditWorker : IPlugin
    {
        public void Execute(IServiceProvider services)
        {
            var context = (IPluginExecutionContext)services.GetService(typeof(IPluginExecutionContext));
            if (context.PrimaryEntityName != "a365_leavecoordination" || context.PrimaryEntityId != LeaveCommand.CreditJob) return;
            if (context.Mode != 1 || context.Stage != 40 || context.IsInTransaction) Rules.Fail("Automatic credits require an asynchronous PostOperation worker.");
            if (!context.PostEntityImages.Contains("CreditJob")) Rules.Fail("The automatic credit worker image is missing.");
            var image = context.PostEntityImages["CreditJob"];
            if (LeaveCommand.CreditState(image).status != "queued") return;
            var factory = (IOrganizationServiceFactory)services.GetService(typeof(IOrganizationServiceFactory));
            // The coordination row is written by the system service. Restore
            // the saved admin as effective caller; the API rechecks their role
            // and binds that identity to the current job under its lock.
            Guid requestedBy;
            if (!Guid.TryParse(LeaveCommand.CreditState(image).requestedBy, out requestedBy) || requestedBy == Guid.Empty)
                Rules.Fail("The automatic credit requesting administrator is missing. Retry the update.");
            var caller = factory.CreateOrganizationService(requestedBy);
            var json = new JavaScriptSerializer();
            var attempt = image.GetAttributeValue<string>("a365_token");
            try
            {
                var step = new OrganizationRequest(LeaveCommand.Api);
                step["Request"] = json.Serialize(new Request { command = "autoStep", version = attempt });
                caller.Execute(step);
            }
            catch (Exception error)
            {
                var tracing = (ITracingService)services.GetService(typeof(ITracingService));
                if (tracing != null) tracing.Trace("Automatic credit page failed: {0}", error.Message);
                // A timeout may have committed the page. autoFail compares the
                // attempt under lock before marking anything failed.
                try
                {
                    var fail = new OrganizationRequest(LeaveCommand.Api);
                    fail["Request"] = json.Serialize(new Request { command = "autoFail", version = attempt });
                    caller.Execute(fail);
                }
                catch { throw new InvalidPluginExecutionException(OperationStatus.Retry, 0, "Automatic leave credit processing requires retry."); }
            }
        }
    }
}
