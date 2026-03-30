using System.ComponentModel;
using System.Xml.Linq;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class ViewTools
{
    private readonly ICrmService _crm;
    public ViewTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all views for an entity")]
    public async Task<string> GetViews(
        [Description("Entity logical name")] string entityLogicalName)
    {
        try
        {
            var views = await _crm.GetViewsAsync(entityLogicalName);
            if (views == null || views.Count == 0)
                return $"No views found for '{entityLogicalName}'.";

            var lines = new List<string> { $"Found {views.Count} views:" };
            foreach (var v in views)
            {
                var id = v["savedqueryid"]?.ToString() ?? "";
                var name = v["name"]?.ToString() ?? "";
                var isDefault = v["isdefault"]?.Value<bool>() == true;
                lines.Add($"  - {name} [ID: {id}]{(isDefault ? " (DEFAULT)" : "")}");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get view details including columns and FetchXML")]
    public async Task<string> GetViewDetails(
        [Description("View ID (GUID)")] string viewId)
    {
        try
        {
            if (!Guid.TryParse(viewId, out var vid))
                return "Error: Invalid view ID.";

            var view = await _crm.GetViewAsync(vid);
            if (view == null) return "Error: View not found.";

            var name = view["name"]?.ToString() ?? "";
            var fetchXml = view["fetchxml"]?.ToString() ?? "";
            var layoutXml = view["layoutxml"]?.ToString() ?? "";

            var lines = new List<string> { $"View: {name} [ID: {viewId}]" };

            if (!string.IsNullOrEmpty(layoutXml))
            {
                var layout = XDocument.Parse(layoutXml);
                var cells = layout.Descendants("cell").ToList();
                lines.Add($"\nColumns ({cells.Count}):");
                foreach (var cell in cells)
                    lines.Add($"  - {cell.Attribute("name")?.Value} (width={cell.Attribute("width")?.Value})");
            }

            if (!string.IsNullOrEmpty(fetchXml))
                lines.Add($"\nFetchXML:\n{XDocument.Parse(fetchXml).ToString(SaveOptions.None)}");

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a new system view with FetchXML and columns")]
    public async Task<string> CreateView(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("View name")] string viewName,
        [Description("FetchXML query")] string fetchXml,
        [Description("Comma-separated column names")] string columns,
        [Description("Comma-separated column widths in pixels")] string columnWidths = "",
        [Description("Is default view?")] bool isDefault = false)
    {
        try
        {
            var colNames = columns.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var colWidthArr = columnWidths.Split(',', StringSplitOptions.RemoveEmptyEntries);

            var row = new XElement("row", new XAttribute("name", "result"), new XAttribute("id", entityLogicalName + "id"));
            for (int i = 0; i < colNames.Length; i++)
            {
                var width = (i < colWidthArr.Length && int.TryParse(colWidthArr[i].Trim(), out var w)) ? w : 150;
                row.Add(new XElement("cell", new XAttribute("name", colNames[i].Trim()), new XAttribute("width", width)));
            }

            var layoutXml = new XElement("grid",
                new XAttribute("name", "resultset"), new XAttribute("object", "1"),
                new XAttribute("jump", colNames.FirstOrDefault()?.Trim() ?? ""),
                new XAttribute("select", "1"), new XAttribute("icon", "1"), new XAttribute("preview", "1"),
                row);

            var body = new JObject
            {
                ["name"] = viewName,
                ["returnedtypecode"] = entityLogicalName,
                ["fetchxml"] = fetchXml,
                ["layoutxml"] = layoutXml.ToString(SaveOptions.DisableFormatting),
                ["querytype"] = 0,
                ["isdefault"] = isDefault
            };

            var id = await _crm.CreateViewAsync(body);
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"View '{viewName}' created. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Update the FetchXML of an existing view")]
    public async Task<string> UpdateViewFetchXml(
        [Description("View ID (GUID)")] string viewId,
        [Description("Entity logical name")] string entityLogicalName,
        [Description("New FetchXML")] string fetchXml)
    {
        try
        {
            if (!Guid.TryParse(viewId, out var vid)) return "Error: Invalid view ID.";
            await _crm.UpdateViewAsync(vid, new JObject { ["fetchxml"] = fetchXml });
            await _crm.PublishEntityAsync(entityLogicalName);
            return "View FetchXML updated.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}
