using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class PluginTools
{
    private readonly ICrmService _crm;
    public PluginTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all registered plugin assemblies")]
    public async Task<string> GetPluginAssemblies(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "")
    {
        try
        {
            var filter = "ismanaged eq false";
            if (!string.IsNullOrWhiteSpace(nameFilter))
                filter += $" and contains(name,'{nameFilter}')";

            var results = await _crm.GetListAsync(
                $"pluginassemblies?$filter={filter}"
                + "&$select=pluginassemblyid,name,version,isolationmode,sourcetype"
                + "&$orderby=name asc&$top=50");

            if (results == null || results.Count == 0) return "No plugin assemblies found.";

            var lines = new List<string> { $"Found {results.Count} assembly(ies):\n" };
            foreach (var a in results)
            {
                lines.Add($"  Name      : {a["name"]}");
                lines.Add($"  Version   : {a["version"]}");
                lines.Add($"  Isolation : {(a["isolationmode"]?.ToString() == "2" ? "Sandbox" : "None")}");
                lines.Add($"  ID        : {a["pluginassemblyid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Get all plugin types (classes) inside a plugin assembly")]
    public async Task<string> GetPluginTypes(
        [Description("Plugin assembly ID (GUID)")] string assemblyId)
    {
        try
        {
            if (!Guid.TryParse(assemblyId, out var id)) return "Error: Invalid assembly ID.";

            var results = await _crm.GetListAsync(
                $"plugintypes?$filter=pluginassemblyid/pluginassemblyid eq {id}"
                + "&$select=plugintypeid,name,typename&$orderby=name asc");

            if (results == null || results.Count == 0)
                return $"No plugin types in assembly '{id}'.";

            var lines = new List<string> { $"Found {results.Count} plugin type(s):\n" };
            foreach (var t in results)
            {
                lines.Add($"  Name     : {t["name"]}");
                lines.Add($"  TypeName : {t["typename"]}");
                lines.Add($"  ID       : {t["plugintypeid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Get all plugin steps registered for a plugin type")]
    public async Task<string> GetPluginSteps(
        [Description("Plugin type ID (GUID) from get_plugin_types")] string pluginTypeId)
    {
        try
        {
            if (!Guid.TryParse(pluginTypeId, out var id)) return "Error: Invalid plugin type ID.";

            var results = await _crm.GetListAsync(
                $"sdkmessageprocessingsteps?$filter=plugintypeid/plugintypeid eq {id}"
                + "&$select=sdkmessageprocessingstepid,name,stage,mode,rank,statecode"
                + "&$orderby=name asc");

            if (results == null || results.Count == 0)
                return $"No steps found for plugin type '{id}'.";

            var lines = new List<string> { $"Found {results.Count} step(s):\n" };
            foreach (var s in results)
            {
                var stage = s["stage"]?.ToString() switch
                {
                    "10" => "PreValidation",
                    "20" => "PreOperation",
                    "40" => "PostOperation",
                    _    => s["stage"]?.ToString() ?? ""
                };
                lines.Add($"  Name  : {s["name"]}");
                lines.Add($"  Stage : {stage}  Mode: {(s["mode"]?.ToString() == "1" ? "Async" : "Sync")}  Rank: {s["rank"]}");
                lines.Add($"  State : {(s["statecode"]?.ToString() == "0" ? "Enabled" : "Disabled")}");
                lines.Add($"  ID    : {s["sdkmessageprocessingstepid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Register a plugin assembly from a Base64-encoded .dll file")]
    public async Task<string> RegisterPluginAssembly(
        [Description("Assembly name (e.g., 'MyCompany.Plugins')")] string name,
        [Description("Assembly version (e.g., '1.0.0.0')")] string version,
        [Description("Base64-encoded content of the compiled .dll file")] string base64Content,
        [Description("Public key token of the signed assembly (leave empty for unsigned)")] string publicKeyToken = "",
        [Description("Isolation mode: Sandbox (recommended) or None")] string isolationMode = "Sandbox")
    {
        try
        {
            var body = new JObject
            {
                ["name"]          = name,
                ["version"]       = version,
                ["content"]       = base64Content,
                ["publickeytoken"]= publicKeyToken,
                ["isolationmode"] = isolationMode == "Sandbox" ? 2 : 1,
                ["sourcetype"]    = 0  // 0 = Database
            };

            var id = await _crm.PostAsync("pluginassemblies", body);
            return $"Plugin assembly registered!\nName    : {name}\nVersion : {version}\nID      : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Register a plugin step (SDK message processing step)")]
    public async Task<string> RegisterPluginStep(
        [Description("Plugin type ID (GUID) from get_plugin_types")] string pluginTypeId,
        [Description("SDK message (e.g., 'Create', 'Update', 'Delete', 'Retrieve')")] string messageName,
        [Description("Primary entity logical name (e.g., 'contact'). Use 'none' for global.")] string entityLogicalName,
        [Description("Stage: PreValidation, PreOperation, PostOperation")] string stage = "PostOperation",
        [Description("Mode: Sync or Async")] string mode = "Sync",
        [Description("Step display name (leave empty to auto-generate)")] string stepName = "",
        [Description("Execution rank (lower = runs first)")] int rank = 1,
        [Description("Comma-separated field names to filter on (leave empty for all)")] string filteringAttributes = "")
    {
        try
        {
            if (!Guid.TryParse(pluginTypeId, out _)) return "Error: Invalid plugin type ID.";

            // Resolve SDK message ID
            var msgs = await _crm.GetListAsync(
                $"sdkmessages?$filter=name eq '{messageName}'&$select=sdkmessageid");
            if (msgs == null || msgs.Count == 0)
                return $"Error: SDK message '{messageName}' not found.";
            var messageId = msgs[0]["sdkmessageid"]!.ToString();

            // Resolve message filter for the entity
            string? filterId = null;
            if (!entityLogicalName.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                var flt = await _crm.GetListAsync(
                    $"sdkmessagefilters?$filter=sdkmessageid/sdkmessageid eq {messageId}"
                    + $" and primaryobjecttypecode eq '{entityLogicalName}'"
                    + "&$select=sdkmessagefilterid");
                filterId = flt?.FirstOrDefault()?["sdkmessagefilterid"]?.ToString();
            }

            var stageCode = stage switch
            {
                "PreValidation" => 10,
                "PreOperation"  => 20,
                _               => 40
            };

            var name = string.IsNullOrWhiteSpace(stepName)
                ? $"{messageName}_{entityLogicalName}_{stage}"
                : stepName;

            var body = new JObject
            {
                ["name"]       = name,
                ["rank"]       = rank,
                ["stage"]      = stageCode,
                ["mode"]       = mode == "Async" ? 1 : 0,
                ["statecode"]  = 0,
                ["statuscode"] = 1,
                ["plugintypeid@odata.bind"] = $"plugintypes({pluginTypeId})",
                ["sdkmessageid@odata.bind"] = $"sdkmessages({messageId})"
            };

            if (!string.IsNullOrWhiteSpace(filterId))
                body["sdkmessagefilterid@odata.bind"] = $"sdkmessagefilters({filterId})";

            if (!string.IsNullOrWhiteSpace(filteringAttributes))
                body["filteringattributes"] = filteringAttributes;

            var id = await _crm.PostAsync("sdkmessageprocessingsteps", body);
            return $"Plugin step registered!\nName    : {name}\nMessage : {messageName}\nEntity  : {entityLogicalName}\nStage   : {stage}  Mode: {mode}\nID      : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Enable or disable a plugin step")]
    public async Task<string> SetPluginStepState(
        [Description("Plugin step ID (GUID)")] string stepId,
        [Description("True to enable, false to disable")] bool enabled)
    {
        try
        {
            if (!Guid.TryParse(stepId, out var id)) return "Error: Invalid step ID.";
            await _crm.PatchAsync($"sdkmessageprocessingsteps({id})", new JObject
            {
                ["statecode"]  = enabled ? 0 : 1,
                ["statuscode"] = enabled ? 1 : 2
            });
            return $"Plugin step '{id}' {(enabled ? "enabled" : "disabled")}.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }
}
