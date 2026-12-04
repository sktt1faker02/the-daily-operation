using System;
using Microsoft.Xrm.Sdk;
using A365.Leave.Plugins;

public static class ProtectLeaveWritesTests
{
    private sealed class Services : IServiceProvider
    {
        private readonly IPluginExecutionContext context;
        public Services(RemoteExecutionContext value) { context = value; }
        public object GetService(Type type) { return type == typeof(IPluginExecutionContext) ? context : null; }
    }

    private static RemoteExecutionContext Context(string message, bool transaction)
    {
        return new RemoteExecutionContext { MessageName = message, IsInTransaction = transaction };
    }

    private static void Check(RemoteExecutionContext context, bool allowed, string scenario)
    {
        bool accepted = true;
        try { new ProtectLeaveWrites().Execute(new Services(context)); }
        catch (InvalidPluginExecutionException) { accepted = false; }
        if (accepted != allowed) throw new Exception("Write guard regression: " + scenario);
    }

    public static int Run()
    {
        // A nested pipeline receives a parent context snapshot; the live API's
        // SharedVariables mutation need not be present in that snapshot.
        var api = Context("a365_LeaveCommand", true);
        api.InputParameters["Request"] = "{\"command\":\"issue\"}";
        var child = Context("Create", true);
        child.ParentContext = api;
        Check(child, true, "validated API ancestor without shared-variable marker");
        var intermediate = Context("CreateMultiple", true);
        intermediate.ParentContext = api;
        child.ParentContext = intermediate;
        Check(child, true, "validated API through an intermediate pipeline");
        var direct = Context("Create", true);
        direct.SharedVariables["A365.ValidatedLeaveCommand"] = true;
        Check(direct, false, "direct write cannot authorize itself with a marker");
        direct.ParentContext = Context("Update", true);
        direct.ParentContext.SharedVariables["A365.ValidatedLeaveCommand"] = true;
        Check(direct, false, "unrelated ancestor with a marker");
        child.ParentContext = Context("a365_LeaveCommand", false);
        Check(child, false, "nontransactional API ancestor");
        child.ParentContext = api;
        child.IsInTransaction = false;
        Check(child, false, "nontransactional child");
        child.IsInTransaction = true;
        child.PrimaryEntityName = "a365_leavecashconversion";
        Check(child, false, "Leave issuance cannot modify conversions");
        foreach (string command in new[] { "conversionCreate", "conversionSave" }) {
            api.InputParameters["Request"] = "{\"command\":\"" + command + "\"}";
            Check(child, true, "validated conversion mutation");
            child.PrimaryEntityName = "a365_leave"; Check(child, false, "conversion mutation cannot change Leave"); child.PrimaryEntityName = "a365_leavecashconversion";
        }
        foreach (string command in new[] { "conversionRows", "conversionYears", "unknown" }) {
            api.InputParameters["Request"] = "{\"command\":\"" + command + "\"}"; Check(child, false, "read command cannot authorize writes");
        }
        api.InputParameters["Request"] = "{\"command\":\"conversionMarkPaid\"}";
        child.MessageName = "Update"; child.PrimaryEntityName = "a365_leaveconversionyear";
        Check(child, true, "payment can lock the year header");
        child.MessageName = "SetState"; Check(child, true, "payment supports header state transition");
        child.MessageName = "Delete"; Check(child, false, "payment cannot delete the year");
        child.MessageName = "Update"; child.PrimaryEntityName = "a365_leavecashconversion";
        Check(child, true, "payment can freeze effective employee conversion values");
        child.PrimaryEntityName = "a365_leave"; Check(child, false, "payment cannot modify Leave");
        api.InputParameters["Request"] = "{\"command\":\"conversionUnlock\"}";
        child.PrimaryEntityName = "a365_leaveconversionyear"; child.MessageName = "Update"; Check(child, true, "unlock can reopen header");
        child.MessageName = "SetState"; Check(child, true, "unlock supports header state transition");
        child.MessageName = "Delete"; Check(child, false, "unlock cannot delete header");
        child.PrimaryEntityName = "a365_leavecashconversion"; child.MessageName = "Update"; Check(child, false, "unlock cannot change paid detail snapshots");
        child.PrimaryEntityName = "a365_leavecredittransaction"; Check(child, false, "unlock cannot change credit history");
        api.InputParameters["Request"] = "{\"command\":\"conversionMarkPaid\",\"year\":2026,\"operationId\":\"10000000-0000-0000-0000-000000000001\",\"version\":\"1\"}";
        child.MessageName = "Create"; Check(child, false, "payment rejects an unvalidated credit movement");
        child.MessageName = "Update"; Check(child, false, "payment cannot overwrite credit history");
        child.MessageName = "Delete"; Check(child, false, "payment cannot delete credit history");
        api.InputParameters["Request"] = "{\"command\":\"delete\"}";
        child.PrimaryEntityName = "a365_leave"; child.MessageName = "Delete"; Check(child, true, "validated source deletion");
        child.MessageName = "Update"; Check(child, false, "deletion cannot edit source values");
        child.PrimaryEntityName = "a365_leavecredittransaction"; Check(child, true, "deletion can detach original credit movements");
        child.MessageName = "Create"; Check(child, true, "deletion can create restoration receipt");
        child.MessageName = "Delete"; Check(child, false, "deletion cannot erase credit movements");
        child.PrimaryEntityName = "a365_leavecashconversion"; Check(child, false, "deletion cannot erase conversions");
        api.InputParameters["Request"] = "{\"command\":\"deletePreview\"}";
        child.PrimaryEntityName = "a365_leave"; Check(child, false, "deletion preview cannot mutate records");
        api.InputParameters["Request"] = "{\"command\":\"delete\"}";
        foreach (string entity in new[] { "a365_leavecredittransaction", "a365_leavecoordination" }) {
            child.PrimaryEntityName = entity;
            foreach (string message in new[] { "Create", "CreateMultiple", "Update", "UpdateMultiple" }) {
                child.MessageName = message; Check(child, true, "validated merged deletion pipeline " + entity + " " + message);
            }
            foreach (string message in new[] { "CreateMultiple", "UpdateMultiple" }) {
                var bulkDirect = Context(message, true); bulkDirect.PrimaryEntityName = entity;
                Check(bulkDirect, false, "direct bulk writes remain blocked " + entity + " " + message);
            }
        }
        child.PrimaryEntityName = "a365_leave";
        foreach (string message in new[] { "CreateMultiple", "UpdateMultiple" }) {
            child.MessageName = message; Check(child, false, "deletion cannot bulk create/edit sources");
        }
        api.InputParameters["Request"] = "{\"command\":\"deletePreview\"}";
        child.MessageName = "UpdateMultiple";
        foreach (string entity in new[] { "a365_leavecredittransaction", "a365_leavecoordination" }) {
            child.PrimaryEntityName = entity; Check(child, false, "preview cannot authorize bulk writes");
        }
        api.InputParameters["Request"] = "{\"command\":\"refreshBalances\"}";
        child.PrimaryEntityName = "a365_leavecredittransaction";
        foreach (string message in new[] { "Create", "CreateMultiple" }) { child.MessageName = message; Check(child, true, "reset can append credit adjustments"); }
        foreach (string message in new[] { "Update", "UpdateMultiple", "Delete" }) { child.MessageName = message; Check(child, false, "reset cannot rewrite credit history"); }
        child.PrimaryEntityName = "a365_leavecoordination";
        foreach (string message in new[] { "Create", "CreateMultiple", "Update", "UpdateMultiple" }) { child.MessageName = message; Check(child, true, "reset coordinates employee writes"); }
        child.PrimaryEntityName = "a365_leave"; child.MessageName = "Create"; Check(child, false, "reset cannot create Leave records");
        child.PrimaryEntityName = "a365_leavecashconversion"; child.MessageName = "Update"; Check(child, false, "refresh cannot modify conversion snapshots or limits");
        child.MessageName = "Delete"; Check(child, false, "reset cannot delete conversion records");
        api.InputParameters["Request"] = "{\"command\":\"refreshPreview\"}";
        child.PrimaryEntityName = "a365_leavecredittransaction"; Check(child, false, "reset preview cannot append credits");
        api.InputParameters["Request"] = "{\"command\":\"syncEmployee\"}";
        foreach (string entity in new[] { "a365_leavecredittransaction", "a365_leavecashconversion", "a365_leaveconversionyear", "a365_leavecoordination", "a365_leave" })
        foreach (string message in new[] { "Create", "CreateMultiple", "Update", "UpdateMultiple", "Delete" })
        {
            child.PrimaryEntityName = entity; child.MessageName = message;
            bool create = message == "Create" || message == "CreateMultiple";
            bool update = message == "Update" || message == "UpdateMultiple";
            bool allowed = entity == "a365_leavecoordination" ? create || update : entity == "a365_leaveconversionyear" ? update : entity == "a365_leavecredittransaction" || entity == "a365_leavecashconversion" ? create : false;
            Check(child, allowed, "sync write scope " + entity + " " + message);
        }
        foreach (string command in new[] { "autoPersonal", "autoAll", "autoRetry", "autoStep", "autoFail", "autoStatus", "recordRegularization" })
        foreach (string entity in new[] { "a365_leavecredittransaction", "a365_leavecashconversion", "a365_leaveconversionyear", "a365_leavecoordination", "a365_leave" })
        foreach (string message in new[] { "Create", "CreateMultiple", "Update", "UpdateMultiple", "Delete" })
        {
            api.InputParameters["Request"] = "{\"command\":\"" + command + "\"}";
            child.PrimaryEntityName = entity; child.MessageName = message;
            bool create = message == "Create" || message == "CreateMultiple";
            bool update = message == "Update" || message == "UpdateMultiple";
            bool allowed = command != "autoStatus" && ((entity == "a365_leavecoordination" && (create || update)) ||
                (entity == "a365_leavecredittransaction" && create && (command == "autoPersonal" || command == "autoStep" || command == "recordRegularization")));
            Check(child, allowed, "automatic credit write scope " + command + " " + entity + " " + message);
        }
        return 255;
    }

    public static void VerifyLegacyMarkerDependency()
    {
        // Read-only replay against the downloaded PRE-FIX DLL, never deployed.
        var api = Context("a365_LeaveCommand", true);
        var child = Context("Create", true);
        child.ParentContext = api;
        Check(child, false, "legacy DLL rejects valid ancestry without marker");
        api.SharedVariables["A365.ValidatedLeaveCommand"] = true;
        Check(child, true, "legacy DLL requires an extra parent snapshot marker");
    }
}
