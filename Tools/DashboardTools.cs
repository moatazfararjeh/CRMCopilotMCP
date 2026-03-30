using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class DashboardTools
{
    private readonly ICrmService _crm;
    public DashboardTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all system dashboards")]
    public async Task<string> GetDashboards(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "")
    {
        try
        {
            var filter = "type eq 0 and objecttypecode eq 'none'";
            if (!string.IsNullOrWhiteSpace(nameFilter))
                filter += $" and contains(name,'{nameFilter}')";

            var results = await _crm.GetListAsync(
                $"systemforms?$filter={filter}"
                + "&$select=formid,name,description,isdefault&$orderby=name asc");

            if (results == null || results.Count == 0) return "No dashboards found.";

            var lines = new List<string> { $"Found {results.Count} dashboard(s):\n" };
            foreach (var d in results)
            {
                lines.Add($"  Name : {d["name"]}{(d["isdefault"]?.Value<bool>() == true ? " (DEFAULT)" : "")}");
                lines.Add($"  Desc : {d["description"]}");
                lines.Add($"  ID   : {d["formid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a system dashboard with an optional grid and/or chart component")]
    public async Task<string> CreateDashboard(
        [Description("Dashboard name")] string name,
        [Description("Entity logical name for the grid (e.g., 'contact')")] string gridEntity = "",
        [Description("View ID (GUID) to use in the grid — leave empty to skip grid")] string viewId = "",
        [Description("Chart ID (GUID) to embed — leave empty to skip chart")] string chartId = "",
        [Description("Description (optional)")] string description = "")
    {
        try
        {
            var formXml = BuildDashboardXml(name, gridEntity, viewId, chartId);

            var body = new JObject
            {
                ["name"]          = name,
                ["description"]   = description,
                ["objecttypecode"]= "none",
                ["type"]          = 0,
                ["formxml"]       = formXml,
                ["isdefault"]     = false
            };

            var id = await _crm.PostAsync("systemforms", body);
            return $"Dashboard created!\nName : {name}\nID   : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Delete a dashboard by ID")]
    public async Task<string> DeleteDashboard(
        [Description("Dashboard ID (GUID)")] string dashboardId)
    {
        try
        {
            if (!Guid.TryParse(dashboardId, out var id)) return "Error: Invalid dashboard ID.";
            await _crm.DeleteAsync($"systemforms({id})");
            return $"Dashboard '{id}' deleted.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Helper ???
    private static string BuildDashboardXml(string name, string entity, string viewId, string chartId)
    {
        var cells = new System.Text.StringBuilder();

        if (!string.IsNullOrWhiteSpace(viewId) && !string.IsNullOrWhiteSpace(entity))
        {
            cells.Append($@"<cell colspan=""1"" rowspan=""6"" showlabel=""false"" id=""{Guid.NewGuid():B}"">
    <labels><label description=""{name} List"" languagecode=""1033"" /></labels>
    <control id=""grid_{entity}"" classid=""{{E7A81278-8635-4d9e-8D4D-59480B391C5B}}"" uniqueid=""{Guid.NewGuid():B}"">
      <parameters>
        <ViewId>{{{viewId}}}</ViewId>
        <ViewIds>{{{viewId}}}</ViewIds>
        <TargetEntityType>{entity}</TargetEntityType>
        <AutoExpand>Fixed</AutoExpand>
        <EnableQuickFind>false</EnableQuickFind>
        <EnableViewPicker>true</EnableViewPicker>
        <ChartGridMode>Grid</ChartGridMode>
        <RecordsPerPage>12</RecordsPerPage>
      </parameters>
    </control>
  </cell>");
        }

        if (!string.IsNullOrWhiteSpace(chartId) && !string.IsNullOrWhiteSpace(entity))
        {
            cells.Append($@"<cell colspan=""1"" rowspan=""6"" showlabel=""false"" id=""{Guid.NewGuid():B}"">
    <labels><label description=""{name} Chart"" languagecode=""1033"" /></labels>
    <control id=""chart_{entity}"" classid=""{{E7A81278-8635-4d9e-8D4D-59480B391C5B}}"" uniqueid=""{Guid.NewGuid():B}"">
      <parameters>
        <VisualizationId>{{{chartId}}}</VisualizationId>
        <TargetEntityType>{entity}</TargetEntityType>
        <ChartGridMode>Chart</ChartGridMode>
      </parameters>
    </control>
  </cell>");
        }

        return $@"<form>
  <tabs>
    <tab name=""dashboardTab"" id=""{Guid.NewGuid():B}"" IsUserDefined=""0"" locklevel=""0"" showlabel=""false"" expanded=""true"">
      <columns>
        <column width=""100%"">
          <sections>
            <section name=""dashboardSection"" showlabel=""false"" showbar=""false"" columns=""2"" id=""{Guid.NewGuid():B}"">
              <rows>
                <row>{cells}</row>
              </rows>
            </section>
          </sections>
        </column>
      </columns>
    </tab>
  </tabs>
</form>";
    }
}
