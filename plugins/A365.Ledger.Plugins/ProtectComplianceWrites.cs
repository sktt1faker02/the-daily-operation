using System;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace A365.Ledger.Plugins
{
    /// <summary>Native pending entry is supported. Lifecycle/provenance and Paid
    /// evidence writes require the validated command. Binary Notes are immutable;
    /// removal deactivates the evidence reference without deleting shared content.</summary>
    public sealed class ProtectComplianceWrites : IPlugin
    {
        public void Execute(IServiceProvider services)
        {
            var context = (IPluginExecutionContext)services.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)services.GetService(typeof(IOrganizationServiceFactory));
            var system = factory.CreateOrganizationService(null);
            object input;
            if (!context.InputParameters.TryGetValue("Target", out input) && !context.InputParameters.TryGetValue("Targets", out input)) Rules.Fail("Unsupported compliance write. Use the application.");
            var collection = input as EntityCollection;
            if (collection != null) { foreach (var target in collection.Entities) Check(context, system, target, null); return; }
            Check(context, system, input as Entity, input as EntityReference);
        }
        private static void Check(IPluginExecutionContext context, IOrganizationService system, Entity target, EntityReference reference)
        {
            var table = target == null ? (reference == null ? context.PrimaryEntityName : reference.LogicalName) : target.LogicalName;
            var id = target == null ? (reference == null ? context.PrimaryEntityId : reference.Id) : target.Id;
            if (table != LedgerCommand.Compliance && table != LedgerCommand.Evidence && table != "annotation") return;
            // Existing note operations outside this domain remain unchanged.
            var original = id == Guid.Empty || context.MessageName == "Create" ? null : LedgerCommand.Find(system, table, id);
            var originalParent = original == null ? null : original.GetAttributeValue<EntityReference>("objectid");
            var newParent = target == null ? null : target.GetAttributeValue<EntityReference>("objectid");
            if (table == "annotation" && (originalParent == null || originalParent.LogicalName != LedgerCommand.Evidence) && (newParent == null || newParent.LogicalName != LedgerCommand.Evidence)) return;
            LedgerCommand.RequireAdmin(system, context.InitiatingUserId);
            if (!context.IsInTransaction) Rules.Fail("A synchronous compliance transaction is required.");
            for (var ancestor = context.ParentContext; ancestor != null; ancestor = ancestor.ParentContext) if (ancestor.MessageName == LedgerCommand.Api && ancestor.IsInTransaction) return;
            var lockRequest = new OrganizationRequest(LedgerCommand.Api);
            var noteParent = table == "annotation" ? (newParent ?? originalParent) : null;
            lockRequest["Request"] = noteParent == null ? "{\"command\":\"complianceNativeLock\"}" : "{\"command\":\"complianceNativeLock\",\"itemId\":\"" + noteParent.Id.ToString("D") + "\"}";
            system.Execute(lockRequest);
            // Refresh AFTER taking the same lock as payment/copy.
            original = id == Guid.Empty || context.MessageName == "Create" ? null : LedgerCommand.Find(system, table, id);
            if (context.MessageName != "Create" && context.MessageName != "Update") Rules.Fail("Use the validated compliance actions. Native deletion, upsert and bulk writes are not supported.");
            if (table == "annotation") {
                if (context.MessageName != "Create") Rules.Fail("Saved compliance attachments are immutable. Add a new file reference instead.");
                var parentRef = target.GetAttributeValue<EntityReference>("objectid");
                if (parentRef == null || parentRef.LogicalName != LedgerCommand.Evidence) Rules.Fail("Select the original evidence reference.");
                var evidence = LedgerCommand.Required(system, LedgerCommand.Evidence, parentRef.Id);
                if (evidence.Contains("a365_fileevidence") || evidence.GetAttributeValue<OptionSetValue>("a365_referencetype").Value != 749910000 || evidence.GetAttributeValue<OptionSetValue>("statecode").Value != 0) Rules.Fail("Upload only to an active original file reference.");
                var noteItem = LedgerCommand.Required(system, LedgerCommand.Compliance, evidence.GetAttributeValue<EntityReference>("a365_complianceitem").Id);
                LedgerCommand.ComplianceActiveOnly(noteItem); LedgerCommand.CompliancePendingOnly(noteItem);
                var notes = system.RetrieveMultiple(new QueryExpression("annotation") { ColumnSet = new ColumnSet("annotationid"), Criteria = LedgerCommand.Where("objectid", evidence.Id), TopCount = 1 });
                if (notes.Entities.Count != 0) Rules.Fail("This evidence already has an attachment. Refresh before retrying.");
                if (!target.GetAttributeValue<bool>("isdocument") || string.IsNullOrWhiteSpace(target.GetAttributeValue<string>("filename")) || string.IsNullOrWhiteSpace(target.GetAttributeValue<string>("mimetype"))) Rules.Fail("Select a file with a filename and content type.");
                var owner = target.GetAttributeValue<EntityReference>("ownerid");
                if (owner != null && (owner.LogicalName != "systemuser" || owner.Id != context.InitiatingUserId)) Rules.Fail("Compliance attachment ownership cannot be assigned to another user or team.");
                try { Convert.FromBase64String(target.GetAttributeValue<string>("documentbody") ?? ""); } catch (FormatException) { Rules.Fail("The attachment content is invalid."); }
                // Platform maxuploadfilesize and blocked extension/MIME settings
                // also apply. Do not weaken those organization settings here.
                return;
            }
            if (target == null) Rules.Fail("A compliance record is required.");
            var merged = original == null ? new Entity(table) : new Entity(table, original.Id);
            if (original != null) foreach (var pair in original.Attributes) merged[pair.Key] = pair.Value;
            foreach (var pair in target.Attributes) merged[pair.Key] = pair.Value;
            if (table == LedgerCommand.Compliance) {
                var technical = new[] { "a365_paymentdate", "a365_paidby", "a365_paidon", "a365_unlockedby", "a365_unlockedon", "a365_copiedfrom", "a365_copyoperationid" };
                if (technical.Any(field => target.Contains(field))) Rules.Fail("Payment, unlock and copy metadata are server controlled.");
                if (original != null) { LedgerCommand.ComplianceActiveOnly(original); LedgerCommand.CompliancePendingOnly(original); }
                if (target.Contains("statecode") || target.Contains("statuscode")) Rules.Fail("Compliance items cannot be deleted or archived through ordinary writes.");
                if (target.Contains("a365_compliancestatus") && target.GetAttributeValue<OptionSetValue>("a365_compliancestatus").Value != LedgerCommand.CompliancePending) Rules.Fail("Use Mark as Paid to post the linked Ledger expense.");
                merged["a365_compliancestatus"] = new OptionSetValue(LedgerCommand.CompliancePending); LedgerCommand.ValidateComplianceItem(system, merged);
                target["a365_name"] = merged["a365_name"]; target["a365_compliancestatus"] = merged["a365_compliancestatus"];
            } else {
                if (target.Contains("a365_fileevidence")) Rules.Fail("Copied file provenance is server controlled.");
                var parent = merged.GetAttributeValue<EntityReference>("a365_complianceitem");
                if (parent == null || parent.LogicalName != LedgerCommand.Compliance) Rules.Fail("Select a compliance item.");
                if (original != null && target.Contains("a365_complianceitem")) Rules.Fail("An evidence reference cannot be moved to another item.");
                var parentItem = LedgerCommand.Required(system, LedgerCommand.Compliance, parent.Id);
                LedgerCommand.ComplianceActiveOnly(parentItem); LedgerCommand.CompliancePendingOnly(parentItem);
                LedgerCommand.ValidateComplianceEvidence(merged);
                if (original == null || target.Contains("a365_evidencecategory") || target.Contains("a365_referencetype") || target.Contains("a365_url") || (target.Contains("statecode") && target.GetAttributeValue<OptionSetValue>("statecode").Value == 0)) {
                    if (merged.GetAttributeValue<OptionSetValue>("a365_referencetype").Value != 749910000) Rules.Fail("Choose an attachment. New URL references are no longer supported.");
                    LedgerCommand.ValidateComplianceEvidenceSlot(system, parent.Id, merged.GetAttributeValue<OptionSetValue>("a365_evidencecategory").Value, id);
                }
                if (original != null && (original.GetAttributeValue<OptionSetValue>("a365_referencetype").Value == 749910000 || original.Contains("a365_fileevidence"))) {
                    if (target.Attributes.Keys.Any(field => field != "statecode" && field != "statuscode" && field != LedgerCommand.Evidence + "id")) Rules.Fail("Saved file references are immutable. Remove the reference and add another file.");
                }
            }
        }
    }
}
