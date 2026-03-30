using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class MetadataTools
{
    private readonly ICrmService _crm;
    public MetadataTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get full entity schema including all fields")]
    public async Task<string> GetEntitySchema(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Include system fields?")] bool includeSystem = false)
    {
        try
        {
            var entity = await _crm.GetEntityDefinitionAsync(entityLogicalName);
            if (entity == null) return $"Entity '{entityLogicalName}' not found.";

            var lines = new List<string>
            {
                $"Entity: {entity["DisplayName"]?["UserLocalizedLabel"]?["Label"] ?? entityLogicalName}",
                $"Logical Name: {entity["LogicalName"]}",
                $"Schema Name: {entity["SchemaName"]}",
                $"Object Type Code: {entity["ObjectTypeCode"]}",
                $"Ownership: {entity["OwnershipType"]}",
                $"Primary Field: {entity["PrimaryNameAttribute"]}",
                $"MetadataId: {entity["MetadataId"]}",
                ""
            };

            var attrs = await _crm.GetEntityAttributesAsync(entityLogicalName);
            if (attrs != null)
            {
                var filtered = includeSystem
                    ? attrs
                    : new JArray(attrs.Where(a => a["IsCustomAttribute"]?.Value<bool>() == true));

                lines.Add($"Custom Fields ({filtered.Count}):");
                lines.Add($"{"Field",-40} {"Type",-25} {"Required",-12} {"Display Name"}");
                lines.Add(new string('-', 100));

                foreach (var attr in filtered.OrderBy(a => a["LogicalName"]?.ToString()))
                {
                    var logicalName = attr["LogicalName"]?.ToString() ?? "";
                    var type = attr["AttributeType"]?.ToString() ?? "";
                    var required = attr["RequiredLevel"]?["Value"]?.ToString() ?? "None";
                    var display = attr["DisplayName"]?["UserLocalizedLabel"]?["Label"]?.ToString() ?? "";
                    lines.Add($"{logicalName,-40} {type,-25} {required,-12} {display}");
                }
            }

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get all custom entities in CRM")]
    public async Task<string> GetAllCustomEntities()
    {
        try
        {
            var entities = await _crm.GetAllCustomEntitiesAsync();
            if (entities == null || entities.Count == 0)
                return "No custom entities found.";

            var lines = new List<string> { $"Found {entities.Count} custom entities:\n" };
            foreach (var e in entities.OrderBy(e => e["LogicalName"]?.ToString()))
            {
                var logicalName = e["LogicalName"]?.ToString() ?? "";
                var display = e["DisplayName"]?["UserLocalizedLabel"]?["Label"]?.ToString() ?? "";
                lines.Add($"  {logicalName} - {display} [MetadataId: {e["MetadataId"]}]");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get relationships for an entity")]
    public async Task<string> GetEntityRelationships(
        [Description("Entity logical name")] string entityLogicalName)
    {
        try
        {
            // Get 1:N relationships
            var oneToMany = await _crm.GetListAsync(
                $"EntityDefinitions(LogicalName='{entityLogicalName}')/OneToManyRelationships?$filter=IsCustomRelationship eq true&$select=SchemaName,ReferencingEntity,ReferencingAttribute");

            // Get N:1 relationships
            var manyToOne = await _crm.GetListAsync(
                $"EntityDefinitions(LogicalName='{entityLogicalName}')/ManyToOneRelationships?$filter=IsCustomRelationship eq true&$select=SchemaName,ReferencedEntity,ReferencingAttribute");

            var lines = new List<string>();

            if (oneToMany != null && oneToMany.Count > 0)
            {
                lines.Add($"One-to-Many ({entityLogicalName} is parent) [{oneToMany.Count}]:");
                foreach (var rel in oneToMany)
                    lines.Add($"  {rel["SchemaName"]}: → {rel["ReferencingEntity"]} (lookup: {rel["ReferencingAttribute"]})");
                lines.Add("");
            }

            if (manyToOne != null && manyToOne.Count > 0)
            {
                lines.Add($"Many-to-One ({entityLogicalName} has lookup) [{manyToOne.Count}]:");
                foreach (var rel in manyToOne)
                    lines.Add($"  {rel["SchemaName"]}: .{rel["ReferencingAttribute"]} → {rel["ReferencedEntity"]}");
            }

            return lines.Count == 0
                ? $"No custom relationships found for '{entityLogicalName}'."
                : string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get entities in a specific solution")]
    public async Task<string> GetSolutionEntities(
        [Description("Solution unique name")] string solutionUniqueName)
    {
        try
        {
            var components = await _crm.GetListAsync(
                $"solutioncomponents?$filter=componenttype eq 1&$select=objectid&$expand=solutionid($filter=uniquename eq '{solutionUniqueName}')");

            if (components == null || components.Count == 0)
                return $"No entities in solution '{solutionUniqueName}'.";

            var lines = new List<string> { $"Entities in solution '{solutionUniqueName}':" };
            foreach (var comp in components)
            {
                var objectId = comp["objectid"]?.ToString() ?? "";
                lines.Add($"  - MetadataId: {objectId}");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Execute a raw OData GET request against the Web API")]
    public async Task<string> ExecuteWebApiGet(
        [Description("Relative URL path (e.g., 'accounts?$top=5&$select=name')")] string relativeUrl)
    {
        try
        {
            var result = await _crm.GetAsync(relativeUrl);
            return result?.ToString(Newtonsoft.Json.Formatting.Indented) ?? "No result.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Execute a raw OData POST request against the Web API")]
    public async Task<string> ExecuteWebApiPost(
        [Description("Relative URL path")] string relativeUrl,
        [Description("JSON body")] string bodyJson)
    {
        try
        {
            var body = JObject.Parse(bodyJson);
            var result = await _crm.PostAsync(relativeUrl, body);
            return $"POST completed. Result: {result ?? "OK"}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}
