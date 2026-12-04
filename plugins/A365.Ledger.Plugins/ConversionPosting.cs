using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Ledger.Plugins
{
    public sealed partial class LedgerCommand
    {
        // Nested API writes can expose the original Leave API snapshot rather
        // than the inner Ledger API in ParentContext. Trust that validated root
        // only for the exact records and operations this payment can produce.
        internal static Guid ConversionOperation(string command, Guid header, string version) { return new Guid(Rules.Hash("LC/" + command + "/" + header.ToString("D") + "/" + (version ?? "")).Substring(0, 32)); }
        internal static bool IsConversionPaymentWrite(IPluginExecutionContext context, IOrganizationService service)
        {
            if (!context.IsInTransaction) return false;
            var targets = new List<Entity>();
            if (context.InputParameters.Contains("Target") && context.InputParameters["Target"] is Entity) targets.Add((Entity)context.InputParameters["Target"]);
            if (context.InputParameters.Contains("Targets") && context.InputParameters["Targets"] is EntityCollection) targets.AddRange(((EntityCollection)context.InputParameters["Targets"]).Entities);
            if (context.InputParameters.Contains("Target") && context.InputParameters["Target"] is EntityReference) { var reference = (EntityReference)context.InputParameters["Target"]; targets.Add(new Entity(reference.LogicalName, reference.Id)); }
            if (targets.Count == 0) return false;
            bool create = context.MessageName == "Create" || context.MessageName == "CreateMultiple";
            bool coordinate = create || context.MessageName == "Update" || context.MessageName == "UpdateMultiple" || context.MessageName == "Upsert" || context.MessageName == "UpsertMultiple";
            for (var parent = context.ParentContext; parent != null; parent = parent.ParentContext)
            {
                if (parent.MessageName != "a365_LeaveCommand" || !parent.IsInTransaction || !parent.InputParameters.Contains("Request")) continue;
                Dictionary<string, object> request;
                try { request = Json.Deserialize<Dictionary<string, object>>(parent.InputParameters["Request"] as string); }
                catch (ArgumentException) { continue; }
                catch (InvalidOperationException) { continue; }
                object command, operation, reviewedVersion; Guid header;
                if (request == null || !request.TryGetValue("command", out command) || (command as string != "conversionMarkPaid" && command as string != "conversionUnlock") || !request.TryGetValue("operationId", out operation) || !Guid.TryParse(operation as string, out header) || header == Guid.Empty) continue;
                request.TryGetValue("version", out reviewedVersion);
                var payment = command as string == "conversionMarkPaid";
                var receiptCommand = payment ? "conversionPay" : "conversionUnlock";
                return targets.All(target =>
                {
                    if (target.LogicalName == Coordination) return coordinate && target.Id == Company;
                    if (target.LogicalName == Receipt) return create && target.Id == ConversionOperation(receiptCommand, header, reviewedVersion as string) && target.GetAttributeValue<string>("a365_name") == receiptCommand;
                    bool change = context.MessageName == "Update" || context.MessageName == "UpdateMultiple" || context.MessageName == "Delete";
                    if (!payment || target.LogicalName != Table || (!create && !change)) return false;
                    if (change) {
                        if (service == null) return false;
                        var original = Required(service, Table, target.Id);
                        if (ConversionId(original) != header) return false;
                        var merged = new Entity(Table, original.Id); foreach (var field in original.Attributes) merged[field.Key] = field.Value; foreach (var field in target.Attributes) merged[field.Key] = field.Value;
                        target = merged;
                    }
                    if (target.Contains("a365_sourceperiod") || target.Contains("a365_sourcecompliance")) return false;
                    var employee = target.GetAttributeValue<EntityReference>("a365_sourceemployee"); Guid detail;
                    if (employee == null || employee.LogicalName != "a365_employee" || !Guid.TryParse(target.GetAttributeValue<string>("a365_sourceentry"), out detail) || detail == Guid.Empty) return false;
                    var key = "LC/" + header.ToString("N") + "/" + employee.Id.ToString("N");
                    return target.GetAttributeValue<string>("a365_sourcekey") == key && target.Id == new Guid(Rules.Hash(key).Substring(0, 32));
                });
            }
            return false;
        }
        // 68 characters fits the verified 73-character unique source key.
        // Keep payroll/compliance keys and their relationships unchanged.
        private static bool IsConversion(Entity row) { return (row.GetAttributeValue<string>("a365_sourcekey") ?? "").StartsWith("LC/", StringComparison.Ordinal); }
        private static Guid ConversionId(Entity row)
        {
            if (!IsConversion(row)) return Guid.Empty;
            var parts = row.GetAttributeValue<string>("a365_sourcekey").Split('/');
            Guid year, employee;
            var source = row.GetAttributeValue<EntityReference>("a365_sourceemployee");
            if (parts.Length != 3 || !Guid.TryParseExact(parts[1], "N", out year) || !Guid.TryParseExact(parts[2], "N", out employee) || source == null || source.Id != employee)
            { Rules.Fail("The leave conversion Ledger source needs review."); return Guid.Empty; }
            return year;
        }
        private static object PayConversion(Request request, IPluginExecutionContext context, IOrganizationService caller, Dictionary<string, int> categories)
        {
            var id = Rules.Id(request.id);
            RequireConversionParent(request, context, "conversionMarkPaid");
            var header = Required(caller, "a365_leaveconversionyear", id);
            if (header.GetAttributeValue<OptionSetValue>("statecode") == null || header.GetAttributeValue<OptionSetValue>("statecode").Value != 1) Rules.Fail("The conversion must be paid and locked before posting.");
            var details = Read(caller, "a365_leavecashconversion", Where("a365_conversionyear", id));
            if (details.Count > 200) Rules.Fail("This conversion exceeds the atomic posting limit of 200 employees. No payment was committed.");
            var recorded = details.Where(row => row.GetAttributeValue<OptionSetValue>("a365_conversionstatus") != null && row.GetAttributeValue<OptionSetValue>("a365_conversionstatus").Value == 749910000).ToList();
            if (details.Any(row => row.GetAttributeValue<OptionSetValue>("a365_conversionstatus") == null) || recorded.Any(row => row.GetAttributeValue<EntityReference>("a365_employee") == null || row.GetAttributeValue<int>("a365_year") != header.GetAttributeValue<int>("a365_year") || row.GetAttributeValue<Money>("a365_amount") == null || row.GetAttributeValue<Money>("a365_amount").Value < 0 || row.GetAttributeValue<Money>("a365_amount").Value > 1000000000m || row.GetAttributeValue<Money>("a365_amount").Value != Math.Round(row.GetAttributeValue<Money>("a365_amount").Value, 2))) Rules.Fail("Review the saved employee conversion amounts before posting.");
            if (recorded.GroupBy(row => row.GetAttributeValue<EntityReference>("a365_employee").Id).Any(group => group.Count() > 1)) Rules.Fail("Duplicate conversion employees require review before posting.");
            var filter = new FilterExpression(); filter.AddCondition("a365_sourcekey", ConditionOperator.BeginsWith, "LC/" + id.ToString("N") + "/");
            var linked = Read(caller, Table, filter);
            if (linked.Any(row => ConversionId(row) != id) || linked.GroupBy(row => row.GetAttributeValue<EntityReference>("a365_sourceemployee").Id).Any(group => group.Count() != 1)) Rules.Fail("Duplicate or incomplete conversion Ledger sources require review.");
            var now = DateTime.UtcNow; var employees = new HashSet<Guid>(); int created = 0, updated = 0, deleted = 0;
            foreach (var detail in recorded)
            {
                var employee = detail.GetAttributeValue<EntityReference>("a365_employee");
                var person = Required(caller, "a365_employee", employee.Id);
                if (!person.Contains("a365_employmentstatus")) Rules.Fail("Verify employee status before conversion posting.");
                // Same roster rule as the conversion grid. An active zero-value
                // conversion remains valid; inactive hidden employees never post.
                if (person.GetAttributeValue<OptionSetValue>("a365_employmentstatus").Value == 749910001) continue;
                employees.Add(employee.Id);
                var key = "LC/" + id.ToString("N") + "/" + employee.Id.ToString("N");
                var existing = linked.FirstOrDefault(item => item.GetAttributeValue<EntityReference>("a365_sourceemployee").Id == employee.Id);
                var row = new Entity(Table, existing == null ? new Guid(Rules.Hash(key).Substring(0, 32)) : existing.Id);
                var name = "Leave conversion - " + header.GetAttributeValue<int>("a365_year") + " - " + person.GetAttributeValue<string>("a365_name");
                row["a365_name"] = name.Substring(0, Math.Min(200, name.Length)); row["a365_description"] = name;
                row["a365_date"] = Rules.Day(Rules.BusinessDate(now)); row["a365_direction"] = "debit";
                row["a365_amount"] = detail.GetAttributeValue<Money>("a365_amount").Value; row["a365_category"] = new OptionSetValue(categories["Payroll"]);
                row["a365_sourcekey"] = key; row["a365_sourceemployee"] = employee; row["a365_sourceentry"] = detail.Id.ToString("D");
                row["a365_postedon"] = now; row["a365_paidsnapshot"] = now; row["a365_postedby"] = new EntityReference("systemuser", context.InitiatingUserId);
                if (existing == null) { caller.Create(row); created++; } else { caller.Update(row); updated++; }
            }
            foreach (var old in linked.Where(row => !employees.Contains(row.GetAttributeValue<EntityReference>("a365_sourceemployee").Id))) { caller.Delete(Table, old.Id); deleted++; }
            return new { id = id.ToString("D"), created = created, updated = updated, deleted = deleted };
        }
        private static object RecordConversionUnlock(Request request, IPluginExecutionContext context, IOrganizationService caller)
        {
            RequireConversionParent(request, context, "conversionUnlock");
            var header = Required(caller, "a365_leaveconversionyear", Rules.Id(request.id));
            if (header.GetAttributeValue<OptionSetValue>("statecode").Value != 0) Rules.Fail("The conversion must be reopened before recording Unlock.");
            return new { id = header.Id.ToString("D") };
        }
        private static void RequireConversionParent(Request request, IPluginExecutionContext context, string command)
        {
            var id = Rules.Id(request.id);
            // Only the Leave payment handler may post its just-frozen snapshot.
            // A browser cannot manufacture this platform execution ancestry.
            bool trusted = false;
            for (var parent = context.ParentContext; parent != null; parent = parent.ParentContext)
            {
                if (parent.MessageName != "a365_LeaveCommand" || !parent.IsInTransaction || !parent.InputParameters.Contains("Request")) continue;
                var source = Json.Deserialize<Dictionary<string, object>>((string)parent.InputParameters["Request"]);
                object sourceCommand, operation, version;
                if (source != null && source.TryGetValue("command", out sourceCommand) && (string)sourceCommand == command && source.TryGetValue("operationId", out operation) && (string)operation == id.ToString("D")) {
                    source.TryGetValue("version", out version); if (version as string == request.version) trusted = true;
                }
            }
            if (!trusted) Rules.Fail("Use the confirmed Leave Conversion action to change its Ledger entries.");
        }
    }
}
