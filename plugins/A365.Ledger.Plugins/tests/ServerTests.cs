using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Web.Script.Serialization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using A365.Ledger.Plugins;

// Dependency-free contract tests run the real command against an in-memory SDK
// boundary. The harness simulates transaction rollback; live Dataverse rollback,
// lock contention, timeouts and role tests remain mandatory release checks.
sealed class Proxy : RealProxy
{
    readonly Dictionary<string, object> values;
    public Proxy(Type type, Dictionary<string, object> data) : base(type) { values = data; }
    public override IMessage Invoke(IMessage message) { var call = (IMethodCallMessage)message; object value; values.TryGetValue(call.MethodName.Replace("get_", ""), out value); return new ReturnMessage(value, null, 0, call.LogicalCallContext, call); }
}
sealed class Boundary : IOrganizationService, IOrganizationServiceFactory, IServiceProvider
{
    public Dictionary<string, Entity> Rows = new Dictionary<string, Entity>();
    public bool Admin = true, Transaction = true, FailPayment, AuditEnabled = true;
    public int FailWrite, Writes;
    public bool FailAllWrites;
    public bool ValidateLedgerGuards, RootOnlyLedgerContext;
    public int MetadataReads;
    public int MaxUploadFileSize = 5242880;
    public Dictionary<string, int> CategoryMetadata = Rules.Labels.Select((label, index) => new { label, index }).ToDictionary(item => item.label, item => 749910000 + item.index);
    public Action BeforeUpsert, BeforeAggregate;
    public Guid Actor = Guid.NewGuid();
    public IPluginExecutionContext Context;
    public IPluginExecutionContext LeaveParent;
    FilterExpression aggregateFilter;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    public static string Key(string table, Guid id) { return table + "/" + id; }
    public static Entity Copy(Entity row) { var copy = new Entity(row.LogicalName, row.Id) { RowVersion = row.RowVersion }; foreach (var field in row.Attributes) copy[field.Key] = field.Value; return copy; }
    public void Put(Entity row) { if (row.RowVersion == null) row.RowVersion = "1"; Rows[Key(row.LogicalName, row.Id)] = Copy(row); }
    public Entity Get(string table, Guid id) { return Copy(Rows[Key(table, id)]); }
    public List<Entity> Ledger { get { return Rows.Values.Where(row => row.LogicalName == LedgerCommand.Table).ToList(); } }
    public object Run(Request request)
    {
        var before = Rows.ToDictionary(pair => pair.Key, pair => Copy(pair.Value));
        var output = new ParameterCollection();
        Context = (IPluginExecutionContext)new Proxy(typeof(IPluginExecutionContext), new Dictionary<string, object> {
            { "MessageName", LedgerCommand.Api }, { "IsInTransaction", Transaction }, { "InitiatingUserId", Actor }, { "UserId", Actor },
            { "InputParameters", new ParameterCollection { { "Request", json.Serialize(request) } } }, { "OutputParameters", output }, { "ParentContext", LeaveParent }
        }).GetTransparentProxy();
        try { new LedgerCommand().Execute(this); return json.DeserializeObject((string)output["Response"]); }
        catch { Rows = before; throw; }
    }
    public object RunLeave(object request)
    {
        var before = Rows.ToDictionary(pair => pair.Key, pair => Copy(pair.Value));
        Context = new RemoteExecutionContext { MessageName = "a365_LeaveCommand", IsInTransaction = Transaction, InitiatingUserId = Actor, UserId = Actor };
        Context.InputParameters["Request"] = json.Serialize(request);
        // RemoteExecutionContext supplies its own output collection.
        try { new A365.Leave.Plugins.LeaveCommand().Execute(this); return json.DeserializeObject((string)Context.OutputParameters["Response"]); }
        catch { Rows = before; throw; }
    }
    public object GetService(Type type) { if (type == typeof(IPluginExecutionContext)) return Context; if (type == typeof(IOrganizationServiceFactory)) return this; return null; }
    public void Guard(IPlugin guard, string message, object target, bool apiParent, string trustedParent = null, string trustedRequest = null, bool transaction = true)
    {
        var entity = target as Entity;
        var values = new Dictionary<string, object> { { "MessageName", message }, { "PrimaryEntityName", entity == null ? null : entity.LogicalName }, { "IsInTransaction", transaction }, { "UserId", Actor }, { "InputParameters", new ParameterCollection { { target is EntityCollection ? "Targets" : "Target", target } } } };
        if (apiParent || trustedParent != null) values["ParentContext"] = new Proxy(typeof(IPluginExecutionContext), new Dictionary<string, object> { { "MessageName", trustedParent ?? LedgerCommand.Api }, { "IsInTransaction", true }, { "InputParameters", new ParameterCollection { { "Request", trustedRequest } } } }).GetTransparentProxy();
        Context = (IPluginExecutionContext)new Proxy(typeof(IPluginExecutionContext), values).GetTransparentProxy(); guard.Execute(this);
    }
    public IOrganizationService CreateOrganizationService(Guid? user) { return this; }
    void Write(Entity row)
    {
        if (ValidateLedgerGuards && new[] { LedgerCommand.Table, LedgerCommand.Receipt, LedgerCommand.Coordination, LedgerCommand.Job }.Contains(row.LogicalName)) {
            var previous = Context;
            var parent = RootOnlyLedgerContext && Context.MessageName == LedgerCommand.Api ? LeaveParent : Context;
            var message = Rows.ContainsKey(Key(row.LogicalName, row.Id)) ? "Update" : "Create";
            try {
                foreach (var pipeline in new[] { message, message + "Multiple" }) {
                    Context = (IPluginExecutionContext)new Proxy(typeof(IPluginExecutionContext), new Dictionary<string, object> {
                        { "MessageName", pipeline }, { "PrimaryEntityName", row.LogicalName }, { "IsInTransaction", Transaction },
                        { "ParentContext", parent }, { "InputParameters", new ParameterCollection { { "Target", row } } }
                    }).GetTransparentProxy();
                    new ProtectLedgerWrites().Execute(this);
                }
            } finally { Context = previous; }
        }
        if ((row.LogicalName == LedgerCommand.Table || FailAllWrites) && ++Writes == FailWrite) throw new InvalidPluginExecutionException("Injected write failure");
        if (FailPayment && row.LogicalName == "a365_payrollperiod" && row.Contains("a365_paidon")) throw new InvalidPluginExecutionException("Injected payment failure");
    }
    public Guid Create(Entity row)
    {
        Write(row); if (row.Id == Guid.Empty) row.Id = Guid.NewGuid();
        if (Rows.ContainsKey(Key(row.LogicalName, row.Id))) throw new InvalidPluginExecutionException("Duplicate primary key");
        if (row.LogicalName == LedgerCommand.Table && row.Contains("a365_sourcekey") && Ledger.Any(item => item.GetAttributeValue<string>("a365_sourcekey") == row.GetAttributeValue<string>("a365_sourcekey"))) throw new InvalidPluginExecutionException("Duplicate alternate source key");
        Put(row); return row.Id;
    }
    public void Update(Entity update)
    {
        Write(update); var row = Get(update.LogicalName, update.Id);
        foreach (var field in update.Attributes) row[field.Key] = field.Value;
        row.RowVersion = (string.IsNullOrEmpty(row.RowVersion) ? Convert.ToInt64(row["versionnumber"]) + 1 : long.Parse(row.RowVersion) + 1).ToString(); Put(row);
        if (row.Contains("versionnumber")) { row["versionnumber"] = long.Parse(row.RowVersion); Put(row); }
    }
    public void Delete(string table, Guid id) { var row = Get(table, id); Write(row); Rows.Remove(Key(table, id)); }
    public Entity Retrieve(string table, Guid id, ColumnSet columns) { return Get(table, id); }
    public EntityCollection RetrieveMultiple(QueryBase queryBase)
    {
        if (queryBase is FetchExpression) {
            var fetch = ((FetchExpression)queryBase).Query;
            if (fetch.Contains("name='a365_governmentcompliance'")) {
                var xml = new System.Xml.XmlDocument(); xml.LoadXml(fetch);
                if (xml.SelectSingleNode("/fetch/entity/filter/condition[@attribute='statecode' and @operator='eq' and @value='0']") == null) throw new Exception("Compliance aggregate must filter active rows");
                var compliance = Rows.Values.Where(row => row.LogicalName == LedgerCommand.Compliance && row.GetAttributeValue<OptionSetValue>("statecode").Value == 0);
                var grouped = compliance.GroupBy(row => new { year = row.GetAttributeValue<int>("a365_year"), month = row.GetAttributeValue<int>("a365_month"), status = row.GetAttributeValue<OptionSetValue>("a365_compliancestatus").Value });
                return new EntityCollection(grouped.Select(group => {
                    var row = new Entity(LedgerCommand.Compliance);
                    row["year"] = new AliasedValue(LedgerCommand.Compliance, "a365_year", group.Key.year);
                    row["month"] = new AliasedValue(LedgerCommand.Compliance, "a365_month", group.Key.month);
                    row["status"] = new AliasedValue(LedgerCommand.Compliance, "a365_compliancestatus", new OptionSetValue(group.Key.status));
                    row["count"] = new AliasedValue(LedgerCommand.Compliance, "a365_governmentcomplianceid", group.Count());
                    row["entered"] = new AliasedValue(LedgerCommand.Compliance, "a365_amountdue", group.Count(item => item.Contains("a365_amountdue") && item["a365_amountdue"] != null));
                    row["amount"] = new AliasedValue(LedgerCommand.Compliance, "a365_amountdue", group.Sum(item => item.GetAttributeValue<decimal?>("a365_amountdue") ?? 0m));
                    return row;
                }).ToList());
            }
            if (BeforeAggregate != null) { var action = BeforeAggregate; BeforeAggregate = null; action(); }
            var groups = Ledger.Where(row => Matches(row, aggregateFilter)).GroupBy(row => row.GetAttributeValue<string>("a365_direction"));
            var aggregates = groups.Select(group => { var row = new Entity(LedgerCommand.Table); row["direction"] = new AliasedValue(LedgerCommand.Table, "a365_direction", group.Key); row["amount"] = new AliasedValue(LedgerCommand.Table, "a365_amount", group.Sum(item => item.GetAttributeValue<decimal>("a365_amount"))); row["count"] = new AliasedValue(LedgerCommand.Table, LedgerCommand.Table + "id", group.Count()); return row; }).ToList();
            return new EntityCollection(aggregates);
        }
        var query = (QueryExpression)queryBase;
        if (query.EntityName == "organization") { var organization = new Entity("organization", Guid.NewGuid()); organization["isauditenabled"] = AuditEnabled; organization["maxuploadfilesize"] = MaxUploadFileSize; organization["blockedattachments"] = "exe"; return new EntityCollection(new List<Entity> { organization }); }
        if (query.EntityName == "role") return new EntityCollection(Admin ? new List<Entity> { new Entity("role", Guid.NewGuid()) } : new List<Entity>());
        var rows = Rows.Values.Where(row => row.LogicalName == query.EntityName && Matches(row, query.Criteria)).Select(Copy).ToList();
        if (query.PageInfo.Count > 0) {
            if (query.EntityName == LedgerCommand.Table) rows = rows.OrderByDescending(row => row.GetAttributeValue<DateTime>("a365_date")).ThenBy(row => row.Id).ToList();
            var offset = (query.PageInfo.PageNumber - 1) * query.PageInfo.Count;
            return new EntityCollection(rows.Skip(offset).Take(query.PageInfo.Count).ToList()) { MoreRecords = rows.Count > offset + query.PageInfo.Count, PagingCookie = "synthetic-page" };
        }
        return new EntityCollection(rows) { MoreRecords = false };
    }
    static object Value(object value) { var option = value as OptionSetValue; if (option != null) return option.Value; var reference = value as EntityReference; return reference == null ? value : reference.Id; }
    static bool Matches(Entity row, FilterExpression filter)
    {
        var results = new List<bool>();
        foreach (var condition in filter.Conditions)
        {
            object value; row.Attributes.TryGetValue(condition.AttributeName, out value);
            if (condition.AttributeName == row.LogicalName + "id") value = row.Id;
            if (condition.Operator == ConditionOperator.Null) results.Add(value == null);
            else if (condition.Operator == ConditionOperator.Equal) results.Add(object.Equals(Value(value), Value(condition.Values[0])));
            else if (condition.Operator == ConditionOperator.In) results.Add(condition.Values.Any(candidate => object.Equals(Value(value), Value(candidate))));
            else if (condition.Operator == ConditionOperator.BeginsWith) results.Add(Convert.ToString(value).StartsWith(Convert.ToString(condition.Values[0]), StringComparison.Ordinal));
            else if (condition.Operator == ConditionOperator.Like) {
                var pattern = Convert.ToString(condition.Values[0]).Trim('%').Replace("[[]", "[").Replace("[%]", "%").Replace("[_]", "_");
                results.Add(Convert.ToString(value).IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            else throw new Exception("Unimplemented test query " + condition.Operator);
        }
        results.AddRange(filter.Filters.Select(child => Matches(row, child)));
        return filter.FilterOperator == LogicalOperator.Or ? results.Any(result => result) : results.All(result => result);
    }
    public OrganizationResponse Execute(OrganizationRequest request)
    {
        var metadata = request as RetrieveAttributeRequest;
        if (metadata != null) {
            if (metadata.RetrieveAsIfPublished) throw new Exception("Expected published choice metadata");
            MetadataReads++;
            var choice = new PicklistAttributeMetadata { OptionSet = new OptionSetMetadata() };
            var options = metadata.EntityLogicalName == LedgerCommand.Table ? CategoryMetadata : new Dictionary<string, int>();
            if (metadata.LogicalName == "a365_governmentagency") options = new Dictionary<string, int> { { "BIR", 749910000 }, { "SSS", 749910001 }, { "PHIC / PhilHealth", 749910002 }, { "HDMF / Pag-IBIG", 749910003 } };
            if (metadata.LogicalName == "a365_paymenttype") options = new Dictionary<string, int> { { "Owner-configured test type", 123 } };
            if (metadata.LogicalName == "a365_evidencecategory") options = new Dictionary<string, int> { { "Source Document", 749910000 }, { "Confirmation Email", 749910001 }, { "Payment Receipt", 749910002 } };
            foreach (var item in options) choice.OptionSet.Options.Add(new OptionMetadata(new Label(item.Key, 1033), item.Value));
            var result = new RetrieveAttributeResponse(); result["AttributeMetadata"] = choice; return result;
        }
        var upsert = request as UpsertRequest;
        if (upsert != null) {
            if (BeforeUpsert != null) { var action = BeforeUpsert; BeforeUpsert = null; action(); }
            var created = !Rows.ContainsKey(Key(upsert.Target.LogicalName, upsert.Target.Id));
            if (created) Create(upsert.Target); else Update(upsert.Target);
            var result = new UpsertResponse(); result["RecordCreated"] = created; result["Target"] = upsert.Target.ToEntityReference(); return result;
        }
        if (request.RequestName == "QueryExpressionToFetchXml") { aggregateFilter = ((QueryExpression)request["Query"]).Criteria; var converted = new OrganizationResponse(); converted["FetchXml"] = "<fetch><entity name='a365_ledgertransaction'/></fetch>"; return converted; }
        var update = request as UpdateRequest;
        if (update != null) { if (Get(update.Target.LogicalName, update.Target.Id).RowVersion != update.Target.RowVersion) throw new InvalidPluginExecutionException("Concurrency conflict"); Update(update.Target); return new UpdateResponse(); }
        if (request.RequestName == LedgerCommand.Api) { var previous = Context; var priorParent = LeaveParent; if (Context.MessageName == "a365_LeaveCommand") LeaveParent = Context; try { var result = Run(json.Deserialize<Request>((string)request["Request"])); var response = new OrganizationResponse(); response["Response"] = json.Serialize(result); return response; } finally { Context = previous; LeaveParent = priorParent; } }
        throw new Exception("Unexpected SDK request " + request.RequestName);
    }
    public void Associate(string a, Guid b, Relationship c, EntityReferenceCollection d) { throw new NotSupportedException(); }
    public void Disassociate(string a, Guid b, Relationship c, EntityReferenceCollection d) { throw new NotSupportedException(); }
}
static class Tests
{
    static int assertions;
    static readonly Guid Period = Guid.NewGuid();
    static readonly DateTime Modified = new DateTime(2026, 11, 3, 1, 0, 0, DateTimeKind.Utc);
    static readonly Dictionary<string, int> Categories = Rules.Labels.Select((label, index) => new { label, index }).ToDictionary(item => item.label, item => 749910000 + item.index);
    static void Check(bool condition, string name) { if (!condition) throw new Exception(name); assertions++; }
    static void Reject(Action action, string name) { try { action(); } catch (Exception) { assertions++; return; } throw new Exception("Expected rejection: " + name); }
    static Boundary Fixture()
    {
        var service = new Boundary(); var json = new JavaScriptSerializer();
        var coordination = new Entity(LedgerCommand.Coordination, LedgerCommand.Company); coordination["a365_revision"] = "first"; coordination["a365_categories"] = json.Serialize(Categories); service.Put(coordination);
        var period = new Entity("a365_payrollperiod", Period); period["a365_name"] = "Test cutoff"; period["a365_payrollstatus"] = new OptionSetValue(Rules.Ready); period["statecode"] = new OptionSetValue(0); period["modifiedon"] = Modified; service.Put(period);
        foreach (decimal amount in new[] { 20000m, 25000m, 0m, -100m }) {
            var entry = new Entity("a365_payrollentry", Guid.NewGuid()); entry["a365_name"] = "Employee " + amount; entry["a365_employee"] = new EntityReference("a365_employee", Guid.NewGuid()); entry["a365_payrollperiod"] = period.ToEntityReference(); entry["a365_netpay"] = new Money(amount); service.Put(entry);
        }
        return service;
    }
    static Request Payment(Guid operation) { return new Request { command = "pay", periodId = Period.ToString(), operationId = operation.ToString(), version = Modified.ToString("o") }; }
    static Request Manual(string amount) { return new Request { command = "save", operationId = Guid.NewGuid().ToString(), date = "2026-11-03", category = Categories["Utilities"].ToString(), direction = "debit", amount = amount, description = "Internet", receipt = "0001", reference = "" }; }
    static void ConversionChecks()
    {
        var service = Fixture(); var id = Guid.NewGuid();
        var sourceRequest = new JavaScriptSerializer().Serialize(new { command = "conversionMarkPaid", operationId = id.ToString("D"), year = 2026, version = "1" });
        service.Guard(new ProtectLedgerWrites(), "Update", new Entity(LedgerCommand.Coordination, LedgerCommand.Company), false, "a365_LeaveCommand", sourceRequest);
        Check(true, "Leave-led payment coordination accepts the platform root context without a nested Ledger snapshot");
        var generated = new Entity(LedgerCommand.Table); var employeeId = Guid.NewGuid();
        var conversionKey = "LC/" + id.ToString("N") + "/" + employeeId.ToString("N"); generated.Id = new Guid(Rules.Hash(conversionKey).Substring(0, 32));
        generated["a365_sourcekey"] = conversionKey; generated["a365_sourceemployee"] = new EntityReference("a365_employee", employeeId); generated["a365_sourceentry"] = Guid.NewGuid().ToString("D");
        service.Guard(new ProtectLedgerWrites(), "Create", generated, false, "a365_LeaveCommand", sourceRequest); Check(true, "Only matching conversion source can be created from Leave payment root");
        var receipt = new Entity(LedgerCommand.Receipt, new Guid(Rules.Hash("LC/conversionPay/" + id.ToString("D") + "/1").Substring(0, 32))); receipt["a365_name"] = "conversionPay";
        service.Guard(new ProtectLedgerWrites(), "Create", receipt, false, "a365_LeaveCommand", sourceRequest); Check(true, "Leave root permits exact payment receipt");
        foreach (var command in new[] { "conversionRows", "conversionSave", "conversionCreate" }) Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", generated, false, "a365_LeaveCommand", new JavaScriptSerializer().Serialize(new { command = command, operationId = id.ToString("D") })), "Other Leave commands cannot write financial rows");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", generated, false, "a365_LeaveCommand", "invalid"), "Malformed Leave ancestry is denied");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", generated, false, "a365_LeaveCommand", sourceRequest, false), "Leave financial writes require transaction");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Update", generated, false, "a365_LeaveCommand", sourceRequest), "Leave payment cannot edit existing Ledger rows");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Delete", generated, false, "a365_LeaveCommand", sourceRequest), "Leave payment cannot delete Ledger rows");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", new Entity(LedgerCommand.Table, Guid.NewGuid()), false, "a365_LeaveCommand", sourceRequest), "Leave payment cannot create unrelated manual rows");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", new Entity("a365_payrollperiod", Guid.NewGuid()), false, "a365_LeaveCommand", sourceRequest), "Leave payment cannot write payroll");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Update", new Entity(LedgerCommand.Coordination, Guid.NewGuid()), false, "a365_LeaveCommand", sourceRequest), "Leave payment cannot write another coordination row");
        var wrongSource = Boundary.Copy(generated); wrongSource["a365_sourcekey"] = "LC/" + Guid.NewGuid().ToString("N") + "/" + employeeId.ToString("N");
        Reject(() => service.Guard(new ProtectLedgerWrites(), "CreateMultiple", new EntityCollection(new List<Entity> { generated, wrongSource }), false, "a365_LeaveCommand", sourceRequest), "Mixed bulk sources are denied");
        var wrongReceipt = Boundary.Copy(receipt); wrongReceipt.Id = Guid.NewGuid();
        Reject(() => service.Guard(new ProtectLedgerWrites(), "Create", wrongReceipt, false, "a365_LeaveCommand", sourceRequest), "Unrelated receipt is denied");
        var header = new Entity("a365_leaveconversionyear", id); header["a365_name"] = "2026 leave conversion"; header["a365_year"] = 2026; header["statecode"] = new OptionSetValue(1); service.Put(header);
        int rosterIndex = 0;
        foreach (var amount in new[] { 1500.25m, 0m, 0m }) {
            var employee = new Entity("a365_employee", Guid.NewGuid()); employee["a365_name"] = "Conversion employee " + amount; employee["a365_employmentstatus"] = new OptionSetValue(rosterIndex++ == 2 ? 749910001 : 749910000); service.Put(employee);
            var detail = new Entity("a365_leavecashconversion", Guid.NewGuid()); detail["a365_name"] = "Employee " + amount;
            detail["a365_employee"] = employee.ToEntityReference(); detail["a365_conversionyear"] = header.ToEntityReference();
            detail["a365_year"] = 2026; detail["a365_conversionstatus"] = new OptionSetValue(749910000); detail["a365_amount"] = new Money(amount); service.Put(detail);
        }
        var request = new Request { command = "conversionPay", id = id.ToString("D"), operationId = id.ToString("D") };
        Reject(() => service.Run(request), "Direct Ledger conversion posting cannot bypass Leave payment");
        service.LeaveParent = new RemoteExecutionContext { MessageName = "a365_LeaveCommand", IsInTransaction = true };
        service.LeaveParent.InputParameters["Request"] = new JavaScriptSerializer().Serialize(new { command = "conversionMarkPaid", operationId = id.ToString("D") });
        service.FailWrite = 2; service.Writes = 0;
        Reject(() => service.Run(request), "Conversion posting mid-batch failure");
        Check(service.Ledger.Count == 0 && !service.Rows.ContainsKey(Boundary.Key(LedgerCommand.Receipt, id)), "Failed conversion posting rolls back rows and receipt in harness");
        service.FailWrite = 0;
        service.Admin = false; Reject(() => service.Run(request), "Employee cannot post conversion"); service.Admin = true;
        service.AuditEnabled = false; Reject(() => service.Run(request), "Conversion posting requires auditing"); service.AuditEnabled = true;
        header["statecode"] = new OptionSetValue(0); service.Put(header);
        Reject(() => service.Run(request), "Unpaid conversion cannot post"); header["statecode"] = new OptionSetValue(1); service.Put(header);
        var source = service.Rows.Values.First(row => row.LogicalName == "a365_leavecashconversion");
        source["a365_amount"] = new Money(1.001m); Reject(() => service.Run(request), "Fractional cents rejected"); source["a365_amount"] = new Money(1500.25m); service.Put(source);
        var duplicate = Boundary.Copy(source); duplicate.Id = Guid.NewGuid(); service.Put(duplicate);
        Reject(() => service.Run(request), "Duplicate conversion employees rejected"); service.Rows.Remove(Boundary.Key(duplicate.LogicalName, duplicate.Id));
        service.Run(request);
        Check(service.Ledger.Count == 2 && service.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 1500.25m, "Conversion posts saved amounts including zero");
        Check(service.Ledger.All(row => row.GetAttributeValue<string>("a365_direction") == "debit" && row.GetAttributeValue<OptionSetValue>("a365_category").Value == Categories["Payroll"] && row.GetAttributeValue<string>("a365_sourcekey").Length == 68 && row.GetAttributeValue<string>("a365_sourceentry").Length == 36 && row.GetAttributeValue<EntityReference>("a365_postedby").Id == service.Actor && row.GetAttributeValue<DateTime>("a365_date") == Rules.Day(Rules.BusinessDate(row.GetAttributeValue<DateTime>("a365_paidsnapshot")))), "Conversion category, source links, actor and Manila paid date");
        var listing = (Dictionary<string, object>)service.Run(new Request { command = "list" });
        Check(Convert.ToDecimal(listing["balance"]) == -1500.25m, "Conversion debits reduce company balance");
        var listed = ((object[])listing["rows"]).Cast<Dictionary<string, object>>().First();
        Check((string)listed["conversionId"] == id.ToString("D") && listed["periodId"] == null, "Conversion source displayed independently of payroll period");
        var preview = (Dictionary<string, object>)service.Run(new Request { command = "historyPreview" });
        Check(((object[])preview["manual"]).Length == 0, "Conversion rows excluded from manual payroll history review");
        var zero = service.Ledger.First(row => row.GetAttributeValue<decimal>("a365_amount") == 0m);
        var edit = Manual("0"); edit.id = zero.Id.ToString("D"); edit.version = zero.RowVersion; service.Run(edit);
        Check(service.Ledger.First(row => row.Id == zero.Id).GetAttributeValue<decimal>("a365_amount") == 0m, "Linked zero conversion remains editable in Ledger");
        service.Run(new Request { command = "delete", id = zero.Id.ToString("D"), version = service.Get(LedgerCommand.Table, zero.Id).RowVersion, operationId = Guid.NewGuid().ToString("D") });
        var afterDelete = service.Ledger.Count; service.Run(request);
        Check(service.Ledger.Count == afterDelete, "Replayed paid operation preserves later Ledger deletion");
        Reject(() => service.Run(new Request { command = "reviewManual", id = service.Ledger[0].Id.ToString("D"), version = service.Ledger[0].RowVersion, operationId = Guid.NewGuid().ToString("D") }), "Cannot relink conversion as manual payroll");
        Check(service.Get("a365_leaveconversionyear", id).GetAttributeValue<OptionSetValue>("statecode").Value == 1, "Ledger edits/deletes preserve locked conversion");
        // Exercise both real handlers together, including a fault after one
        // Ledger row, under the same simulated outer transaction.
        var integrated = Fixture(); integrated.ValidateLedgerGuards = true; integrated.RootOnlyLedgerContext = true; id = Guid.NewGuid();
        header = new Entity("a365_leaveconversionyear", id); header["a365_year"] = 2026; header["a365_name"] = "2026 conversion"; header["statecode"] = new OptionSetValue(0); header["versionnumber"] = 1L; integrated.Put(header);
        foreach (var limit in new[] { 5m, 3m }) {
            var employee = new Entity("a365_employee", Guid.NewGuid()); employee["a365_employmentstatus"] = new OptionSetValue(749910000); integrated.Put(employee);
            var detail = new Entity("a365_leavecashconversion", Guid.NewGuid()); detail["a365_name"] = "Employee"; detail["a365_employee"] = employee.ToEntityReference(); detail["a365_conversionyear"] = header.ToEntityReference(); detail["a365_year"] = 2026;
            detail["a365_conversionstatus"] = new OptionSetValue(749910000); detail["a365_availablevl"] = 10m; detail["a365_days"] = limit; detail["a365_dailyrateused"] = new Money(100m); detail["a365_amount"] = new Money(limit * 100m); integrated.Put(detail);
            var credit = new Entity("a365_leavecredittransaction", Guid.NewGuid()); credit["a365_employee"] = employee.ToEntityReference(); credit["a365_year"] = 2026; credit["a365_creditpool"] = new OptionSetValue(749910000); credit["a365_days"] = 2m; integrated.Put(credit);
        }
        var payment = new { command = "conversionMarkPaid", operationId = id.ToString("D"), year = 2026, version = "1" };
        integrated.FailWrite = 2;
        Reject(() => integrated.RunLeave(payment), "Nested ledger failure propagates through actual Leave handler");
        Check(integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && integrated.Ledger.Count == 0 && integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecashconversion").All(row => row.GetAttributeValue<decimal>("a365_days") >= 3m), "Outer transaction restores unpaid header, original amounts and all ledger rows");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 4m, "Initial posting failure restores all original available VL credits");
        integrated.FailWrite = 0; integrated.RunLeave(payment);
        Check(integrated.Ledger.Count == 2 && integrated.Ledger.All(row => row.GetAttributeValue<decimal>("a365_amount") == 200m), "Ledger uses actual capped amounts frozen by Leave rather than original limits");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 0m, "Paid conversion deducts accepted days from available VL immediately");
        integrated.RunLeave(payment); Check(integrated.Ledger.Count == 2, "Nested paid retry creates no duplicates");
        var inactiveEmployee = new Entity("a365_employee", Guid.NewGuid()); inactiveEmployee["a365_name"] = "Hidden inactive"; inactiveEmployee["a365_employmentstatus"] = new OptionSetValue(749910001); integrated.Put(inactiveEmployee);
        var inactiveDetail = new Entity("a365_leavecashconversion", Guid.NewGuid()); inactiveDetail["a365_name"] = "Hidden inactive"; inactiveDetail["a365_employee"] = inactiveEmployee.ToEntityReference(); inactiveDetail["a365_conversionyear"] = header.ToEntityReference(); inactiveDetail["a365_year"] = 2026; inactiveDetail["a365_conversionstatus"] = new OptionSetValue(749910000); inactiveDetail["a365_availablevl"] = 0m; inactiveDetail["a365_days"] = 0m; inactiveDetail["a365_dailyrateused"] = new Money(100m); inactiveDetail["a365_amount"] = new Money(0m); integrated.Put(inactiveDetail);
        var legacyKey = "LC/" + id.ToString("N") + "/" + inactiveEmployee.Id.ToString("N");
        var legacy = new Entity(LedgerCommand.Table, new Guid(Rules.Hash(legacyKey).Substring(0, 32))); legacy["a365_sourcekey"] = legacyKey; legacy["a365_sourceemployee"] = inactiveEmployee.ToEntityReference(); legacy["a365_sourceentry"] = inactiveDetail.Id.ToString("D"); legacy["a365_paidsnapshot"] = Modified; legacy["a365_amount"] = 0m; legacy["a365_category"] = new OptionSetValue(Categories["Payroll"]); legacy["a365_direction"] = "debit"; integrated.Put(legacy);
        var paidVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        var unlock = new { command = "conversionUnlock", year = 2026, operationId = id.ToString("D"), version = paidVersion };
        integrated.Admin = false; Reject(() => integrated.RunLeave(unlock), "Employee cannot unlock conversion"); integrated.Admin = true;
        Reject(() => integrated.RunLeave(new { command = "conversionUnlock", year = 2026, operationId = id.ToString("D"), version = "stale" }), "Stale unlock denied");
        integrated.RunLeave(unlock);
        Check(integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && integrated.Ledger.Count == 3 && integrated.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 400m, "Unlock reopens only the source and retains all Ledger amounts");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 0m, "Unlock retains converted VL deduction");
        var reopenListing = (Dictionary<string, object>)integrated.Run(new Request { command = "list" });
        Check(((object[])reopenListing["rows"]).Cast<Dictionary<string, object>>().All(row => (bool)row["reopened"]), "Ledger indicates reopened conversion sources");
        integrated.RunLeave(unlock); Check(integrated.Ledger.Count == 3, "Unlock retry cannot touch Ledger rows");
        var editDetail = integrated.Rows.Values.First(row => row.LogicalName == "a365_leavecashconversion" && row.Id != inactiveDetail.Id);
        var reopenedVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        integrated.RunLeave(new { command = "conversionSave", year = 2026, operationId = id.ToString("D"), version = reopenedVersion, changes = new[] { new { id = editDetail.Id.ToString("D"), employeeId = editDetail.GetAttributeValue<EntityReference>("a365_employee").Id.ToString("D"), availableVL = 2m, days = 1m } } });
        Check(integrated.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 400m, "Editing reopened source retains Ledger until repayment");
        var originalLedger = integrated.Ledger.First(row => row.GetAttributeValue<string>("a365_sourceentry") == editDetail.Id.ToString("D"));
        var editedLedger = Boundary.Copy(originalLedger); editedLedger["a365_amount"] = 999m; editedLedger["a365_reference"] = "Keep receipt"; integrated.Put(editedLedger);
        var deletedLedger = integrated.Ledger.First(row => row.Id != originalLedger.Id && row.Id != legacy.Id); integrated.Rows.Remove(Boundary.Key(LedgerCommand.Table, deletedLedger.Id));
        var repayVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        var repay = new { command = "conversionMarkPaid", year = 2026, operationId = id.ToString("D"), version = repayVersion };
        integrated.FailWrite = 2; integrated.Writes = 0;
        Reject(() => integrated.RunLeave(repay), "Repayment mid-posting fault rolls back payment and resync");
        Check(integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && integrated.Ledger.Count == 2 && integrated.Get(LedgerCommand.Table, originalLedger.Id).GetAttributeValue<decimal>("a365_amount") == 999m, "Failed repayment retains unpaid source and edited/stale Ledger rows");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 0m, "Failed repayment also rolls back its compensating credit movement");
        integrated.FailWrite = 0; integrated.RunLeave(repay);
        Check(integrated.Ledger.Count == 2 && integrated.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 300m && !integrated.Rows.ContainsKey(Boundary.Key(LedgerCommand.Table, legacy.Id)), "Repayment recreates missing active source and removes hidden inactive source");
        Check(integrated.Get(LedgerCommand.Table, originalLedger.Id).GetAttributeValue<decimal>("a365_amount") == 100m && integrated.Get(LedgerCommand.Table, originalLedger.Id).GetAttributeValue<string>("a365_reference") == "Keep receipt", "Repayment updates same row and preserves optional references");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 1m, "Reduced conversion restores only the corrected one-day difference");
        integrated.RunLeave(repay); Reject(() => integrated.RunLeave(unlock), "Old Unlock replay cannot reopen a later payment");
        integrated.RootOnlyLedgerContext = false;
        integrated.Run(new Request { command = "conversionPay", id = id.ToString("D"), operationId = id.ToString("D"), version = "1" });
        Check(integrated.Ledger.Count == 2 && integrated.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 300m, "Old completed payment replay cannot overwrite later corrections");
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 1m, "Payment retries and old replay cannot deduct leave twice");
        integrated.RootOnlyLedgerContext = true;
        var nextPaidVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        integrated.RunLeave(new { command = "conversionUnlock", year = 2026, operationId = id.ToString("D"), version = nextPaidVersion });
        var nextEditVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        integrated.RunLeave(new { command = "conversionSave", year = 2026, operationId = id.ToString("D"), version = nextEditVersion, changes = new[] { new { id = editDetail.Id.ToString("D"), employeeId = editDetail.GetAttributeValue<EntityReference>("a365_employee").Id.ToString("D"), availableVL = 2m, days = 2m } } });
        var nextPayVersion = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString();
        integrated.RunLeave(new { command = "conversionMarkPaid", year = 2026, operationId = id.ToString("D"), version = nextPayVersion });
        Check(integrated.Rows.Values.Where(row => row.LogicalName == "a365_leavecredittransaction").Sum(row => row.GetAttributeValue<decimal>("a365_days")) == 0m, "Increased corrected conversion deducts only the additional one day");
        Check(integrated.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 400m, "Credit and cash corrections use the same accepted converted days");
        var slCredit = new Entity("a365_leavecredittransaction", Guid.NewGuid()); slCredit["a365_employee"] = editDetail.GetAttributeValue<EntityReference>("a365_employee"); slCredit["a365_year"] = 2026; slCredit["a365_creditpool"] = new OptionSetValue(749910001); slCredit["a365_days"] = 3m; integrated.Put(slCredit);
        var nextYearCredit = Boundary.Copy(slCredit); nextYearCredit.Id = Guid.NewGuid(); nextYearCredit["a365_year"] = 2027; nextYearCredit["a365_creditpool"] = new OptionSetValue(749910000); nextYearCredit["a365_days"] = 9m; integrated.Put(nextYearCredit);
        int movementCount = integrated.Rows.Values.Count(row => row.LogicalName == "a365_leavecredittransaction");
        integrated.RunLeave(new { command = "conversionUnlock", year = 2026, operationId = id.ToString("D"), version = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString() });
        integrated.RunLeave(new { command = "conversionMarkPaid", year = 2026, operationId = id.ToString("D"), version = integrated.Get("a365_leaveconversionyear", id).GetAttributeValue<long>("versionnumber").ToString() });
        Check(integrated.Rows.Values.Count(row => row.LogicalName == "a365_leavecredittransaction") == movementCount, "Unchanged re-payment appends no further deduction");
        Check(integrated.Get("a365_leavecredittransaction", slCredit.Id).GetAttributeValue<decimal>("a365_days") == 3m && integrated.Get("a365_leavecredittransaction", nextYearCredit.Id).GetAttributeValue<decimal>("a365_days") == 9m, "VL conversion leaves SL and another year's credits untouched");
    }
    static void Main()
    {
        ConversionChecks();
        var fresh = Fixture(); fresh.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company));
        // Values are deliberately different from Dev: initialization must inspect
        // actual target metadata rather than infer option numbers from labels.
        fresh.CategoryMetadata = Rules.Labels.Select((label, index) => new { label, index }).ToDictionary(item => item.label, item => 800000000 + item.index);
        var initialRows = fresh.Rows.Count;
        var freshList = (Dictionary<string, object>)fresh.Run(new Request { command = "list" });
        Check((decimal)Convert.ToDecimal(freshList["balance"]) == 0m && fresh.Rows.Count == initialRows, "Fresh Ledger loads without seeding records during reads");
        fresh.Run(new Request { command = "historyPreview" }); fresh.Run(new Request { command = "historyJobs" });
        Check(!fresh.Rows.ContainsKey(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)), "Preview/progress stay read-only before initialization");
        var firstSave = Manual("10"); firstSave.category = fresh.CategoryMetadata["Utilities"].ToString(); fresh.Run(firstSave);
        Check(fresh.Ledger.Count == 1 && fresh.Ledger[0].GetAttributeValue<OptionSetValue>("a365_category").Value == fresh.CategoryMetadata["Utilities"], "First save uses actual target choices");
        var initialized = fresh.Get(LedgerCommand.Coordination, LedgerCommand.Company);
        Check(initialized.GetAttributeValue<string>("a365_revision") != "uninitialized", "First save persists financial revision");
        var metadataReads = fresh.MetadataReads; fresh.Run(firstSave);
        Check(fresh.Ledger.Count == 1 && fresh.MetadataReads == metadataReads && fresh.Get(LedgerCommand.Coordination, LedgerCommand.Company).GetAttributeValue<string>("a365_revision") == initialized.GetAttributeValue<string>("a365_revision"), "Retry is idempotent and reuses existing configuration and revision");
        Reject(() => fresh.Run(new Request { command = "list", revision = (string)freshList["revision"] }), "Export detects first save after uninitialized read");
        var missingAudit = Fixture(); missingAudit.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); missingAudit.AuditEnabled = false;
        Reject(() => missingAudit.Run(Manual("1")), "Fresh initialization cannot bypass audit");
        Check(missingAudit.Ledger.Count == 0 && !missingAudit.Rows.ContainsKey(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)), "Failed save rolls back initialization too");
        var freshDenied = Fixture(); freshDenied.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); freshDenied.Admin = false;
        Reject(() => freshDenied.Run(new Request { command = "list" }), "Fresh initialization requires Payroll Admin");
        Check(freshDenied.MetadataReads == 0, "Unauthorized requests do not initialize or inspect configuration");
        var invalidMetadata = Fixture(); invalidMetadata.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); invalidMetadata.CategoryMetadata.Remove("Payroll");
        Reject(() => invalidMetadata.Run(Manual("1")), "Incomplete target choice metadata is rejected");
        Check(!invalidMetadata.Rows.ContainsKey(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)), "Invalid metadata cannot seed configuration");
        var extraCategory = Fixture(); extraCategory.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); extraCategory.CategoryMetadata.Add("Unexpected", 42);
        Reject(() => extraCategory.Run(new Request { command = "list" }), "Unexpected target category is rejected");
        var duplicateValue = Fixture(); duplicateValue.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); duplicateValue.CategoryMetadata["Payroll"] = duplicateValue.CategoryMetadata["Utilities"];
        Reject(() => duplicateValue.Run(new Request { command = "list" }), "Duplicate target category values are rejected");
        var firstWriteFailure = Fixture(); firstWriteFailure.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)); firstWriteFailure.FailWrite = 1;
        Reject(() => firstWriteFailure.Run(Manual("1")), "First financial write failure");
        Check(!firstWriteFailure.Rows.ContainsKey(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company)) && firstWriteFailure.Ledger.Count == 0, "Financial failure rolls back automatic initialization");
        var racing = Fixture(); racing.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company));
        racing.CategoryMetadata = new Dictionary<string, int>(fresh.CategoryMetadata);
        racing.BeforeUpsert = () => { var winner = new Entity(LedgerCommand.Coordination, LedgerCommand.Company); winner["a365_revision"] = "other-writer"; winner["a365_categories"] = new JavaScriptSerializer().Serialize(Categories); racing.Put(winner); };
        racing.Run(Manual("1"));
        Check(racing.Get(LedgerCommand.Coordination, LedgerCommand.Company).GetAttributeValue<string>("a365_categories") == new JavaScriptSerializer().Serialize(Categories), "Concurrent initialization preserves winner's configuration");
        var overlappingRead = Fixture(); overlappingRead.Rows.Remove(Boundary.Key(LedgerCommand.Coordination, LedgerCommand.Company));
        overlappingRead.BeforeAggregate = () => { var winner = new Entity(LedgerCommand.Coordination, LedgerCommand.Company); winner["a365_revision"] = "committed-write"; overlappingRead.Put(winner); };
        Reject(() => overlappingRead.Run(new Request { command = "list" }), "First-use read rejects concurrent committed initialization");
        Check(Rules.BusinessDate(new DateTime(2026, 11, 2, 16, 1, 0, DateTimeKind.Utc)) == "2026-11-03", "Manila UTC date boundary");
        Check(Rules.Amount("0.10", false) + Rules.Amount("0.20", false) == 0.30m, "Decimal money");
        var canonical = new JavaScriptSerializer();
        Check(Rules.Fingerprint(canonical.Deserialize<Request>("{\"command\":\"save\",\"amount\":\"1\",\"reference\":\"a|b\"}")) == Rules.Fingerprint(canonical.Deserialize<Request>("{\"reference\":\"a|b\",\"amount\":\"1\",\"command\":\"save\"}")), "Fingerprint ignores JSON property order across workers");
        Check(Rules.Fingerprint(new Request { command = "save", receipt = "a|b", reference = "c" }) != Rules.Fingerprint(new Request { command = "save", receipt = "a", reference = "b|c" }), "Fingerprint distinguishes separators between fields");
        Check(Rules.Fingerprint(new Request { command = "save", receipt = null }) != Rules.Fingerprint(new Request { command = "save", receipt = "" }), "Fingerprint distinguishes null and empty fields");
        foreach (var bad in new[] { "0", "-1", "1.001", "NaN", "1e3" }) Reject(() => Rules.Amount(bad, false), "Manual amount");
        var service = Fixture(); var request = Payment(Guid.NewGuid()); service.Run(request);
        Check(service.Ledger.Count == 4, "One row per existing employee including zero and negative");
        Check(service.Ledger.Sum(row => row.GetAttributeValue<decimal>("a365_amount")) == 44900m, "Saved signed net pays");
        Check(service.Ledger.All(row => row.GetAttributeValue<string>("a365_direction") == "debit" && row.GetAttributeValue<OptionSetValue>("a365_category").Value == Categories["Payroll"]), "Payroll category and debit");
        var paid = service.Get("a365_payrollperiod", Period);
        Check(paid.GetAttributeValue<DateTime>("a365_paidon") == paid.GetAttributeValue<DateTime>("a365_lockedon"), "Same payment and locking timestamp");
        Check(paid.GetAttributeValue<EntityReference>("a365_paidby").Id == service.Actor && paid.GetAttributeValue<OptionSetValue>("a365_payrollstatus").Value == Rules.Locked, "Actor and locked status");
        var changed = service.Ledger[0]; changed["a365_amount"] = 12m; changed["a365_reference"] = "Keep admin reference"; service.Put(changed);
        service.Run(request); Check(service.Get(LedgerCommand.Table, changed.Id).GetAttributeValue<decimal>("a365_amount") == 12m, "Replay never overwrites manual edits");
        var collision = Payment(Rules.Id(request.operationId)); collision.version = "2026-11-03T02:00:00Z"; Reject(() => service.Run(collision), "Operation identity binding");
        for (int failure = 1; failure <= 4; failure++) {
            var failing = Fixture(); failing.FailWrite = failure;
            Reject(() => failing.Run(Payment(Guid.NewGuid())), "Injected write failure");
            Check(failing.Ledger.Count == 0 && !failing.Get("a365_payrollperiod", Period).Contains("a365_paidon"), "Simulated transaction rollback");
        }
        var paymentFailure = Fixture(); paymentFailure.FailPayment = true; Reject(() => paymentFailure.Run(Payment(Guid.NewGuid())), "Payment failure"); Check(paymentFailure.Ledger.Count == 0, "No partial ledger after payment failure");
        var denied = Fixture(); denied.Admin = false; Reject(() => denied.Run(Manual("1")), "Server role denial"); Check(denied.Ledger.Count == 0, "No unauthorized write");
        var noTransaction = Fixture(); noTransaction.Transaction = false; Reject(() => noTransaction.Run(Manual("1")), "Missing server transaction");
        var noAudit = Fixture(); noAudit.AuditEnabled = false; Reject(() => noAudit.Run(Manual("1")), "Financial writes require active native auditing"); Check(noAudit.Ledger.Count == 0, "No unaudited financial write");
        foreach (var amount in new[] { "0", "-1", "1.001" }) { var invalid = Fixture(); Reject(() => invalid.Run(Manual(amount)), "Manual command amount validation"); }
        var manual = Fixture(); var save = Manual("100.01"); manual.Run(save); Check(manual.Ledger.Single().GetAttributeValue<string>("a365_receipt") == "0001", "Receipt zeros retained");
        var raw = manual.Ledger.Single(); raw.RowVersion = null; raw["versionnumber"] = 7L;
        var versionedEdit = Manual("101"); versionedEdit.id = raw.Id.ToString(); versionedEdit.version = "7"; manual.Run(versionedEdit);
        Check(manual.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 101m, "SDK versionnumber fallback allows a verified edit");
        var invalidCategory = Manual("1"); invalidCategory.category = "123"; Reject(() => manual.Run(invalidCategory), "Invalid category");
        var capital = Manual("10000"); capital.category = Categories["Capital Deposits"].ToString(); Reject(() => manual.Run(capital), "Capital direction"); capital.direction = "credit"; manual.Run(capital);
        var duplicate = Fixture(); var entries = duplicate.Rows.Values.Where(row => row.LogicalName == "a365_payrollentry").ToArray(); entries[1]["a365_employee"] = entries[0]["a365_employee"]; Reject(() => duplicate.Run(Payment(Guid.NewGuid())), "Duplicate employees");
        // Reopen preserves amounts until re-payment, then updates/recreates and
        // removes only the source whose payroll entry was deleted.
        var oldRows = service.Ledger.ToArray(); var reopened = service.Get("a365_payrollperiod", Period); reopened["a365_payrollstatus"] = new OptionSetValue(Rules.Ready); reopened["modifiedon"] = Modified; service.Put(reopened);
        service.Rows.Remove(Boundary.Key(LedgerCommand.Table, oldRows[1].Id));
        var removedEmployee = oldRows[2].GetAttributeValue<EntityReference>("a365_sourceemployee").Id;
        var removedEntry = service.Rows.Values.Single(row => row.LogicalName == "a365_payrollentry" && row.GetAttributeValue<EntityReference>("a365_employee").Id == removedEmployee); service.Rows.Remove(Boundary.Key(removedEntry.LogicalName, removedEntry.Id));
        var unrelated = Manual("5"); service.Run(unrelated); service.Run(Payment(Guid.NewGuid()));
        Check(service.Ledger.Count == 4, "Resync recreates one, removes deleted source, keeps manual");
        Check(service.Ledger.All(row => row.GetAttributeValue<EntityReference>("a365_sourceemployee") == null || row.GetAttributeValue<EntityReference>("a365_sourceemployee").Id != removedEmployee), "Deleted source row removed");
        Check(service.Get(LedgerCommand.Table, changed.Id).GetAttributeValue<string>("a365_reference") == "Keep admin reference", "Optional admin reference survives resync");
        // Historical posting uses the exact same server synchronization, skipping
        // an edited existing row and restoring only missing rows.
        var history = Fixture(); var historicalPeriod = history.Get("a365_payrollperiod", Period); historicalPeriod["a365_payrollstatus"] = new OptionSetValue(Rules.Locked); historicalPeriod["a365_paidon"] = new DateTime(2025, 4, 2, 16, 0, 0, DateTimeKind.Utc); history.Put(historicalPeriod);
        var work = new Entity(LedgerCommand.Job, Guid.NewGuid()); var attempt = Guid.NewGuid().ToString(); work["a365_name"] = "Historical"; work["a365_period"] = historicalPeriod.ToEntityReference(); work["a365_status"] = "queued"; work["a365_attempt"] = attempt; history.Put(work);
        var historyRequest = new Request { command = "historyStep", id = work.Id.ToString(), operationId = attempt, version = attempt }; history.Run(historyRequest);
        Check(history.Ledger.Count == 4 && history.Ledger.All(row => Rules.Iso(row.GetAttributeValue<DateTime>("a365_date")) == "2025-04-03"), "History preserves stored actual paid date");
        var edited = history.Ledger.First(); edited["a365_amount"] = 1m; history.Put(edited); history.Run(historyRequest); Check(history.Get(LedgerCommand.Table, edited.Id).GetAttributeValue<decimal>("a365_amount") == 1m, "History replay preserves edit");
        Check(history.Get("a365_payrollperiod", Period).RowVersion == historicalPeriod.RowVersion, "History never updates source payroll");
        var unlinked = Manual("5"); unlinked.category = Categories["Payroll"].ToString(); history.Run(unlinked);
        var nextWork = Boundary.Copy(work); nextWork.Id = Guid.NewGuid(); nextWork["a365_attempt"] = Guid.NewGuid().ToString(); history.Put(nextWork);
        Reject(() => history.Run(new Request { command = "historyStep", id = nextWork.Id.ToString(), operationId = nextWork.GetAttributeValue<string>("a365_attempt"), version = nextWork.GetAttributeValue<string>("a365_attempt") }), "Unreviewed manual payroll blocks history");
        // Real guard implementations, exercised separately from command transport.
        var guards = Fixture(); var target = new Entity(LedgerCommand.Table, Guid.NewGuid());
        Reject(() => guards.Guard(new ProtectLedgerWrites(), "Create", target, false), "Native ledger create is denied");
        guards.Guard(new ProtectLedgerWrites(), "Create", target, true); assertions++;
        var paymentTarget = new Entity("a365_payrollperiod", Period); paymentTarget["a365_payrollstatus"] = new OptionSetValue(Rules.Locked);
        Reject(() => guards.Guard(new ProtectPayrollPayment(), "Update", paymentTarget, false), "Native payment is denied");
        guards.Guard(new ProtectPayrollPayment(), "Update", paymentTarget, true); assertions++;
        paymentTarget["a365_payrollstatus"] = new OptionSetValue(Rules.Ready); guards.Guard(new ProtectPayrollPayment(), "Update", paymentTarget, false); assertions++;
        paymentTarget["a365_payrollstatus"] = new OptionSetValue(749910001); paymentTarget["a365_lockedon"] = null; guards.Guard(new ProtectPayrollPayment(), "Update", paymentTarget, false); assertions++;
        var createEntry = new Entity("a365_payrollentry", Guid.NewGuid()); createEntry["a365_payrollperiod"] = new EntityReference("a365_payrollperiod", Period);
        Reject(() => guards.Guard(new ProtectPayrollEntries(), "Create", createEntry, false), "Cannot add entries to Ready payroll");
        var editablePeriod = guards.Get("a365_payrollperiod", Period); editablePeriod["a365_payrollstatus"] = new OptionSetValue(749910001); guards.Put(editablePeriod);
        guards.Guard(new ProtectPayrollEntries(), "Create", createEntry, false); assertions++;
        editablePeriod["a365_payrollstatus"] = new OptionSetValue(Rules.Locked); guards.Put(editablePeriod);
        var sourceEntry = guards.Rows.Values.First(row => row.LogicalName == "a365_payrollentry");
        Reject(() => guards.Guard(new ProtectPayrollEntries(), "Delete", sourceEntry.ToEntityReference(), false), "Cannot delete locked source entries");
        var otherPeriod = Boundary.Copy(editablePeriod); otherPeriod.Id = Guid.NewGuid(); otherPeriod["a365_payrollstatus"] = new OptionSetValue(749910001); guards.Put(otherPeriod);
        var move = new Entity("a365_payrollentry", sourceEntry.Id); move["a365_payrollperiod"] = otherPeriod.ToEntityReference();
        Reject(() => guards.Guard(new ProtectPayrollEntries(), "Update", move, false), "Cannot move a source out of locked payroll");
        editablePeriod["a365_payrollstatus"] = new OptionSetValue(749910001); editablePeriod["statecode"] = new OptionSetValue(1); guards.Put(editablePeriod);
        Reject(() => guards.Guard(new ProtectPayrollEntries(), "Delete", sourceEntry.ToEntityReference(), false), "Archived entries cannot be deleted directly");
        guards.Guard(new ProtectPayrollEntries(), "Delete", sourceEntry.ToEntityReference(), false, "a365_DeletePayrollPeriod"); assertions++;
        // A reviewed manual match preserves amount/date and becomes a skipped
        // existing source, even when it differs from today's saved payroll.
        var matching = Fixture(); var matchedEntry = matching.Rows.Values.First(row => row.LogicalName == "a365_payrollentry");
        var manualMatch = Manual("123.45"); manualMatch.category = Categories["Payroll"].ToString(); manualMatch.date = "2025-04-01"; matching.Run(manualMatch);
        var matchRow = matching.Ledger.Single(); matching.Run(new Request { command = "link", id = matchRow.Id.ToString(), entryId = matchedEntry.Id.ToString(), version = matchRow.RowVersion, operationId = Guid.NewGuid().ToString() });
        var linkedMatch = matching.Get(LedgerCommand.Table, matchRow.Id);
        Check(linkedMatch.GetAttributeValue<decimal>("a365_amount") == 123.45m && Rules.Iso(linkedMatch.GetAttributeValue<DateTime>("a365_date")) == "2025-04-01", "Link preserves manual financial values");
        var oldPeriod = matching.Get("a365_payrollperiod", Period); oldPeriod["a365_payrollstatus"] = new OptionSetValue(Rules.Paid); oldPeriod["a365_paidon"] = Modified; matching.Put(oldPeriod);
        var matchJob = new Entity(LedgerCommand.Job, Guid.NewGuid()); var matchAttempt = Guid.NewGuid().ToString(); matchJob["a365_name"] = "Match test"; matchJob["a365_period"] = oldPeriod.ToEntityReference(); matchJob["a365_status"] = "queued"; matchJob["a365_attempt"] = matchAttempt; matching.Put(matchJob);
        matching.Run(new Request { command = "historyStep", id = matchJob.Id.ToString(), version = matchAttempt, operationId = matchAttempt });
        Check(matching.Get(LedgerCommand.Table, matchRow.Id).GetAttributeValue<decimal>("a365_amount") == 123.45m && matching.Get(LedgerCommand.Job, matchJob.Id).GetAttributeValue<int>("a365_skippedcount") == 1, "History skips the confirmed manual match");
        var totals = Fixture(); var deposit = Manual("10000"); deposit.category = Categories["Capital Deposits"].ToString(); deposit.direction = "credit"; totals.Run(deposit);
        var clientPayment = Manual("2000"); clientPayment.category = Categories["Client Payments"].ToString(); clientPayment.direction = "credit"; totals.Run(clientPayment);
        var payrollDebit = Manual("3000"); payrollDebit.category = Categories["Payroll"].ToString(); totals.Run(payrollDebit);
        var beforeRead = totals.Get(LedgerCommand.Coordination, LedgerCommand.Company).RowVersion;
        var filtered = (Dictionary<string, object>)totals.Run(new Request { command = "list", category = Categories["Payroll"].ToString() });
        Check(Convert.ToDecimal(filtered["balance"]) == 9000m, "Company balance includes deposits once");
        var filteredTotals = (Dictionary<string, object>)filtered["totals"];
        Check(Convert.ToDecimal(filteredTotals["debit"]) == 3000m && Convert.ToDecimal(filteredTotals["credit"]) == 0m && Convert.ToDecimal(filteredTotals["net"]) == -3000m, "Filtered totals independent of company balance");
        Check(beforeRead == totals.Get(LedgerCommand.Coordination, LedgerCommand.Company).RowVersion, "List/export reads make no coordination or business writes");
        Reject(() => totals.Run(new Request { command = "list", revision = "stale-export" }), "Concurrent revision rejects export");
        var paging = Fixture();
        for (int index = 0; index < 23; index++) paging.Run(Manual("1"));
        var seen = new HashSet<string>(); string cursor = null;
        foreach (var expected in new[] { 10, 10, 3 }) {
            var result = (Dictionary<string, object>)paging.Run(new Request { command = "list", cursor = cursor });
            var pageRows = (object[])result["rows"];
            Check(pageRows.Length == expected, "Ledger pages contain ten rows and a partial final page");
            foreach (Dictionary<string, object> row in pageRows) Check(seen.Add((string)row["id"]), "Paging never repeats a ledger row");
            var pageTotals = (Dictionary<string, object>)result["totals"];
            Check(Convert.ToInt32(pageTotals["count"]) == 23 && Convert.ToDecimal(pageTotals["debit"]) == 23m && Convert.ToDecimal(result["balance"]) == -23m, "Totals and balance cover every row on every page");
            cursor = (string)result["next"];
        }
        Check(cursor == null && seen.Count == 23, "Paging terminates after returning every ledger row");
        ComplianceTests();
        Console.WriteLine("Passed " + assertions + " Ledger/compliance server contract assertions. Transaction rollback is simulated; live Dataverse checks remain required.");
    }
    static Request ComplianceSave(string amount) { return new Request { command = "complianceSave", operationId = Guid.NewGuid().ToString("D"), year = "2026", month = "2", agency = "749910000", paymentType = "123", dueDate = "2026-02-20", amount = amount }; }
    static Request ComplianceAction(Boundary service, Guid id, string command) { return new Request { command = command, id = id.ToString("D"), version = service.Get(LedgerCommand.Compliance, id).RowVersion, operationId = Guid.NewGuid().ToString("D"), date = "2026-03-01" }; }
    static void ComplianceTests()
    {
        ComplianceMonthAndDeleteTests();
        ComplianceWholeMonthDeleteTests();
        ComplianceUploadTests();
        ComplianceSingleAttachmentTests();
        ComplianceReplacementTests();
        var service = Fixture(); var save = ComplianceSave(null); service.Run(save); var id = Rules.Id(save.operationId);
        Check(service.Get(LedgerCommand.Compliance, id)["a365_amountdue"] == null && service.Ledger.Count == 0, "Blank pending amount stays null and creates no ledger");
        Reject(() => service.Run(ComplianceAction(service, id, "compliancePay")), "Blank amount cannot be Paid");
        var edit = ComplianceSave("7600"); edit.id = id.ToString("D"); edit.version = service.Get(LedgerCommand.Compliance, id).RowVersion; service.Run(edit);
        var pay = ComplianceAction(service, id, "compliancePay"); service.Run(pay);
        var ledger = service.Ledger.Single();
        Check(ledger.GetAttributeValue<decimal>("a365_amount") == 7600m && ledger.GetAttributeValue<OptionSetValue>("a365_category").Value == Categories["Taxes"] && ledger.GetAttributeValue<DateTime>("a365_date") == new DateTime(2026, 3, 1), "BIR payment posts Taxes Debit on payment date");
        var originalLedgerId = ledger.Id; ledger["a365_amount"] = 1m; service.Put(ledger); service.Run(pay);
        Check(service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 1m, "Compliance receipt replay preserves later manual Ledger edit");
        service.Run(ComplianceAction(service, id, "complianceUnlock"));
        Check(service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 1m, "Compliance unlock leaves Ledger unchanged");
        edit = ComplianceSave("8000"); edit.id = id.ToString("D"); edit.version = service.Get(LedgerCommand.Compliance, id).RowVersion; service.Run(edit);
        Check(service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 1m, "Pending compliance edit does not resync Ledger");
        service.Run(ComplianceAction(service, id, "compliancePay"));
        Check(service.Ledger.Single().Id == originalLedgerId && service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 8000m, "Re-payment updates same compliance Ledger row");
        var sourceEvidence = new List<Entity>();
        for (var index = 0; index < 4; index++) {
            var entry = new Entity(LedgerCommand.Evidence, Guid.NewGuid()); entry["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, id); entry["a365_name"] = "Source evidence " + index; entry["statecode"] = new OptionSetValue(0); entry["a365_evidencecategory"] = new OptionSetValue(index == 0 ? 749910000 : index == 3 ? 749910002 : 749910001); entry["a365_referencetype"] = new OptionSetValue(index == 0 || index == 3 ? 749910000 : 749910001); if (index == 1 || index == 2) entry["a365_url"] = "https://example.com/email/" + index; service.Put(entry); sourceEvidence.Add(entry);
            if (index == 0 || index == 3) { var attachment = new Entity("annotation", Guid.NewGuid()); attachment["objectid"] = entry.ToEntityReference(); attachment["isdocument"] = true; attachment["filename"] = "original.pdf"; attachment["documentbody"] = "YQ=="; service.Put(attachment); }
        }
        var preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceCopyPreview", sourceYear = "2026", sourceMonth = "2" });
        var copy = new Request { command = "complianceCopy", operationId = Guid.NewGuid().ToString("D"), year = "2026", month = "3", sourceYear = "2026", sourceMonth = "2", revision = (string)preview["revision"] }; service.Run(copy); service.Run(copy);
        var copied = service.Rows.Values.Single(row => row.LogicalName == LedgerCommand.Compliance && row.Id != id);
        Check(copied.GetAttributeValue<OptionSetValue>("a365_compliancestatus").Value == LedgerCommand.CompliancePending && !copied.Contains("a365_paidon") && copied.GetAttributeValue<DateTime>("a365_duedate") == new DateTime(2026, 2, 20), "Copy retry creates one pending item preserving date and clearing payment");
        var copiedEvidence = service.Rows.Values.Where(row => row.LogicalName == LedgerCommand.Evidence && row.GetAttributeValue<EntityReference>("a365_complianceitem").Id == copied.Id).ToList();
        Check(copiedEvidence.Count == 4 && copiedEvidence.All(row => sourceEvidence.All(source => source.Id != row.Id)), "Copy creates four independent evidence identities");
        Check(copiedEvidence.Count(row => row.Contains("a365_fileevidence")) == 2 && service.Rows.Values.Count(row => row.LogicalName == "annotation") == 2, "Copy reuses immutable original binaries without duplicating files");
        copied["a365_amountdue"] = 9100m; service.Put(copied); service.Run(copy);
        Check(service.Get(LedgerCommand.Compliance, copied.Id).GetAttributeValue<decimal>("a365_amountdue") == 9100m && service.Rows.Values.Count(row => row.LogicalName == LedgerCommand.Evidence) == 8, "Copy receipt replay preserves target edits and never duplicates evidence");
        Check(service.Get(LedgerCommand.Compliance, id).GetAttributeValue<decimal>("a365_amountdue") == 8000m && sourceEvidence.All(row => service.Rows.ContainsKey(Boundary.Key(LedgerCommand.Evidence, row.Id))), "Copy does not alter source values or evidence");
        Check(service.Ledger.Count == 1, "Copy posts no expense");
        service.Run(ComplianceAction(service, id, "complianceUnlock")); service.Rows.Remove(Boundary.Key(LedgerCommand.Table, originalLedgerId)); service.Run(ComplianceAction(service, id, "compliancePay"));
        Check(service.Ledger.Count == 1 && service.Ledger.Single().Id == originalLedgerId && service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 8000m, "Re-payment recreates a deleted linked compliance Ledger row exactly once");
        foreach (var amount in new[] { "0", "-100" }) { var signed = Fixture(); var source = ComplianceSave(amount); source.agency = "749910001"; signed.Run(source); signed.Run(ComplianceAction(signed, Rules.Id(source.operationId), "compliancePay")); Check(signed.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == decimal.Parse(amount) && signed.Ledger.Single().GetAttributeValue<OptionSetValue>("a365_category").Value == Categories["Government Contributions"], "Signed/zero contribution amount preserved"); }
        for (var write = 1; write <= 6; write++) { var failed = Fixture(); var source = ComplianceSave("7600"); failed.Run(source); failed.Writes = 0; failed.FailAllWrites = true; failed.FailWrite = write; Reject(() => failed.Run(ComplianceAction(failed, Rules.Id(source.operationId), "compliancePay")), "Injected compliance payment failure"); Check(failed.Ledger.Count == 0 && failed.Get(LedgerCommand.Compliance, Rules.Id(source.operationId)).GetAttributeValue<OptionSetValue>("a365_compliancestatus").Value == LedgerCommand.CompliancePending, "Payment failure rolls back status and Ledger"); }
        var stale = ComplianceAction(service, id, "complianceUnlock"); stale.version = "stale"; Reject(() => service.Run(stale), "Stale compliance edits fail");
        var changedItem = new Entity(LedgerCommand.Compliance, id); changedItem["a365_amountdue"] = 5m;
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Update", changedItem, false), "Native Paid item writes blocked");
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Delete", new EntityReference(LedgerCommand.Compliance, id), false), "Native compliance deletion blocked");
        var forged = new Entity(LedgerCommand.Compliance); forged["a365_compliancestatus"] = new OptionSetValue(LedgerCommand.CompliancePaid); Reject(() => service.Guard(new ProtectComplianceWrites(), "Create", forged, false), "Native paid creation cannot bypass Ledger");
        var reference = new Entity(LedgerCommand.Evidence, Guid.NewGuid()); reference["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, id); reference["a365_name"] = "Source PDF"; reference["a365_evidencecategory"] = new OptionSetValue(749910000); reference["a365_referencetype"] = new OptionSetValue(749910000); reference["statecode"] = new OptionSetValue(0); service.Put(reference);
        var note = new Entity("annotation", Guid.NewGuid()); note["objectid"] = reference.ToEntityReference(); note["filename"] = "source.pdf"; note["mimetype"] = "application/pdf"; note["isdocument"] = true; note["documentbody"] = "YQ==";
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Create", note, false), "Paid evidence attachment upload is blocked");
        service.Put(note); var changedNote = new Entity("annotation", note.Id); changedNote["documentbody"] = "Yg==";
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Update", changedNote, false), "Saved binary cannot be replaced through native Notes Update");
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Delete", note.ToEntityReference(), false), "Shared evidence binary cannot be deleted through native Notes Delete");
        service.Admin = false; Reject(() => service.Run(new Request { command = "complianceList", year = "2026", month = "2" }), "Employee cannot query compliance command");
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Create", reference, false), "Employee cannot create native evidence");
    }
    static Boundary ReplacementFixture(out Guid parent, out Guid root, out Guid previous)
    {
        var service = Fixture(); var source = ComplianceSave("0"); service.Run(source); var target = ComplianceSave("0"); service.Run(target); parent = Rules.Id(target.operationId); root = Guid.NewGuid(); previous = Guid.NewGuid();
        var original = new Entity(LedgerCommand.Evidence, root); original["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, Rules.Id(source.operationId)); original["a365_name"] = "Original file"; original["a365_evidencecategory"] = new OptionSetValue(749910000); original["a365_referencetype"] = new OptionSetValue(749910000); original["statecode"] = new OptionSetValue(0); service.Put(original);
        var note = new Entity("annotation", root); note["objectid"] = original.ToEntityReference(); note["filename"] = "original.pdf"; note["mimetype"] = "application/pdf"; note["documentbody"] = "YQ=="; note["isdocument"] = true; service.Put(note);
        var copied = Boundary.Copy(original); copied.Id = previous; copied["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, parent); copied["a365_fileevidence"] = original.ToEntityReference(); service.Put(copied);
        return service;
    }
    static Request ReplacementRequest(Boundary service, Guid parent, Guid previous)
    {
        var request = ComplianceAction(service, parent, "complianceEvidenceReplace"); request.evidenceCategory = "749910000"; request.revision = previous.ToString("D") + ":" + service.Get(LedgerCommand.Evidence, previous).RowVersion; request.fileName = "replacement.xlsx"; request.fileType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"; request.fileBody = "Yg=="; return request;
    }
    static void ComplianceReplacementTests()
    {
        Guid parent, root, previous; var service = ReplacementFixture(out parent, out root, out previous); var replace = ReplacementRequest(service, parent, previous);
        replace.fileName = "blocked.exe"; Reject(() => service.Run(replace), "Replacement enforces blocked extensions"); replace.fileName = "replacement.xlsx";
        replace.fileBody = "invalid!"; Reject(() => service.Run(replace), "Replacement rejects invalid bytes without removing the original"); replace.fileBody = "Yg==";
        service.MaxUploadFileSize = 2; Reject(() => service.Run(replace), "Replacement enforces encoded upload limits"); service.MaxUploadFileSize = 5242880;
        var version = replace.version; replace.version = "stale"; Reject(() => service.Run(replace), "Replacement rejects a stale parent version"); replace.version = version;
        var revision = replace.revision; replace.revision = "changed"; Reject(() => service.Run(replace), "Replacement rejects changed evidence"); replace.revision = revision;
        Check(service.Get(LedgerCommand.Evidence, previous).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && service.Get("annotation", root).GetAttributeValue<string>("documentbody") == "YQ==", "Failed replacements preserve the active original and its bytes");
        service.FailAllWrites = true; service.Writes = 0; service.Run(replace); var writes = service.Writes; service.FailAllWrites = false;
        var replacementId = Rules.Id(replace.operationId);
        Check(service.Get(LedgerCommand.Evidence, previous).GetAttributeValue<OptionSetValue>("statecode").Value == 1 && service.Get("annotation", replacementId).GetAttributeValue<string>("documentbody") == "Yg==", "Replacement atomically saves a new file and deactivates the old reference");
        Check(service.Get(LedgerCommand.Evidence, root).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && service.Get("annotation", root).GetAttributeValue<string>("documentbody") == "YQ==", "Replacing copied evidence never changes its source reference or binary");
        service.Run(replace); Check(service.Rows.Values.Count(row => row.LogicalName == "annotation") == 2, "Replacement receipt replay creates no duplicate files");
        replace.fileBody = "Yw=="; Reject(() => service.Run(replace), "Replacement receipt cannot be replayed with changed bytes"); replace.fileBody = "Yg==";
        var next = ReplacementRequest(service, parent, replacementId); next.fileBody = "Yw=="; service.Run(next); service.Run(replace);
        Check(service.Get(LedgerCommand.Evidence, Rules.Id(next.operationId)).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && service.Get(LedgerCommand.Evidence, replacementId).GetAttributeValue<OptionSetValue>("statecode").Value == 1, "Replaying an older replacement never restores it over a later file");
        for (var failure = 1; failure <= writes; failure++) {
            Guid failedParent, failedRoot, failedPrevious; var failed = ReplacementFixture(out failedParent, out failedRoot, out failedPrevious); var request = ReplacementRequest(failed, failedParent, failedPrevious); failed.FailAllWrites = true; failed.Writes = 0; failed.FailWrite = failure;
            Reject(() => failed.Run(request), "Replacement rollback at write " + failure);
            Check(failed.Get(LedgerCommand.Evidence, failedPrevious).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && !failed.Rows.ContainsKey(Boundary.Key(LedgerCommand.Evidence, Rules.Id(request.operationId))) && failed.Get("annotation", failedRoot).GetAttributeValue<string>("documentbody") == "YQ==", "Replacement failure rolls back new evidence and retains the prior attachment");
        }
        service.Run(ComplianceAction(service, parent, "compliancePay")); Reject(() => service.Run(ReplacementRequest(service, parent, Rules.Id(next.operationId))), "Paid items cannot replace evidence");
        service.Admin = false; Reject(() => service.Run(replace), "Employees cannot invoke or replay replacement commands");
        Guid legacyParent, legacyRoot, legacyPrevious; var legacy = ReplacementFixture(out legacyParent, out legacyRoot, out legacyPrevious); var legacyRequest = ReplacementRequest(legacy, legacyParent, legacyPrevious);
        var link = new Entity(LedgerCommand.Evidence, Guid.NewGuid()); link["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, legacyParent); link["a365_name"] = "Legacy link"; link["a365_evidencecategory"] = new OptionSetValue(749910000); link["a365_referencetype"] = new OptionSetValue(749910001); link["a365_url"] = "https://example.com/evidence"; link["statecode"] = new OptionSetValue(0); legacy.Put(link);
        Reject(() => legacy.Run(legacyRequest), "A newly added reference invalidates the reviewed replacement snapshot");
        var other = Boundary.Copy(link); other.Id = Guid.NewGuid(); other["a365_evidencecategory"] = new OptionSetValue(749910002); legacy.Put(other);
        legacyRequest.revision = string.Join("|", new[] { legacyRequest.revision, link.Id.ToString("D") + ":" + legacy.Get(LedgerCommand.Evidence, link.Id).RowVersion }.OrderBy(value => value, StringComparer.Ordinal)); legacy.Run(legacyRequest);
        Check(legacy.Get(LedgerCommand.Evidence, link.Id).GetAttributeValue<OptionSetValue>("statecode").Value == 1 && legacy.Get(LedgerCommand.Evidence, legacyPrevious).GetAttributeValue<OptionSetValue>("statecode").Value == 1, "Reviewed legacy file and URL references are retired together without deleting them");
        Check(legacy.Get(LedgerCommand.Evidence, other.Id).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && legacy.Get("annotation", legacyRoot).GetAttributeValue<string>("documentbody") == "YQ==", "Replacing one field preserves other categories and the original shared file");
    }
    static void ComplianceSingleAttachmentTests()
    {
        var service = Fixture(); var save = ComplianceSave("0"); service.Run(save); var parentId = Rules.Id(save.operationId);
        var url = ComplianceAction(service, parentId, "complianceEvidenceAdd"); url.description = "Email URL"; url.evidenceCategory = "749910001"; url.referenceType = "url"; url.url = "https://example.com/email";
        Reject(() => service.Run(url), "New URL evidence is rejected by the command");
        Guid firstId = Guid.Empty;
        foreach (var category in new[] { "749910000", "749910001", "749910002" }) {
            var add = ComplianceAction(service, parentId, "complianceEvidenceAdd"); add.description = "Attachment"; add.evidenceCategory = category; add.referenceType = "file";
            service.Run(add); service.Run(add);
            if (firstId == Guid.Empty) firstId = Rules.Id(add.operationId);
            var duplicate = ComplianceAction(service, parentId, "complianceEvidenceAdd"); duplicate.description = "Another attachment"; duplicate.evidenceCategory = category; duplicate.referenceType = "file";
            Reject(() => service.Run(duplicate), "A second reference is blocked even before the first upload completes");
        }
        Check(service.Rows.Values.Count(row => row.LogicalName == LedgerCommand.Evidence) == 3, "Three fields accept one reference each and retries do not duplicate them");
        var native = new Entity(LedgerCommand.Evidence, Guid.NewGuid()); native["a365_complianceitem"] = new EntityReference(LedgerCommand.Compliance, parentId); native["a365_name"] = "Native attachment"; native["a365_evidencecategory"] = new OptionSetValue(749910000); native["a365_referencetype"] = new OptionSetValue(749910000);
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Create", native, false), "Native writes cannot bypass the single attachment limit");
        native["a365_referencetype"] = new OptionSetValue(749910001); native["a365_url"] = "https://example.com/email";
        Reject(() => service.Guard(new ProtectComplianceWrites(), "Create", native, false), "Native writes cannot create URL evidence");
        var remove = ComplianceAction(service, parentId, "complianceEvidenceRemove"); remove.itemId = firstId.ToString("D"); service.Run(remove);
        var replacement = ComplianceAction(service, parentId, "complianceEvidenceAdd"); replacement.description = "Replacement"; replacement.evidenceCategory = "749910000"; replacement.referenceType = "file"; service.Run(replacement);
        Check(service.Get(LedgerCommand.Evidence, firstId).GetAttributeValue<OptionSetValue>("statecode").Value == 1, "Removing a reference permits a new file and retains old evidence history");
    }
    static Request UploadRequest(Guid evidence) { return new Request { command = "complianceUpload", id = evidence.ToString("D"), operationId = Guid.NewGuid().ToString("D"), fileName = "original.docx", fileType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileBody = "dGVzdA==" }; }
    static void ComplianceUploadTests()
    {
        var service = Fixture(); var parent = ComplianceSave("0"); service.Run(parent); var parentId = Rules.Id(parent.operationId);
        var add = new Request { command = "complianceEvidenceAdd", id = parentId.ToString("D"), version = service.Get(LedgerCommand.Compliance, parentId).RowVersion, operationId = Guid.NewGuid().ToString("D"), description = "Existing original reference", referenceType = "file", evidenceCategory = "749910000" };
        service.Run(add); var evidenceId = Rules.Id(add.operationId);
        var oldFingerprint = Rules.Fingerprint(add); add.fileName = "ignored"; add.fileBody = "ignored";
        Check(Rules.Fingerprint(add) == oldFingerprint, "New upload fields preserve older evidence-operation fingerprints"); service.Run(add);
        var upload = UploadRequest(evidenceId);
        upload.fileName = "blocked.exe"; Reject(() => service.Run(upload), "Server enforces blocked file extensions"); upload.fileName = "original.docx";
        upload.fileBody = "not-base64!"; Reject(() => service.Run(upload), "Server rejects invalid attachment content"); upload.fileBody = "dGVzdA==";
        service.MaxUploadFileSize = 4; Reject(() => service.Run(upload), "Server enforces the live encoded attachment limit"); service.MaxUploadFileSize = 5242880;
        for (var failure = 1; failure <= 5; failure++) {
            service.FailAllWrites = true; service.Writes = 0; service.FailWrite = failure;
            Reject(() => service.Run(upload), "Upload rollback at write " + failure);
            Check(!service.Rows.Values.Any(row => row.LogicalName == "annotation") && service.Get(LedgerCommand.Evidence, evidenceId).GetAttributeValue<string>("a365_name") == "Existing original reference", "Failed upload leaves the reference retryable without a partial attachment");
        }
        service.FailAllWrites = false; service.FailWrite = 0;
        service.Run(upload); service.Run(upload);
        var note = service.Get("annotation", evidenceId);
        Check(note.GetAttributeValue<string>("documentbody") == "dGVzdA==" && note.GetAttributeValue<string>("filename") == "original.docx" && note.GetAttributeValue<EntityReference>("objectid").Id == evidenceId, "Command creates the exact file on its existing original reference");
        Check(service.Rows.Values.Count(row => row.LogicalName == "annotation") == 1, "Lost upload response replays without another Note");
        service.Run(UploadRequest(evidenceId));
        Check(service.Rows.Values.Count(row => row.LogicalName == "annotation") == 1, "Another matching retry preserves the immutable saved file");
        var different = UploadRequest(evidenceId); different.fileBody = "bmV3";
        Reject(() => service.Run(different), "A retry cannot overwrite the file with different bytes");
        var copied = service.Get(LedgerCommand.Evidence, evidenceId); copied["a365_fileevidence"] = copied.ToEntityReference(); service.Put(copied);
        Reject(() => service.Run(UploadRequest(evidenceId)), "Uploads to copied references are rejected"); copied.Attributes.Remove("a365_fileevidence"); service.Put(copied);
        service.Run(ComplianceAction(service, parentId, "compliancePay"));
        Reject(() => service.Run(UploadRequest(evidenceId)), "Paid items reject new upload operations");
        service.Run(upload);
        Check(service.Get("annotation", evidenceId).GetAttributeValue<string>("documentbody") == "dGVzdA==", "Old upload receipt after payment never rewrites file bytes");
        service.Admin = false; Reject(() => service.Run(upload), "Employees cannot replay or invoke upload commands");
    }
    static void ComplianceWholeMonthDeleteTests()
    {
        var service = Fixture();
        var first = ComplianceSave("7600"); service.Run(first); var firstId = Rules.Id(first.operationId);
        var second = ComplianceSave("-100.25"); service.Run(second); var secondId = Rules.Id(second.operationId);
        var other = ComplianceSave("1"); other.month = "3"; service.Run(other);
        service.Run(ComplianceAction(service, firstId, "compliancePay"));
        var preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" });
        Check(Convert.ToInt32(preview["count"]) == 2 && Convert.ToInt32(preview["paidCount"]) == 1, "Month deletion preview identifies every active item and Paid blocker");
        var remove = new Request { command = "complianceDeleteMonth", year = "2026", month = "2", revision = (string)preview["revision"], operationId = Guid.NewGuid().ToString("D") };
        Reject(() => service.Run(remove), "A mixed Paid/Pending month cannot be partially deleted");
        Check(service.Get(LedgerCommand.Compliance, firstId).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && service.Get(LedgerCommand.Compliance, secondId).GetAttributeValue<OptionSetValue>("statecode").Value == 0, "Blocked month deletion leaves all items active");
        service.Run(ComplianceAction(service, firstId, "complianceUnlock"));
        preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" });
        var added = ComplianceSave(null); service.Run(added);
        remove.revision = (string)preview["revision"];
        Reject(() => service.Run(remove), "A newly added item invalidates a reviewed month deletion");
        preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" });
        var edit = ComplianceSave("-200"); edit.id = secondId.ToString("D"); edit.version = service.Get(LedgerCommand.Compliance, secondId).RowVersion; service.Run(edit);
        remove.revision = (string)preview["revision"];
        Reject(() => service.Run(remove), "An edited item invalidates a reviewed month deletion");
        preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" });
        remove.revision = (string)preview["revision"];
        // Coordination + two writes per item + operation receipt + revision.
        for (var failure = 1; failure <= 9; failure++) {
            service.FailAllWrites = true; service.Writes = 0; service.FailWrite = failure;
            Reject(() => service.Run(remove), "Month deletion rolls back at write " + failure);
            Check(service.Rows.Values.Count(row => row.LogicalName == LedgerCommand.Compliance && row.GetAttributeValue<int>("a365_month") == 2 && row.GetAttributeValue<OptionSetValue>("statecode").Value == 0) == 3, "Failed month deletion never leaves a partially removed month");
        }
        service.FailAllWrites = false; service.FailWrite = 0;
        var result = (Dictionary<string, object>)service.Run(remove);
        Check(Convert.ToInt32(result["count"]) == 3 && ((object[])result["itemIds"]).Length == 3, "Confirmed month deletion removes all reviewed items together");
        Check(service.Rows.Values.Count(row => row.LogicalName == LedgerCommand.Compliance && row.GetAttributeValue<int>("a365_month") == 2 && row.GetAttributeValue<OptionSetValue>("statecode").Value == 0) == 0, "Deleted month has no active items");
        Check(service.Get(LedgerCommand.Compliance, Rules.Id(other.operationId)).GetAttributeValue<OptionSetValue>("statecode").Value == 0, "Another month is unchanged");
        Check(service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 7600m && service.Get(LedgerCommand.Compliance, firstId).Contains("a365_paidon"), "Whole-month deletion after Unlock retains financial history and expense");
        var late = ComplianceSave("9"); service.Run(late); service.Run(remove);
        Check(service.Get(LedgerCommand.Compliance, Rules.Id(late.operationId)).GetAttributeValue<OptionSetValue>("statecode").Value == 0, "Receipt replay cannot delete later new items in the same month");
        service.Admin = false;
        Reject(() => service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" }), "Employee cannot preview whole-month deletion");
        Reject(() => service.Run(remove), "Employee cannot invoke whole-month deletion");
        service = Fixture();
        for (var index = 0; index < 201; index++) service.Run(ComplianceSave("0"));
        preview = (Dictionary<string, object>)service.Run(new Request { command = "complianceDeleteMonthPreview", year = "2026", month = "2" });
        Check(!(bool)preview["supported"], "Oversized month deletion has an explicit setup limit");
        Reject(() => service.Run(new Request { command = "complianceDeleteMonth", year = "2026", month = "2", revision = (string)preview["revision"], operationId = Guid.NewGuid().ToString("D") }), "Oversized month fails before removing any item");
    }
    static void ComplianceMonthAndDeleteTests()
    {
        var service = Fixture();
        var first = ComplianceSave("7600"); service.Run(first); var id = Rules.Id(first.operationId);
        var blank = ComplianceSave(null); service.Run(blank);
        var negative = ComplianceSave("-100.25"); service.Run(negative);
        var pay = ComplianceAction(service, id, "compliancePay"); service.Run(pay);
        var paidDelete = ComplianceAction(service, id, "complianceDelete");
        Reject(() => service.Run(paidDelete), "Paid compliance cannot be deleted");
        var months = service.Run(new Request { command = "complianceMonths" }) as Dictionary<string, object>;
        var summary = ((object[])months["rows"]).Cast<Dictionary<string, object>>().Single();
        Check(Convert.ToInt32(summary["count"]) == 3 && Convert.ToInt32(summary["paidCount"]) == 1 && Convert.ToInt32(summary["unentered"]) == 1, "Month overview counts all active items and distinguishes blank amounts");
        Check((string)summary["total"] == "7499.75" && (string)summary["paid"] == "7600.00" && (string)summary["pending"] == "-100.25", "Month totals preserve signed decimals across statuses");
        service.Run(ComplianceAction(service, id, "complianceUnlock"));
        var staleDelete = ComplianceAction(service, id, "complianceDelete"); staleDelete.version = "stale";
        Reject(() => service.Run(staleDelete), "Stale deletion is rejected");
        for (var failure = 1; failure <= 5; failure++) {
            service.FailAllWrites = true; service.Writes = 0; service.FailWrite = failure;
            var failedDelete = ComplianceAction(service, id, "complianceDelete");
            Reject(() => service.Run(failedDelete), "Delete failure at write " + failure + " rolls back the operation");
            Check(service.Get(LedgerCommand.Compliance, id).GetAttributeValue<OptionSetValue>("statecode").Value == 0 && service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 7600m, "Failed delete keeps active source and expense intact");
        }
        service.FailAllWrites = false; service.FailWrite = 0;
        var remove = ComplianceAction(service, id, "complianceDelete"); service.Run(remove);
        Check(service.Get(LedgerCommand.Compliance, id).GetAttributeValue<OptionSetValue>("statecode").Value == 1, "Delete removes a pending compliance item from active work");
        Check(service.Ledger.Single().GetAttributeValue<decimal>("a365_amount") == 7600m && service.Get(LedgerCommand.Compliance, id).Contains("a365_paidon"), "Delete after Unlock preserves payment metadata and linked expense");
        var replay = service.Run(remove) as Dictionary<string, object>;
        Check((string)replay["id"] == id.ToString("D"), "Lost deletion response can be retried using the same operation receipt");
        Reject(() => service.Run(ComplianceAction(service, id, "compliancePay")), "Removed item cannot be paid again");
        var edit = ComplianceSave("8000"); edit.id = id.ToString("D"); edit.version = service.Get(LedgerCommand.Compliance, id).RowVersion;
        Reject(() => service.Run(edit), "Removed item cannot be edited through a stale form");
        months = service.Run(new Request { command = "complianceMonths" }) as Dictionary<string, object>;
        summary = ((object[])months["rows"]).Cast<Dictionary<string, object>>().Single();
        Check(Convert.ToInt32(summary["count"]) == 2 && (string)summary["total"] == "-100.25", "Deleted amounts are excluded from monthly summaries");
        var search = service.Run(new Request { command = "complianceList", year = "2026", month = "2", search = "not present" }) as Dictionary<string, object>;
        Check(((object[])search["rows"]).Length == 0, "Search filters items on the server");
        service.Admin = false;
        Reject(() => service.Run(new Request { command = "complianceMonths" }), "Employee cannot retrieve monthly summaries");
        Reject(() => service.Run(ComplianceAction(service, Rules.Id(blank.operationId), "complianceDelete")), "Employee cannot delete a compliance item");
    }
}
