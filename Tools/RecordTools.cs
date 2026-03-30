using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class RecordTools
{
    private readonly ICrmService _crm;
    public RecordTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Create a new record. Fields are provided as JSON object.")]
    public async Task<string> CreateRecord(
        [Description("Entity set name (plural, e.g., 'contacts', 'incidents', 'ntw_prisons')")] string entitySetName,
        [Description("JSON object with field values")] string fieldsJson)
    {
        try
        {
            var body = JObject.Parse(fieldsJson);
            var id = await _crm.PostAsync(entitySetName, body);
            return $"Record created. Entity: {entitySetName}, ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Update an existing record")]
    public async Task<string> UpdateRecord(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("Record ID (GUID)")] string recordId,
        [Description("JSON object with fields to update")] string fieldsJson)
    {
        try
        {
            if (!Guid.TryParse(recordId, out var id)) return "Error: Invalid record ID.";
            var body = JObject.Parse(fieldsJson);
            await _crm.PatchAsync($"{entitySetName}({id})", body);
            return $"Record updated. Entity: {entitySetName}, ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Delete a record")]
    public async Task<string> DeleteRecord(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("Record ID (GUID)")] string recordId)
    {
        try
        {
            if (!Guid.TryParse(recordId, out var id)) return "Error: Invalid record ID.";
            await _crm.DeleteAsync($"{entitySetName}({id})");
            return $"Record deleted. Entity: {entitySetName}, ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get a single record by ID")]
    public async Task<string> GetRecord(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("Record ID (GUID)")] string recordId,
        [Description("Comma-separated columns to select (leave empty for all)")] string select = "")
    {
        try
        {
            if (!Guid.TryParse(recordId, out var id)) return "Error: Invalid record ID.";
            var url = $"{entitySetName}({id})";
            if (!string.IsNullOrEmpty(select))
                url += $"?$select={select}";

            var result = await _crm.GetAsync(url);
            return result?.ToString(Newtonsoft.Json.Formatting.Indented) ?? "Record not found.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Query records with OData filter, select, and top")]
    public async Task<string> GetRecords(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("OData $select (comma-separated columns)")] string select = "",
        [Description("OData $filter expression")] string filter = "",
        [Description("OData $orderby expression")] string orderby = "",
        [Description("Maximum records to return")] int top = 50)
    {
        try
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(select)) parts.Add($"$select={select}");
            if (!string.IsNullOrEmpty(filter)) parts.Add($"$filter={filter}");
            if (!string.IsNullOrEmpty(orderby)) parts.Add($"$orderby={orderby}");
            parts.Add($"$top={top}");

            var url = $"{entitySetName}?{string.Join("&", parts)}";
            var results = await _crm.GetListAsync(url);

            if (results == null || results.Count == 0)
                return $"No records found in '{entitySetName}'.";

            var lines = new List<string> { $"Found {results.Count} records:\n" };
            foreach (var record in results)
            {
                lines.Add(((JObject)record).ToString(Newtonsoft.Json.Formatting.Indented));
                lines.Add("---");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Query records using FetchXML")]
    public async Task<string> GetRecordsByFetchXml(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("FetchXML query string")] string fetchXml)
    {
        try
        {
            var encodedFetch = Uri.EscapeDataString(fetchXml);
            var results = await _crm.GetListAsync($"{entitySetName}?fetchXml={encodedFetch}");

            if (results == null || results.Count == 0)
                return "No records found.";

            var lines = new List<string> { $"Found {results.Count} records:\n" };
            foreach (var record in results)
            {
                lines.Add(((JObject)record).ToString(Newtonsoft.Json.Formatting.Indented));
                lines.Add("---");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create multiple records in bulk")]
    public async Task<string> CreateRecordsBulk(
        [Description("Entity set name (plural)")] string entitySetName,
        [Description("JSON array of objects")] string recordsJson)
    {
        try
        {
            var records = JArray.Parse(recordsJson);
            var created = new List<string>();

            foreach (JObject record in records)
            {
                var id = await _crm.PostAsync(entitySetName, record);
                created.Add($"  - ID: {id}");
            }

            return $"Created {created.Count} records in '{entitySetName}':\n" + string.Join("\n", created);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}
