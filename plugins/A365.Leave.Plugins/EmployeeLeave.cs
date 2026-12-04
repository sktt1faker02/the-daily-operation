using System;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Leave.Plugins
{
    public sealed partial class LeaveCommand
    {
        private object RecordRegularization(Request request, IPluginExecutionContext context, IOrganizationService system)
        {
            Guid employee;
            if (!Guid.TryParse(request.employeeId, out employee)) Rules.Fail("Select an employee.");
            var parent = context.ParentContext;
            // Custom API execution can add API pipeline snapshots between this
            // handler and the originating Update. Skip only this same command;
            // never authorize using an unrelated operation higher in the chain.
            while (parent != null && parent.MessageName == Api)
            {
                Request nested = null;
                try { if (parent.InputParameters.Contains("Request")) nested = Json.Deserialize<Request>((string)parent.InputParameters["Request"]); } catch { }
                Guid nestedEmployee;
                if (!parent.IsInTransaction || nested == null || nested.command != "recordRegularization" ||
                    !Guid.TryParse(nested.employeeId, out nestedEmployee) || nestedEmployee != employee) break;
                parent = parent.ParentContext;
            }
            if (!context.IsInTransaction || parent == null || parent.MessageName != "Update" || parent.PrimaryEntityName != "a365_employee" ||
                parent.Stage != 40 || parent.Mode != 0 || !parent.IsInTransaction ||
                (parent.PrimaryEntityId != Guid.Empty && parent.PrimaryEntityId != employee) ||
                !parent.PreEntityImages.Contains("EmploymentBefore")) Rules.Fail("Regularization can only be recorded by the employee employment-type transition.");
            var target = parent.InputParameters.Contains("Target") ? parent.InputParameters["Target"] as Entity : null;
            var before = parent.PreEntityImages["EmploymentBefore"];
            // Target identity remains authoritative when a parent snapshot has
            // no PrimaryEntityId. The before-image must belong to the same row.
            if (target == null || target.LogicalName != "a365_employee" || target.Id != employee ||
                before == null || before.LogicalName != "a365_employee" || (before.Id != Guid.Empty && before.Id != employee) ||
                Choice(before, "a365_employmenttype") != 749910101 || Choice(target, "a365_employmenttype") != 749910100)
                Rules.Fail("Only a Probationary to Regular transition records a regularization month.");
            Lock(system, employee);
            var today = DateTime.UtcNow.AddHours(8).Date;
            var key = "REGULARIZATION-" + Rules.Iso(today);
            var rows = Read(system, Ledger, "a365_employee", employee);
            if (!rows.Any(row => row.GetAttributeValue<string>("a365_transactionkey") == key))
            {
                var marker = Movement(employee, Rules.Period(today), today.Year, 749910000, 749910001, 0m, key, key);
                marker["a365_note"] = Rules.Iso(today);
                system.Create(marker);
            }
            return new { recorded = true };
        }

        private object SyncEmployee(Request request, IOrganizationService system, IOrganizationService caller, Guid actor)
        {
            Guid employeeId;
            if (!Guid.TryParse(request.employeeId, out employeeId)) { Rules.Fail("Select an employee."); return null; }
            var today = DateTime.UtcNow.AddHours(8).Date;
            if (request.year != today.Year) Rules.Fail("Leave credits can only be synchronized for the current year.");
            return SyncCredits(employeeId, system, caller, actor, true);
        }

        private object SyncCredits(Guid employeeId, IOrganizationService system, IOrganizationService caller, Guid actor = default(Guid), bool includeConversion = false, Entity loadedPolicy = null)
        {
            var today = DateTime.UtcNow.AddHours(8).Date;
            Lock(system, employeeId);
            var employee = caller.Retrieve("a365_employee", employeeId, new ColumnSet("a365_employmentstatus", "a365_employmenttype", "a365_datehired", "a365_enddate"));
            if (Choice(employee, "a365_employmentstatus") != 749910000 && Choice(employee, "a365_employmentstatus") != 749910002)
                return new { employeeId = employeeId.ToString("D"), year = today.Year, eligible = false, VL = 0m, SL = 0m, conversionAdded = false };
            if (!employee.Contains("a365_datehired")) Rules.Fail("The employee hire date is required for credit accrual.");
            var hired = employee.GetAttributeValue<DateTime>("a365_datehired").Date;
            bool eligible = (Choice(employee, "a365_employmentstatus") == 749910000 || Choice(employee, "a365_employmentstatus") == 749910002)
                && hired <= today && (!employee.Contains("a365_enddate") || employee.GetAttributeValue<DateTime>("a365_enddate").Date >= today);
            if (!eligible) return new { employeeId = employeeId.ToString("D"), year = today.Year, eligible = false, VL = 0m, SL = 0m, conversionAdded = false };
            var policy = loadedPolicy ?? Find(system, "a365_leavepolicy", "a365_name", "active");
            var configured = policy == null ? null : Json.Deserialize<Policy>(policy.GetAttributeValue<string>("a365_policyjson"));
            if (configured == null || configured.version != "2026-10-22.1") Rules.Fail("The Leave policy is missing or unsupported.");
            var period = Rules.Period(today);
            var rows = Read(caller, Ledger, "a365_employee", employeeId);
            if (rows.Any(row => String.IsNullOrEmpty(row.GetAttributeValue<string>("a365_creditperiod")) ||
                (row.GetAttributeValue<int>("a365_year") == today.Year && row.GetAttributeValue<string>("a365_creditperiod") != Rules.Iso(period))))
                Rules.Fail("Existing credit history needs period reconciliation before syncing. No credits were changed.");
            EnsureCredits(caller, rows, employeeId, hired, period, today, true, Choice(employee, "a365_employmenttype"));
            bool added = includeConversion && Choice(employee, "a365_employmentstatus") == 749910000 && ConversionCommands.AddMissingEmployee(caller, today.Year, employeeId, actor);
            var current = rows.Where(row => row.GetAttributeValue<string>("a365_creditperiod") == Rules.Iso(period));
            return new { employeeId = employeeId.ToString("D"), year = today.Year, eligible = true,
                VL = current.Where(row => Choice(row, "a365_creditpool") == 749910000).Sum(row => row.GetAttributeValue<decimal>("a365_days")),
                SL = current.Where(row => Choice(row, "a365_creditpool") == 749910001).Sum(row => row.GetAttributeValue<decimal>("a365_days")), conversionAdded = added };
        }
    }

    /// <summary>Synchronous PostOperation, employee Update filtered to employment
    /// type; PreImage EmploymentBefore contains employment type. The date is
    /// captured in the same transaction as the admin's regularization edit.</summary>
    public sealed class RecordEmployeeRegularization : IPlugin
    {
        public void Execute(IServiceProvider services)
        {
            var context = (IPluginExecutionContext)services.GetService(typeof(IPluginExecutionContext));
            if (context.MessageName != "Update" || context.PrimaryEntityName != "a365_employee") return;
            if (!context.IsInTransaction || context.Stage != 40 || !context.PreEntityImages.Contains("EmploymentBefore")) Rules.Fail("Regularization requires a transactional employee transition image.");
            var target = context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as Entity : null;
            var before = context.PreEntityImages["EmploymentBefore"].GetAttributeValue<OptionSetValue>("a365_employmenttype");
            var after = target == null ? null : target.GetAttributeValue<OptionSetValue>("a365_employmenttype");
            if (before == null || before.Value != 749910101 || after == null || after.Value != 749910100) return;
            var factory = (IOrganizationServiceFactory)services.GetService(typeof(IOrganizationServiceFactory));
            var caller = factory.CreateOrganizationService(context.InitiatingUserId);
            var command = new OrganizationRequest(LeaveCommand.Api);
            command["Request"] = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Request { command = "recordRegularization", employeeId = context.PrimaryEntityId.ToString("D") });
            caller.Execute(command);
        }
    }
}
