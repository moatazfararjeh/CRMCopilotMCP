using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class OptionSetTools
{
    private readonly ICrmService _crm;
    public OptionSetTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all global option sets in CRM")]
    public async Task<string> GetGlobalOptionSets(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "")
    {
        try
        {
            var results = await _crm.GetListAsync(
                "GlobalOptionSetDefinitions?$select=Name,DisplayName,OptionSetType,MetadataId");

            if (results == null || results.Count == 0) return "No global option sets found.";

            var filtered = string.IsNullOrWhiteSpace(nameFilter) ? results
                : new JArray(results.Where(r =>
                    (r["Name"]?.ToString() ?? "").Contains(nameFilter, StringComparison.OrdinalIgnoreCase)));

            if (filtered.Count == 0) return $"No global option sets matching '{nameFilter}'.";

            var lines = new List<string> { $"Found {filtered.Count} global option set(s):\n" };
            foreach (var os in filtered)
            {
                var label = os["DisplayName"]?["UserLocalizedLabel"]?["Label"]?.ToString()
                          ?? os["Name"]?.ToString() ?? "";
                lines.Add($"  Name    : {os["Name"]}");
                lines.Add($"  Display : {label}");
                lines.Add($"  ID      : {os["MetadataId"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Get all options (value + label) of a global option set")]
    public async Task<string> GetGlobalOptionSetValues(
        [Description("Global option set schema name (e.g., 'ntw_priority')")] string optionSetName)
    {
        try
        {
            var result = await _crm.GetAsync(
                $"GlobalOptionSetDefinitions(Name='{optionSetName}')?$select=Name,Options");
            if (result == null) return $"Option set '{optionSetName}' not found.";

            var opts = result["Options"] as JArray;
            if (opts == null || opts.Count == 0) return $"'{optionSetName}' has no options.";

            var lines = new List<string> { $"Option set '{optionSetName}' — {opts.Count} options:\n" };
            foreach (var o in opts)
            {
                var label = o["Label"]?["UserLocalizedLabel"]?["Label"]?.ToString() ?? "";
                lines.Add($"  {o["Value"]} = {label}");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a new global option set with initial options")]
    public async Task<string> CreateGlobalOptionSet(
        [Description("Schema name with prefix (e.g., 'ntw_priority')")] string schemaName,
        [Description("Display name")] string displayName,
        [Description("Comma-separated option labels (e.g., 'Low,Medium,High')")] string options,
        [Description("Starting integer value (default 100000000)")] int startValue = 100000000)
    {
        try
        {
            var labels = options.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var arr = new JArray();
            for (int i = 0; i < labels.Length; i++)
                arr.Add(new JObject
                {
                    ["Value"] = startValue + i,
                    ["Label"] = MakeLabel(labels[i].Trim()),
                    ["Description"] = MakeLabel("")
                });

            var body = new JObject
            {
                ["@odata.type"]  = "Microsoft.Dynamics.CRM.OptionSetMetadata",
                ["Name"]         = schemaName,
                ["DisplayName"]  = MakeLabel(displayName),
                ["Description"]  = MakeLabel(""),
                ["IsGlobal"]     = true,
                ["OptionSetType"]= "Picklist",
                ["Options"]      = arr
            };

            var id = await _crm.PostAsync("GlobalOptionSetDefinitions", body);
            return $"Global option set created!\nName    : {schemaName}\nOptions : {labels.Length}\nID      : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Add a new option to an existing global option set")]
    public async Task<string> AddOptionToGlobalOptionSet(
        [Description("Global option set schema name")] string optionSetName,
        [Description("Label for the new option")] string label,
        [Description("Integer value (leave 0 to auto-assign next available)")] int value = 0)
    {
        try
        {
            if (value == 0)
            {
                var cur = await _crm.GetAsync(
                    $"GlobalOptionSetDefinitions(Name='{optionSetName}')?$select=Options");
                var existing = cur?["Options"] as JArray;
                var maxVal = existing?.Max(o => o["Value"]?.Value<int>() ?? 0) ?? 100000000;
                value = maxVal + 1;
            }

            var body = new JObject
            {
                ["OptionSetName"] = optionSetName,
                ["Value"]         = value,
                ["Label"]         = MakeLabel(label),
                ["Description"]   = MakeLabel("")
            };

            await _crm.PostAsync("InsertOptionValue", body);
            await _crm.PublishAllCustomizationsAsync();
            return $"Option '{label}' (value={value}) added to '{optionSetName}'.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a picklist field on an entity that binds to an existing global option set")]
    public async Task<string> CreateGlobalOptionSetField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name (e.g., 'ntw_priority')")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Global option set schema name to bind")] string globalOptionSetName,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"]   = "Microsoft.Dynamics.CRM.PicklistAttributeMetadata",
                ["SchemaName"]    = fieldSchemaName,
                ["DisplayName"]   = MakeLabel(displayName),
                ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" },
                ["OptionSet"]     = new JObject
                {
                    ["@odata.type"]   = "Microsoft.Dynamics.CRM.OptionSetMetadata",
                    ["Name"]          = globalOptionSetName,
                    ["IsGlobal"]      = true,
                    ["OptionSetType"] = "Picklist"
                }
            };

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"Field '{fieldSchemaName}' bound to global option set '{globalOptionSetName}' on '{entityLogicalName}'. ID: {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Helper ???
    private static JObject MakeLabel(string text) => new JObject
    {
        ["@odata.type"] = "Microsoft.Dynamics.CRM.Label",
        ["LocalizedLabels"] = new JArray
        {
            new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.LocalizedLabel",
                ["Label"]       = text,
                ["LanguageCode"]= 1033
            }
        }
    };
}
