using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Leave.Plugins
{
    public static partial class ConversionCommands
    {
        private const string Credits = "a365_leavecredittransaction";
        internal sealed class CreditPosition { public bool Tracked; public decimal Consumed; }
        internal static CreditPosition Position(IEnumerable<Entity> history, Entity detail)
        {
            var employee = detail.GetAttributeValue<EntityReference>("a365_employee");
            var rows = history.Where(row => row.GetAttributeValue<EntityReference>("a365_cashconversion") != null && row.GetAttributeValue<EntityReference>("a365_cashconversion").Id == detail.Id).ToList();
            if (rows.Select(row => row.Id).Distinct().Count() != rows.Count) Rules.Fail("Conversion credit history contains repeated records.");
            foreach (var row in rows)
            {
                var owner = row.GetAttributeValue<EntityReference>("a365_employee");
                var pool = row.GetAttributeValue<OptionSetValue>("a365_creditpool");
                var type = row.GetAttributeValue<OptionSetValue>("a365_transactiontype");
                decimal days = row.GetAttributeValue<decimal>("a365_days");
                if (employee == null || owner == null || owner.Id != employee.Id || row.GetAttributeValue<int>("a365_year") != detail.GetAttributeValue<int>("a365_year") || pool == null || pool.Value != 749910000 || type == null || !row.Contains("a365_days") || days != Math.Round(days, 2) || Math.Abs(days) > 5 || (days <= 0 ? type.Value != 749910004 : type.Value != 749910003)) Rules.Fail("Conversion credit history needs review before payment.");
            }
            decimal consumed = -rows.Sum(row => row.GetAttributeValue<decimal>("a365_days"));
            if (consumed < 0 || consumed > 5) Rules.Fail("Conversion credit history has an inconsistent retained deduction.");
            return new CreditPosition { Tracked = rows.Count != 0, Consumed = consumed };
        }
        private static List<Entity> ConversionCreditRows(IOrganizationService caller, IEnumerable<Entity> details)
        {
            var ids = details.Select(row => row.Id).Distinct().ToArray(); var rows = new List<Entity>();
            for (int offset = 0; offset < ids.Length; offset += 100) {
                var query = Query(Credits, "a365_cashconversion", "a365_employee", "a365_year", "a365_creditpool", "a365_transactiontype", "a365_days");
                query.Criteria.AddCondition("a365_cashconversion", ConditionOperator.In, ids.Skip(offset).Take(100).Cast<object>().ToArray());
                rows.AddRange(All(caller, query));
            }
            return rows;
        }
        private static string CreditKey(Guid header, string version, Guid detail) { return "LC-VL/" + header.ToString("D") + "/" + version + "/" + detail.ToString("D"); }
        private static Guid CreditId(string key) { using (var sha = SHA256.Create()) return new Guid(BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "").Substring(0, 32)); }
        private static void DeductCredits(IOrganizationService caller, Request request, Entity detail, CreditPosition position, decimal days)
        {
            if (position.Tracked && position.Consumed == days) return;
            string key = CreditKey(Guid.Parse(request.operationId), request.version, detail.Id);
            decimal delta = position.Consumed - days;
            var movement = new Entity(Credits, CreditId(key));
            movement["a365_name"] = key; movement["a365_transactionkey"] = key;
            movement["a365_employee"] = detail.GetAttributeValue<EntityReference>("a365_employee");
            movement["a365_cashconversion"] = detail.ToEntityReference(); movement["a365_year"] = request.year;
            movement["a365_creditperiod"] = Rules.Iso(Rules.Period(new DateTime(request.year, 12, 31)));
            movement["a365_creditpool"] = new OptionSetValue(749910000);
            movement["a365_transactiontype"] = new OptionSetValue(delta > 0 ? 749910003 : 749910004);
            movement["a365_days"] = delta;
            movement["a365_note"] = "Paid VL conversion; prior deduction " + position.Consumed.ToString("0.00", CultureInfo.InvariantCulture) + "; converted days " + days.ToString("0.00", CultureInfo.InvariantCulture) + ". Unlock retains this deduction; re-payment applies only the difference.";
            caller.Create(movement);
        }
        internal static bool IsPaymentCreditWrite(IPluginExecutionContext context, Request request)
        {
            if (!context.IsInTransaction || request.command != "conversionMarkPaid" || (context.MessageName != "Create" && context.MessageName != "CreateMultiple")) return false;
            Guid header; if (!Guid.TryParse(request.operationId, out header) || String.IsNullOrEmpty(request.version) || request.year < 1900 || request.year > 9998) return false;
            var targets = new List<Entity>();
            if (context.InputParameters.Contains("Target") && context.InputParameters["Target"] is Entity) targets.Add((Entity)context.InputParameters["Target"]);
            if (context.InputParameters.Contains("Targets") && context.InputParameters["Targets"] is EntityCollection) targets.AddRange(((EntityCollection)context.InputParameters["Targets"]).Entities);
            return targets.Count > 0 && targets.All(row => {
                var source = row.GetAttributeValue<EntityReference>("a365_cashconversion"); var employee = row.GetAttributeValue<EntityReference>("a365_employee");
                var pool = row.GetAttributeValue<OptionSetValue>("a365_creditpool"); var type = row.GetAttributeValue<OptionSetValue>("a365_transactiontype");
                if (row.LogicalName != Credits || row.Contains("a365_leave") || source == null || source.LogicalName != Detail || employee == null || employee.LogicalName != "a365_employee" || pool == null || pool.Value != 749910000 || type == null || row.GetAttributeValue<int>("a365_year") != request.year || !row.Contains("a365_days")) return false;
                decimal delta = row.GetAttributeValue<decimal>("a365_days"); string key = CreditKey(header, request.version, source.Id);
                return Math.Abs(delta) <= 5 && delta == Math.Round(delta, 2) && type.Value == (delta > 0 ? 749910003 : 749910004) && row.Id == CreditId(key) && row.GetAttributeValue<string>("a365_transactionkey") == key && row.GetAttributeValue<string>("a365_creditperiod") == Rules.Iso(Rules.Period(new DateTime(request.year, 12, 31)));
            });
        }
        private static void VerifyLegacyDeduction(IOrganizationService caller, Entity header, Entity detail, CreditPosition position)
        {
            if (position.Tracked) return;
            // Old Refresh could already have included a paid conversion without
            // a linked movement. Never blindly deduct that legacy balance again.
            var ledger = Query("a365_ledgertransaction", "a365_paidsnapshot"); ledger.TopCount = 2;
            var employee = detail.GetAttributeValue<EntityReference>("a365_employee");
            ledger.Criteria.AddCondition("a365_sourcekey", ConditionOperator.Equal, "LC/" + header.Id.ToString("N") + "/" + employee.Id.ToString("N"));
            var linked = caller.RetrieveMultiple(ledger).Entities;
            if (linked.Count == 0) return;
            if (linked.Count != 1 || !linked[0].Contains("a365_paidsnapshot")) Rules.Fail("Review this legacy conversion's deduction before re-payment.");
            var query = Query(Credits, "a365_transactionkey", "createdon");
            query.Criteria.AddCondition("a365_employee", ConditionOperator.Equal, employee.Id); query.Criteria.AddCondition("a365_year", ConditionOperator.Equal, detail.GetAttributeValue<int>("a365_year"));
            if (All(caller, query).Any(row => (row.GetAttributeValue<string>("a365_transactionkey") ?? "").StartsWith("REFRESH-", StringComparison.Ordinal) && row.GetAttributeValue<DateTime>("createdon") >= linked[0].GetAttributeValue<DateTime>("a365_paidsnapshot"))) Rules.Fail("A balance refresh may already include this legacy conversion. Reconcile its credit history before re-payment to avoid deducting twice.");
        }
    }
}
