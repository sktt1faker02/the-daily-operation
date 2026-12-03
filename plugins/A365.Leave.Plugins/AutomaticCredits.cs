using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        }

        private object AutomaticPersonal(Request request, IPluginExecutionContext context, IOrganizationService system)
        {
            var employee = PersonalLeaveReads.ResolveEmployee(request, context.InitiatingUserId, system);
            return SyncCredits(employee.Id, system, system);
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
                if (progress == null || progress.day != Rules.Iso(today) || progress.status == "completed")
                {
                    progress = new CreditProgress { day = Rules.Iso(today), status = "queued", page = 1, requestedBy = actor.ToString("D") };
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
            foreach (var employee in page.Entities) SyncCredits(employee.Id, system, system);
            state.processed += page.Entities.Count;
            state.status = page.MoreRecords ? "queued" : "completed";
            if (page.MoreRecords)
            {
                if (String.IsNullOrEmpty(page.PagingCookie)) Rules.Fail("Employee paging could not be verified. No partial page was committed.");
                state.page++;
                state.cookie = page.PagingCookie;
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
