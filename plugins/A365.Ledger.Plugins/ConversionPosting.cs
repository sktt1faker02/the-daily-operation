using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;

namespace A365.Ledger.Plugins
{
    public sealed partial class LedgerCommand
    {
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
            // Only the Leave payment handler may post its just-frozen snapshot.
            // A browser cannot manufacture this platform execution ancestry.
            bool trusted = false;
            for (var parent = context.ParentContext; parent != null; parent = parent.ParentContext)
            {
                if (parent.MessageName != "a365_LeaveCommand" || !parent.IsInTransaction || !parent.InputParameters.Contains("Request")) continue;
                var source = Json.Deserialize<Dictionary<string, object>>((string)parent.InputParameters["Request"]);
                object command, operation;
                if (source != null && source.TryGetValue("command", out command) && (string)command == "conversionMarkPaid" && source.TryGetValue("operationId", out operation) && (string)operation == id.ToString("D")) trusted = true;
            }
            if (!trusted || Rules.Id(request.operationId) != id) Rules.Fail("Use Leave Conversion Mark as Paid to post its Ledger entries.");
            var header = Required(caller, "a365_leaveconversionyear", id);
            if (header.GetAttributeValue<OptionSetValue>("statecode") == null || header.GetAttributeValue<OptionSetValue>("statecode").Value != 1) Rules.Fail("The conversion must be paid and locked before posting.");
            var details = Read(caller, "a365_leavecashconversion", Where("a365_conversionyear", id));
            if (details.Count > 200) Rules.Fail("This conversion exceeds the atomic posting limit of 200 employees. No payment was committed.");
            var recorded = details.Where(row => row.GetAttributeValue<OptionSetValue>("a365_conversionstatus") != null && row.GetAttributeValue<OptionSetValue>("a365_conversionstatus").Value == 749910000).ToList();
            if (details.Any(row => row.GetAttributeValue<OptionSetValue>("a365_conversionstatus") == null) || recorded.Any(row => row.GetAttributeValue<EntityReference>("a365_employee") == null || row.GetAttributeValue<int>("a365_year") != header.GetAttributeValue<int>("a365_year") || row.GetAttributeValue<Money>("a365_amount") == null || row.GetAttributeValue<Money>("a365_amount").Value < 0 || row.GetAttributeValue<Money>("a365_amount").Value > 1000000000m || row.GetAttributeValue<Money>("a365_amount").Value != Math.Round(row.GetAttributeValue<Money>("a365_amount").Value, 2))) Rules.Fail("Review the saved employee conversion amounts before posting.");
            if (recorded.GroupBy(row => row.GetAttributeValue<EntityReference>("a365_employee").Id).Any(group => group.Count() > 1)) Rules.Fail("Duplicate conversion employees require review before posting.");
            var now = DateTime.UtcNow;
            foreach (var detail in recorded)
            {
                var employee = detail.GetAttributeValue<EntityReference>("a365_employee");
                var key = "LC/" + id.ToString("N") + "/" + employee.Id.ToString("N");
                var existing = Read(caller, Table, Where("a365_sourcekey", key));
                if (existing.Count != 0) Rules.Fail("This conversion already has a Ledger source. Review it before posting.");
                var row = new Entity(Table, new Guid(Rules.Hash(key).Substring(0, 32)));
                var person = Required(caller, "a365_employee", employee.Id);
                var name = "Leave conversion - " + header.GetAttributeValue<int>("a365_year") + " - " + person.GetAttributeValue<string>("a365_name");
                row["a365_name"] = name.Substring(0, Math.Min(200, name.Length)); row["a365_description"] = name;
                row["a365_date"] = Rules.Day(Rules.BusinessDate(now)); row["a365_direction"] = "debit";
                row["a365_amount"] = detail.GetAttributeValue<Money>("a365_amount").Value; row["a365_category"] = new OptionSetValue(categories["Payroll"]);
                row["a365_sourcekey"] = key; row["a365_sourceemployee"] = employee; row["a365_sourceentry"] = detail.Id.ToString("D");
                row["a365_postedon"] = now; row["a365_paidsnapshot"] = now; row["a365_postedby"] = new EntityReference("systemuser", context.InitiatingUserId);
                caller.Create(row);
            }
            return new { id = id.ToString("D"), created = recorded.Count };
        }
    }
}
