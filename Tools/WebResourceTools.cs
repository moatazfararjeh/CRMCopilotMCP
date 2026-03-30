using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class WebResourceTools
{
    private readonly ICrmService _crm;
    public WebResourceTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get web resources filtered by name or type")]
    public async Task<string> GetWebResources(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "",
        [Description("Type: JS, HTML, CSS, PNG, JPG, GIF, XML, SVG, ICO (leave empty for all)")] string typeFilter = "",
        [Description("Max records")] int top = 50)
    {
        try
        {
            var filters = new List<string> { "ismanaged eq false" };
            if (!string.IsNullOrWhiteSpace(nameFilter))
                filters.Add($"contains(name,'{nameFilter}')");
            if (!string.IsNullOrWhiteSpace(typeFilter))
            {
                var tc = TypeCode(typeFilter);
                if (tc > 0) filters.Add($"webresourcetype eq {tc}");
            }

            var url = $"webresourceset?$filter={string.Join(" and ", filters)}"
                    + "&$select=webresourceid,name,displayname,webresourcetype"
                    + $"&$orderby=name asc&$top={top}";

            var results = await _crm.GetListAsync(url);
            if (results == null || results.Count == 0) return "No web resources found.";

            var lines = new List<string> { $"Found {results.Count} web resource(s):\n" };
            foreach (var wr in results)
            {
                lines.Add($"  Name    : {wr["name"]}");
                lines.Add($"  Display : {wr["displayname"]}");
                lines.Add($"  Type    : {TypeLabel(wr["webresourcetype"]?.ToString() ?? "")}");
                lines.Add($"  ID      : {wr["webresourceid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Get the full source code of a JS / HTML / CSS web resource by ID")]
    public async Task<string> GetWebResourceContent(
        [Description("Web resource ID (GUID)")] string webResourceId)
    {
        try
        {
            if (!Guid.TryParse(webResourceId, out var id))
                return "Error: Invalid web resource ID.";

            var result = await _crm.GetAsync(
                $"webresourceset({id})?$select=name,webresourcetype,content");
            if (result == null) return "Web resource not found.";

            var tc = result["webresourcetype"]?.Value<int>() ?? 0;
            if (!IsText(tc))
                return $"'{result["name"]}' is binary — content not shown.";

            var text = System.Text.Encoding.UTF8.GetString(
                Convert.FromBase64String(result["content"]?.ToString() ?? ""));
            return $"// {result["name"]} ({TypeLabel(tc.ToString())})\n\n{text}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a new web resource (JS, HTML, CSS, image). Pass JS/HTML/CSS as plain text; images as Base64.")]
    public async Task<string> CreateWebResource(
        [Description("Unique name with publisher prefix, including extension (e.g. 'ntw_MyScript.js')")] string name,
        [Description("Display name shown in CRM")] string displayName,
        [Description("Type: JS, HTML, CSS, PNG, JPG, GIF, XML, SVG, ICO")] string type,
        [Description("File content — plain text for JS/HTML/CSS, Base64 string for images")] string content,
        [Description("Description (optional)")] string description = "",
        [Description("Solution unique name to add resource to (optional)")] string solutionName = "")
    {
        try
        {
            var tc = TypeCode(type);
            if (tc == 0)
                return $"Error: Unknown type '{type}'. Supported: JS, HTML, CSS, PNG, JPG, GIF, XML, SVG, ICO";

            var base64 = IsText(tc)
                ? Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(content))
                : content;

            var body = new JObject
            {
                ["name"]            = name,
                ["displayname"]     = displayName,
                ["description"]     = description,
                ["webresourcetype"] = tc,
                ["content"]         = base64
            };

            var id = await _crm.PostAsync("webresourceset", body);

            if (!string.IsNullOrWhiteSpace(solutionName) && Guid.TryParse(id, out var wrGuid))
                await _crm.AddComponentToSolutionAsync(solutionName, 61, wrGuid);

            await _crm.PublishAllCustomizationsAsync();

            return $"Web resource created and published!\nName    : {name}\nType    : {type.ToUpper()}\nID      : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Update the content and/or display name of an existing web resource")]
    public async Task<string> UpdateWebResource(
        [Description("Web resource ID (GUID)")] string webResourceId,
        [Description("New content — plain text for JS/HTML/CSS, Base64 for images")] string content,
        [Description("New display name (leave empty to keep current)")] string displayName = "")
    {
        try
        {
            if (!Guid.TryParse(webResourceId, out var id))
                return "Error: Invalid web resource ID.";

            var current = await _crm.GetAsync(
                $"webresourceset({id})?$select=webresourcetype,name");
            var tc = current?["webresourcetype"]?.Value<int>() ?? 3;

            var base64 = IsText(tc)
                ? Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(content))
                : content;

            var patch = new JObject { ["content"] = base64 };
            if (!string.IsNullOrWhiteSpace(displayName))
                patch["displayname"] = displayName;

            await _crm.PatchAsync($"webresourceset({id})", patch);
            await _crm.PublishAllCustomizationsAsync();

            return $"Web resource '{current?["name"]}' updated and published.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Delete a web resource by ID")]
    public async Task<string> DeleteWebResource(
        [Description("Web resource ID (GUID)")] string webResourceId)
    {
        try
        {
            if (!Guid.TryParse(webResourceId, out var id))
                return "Error: Invalid web resource ID.";
            await _crm.DeleteAsync($"webresourceset({id})");
            return $"Web resource '{id}' deleted.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Helpers ???
    private static int TypeCode(string t) => t.ToUpperInvariant() switch
    {
        "HTML" => 1, "CSS" => 2,  "JS"  => 3,  "XML" => 4,
        "PNG"  => 5, "JPG" => 6,  "GIF" => 7,  "XAP" => 8,
        "XSL"  => 9, "ICO" => 10, "SVG" => 11, "RESX"=> 12,
        _ => 0
    };

    private static string TypeLabel(string c) => c switch
    {
        "1" => "HTML", "2" => "CSS",  "3"  => "JS",   "4"  => "XML",
        "5" => "PNG",  "6" => "JPG",  "7"  => "GIF",  "8"  => "XAP",
        "9" => "XSL",  "10"=> "ICO",  "11" => "SVG",  "12" => "RESX",
        _ => $"Type{c}"
    };

    private static bool IsText(int t) => t is 1 or 2 or 3 or 4 or 9 or 11 or 12;
}
