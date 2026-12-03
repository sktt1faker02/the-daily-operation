using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Ledger.Plugins
{
    public sealed partial class Request
    {
        public string year { get; set; } public string month { get; set; }
        public string sourceYear { get; set; } public string sourceMonth { get; set; }
        public string agency { get; set; } public string paymentType { get; set; } public string dueDate { get; set; }
        public string evidenceCategory { get; set; } public string referenceType { get; set; } public string url { get; set; }
        public string itemId { get; set; }
        public string fileName { get; set; } public string fileType { get; set; } public string fileBody { get; set; }
        public string[] ComplianceFingerprint() {
            var fields = new[] { year, month, sourceYear, sourceMonth, agency, paymentType, dueDate, evidenceCategory, referenceType, url, itemId };
            // Preserve every previously committed compliance receipt fingerprint.
            return command == "complianceUpload" || command == "complianceEvidenceReplace" ? fields.Concat(new[] { fileName, fileType, fileBody }).ToArray() : fields;
        }
    }
    public sealed partial class LedgerCommand
    {
        public const string Compliance = "a365_governmentcompliance", Evidence = "a365_complianceevidence";
        public const int CompliancePending = 749910000, CompliancePaid = 749910001;
        private const int CopyWorkLimit = 200;
        internal static int ComplianceStatus(Entity row) { var value = row.GetAttributeValue<OptionSetValue>("a365_compliancestatus"); if (value == null) Rules.Fail("The compliance status is missing. Review the item."); return value.Value; }
        internal static Dictionary<int, string> ComplianceChoices(IOrganizationService service, string table, string field)
        {
            var response = (RetrieveAttributeResponse)service.Execute(new RetrieveAttributeRequest { EntityLogicalName = table, LogicalName = field, RetrieveAsIfPublished = false });
            var attribute = response.AttributeMetadata as PicklistAttributeMetadata;
            if (attribute == null || attribute.OptionSet == null) Rules.Fail("Compliance choices are not configured. Contact your administrator.");
            return attribute.OptionSet.Options.Where(option => option.Value.HasValue).ToDictionary(option => option.Value.Value, option => {
                var label = option.Label.LocalizedLabels.FirstOrDefault(item => item.LanguageCode == 1033);
                return label == null ? option.Value.Value.ToString(CultureInfo.InvariantCulture) : label.Label;
            });
        }
        private static int ComplianceChoice(IOrganizationService service, string table, string field, string value)
        {
            int parsed; if (!int.TryParse(value, out parsed) || !ComplianceChoices(service, table, field).ContainsKey(parsed)) Rules.Fail("Select a configured " + (field == "a365_paymenttype" ? "Payment Type. Ask the owner to configure choices if none are available." : "choice.")); return parsed;
        }
        private static int ComplianceInteger(string text, int min, int max) { int value; if (!int.TryParse(text, out value) || value < min || value > max) Rules.Fail("Select a valid year and month."); return value; }
        private static FilterExpression ComplianceMonth(string year, string month)
        {
            var filter = Where("a365_year", ComplianceInteger(year, 1900, 9999)); filter.AddCondition("a365_month", ConditionOperator.Equal, ComplianceInteger(month, 1, 12)); filter.AddCondition("statecode", ConditionOperator.Equal, 0); return filter;
        }
        internal static void CompliancePendingOnly(Entity item) { if (ComplianceStatus(item) != CompliancePending) Rules.Fail("Unlock this Paid compliance item before changing it."); }
        internal static void ComplianceActiveOnly(Entity item) { var state = item.GetAttributeValue<OptionSetValue>("statecode"); if (state != null && state.Value != 0) Rules.Fail("This compliance item was deleted. Refresh the month."); }
        internal static void ComplianceLock(IOrganizationService service, Entity item)
        {
            var target = new Entity(item.LogicalName, item.Id) { RowVersion = Version(item) }; target["a365_name"] = item.GetAttributeValue<string>("a365_name");
            service.Execute(new UpdateRequest { Target = target, ConcurrencyBehavior = ConcurrencyBehavior.IfRowVersionMatches });
        }
        internal static void ValidateComplianceItem(IOrganizationService service, Entity row)
        {
            ComplianceInteger(Convert.ToString(row.GetAttributeValue<int>("a365_year"), CultureInfo.InvariantCulture), 1900, 9999);
            ComplianceInteger(Convert.ToString(row.GetAttributeValue<int>("a365_month"), CultureInfo.InvariantCulture), 1, 12);
            var agency = row.GetAttributeValue<OptionSetValue>("a365_governmentagency"); var type = row.GetAttributeValue<OptionSetValue>("a365_paymenttype");
            if (agency == null || type == null) Rules.Fail("Select Government Agency and Payment Type.");
            var agencies = ComplianceChoices(service, Compliance, "a365_governmentagency"); var types = ComplianceChoices(service, Compliance, "a365_paymenttype");
            if (!agencies.ContainsKey(agency.Value) || !types.ContainsKey(type.Value)) Rules.Fail("Select configured Government Agency and Payment Type choices.");
            if (!row.Contains("a365_duedate")) Rules.Fail("Enter a Due Date.");
            Rules.Day(Rules.Iso(row.GetAttributeValue<DateTime>("a365_duedate")));
            if (row.Contains("a365_amountdue") && row["a365_amountdue"] != null) {
                var amount = row.GetAttributeValue<decimal>("a365_amountdue");
                if (decimal.Round(amount, 2) != amount || Math.Abs(amount) > 1000000000m) Rules.Fail("Enter an amount within the supported range with at most two decimal places.");
            }
            row["a365_name"] = agencies[agency.Value] + " / " + types[type.Value] + " / " + row.GetAttributeValue<int>("a365_year") + "-" + row.GetAttributeValue<int>("a365_month").ToString("00", CultureInfo.InvariantCulture);
        }
        private static object ComplianceRow(Entity item, IOrganizationService service)
        {
            var linked = Read(service, Table, Where("a365_sourcecompliance", item.Id)); if (linked.Count > 1) Rules.Fail("Duplicate compliance Ledger sources require review.");
            return new { id = item.Id.ToString("D"), version = Version(item), name = item.GetAttributeValue<string>("a365_name"), year = item.GetAttributeValue<int>("a365_year"), month = item.GetAttributeValue<int>("a365_month"), agency = item.GetAttributeValue<OptionSetValue>("a365_governmentagency").Value, paymentType = item.GetAttributeValue<OptionSetValue>("a365_paymenttype").Value,
                dueDate = Rules.Iso(item.GetAttributeValue<DateTime>("a365_duedate")), amount = item.Contains("a365_amountdue") && item["a365_amountdue"] != null ? item.GetAttributeValue<decimal>("a365_amountdue").ToString("0.00", CultureInfo.InvariantCulture) : null,
                status = ComplianceStatus(item) == CompliancePaid ? "paid" : "pending", paymentDate = item.Contains("a365_paymentdate") ? Rules.Iso(item.GetAttributeValue<DateTime>("a365_paymentdate")) : null,
                paidOn = item.Contains("a365_paidon") ? item.GetAttributeValue<DateTime>("a365_paidon").ToString("o") : null, paidBy = ReferenceId(item, "a365_paidby"), unlockedOn = item.Contains("a365_unlockedon") ? item.GetAttributeValue<DateTime>("a365_unlockedon").ToString("o") : null, unlockedBy = ReferenceId(item, "a365_unlockedby"), copiedFrom = ReferenceId(item, "a365_copiedfrom"), ledgerId = linked.Count == 0 ? null : linked[0].Id.ToString("D"), ledgerAmount = linked.Count == 0 ? null : linked[0].GetAttributeValue<decimal>("a365_amount").ToString("0.00", CultureInfo.InvariantCulture) };
        }
        private static string ReferenceId(Entity row, string field) { var value = row.GetAttributeValue<EntityReference>(field); return value == null ? null : value.Id.ToString("D"); }
        private static string ComplianceMonthRevision(IEnumerable<Entity> rows)
        {
            return Rules.Hash(string.Join("|", rows.OrderBy(row => row.Id).Select(row => row.Id.ToString("D") + ":" + Version(row))));
        }
        private static decimal ComplianceAggregate(Entity row, string alias)
        {
            var value = row.GetAttributeValue<AliasedValue>(alias);
            if (value == null || value.Value == null) return 0m;
            var choice = value.Value as OptionSetValue;
            return choice == null ? Convert.ToDecimal(value.Value, CultureInfo.InvariantCulture) : choice.Value;
        }
        private static object ComplianceMonths(IOrganizationService caller)
        {
            // Return only grouped summaries, never every obligation's history.
            // Platform aggregate limits fail explicitly rather than truncate totals.
            var fetch = "<fetch aggregate='true'><entity name='" + Compliance + "'>" +
                "<attribute name='a365_year' alias='year' groupby='true'/>" +
                "<attribute name='a365_month' alias='month' groupby='true'/>" +
                "<attribute name='a365_compliancestatus' alias='status' groupby='true'/>" +
                "<attribute name='a365_governmentcomplianceid' alias='count' aggregate='count'/>" +
                "<attribute name='a365_amountdue' alias='entered' aggregate='countcolumn'/>" +
                "<attribute name='a365_amountdue' alias='amount' aggregate='sum'/>" +
                "<filter><condition attribute='statecode' operator='eq' value='0'/></filter>" +
                "<order alias='year' descending='true'/><order alias='month' descending='true'/></entity></fetch>";
            var result = caller.RetrieveMultiple(new FetchExpression(fetch));
            if (result.MoreRecords) Rules.Fail("There are too many compliance months to summarize. Contact your administrator.");
            return new { rows = result.Entities.GroupBy(row => new { year = (int)ComplianceAggregate(row, "year"), month = (int)ComplianceAggregate(row, "month") })
                .OrderByDescending(group => group.Key.year).ThenByDescending(group => group.Key.month).Select(group => new {
                    year = group.Key.year, month = group.Key.month,
                    count = (int)group.Sum(row => ComplianceAggregate(row, "count")),
                    paidCount = (int)group.Where(row => ComplianceAggregate(row, "status") == CompliancePaid).Sum(row => ComplianceAggregate(row, "count")),
                    unentered = (int)group.Sum(row => ComplianceAggregate(row, "count") - ComplianceAggregate(row, "entered")),
                    total = group.Sum(row => ComplianceAggregate(row, "amount")).ToString("0.00", CultureInfo.InvariantCulture),
                    paid = group.Where(row => ComplianceAggregate(row, "status") == CompliancePaid).Sum(row => ComplianceAggregate(row, "amount")).ToString("0.00", CultureInfo.InvariantCulture),
                    pending = group.Where(row => ComplianceAggregate(row, "status") == CompliancePending).Sum(row => ComplianceAggregate(row, "amount")).ToString("0.00", CultureInfo.InvariantCulture)
                }).ToArray() };
        }
        private static object ComplianceRead(Request request, IOrganizationService caller, IOrganizationService system)
        {
            if (request.command == "complianceMonths") return ComplianceMonths(caller);
            if (request.command == "complianceDeleteMonthPreview") {
                var items = Read(caller, Compliance, ComplianceMonth(request.year, request.month));
                return new { count = items.Count, paidCount = items.Count(item => ComplianceStatus(item) == CompliancePaid), supported = items.Count <= CopyWorkLimit, workLimit = CopyWorkLimit, revision = ComplianceMonthRevision(items) };
            }
            if (request.command == "complianceOptions") {
                var org = system.RetrieveMultiple(new QueryExpression("organization") { ColumnSet = new ColumnSet("maxuploadfilesize", "blockedattachments"), TopCount = 1 }).Entities.Single();
                return new { agencies = ComplianceChoices(caller, Compliance, "a365_governmentagency").Select(pair => new { value = pair.Key, label = pair.Value }), paymentTypes = ComplianceChoices(caller, Compliance, "a365_paymenttype").Select(pair => new { value = pair.Key, label = pair.Value }), maxEncodedFileBytes = org.GetAttributeValue<int>("maxuploadfilesize"), blockedExtensions = org.GetAttributeValue<string>("blockedattachments") };
            }
            if (request.command == "complianceList") {
                var query = new QueryExpression(Compliance) { ColumnSet = new ColumnSet(true), Criteria = ComplianceMonth(request.year, request.month), PageInfo = new PagingInfo { Count = 25, PageNumber = 1 } };
                var search = (request.search ?? "").Trim();
                if (search.Length > 200) Rules.Fail("Search allows at most 200 characters.");
                if (search.Length > 0) query.Criteria.AddCondition("a365_name", ConditionOperator.Like, "%" + search.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%");
                var scope = request.year + "/" + request.month + (search.Length == 0 ? "" : "/" + Rules.Hash(search));
                query.AddOrder("a365_duedate", OrderType.Ascending); query.AddOrder(Compliance + "id", OrderType.Ascending);
                if (!string.IsNullOrEmpty(request.cursor)) {
                    try { var page = Json.Deserialize<Dictionary<string, string>>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(request.cursor))); if (page["scope"] != scope) Rules.Fail("Refresh this month before paging."); query.PageInfo.PageNumber = ComplianceInteger(page["page"], 2, 100000); query.PageInfo.PagingCookie = page["cookie"]; }
                    catch { Rules.Fail("The page cursor is invalid. Refresh this month."); }
                }
                var rows = caller.RetrieveMultiple(query);
                var next = rows.MoreRecords ? Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(new { scope, page = (query.PageInfo.PageNumber + 1).ToString(CultureInfo.InvariantCulture), cookie = rows.PagingCookie }))) : null;
                return new { rows = rows.Entities.Select(item => ComplianceRow(item, caller)).ToArray(), next = next };
            }
            if (request.command == "complianceCopyPreview") {
                var source = Read(caller, Compliance, ComplianceMonth(request.sourceYear, request.sourceMonth));
                var evidence = ComplianceEvidence(caller, source.Select(item => item.Id));
                var fingerprint = Rules.Hash(string.Join("|", source.OrderBy(item => item.Id).Select(item => item.Id + ":" + Version(item)).Concat(evidence.OrderBy(item => item.Id).Select(item => item.Id + ":" + Version(item)))));
                return new { count = source.Count, evidenceCount = evidence.Count, supported = source.Count + evidence.Count <= CopyWorkLimit, workLimit = CopyWorkLimit, revision = fingerprint };
            }
            var parent = Required(caller, Compliance, Rules.Id(request.id));
            if (request.command == "complianceDownload") {
                var evidence = Required(caller, Evidence, Rules.Id(request.itemId));
                if (evidence.GetAttributeValue<EntityReference>("a365_complianceitem").Id != parent.Id || evidence.GetAttributeValue<OptionSetValue>("statecode").Value != 0) Rules.Fail("This file reference is no longer available.");
                var root = evidence.GetAttributeValue<EntityReference>("a365_fileevidence");
                var notes = Read(system, "annotation", Where("objectid", root == null ? evidence.Id : root.Id));
                if (notes.Count != 1 || !notes[0].GetAttributeValue<bool>("isdocument")) Rules.Fail("The file upload is incomplete. Retry uploading the original file.");
                return new { fileName = notes[0].GetAttributeValue<string>("filename"), mimeType = notes[0].GetAttributeValue<string>("mimetype"), body = notes[0].GetAttributeValue<string>("documentbody") };
            }
            if (request.command != "complianceDetail") Rules.Fail("Unknown compliance read command.");
            return new { item = ComplianceRow(parent, caller), evidence = ComplianceEvidence(caller, new[] { parent.Id }).Select(row => {
                var root = row.GetAttributeValue<EntityReference>("a365_fileevidence");
                var noteQuery = new QueryExpression("annotation") { ColumnSet = new ColumnSet("filename", "filesize"), Criteria = Where("objectid", root == null ? row.Id : root.Id), TopCount = 2 };
                var notes = row.GetAttributeValue<OptionSetValue>("a365_referencetype").Value == 749910000 ? system.RetrieveMultiple(noteQuery).Entities : null;
                return new { id = row.Id.ToString("D"), version = Version(row), name = row.GetAttributeValue<string>("a365_name"), category = row.GetAttributeValue<OptionSetValue>("a365_evidencecategory").Value, referenceType = row.GetAttributeValue<OptionSetValue>("a365_referencetype").Value == 749910000 ? "file" : "url", url = row.GetAttributeValue<string>("a365_url"), fileReady = notes != null && notes.Count == 1, fileName = notes != null && notes.Count == 1 ? notes[0].GetAttributeValue<string>("filename") : null, copiedFile = root != null };
            }).ToArray() };
        }
        private static List<Entity> ComplianceEvidence(IOrganizationService service, IEnumerable<Guid> ids)
        {
            var parents = ids.ToArray(); if (parents.Length == 0) return new List<Entity>();
            var filter = new FilterExpression(); filter.AddCondition("a365_complianceitem", ConditionOperator.In, parents.Cast<object>().ToArray()); filter.AddCondition("statecode", ConditionOperator.Equal, 0); return Read(service, Evidence, filter);
        }
        private static object ComplianceWrite(Request request, IPluginExecutionContext context, IOrganizationService caller, IOrganizationService system, Dictionary<string, int> categories)
        {
            if (request.command == "complianceUpload") {
                var evidence = Required(caller, Evidence, Rules.Id(request.id));
                var uploadParent = Required(caller, Compliance, evidence.GetAttributeValue<EntityReference>("a365_complianceitem").Id);
                ComplianceActiveOnly(uploadParent); CompliancePendingOnly(uploadParent);
                if (evidence.Contains("a365_fileevidence") || evidence.GetAttributeValue<OptionSetValue>("a365_referencetype").Value != 749910000 || evidence.GetAttributeValue<OptionSetValue>("statecode").Value != 0) Rules.Fail("Upload only to an active original file reference.");
                if (string.IsNullOrWhiteSpace(request.fileName) || request.fileName.Length > 255 || string.IsNullOrWhiteSpace(request.fileType) || request.fileType.Length > 256) Rules.Fail("Select a file with a supported filename and content type.");
                var organization = system.RetrieveMultiple(new QueryExpression("organization") { ColumnSet = new ColumnSet("maxuploadfilesize", "blockedattachments"), TopCount = 1 }).Entities.Single();
                if (request.fileBody == null || request.fileBody.Length > organization.GetAttributeValue<int>("maxuploadfilesize")) Rules.Fail("The file exceeds the environment's configured attachment limit.");
                var blocked = (organization.GetAttributeValue<string>("blockedattachments") ?? "").Split(';');
                if (blocked.Any(extension => string.Equals(extension, request.fileName.Split('.').Last(), StringComparison.OrdinalIgnoreCase))) Rules.Fail("This file type is blocked by the environment's attachment settings.");
                byte[] bytes;
                try { bytes = Convert.FromBase64String(request.fileBody); } catch (FormatException) { Rules.Fail("The attachment content is invalid."); return null; }
                var notes = system.RetrieveMultiple(new QueryExpression("annotation") { ColumnSet = new ColumnSet("annotationid", "filename", "documentbody"), Criteria = Where("objectid", evidence.Id), TopCount = 2 }).Entities;
                if (notes.Count > 1) Rules.Fail("More than one attachment is linked to this reference. Contact your administrator.");
                if (notes.Count == 1) {
                    byte[] saved;
                    try { saved = Convert.FromBase64String(notes[0].GetAttributeValue<string>("documentbody") ?? ""); } catch (FormatException) { Rules.Fail("The saved attachment could not be verified. Contact your administrator."); return null; }
                    if (notes[0].GetAttributeValue<string>("filename") != request.fileName || !saved.SequenceEqual(bytes)) Rules.Fail("A different file is already saved to this reference. Refresh before continuing.");
                    return new { id = evidence.Id.ToString("D"), evidenceId = evidence.Id.ToString("D") };
                }
                if (Find(system, "annotation", evidence.Id) != null) Rules.Fail("This attachment identifier is already in use. Add a new evidence reference.");
                ComplianceLock(caller, evidence);
                var note = new Entity("annotation", evidence.Id);
                note["subject"] = request.fileName; note["filename"] = request.fileName; note["mimetype"] = request.fileType; note["documentbody"] = request.fileBody; note["isdocument"] = true; note["objectid"] = evidence.ToEntityReference();
                caller.Create(note);
                return new { id = evidence.Id.ToString("D"), evidenceId = evidence.Id.ToString("D") };
            }
            if (request.command == "complianceDeleteMonth") {
                var items = Read(caller, Compliance, ComplianceMonth(request.year, request.month));
                if (items.Count == 0) Rules.Fail("This month has no active items to delete. Refresh the month list.");
                if (items.Count > CopyWorkLimit) Rules.Fail("This month exceeds the supported deletion work limit. No items were deleted.");
                if (request.revision != ComplianceMonthRevision(items)) Rules.Fail("This month changed. Refresh the deletion preview and confirm again.");
                foreach (var item in items) CompliancePendingOnly(item);
                foreach (var item in items.OrderBy(item => item.Id)) {
                    ComplianceLock(caller, item);
                    var removed = new Entity(Compliance, item.Id);
                    removed["statecode"] = new OptionSetValue(1); removed["statuscode"] = new OptionSetValue(2);
                    caller.Update(removed);
                }
                return new { id = request.operationId, count = items.Count, itemIds = items.Select(item => item.Id.ToString("D")).ToArray() };
            }
            if (request.command == "complianceCopy") {
                ComplianceMonth(request.year, request.month);
                if (request.year == request.sourceYear && request.month == request.sourceMonth) Rules.Fail("Select a different target month.");
                var source = Read(caller, Compliance, ComplianceMonth(request.sourceYear, request.sourceMonth));
                if (source.Count == 0) Rules.Fail("The source month is empty. Nothing was copied.");
                if (source.Count > CopyWorkLimit) Rules.Fail("This copy exceeds the supported work limit. No items were copied.");
                foreach (var item in source.OrderBy(item => item.Id)) ComplianceLock(caller, item);
                var evidence = ComplianceEvidence(caller, source.Select(item => item.Id));
                if (source.Count + evidence.Count > CopyWorkLimit) Rules.Fail("This copy exceeds the supported work limit. No items were copied.");
                var sourceFingerprint = Rules.Hash(string.Join("|", source.OrderBy(item => item.Id).Select(item => item.Id + ":" + Version(item)).Concat(evidence.OrderBy(item => item.Id).Select(item => item.Id + ":" + Version(item)))));
                if (request.revision != sourceFingerprint) Rules.Fail("The source month changed. Preview and confirm the copy again.");
                foreach (var original in source) {
                    var id = new Guid(Rules.Hash(request.operationId + "/item/" + original.Id).Substring(0, 32));
                    var target = new Entity(Compliance, id);
                    foreach (var field in new[] { "a365_governmentagency", "a365_paymenttype", "a365_duedate", "a365_amountdue" }) if (original.Contains(field)) target[field] = original[field];
                    target["statecode"] = new OptionSetValue(0); target["statuscode"] = new OptionSetValue(1);
                    target["a365_year"] = ComplianceInteger(request.year, 1900, 9999); target["a365_month"] = ComplianceInteger(request.month, 1, 12); target["a365_compliancestatus"] = new OptionSetValue(CompliancePending); target["a365_copiedfrom"] = original.ToEntityReference(); target["a365_copyoperationid"] = request.operationId; ValidateComplianceItem(caller, target); caller.Create(target);
                    foreach (var file in evidence.Where(row => row.GetAttributeValue<EntityReference>("a365_complianceitem").Id == original.Id)) {
                        var copied = new Entity(Evidence, new Guid(Rules.Hash(request.operationId + "/evidence/" + file.Id).Substring(0, 32)));
                        foreach (var field in new[] { "a365_name", "a365_evidencecategory", "a365_referencetype", "a365_url" }) if (file.Contains(field)) copied[field] = file[field];
                        copied["statecode"] = new OptionSetValue(0); copied["statuscode"] = new OptionSetValue(1); copied["a365_complianceitem"] = target.ToEntityReference();
                        if (file.GetAttributeValue<OptionSetValue>("a365_referencetype").Value == 749910000) {
                            var root = file.GetAttributeValue<EntityReference>("a365_fileevidence") ?? file.ToEntityReference();
                            var notes = system.RetrieveMultiple(new QueryExpression("annotation") { ColumnSet = new ColumnSet("annotationid"), Criteria = Where("objectid", root.Id), TopCount = 2 }).Entities;
                            if (notes.Count != 1) Rules.Fail("Complete or remove the incomplete source upload before copying.");
                            copied["a365_fileevidence"] = root;
                        }
                        caller.Create(copied);
                    }
                }
                return new { id = request.operationId, count = source.Count };
            }
            if (request.command == "complianceSave") {
                var row = string.IsNullOrEmpty(request.id) ? new Entity(Compliance, Rules.Id(request.operationId)) : Required(caller, Compliance, Rules.Id(request.id));
                var exists = !string.IsNullOrEmpty(request.id);
                if (exists) { ComplianceActiveOnly(row); MatchVersion(row, request.version); CompliancePendingOnly(row); ComplianceLock(caller, row); }
                var update = new Entity(Compliance, row.Id); update["a365_year"] = ComplianceInteger(request.year, 1900, 9999); update["a365_month"] = ComplianceInteger(request.month, 1, 12); update["a365_governmentagency"] = new OptionSetValue(ComplianceChoice(caller, Compliance, "a365_governmentagency", request.agency)); update["a365_paymenttype"] = new OptionSetValue(ComplianceChoice(caller, Compliance, "a365_paymenttype", request.paymentType)); update["a365_duedate"] = Rules.Day(request.dueDate); update["a365_amountdue"] = string.IsNullOrWhiteSpace(request.amount) ? (object)null : Rules.Amount(request.amount, true);
                update["a365_compliancestatus"] = new OptionSetValue(CompliancePending); ValidateComplianceItem(caller, update);
                if (exists) caller.Update(update); else { update["statecode"] = new OptionSetValue(0); update["statuscode"] = new OptionSetValue(1); caller.Create(update); }
                return new { id = row.Id.ToString("D") };
            }
            var parent = Required(caller, Compliance, Rules.Id(request.id)); ComplianceActiveOnly(parent); MatchVersion(parent, request.version); ComplianceLock(caller, parent);
            if (request.command == "complianceDelete") {
                CompliancePendingOnly(parent);
                // Remove from active work without deleting financial/audit history,
                // copied references, immutable attachments or the linked expense.
                var removed = new Entity(Compliance, parent.Id);
                removed["statecode"] = new OptionSetValue(1); removed["statuscode"] = new OptionSetValue(2);
                caller.Update(removed);
                return new { id = parent.Id.ToString("D") };
            }
            if (request.command == "compliancePay") {
                CompliancePendingOnly(parent); ValidateComplianceItem(caller, parent);
                if (!parent.Contains("a365_amountdue") || parent["a365_amountdue"] == null) Rules.Fail("Enter an amount before marking this item Paid. Zero and signed amounts are allowed.");
                var paymentDate = Rules.Day(request.date); var amount = parent.GetAttributeValue<decimal>("a365_amountdue");
                var agency = ComplianceChoices(caller, Compliance, "a365_governmentagency")[parent.GetAttributeValue<OptionSetValue>("a365_governmentagency").Value];
                if (!new[] { "BIR", "SSS", "PHIC / PhilHealth", "HDMF / Pag-IBIG" }.Contains(agency)) Rules.Fail("Verify the agency-to-Ledger mapping before payment.");
                var linked = Read(caller, Table, Where("a365_sourcekey", "GC/" + parent.Id.ToString("D")));
                var sourceLinked = Read(caller, Table, Where("a365_sourcecompliance", parent.Id));
                if (linked.Count > 1 || sourceLinked.Count > 1 || (linked.Count == 1 && linked[0].GetAttributeValue<EntityReference>("a365_sourcecompliance").Id != parent.Id) || (sourceLinked.Count == 1 && (linked.Count != 1 || linked[0].Id != sourceLinked[0].Id))) Rules.Fail("Inconsistent compliance Ledger source links require review.");
                var ledger = new Entity(Table, linked.Count == 0 ? new Guid(Rules.Hash("GC/" + parent.Id).Substring(0, 32)) : linked[0].Id);
                ledger["a365_name"] = parent.GetAttributeValue<string>("a365_name"); ledger["a365_description"] = parent.GetAttributeValue<string>("a365_name"); ledger["a365_date"] = paymentDate; ledger["a365_direction"] = "debit"; ledger["a365_amount"] = amount; ledger["a365_category"] = new OptionSetValue(categories[agency == "BIR" ? "Taxes" : "Government Contributions"]); ledger["a365_sourcecompliance"] = parent.ToEntityReference(); ledger["a365_sourcekey"] = "GC/" + parent.Id.ToString("D"); ledger["a365_postedby"] = new EntityReference("systemuser", context.InitiatingUserId); ledger["a365_postedon"] = DateTime.UtcNow;
                if (linked.Count == 0) caller.Create(ledger); else caller.Update(ledger);
                var paid = new Entity(Compliance, parent.Id); paid["a365_compliancestatus"] = new OptionSetValue(CompliancePaid); paid["a365_paymentdate"] = paymentDate; paid["a365_paidby"] = new EntityReference("systemuser", context.InitiatingUserId); paid["a365_paidon"] = DateTime.UtcNow; caller.Update(paid);
                return new { id = parent.Id.ToString("D"), ledgerId = ledger.Id.ToString("D") };
            }
            if (request.command == "complianceUnlock") {
                if (ComplianceStatus(parent) != CompliancePaid) Rules.Fail("Only a Paid item can be unlocked.");
                var update = new Entity(Compliance, parent.Id); update["a365_compliancestatus"] = new OptionSetValue(CompliancePending); update["a365_unlockedby"] = new EntityReference("systemuser", context.InitiatingUserId); update["a365_unlockedon"] = DateTime.UtcNow; caller.Update(update); return new { id = parent.Id.ToString("D") };
            }
            CompliancePendingOnly(parent);
            if (request.command == "complianceEvidenceReplace") {
                var category = ComplianceChoice(caller, Evidence, "a365_evidencecategory", request.evidenceCategory);
                var filter = Where("a365_complianceitem", parent.Id); filter.AddCondition("a365_evidencecategory", ConditionOperator.Equal, category); filter.AddCondition("statecode", ConditionOperator.Equal, 0);
                var previous = Read(caller, Evidence, filter);
                var revision = string.Join("|", previous.Select(row => row.Id.ToString("D") + ":" + Version(row)).OrderBy(value => value, StringComparer.Ordinal));
                if (previous.Count + 2 > CopyWorkLimit) Rules.Fail("This field exceeds the supported replacement work limit. No files were changed.");
                if (previous.Count == 0 || request.revision != revision) Rules.Fail("The attachments changed. Reopen the item and review them before replacing the file.");
                foreach (var old in previous) {
                    var removed = new Entity(Evidence, old.Id); removed["statecode"] = new OptionSetValue(1); removed["statuscode"] = new OptionSetValue(2); caller.Update(removed);
                }
                var replacement = new Entity(Evidence, Rules.Id(request.operationId)); replacement["statecode"] = new OptionSetValue(0); replacement["statuscode"] = new OptionSetValue(1); replacement["a365_name"] = request.fileName; replacement["a365_complianceitem"] = parent.ToEntityReference(); replacement["a365_evidencecategory"] = new OptionSetValue(category); replacement["a365_referencetype"] = new OptionSetValue(749910000); ValidateComplianceEvidence(replacement); caller.Create(replacement);
                // This is an ordinary method call inside the same transaction,
                // reusing upload validation and immutable Notes creation. A failed
                // upload rolls back the reference changes as well as the new Note.
                ComplianceWrite(new Request { command = "complianceUpload", id = replacement.Id.ToString("D"), fileName = request.fileName, fileType = request.fileType, fileBody = request.fileBody }, context, caller, system, categories);
                return new { id = parent.Id.ToString("D"), evidenceId = replacement.Id.ToString("D") };
            }
            if (request.command == "complianceEvidenceAdd") {
                if (request.referenceType != "file") Rules.Fail("Choose an attachment. New URL references are no longer supported.");
                var category = ComplianceChoice(caller, Evidence, "a365_evidencecategory", request.evidenceCategory);
                ValidateComplianceEvidenceSlot(caller, parent.Id, category, Guid.Empty);
                var evidence = new Entity(Evidence, Rules.Id(request.operationId)); evidence["statecode"] = new OptionSetValue(0); evidence["statuscode"] = new OptionSetValue(1); evidence["a365_name"] = request.description; evidence["a365_complianceitem"] = parent.ToEntityReference(); evidence["a365_evidencecategory"] = new OptionSetValue(category); evidence["a365_referencetype"] = new OptionSetValue(request.referenceType == "file" ? 749910000 : 749910001); evidence["a365_url"] = request.referenceType == "file" ? null : request.url; ValidateComplianceEvidence(evidence); caller.Create(evidence); return new { id = parent.Id.ToString("D"), evidenceId = evidence.Id.ToString("D") };
            }
            if (request.command == "complianceEvidenceRemove") {
                var evidence = Required(caller, Evidence, Rules.Id(request.itemId)); if (evidence.GetAttributeValue<EntityReference>("a365_complianceitem").Id != parent.Id) Rules.Fail("This evidence belongs to a different item.");
                var update = new Entity(Evidence, evidence.Id); update["statecode"] = new OptionSetValue(1); update["statuscode"] = new OptionSetValue(2); caller.Update(update); return new { id = parent.Id.ToString("D") };
            }
            Rules.Fail("Unknown compliance command."); return null;
        }
        internal static void ValidateComplianceEvidenceSlot(IOrganizationService service, Guid parentId, int category, Guid excludeId)
        {
            var filter = Where("a365_complianceitem", parentId);
            filter.AddCondition("a365_evidencecategory", ConditionOperator.Equal, category);
            filter.AddCondition("statecode", ConditionOperator.Equal, 0);
            if (Read(service, Evidence, filter).Any(row => row.Id != excludeId)) Rules.Fail("Only one attachment is allowed per field. Remove the existing reference before adding another file.");
        }
        internal static void ValidateComplianceEvidence(Entity row)
        {
            var name = row.GetAttributeValue<string>("a365_name"); if (string.IsNullOrWhiteSpace(name) || name.Length > 850) Rules.Fail("Enter an evidence label of at most 850 characters.");
            var category = row.GetAttributeValue<OptionSetValue>("a365_evidencecategory"); var kind = row.GetAttributeValue<OptionSetValue>("a365_referencetype");
            if (category == null || category.Value < 749910000 || category.Value > 749910002 || kind == null || (kind.Value != 749910000 && kind.Value != 749910001)) Rules.Fail("Select a valid evidence category and reference type.");
            if (kind.Value == 749910001) { Uri url; var text = row.GetAttributeValue<string>("a365_url"); if (text == null || text.Length > 1048576 || !Uri.TryCreate(text, UriKind.Absolute, out url) || (url.Scheme != "https" && url.Scheme != "http")) Rules.Fail("Enter a complete HTTP or HTTPS evidence URL."); }
            else if (!string.IsNullOrEmpty(row.GetAttributeValue<string>("a365_url"))) Rules.Fail("A file reference cannot also contain a URL.");
        }
    }
}
