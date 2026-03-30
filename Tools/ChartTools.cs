using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class ChartTools
{
    private readonly ICrmService _crm;
    public ChartTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all charts for an entity")]
    public async Task<string> GetCharts(
        [Description("Entity logical name (e.g., 'contact', 'opportunity')")] string entityLogicalName)
    {
        try
        {
            var results = await _crm.GetListAsync(
                $"savedqueryvisualizations?$filter=primaryentitytypecode eq '{entityLogicalName}'"
                + "&$select=savedqueryvisualizationid,name,description,isdefault&$orderby=name asc");

            if (results == null || results.Count == 0)
                return $"No charts found for '{entityLogicalName}'.";

            var lines = new List<string> { $"Found {results.Count} chart(s) for '{entityLogicalName}':\n" };
            foreach (var c in results)
            {
                lines.Add($"  Name    : {c["name"]}{(c["isdefault"]?.Value<bool>() == true ? " (DEFAULT)" : "")}");
                lines.Add($"  Desc    : {c["description"]}");
                lines.Add($"  ID      : {c["savedqueryvisualizationid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a chart for an entity. Supports bar, column, pie, line chart types.")]
    public async Task<string> CreateChart(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Chart name")] string chartName,
        [Description("Field to group by on the X-axis / legend (e.g., 'statuscode')")] string groupByField,
        [Description("Field to measure / aggregate (e.g., 'estimatedvalue'). Use 'count' to count records.")] string measureField,
        [Description("Aggregate function: count, sum, avg, min, max")] string aggregateFunction = "count",
        [Description("Chart type: bar, column, pie, line")] string chartType = "bar",
        [Description("Description (optional)")] string description = "")
    {
        try
        {
            var isCount = measureField.Equals("count", StringComparison.OrdinalIgnoreCase)
                       || aggregateFunction.Equals("count", StringComparison.OrdinalIgnoreCase);

            var actualMeasure = isCount ? groupByField : measureField;
            var actualFunc    = isCount ? "count" : aggregateFunction.ToLower();

            var dataDesc = BuildDataDescription(entityLogicalName, groupByField, actualMeasure, actualFunc);
            var presDesc  = BuildPresentation(chartName, chartType, groupByField, actualMeasure);

            var body = new JObject
            {
                ["name"]                    = chartName,
                ["description"]             = description,
                ["primaryentitytypecode"]   = entityLogicalName,
                ["datadescription"]         = dataDesc,
                ["presentationdescription"] = presDesc,
                ["isdefault"]               = false
            };

            var id = await _crm.PostAsync("savedqueryvisualizations", body);
            return $"Chart created!\nName   : {chartName}\nEntity : {entityLogicalName}\nType   : {chartType}\nID     : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Delete a chart by ID")]
    public async Task<string> DeleteChart(
        [Description("Chart ID (GUID)")] string chartId)
    {
        try
        {
            if (!Guid.TryParse(chartId, out var id)) return "Error: Invalid chart ID.";
            await _crm.DeleteAsync($"savedqueryvisualizations({id})");
            return $"Chart '{id}' deleted.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Helpers ???

    private static string BuildDataDescription(string entity, string groupBy, string measure, string func)
    {
        var measureAttr = func == "count"
            ? $@"<attribute groupby=""true"" alias=""groupby_{groupBy}"" name=""{groupBy}"" />"
            : $@"<attribute groupby=""true"" alias=""groupby_{groupBy}"" name=""{groupBy}"" />
             <attribute aggregate=""{func}"" alias=""aggregate_{measure}"" name=""{measure}"" />";

        return $@"<datadefinition>
  <fetchcollection>
    <fetch aggregate=""true"">
      <entity name=""{entity}"">
        {measureAttr}
        {(func == "count" ? $@"<attribute aggregate=""count"" alias=""aggregate_count"" name=""{groupBy}"" />" : "")}
      </entity>
    </fetch>
  </fetchcollection>
  <categorycollection>
    <category>
      <measurecollection>
        <measure alias=""{(func == "count" ? "aggregate_count" : $"aggregate_{measure}")}"" />
      </measurecollection>
    </category>
  </categorycollection>
</datadefinition>";
    }

    private static string BuildPresentation(string name, string chartType, string xField, string yField)
    {
        var seriesType = chartType.ToLower() switch
        {
            "pie"    => "Pie",
            "line"   => "Line",
            "column" => "Column",
            _        => "Bar"
        };

        return $@"<Chart Palette=""BrightPastel"">
  <Series>
    <Series Name=""{name}"" ChartType=""{seriesType}"" IsValueShownAsLabel=""true"" Color=""#4e9bde"" />
  </Series>
  <ChartAreas>
    <ChartArea Name=""Default"">
      <AxisX Title=""{xField}"" />
      <AxisY Title=""{yField}"" />
    </ChartArea>
  </ChartAreas>
  <Legends>
    <Legend Alignment=""Center"" LegendStyle=""Table"" Docking=""Bottom"" Name=""Default"" />
  </Legends>
  <Titles>
    <Title Alignment=""TopLeft"" Name=""{name}"" />
  </Titles>
</Chart>";
    }
}
