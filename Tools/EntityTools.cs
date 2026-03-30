using System.ComponentModel;
using System.Text;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class EntityTools
{
    private readonly ICrmService _crm;
    public EntityTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Create a new custom entity in CRM")]
    public async Task<string> CreateEntity(
        [Description("Entity schema name with prefix (e.g., 'ntw_exitreason')")] string schemaName,
        [Description("Display name (e.g., 'Exit Reason')")] string displayName,
        [Description("Plural display name (e.g., 'Exit Reasons')")] string pluralName,
        [Description("Description")] string description = "",
        [Description("Primary field display name")] string primaryFieldDisplayName = "Name",
        [Description("Primary field schema name")] string primaryFieldSchemaName = "ntw_name",
        [Description("Primary field max length")] int primaryFieldMaxLength = 200,
        [Description("Solution unique name (optional)")] string solutionName = "",
        [Description("Ownership type: 'UserOwned' (User or Team) or 'OrganizationOwned'")] string ownershipType = "UserOwned")
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.EntityMetadata",
                ["SchemaName"] = schemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["DisplayCollectionName"] = CreateLabel(pluralName),
                ["Description"] = CreateLabel(description),
                ["OwnershipType"] = ownershipType,
                ["HasNotes"] = true,
                ["HasActivities"] = false,
                ["PrimaryNameAttribute"] = primaryFieldSchemaName.ToLower(),
                ["Attributes"] = new JArray
                {
                    new JObject
                    {
                        ["@odata.type"] = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                        ["SchemaName"] = primaryFieldSchemaName,
                        ["DisplayName"] = CreateLabel(primaryFieldDisplayName),
                        ["MaxLength"] = primaryFieldMaxLength,
                        ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" },
                        ["IsPrimaryName"] = true
                    }
                }
            };

            if (!string.IsNullOrEmpty(solutionName))
            {
                // Use MSCRM.SolutionUniqueName header - handled in PostAsync via custom header
            }

            var id = await _crm.CreateEntityAsync(body);
            return $"Entity '{schemaName}' created successfully. MetadataId: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a text field (single line or multi-line) on an entity")]
    public async Task<string> CreateTextField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name (e.g., 'ntw_notes')")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Max length (default 200)")] int maxLength = 200,
        [Description("Is multi-line memo field?")] bool isMultiLine = false,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = isMultiLine
                    ? "Microsoft.Dynamics.CRM.MemoAttributeMetadata"
                    : "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                ["SchemaName"] = fieldSchemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["MaxLength"] = maxLength,
                ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" }
            };

            if (isMultiLine)
                body["Format"] = "TextArea";

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"Text field '{fieldSchemaName}' created on '{entityLogicalName}'. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a lookup field (1:N relationship) from source entity to target entity")]
    public async Task<string> CreateLookupField(
        [Description("Source entity logical name (entity that gets the lookup)")] string sourceEntity,
        [Description("Target entity logical name (entity being looked up)")] string targetEntity,
        [Description("Lookup field schema name on source (e.g., 'ntw_inmateid')")] string lookupFieldSchemaName,
        [Description("Lookup field display name")] string lookupFieldDisplayName,
        [Description("Relationship schema name (e.g., 'ntw_contact_emergencyexit')")] string relationshipName,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata",
                ["SchemaName"] = relationshipName,
                ["ReferencedEntity"] = targetEntity,
                ["ReferencingEntity"] = sourceEntity,
                ["Lookup"] = new JObject
                {
                    ["@odata.type"] = "Microsoft.Dynamics.CRM.LookupAttributeMetadata",
                    ["SchemaName"] = lookupFieldSchemaName,
                    ["DisplayName"] = CreateLabel(lookupFieldDisplayName),
                    ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" }
                }
            };

            var id = await _crm.CreateRelationshipAsync(body);
            return $"Lookup '{lookupFieldSchemaName}' ({sourceEntity} → {targetEntity}) created. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a date/datetime field on an entity")]
    public async Task<string> CreateDateField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Date only (true) or Date+Time (false)")] bool dateOnly = true,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.DateTimeAttributeMetadata",
                ["SchemaName"] = fieldSchemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["Format"] = dateOnly ? "DateOnly" : "DateAndTime",
                ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" }
            };

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"Date field '{fieldSchemaName}' created on '{entityLogicalName}'. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a Yes/No (boolean) field on an entity")]
    public async Task<string> CreateBooleanField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Default value")] bool defaultValue = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.BooleanAttributeMetadata",
                ["SchemaName"] = fieldSchemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["DefaultValue"] = defaultValue,
                ["OptionSet"] = new JObject
                {
                    ["TrueOption"] = new JObject { ["Value"] = 1, ["Label"] = CreateLabel("Yes") },
                    ["FalseOption"] = new JObject { ["Value"] = 0, ["Label"] = CreateLabel("No") }
                }
            };

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"Boolean field '{fieldSchemaName}' created on '{entityLogicalName}'. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create an integer (whole number) field on an entity")]
    public async Task<string> CreateIntegerField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Minimum value")] int minValue = 0,
        [Description("Maximum value")] int maxValue = 2147483647,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.IntegerAttributeMetadata",
                ["SchemaName"] = fieldSchemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["MinValue"] = minValue,
                ["MaxValue"] = maxValue,
                ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" }
            };

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"Integer field '{fieldSchemaName}' created on '{entityLogicalName}'. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a picklist/optionset field on an entity")]
    public async Task<string> CreateOptionSetField(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field schema name")] string fieldSchemaName,
        [Description("Field display name")] string displayName,
        [Description("Comma-separated option labels (e.g., 'Low,Medium,High')")] string options,
        [Description("Starting value (default 100000000)")] int startValue = 100000000,
        [Description("Is required?")] bool isRequired = false)
    {
        try
        {
            var optionLabels = options.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var optionsArray = new JArray();
            for (int i = 0; i < optionLabels.Length; i++)
            {
                optionsArray.Add(new JObject
                {
                    ["Value"] = startValue + i,
                    ["Label"] = CreateLabel(optionLabels[i].Trim())
                });
            }

            var body = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.PicklistAttributeMetadata",
                ["SchemaName"] = fieldSchemaName,
                ["DisplayName"] = CreateLabel(displayName),
                ["RequiredLevel"] = new JObject { ["Value"] = isRequired ? "ApplicationRequired" : "None" },
                ["OptionSet"] = new JObject
                {
                    ["IsGlobal"] = false,
                    ["OptionSetType"] = "Picklist",
                    ["Options"] = optionsArray
                }
            };

            var id = await _crm.CreateAttributeAsync(entityLogicalName, body);
            return $"OptionSet field '{fieldSchemaName}' created with {optionLabels.Length} options. ID: {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Enable Notes (annotations) on an entity")]
    public async Task<string> EnableNotesOnEntity(
        [Description("Entity logical name")] string entityLogicalName)
    {
        try
        {
            var body = new JObject { ["HasNotes"] = true };
            await _crm.PatchAsync($"EntityDefinitions(LogicalName='{entityLogicalName}')", body);
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Notes enabled on entity '{entityLogicalName}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a Many-to-Many (N:N) relationship between two entities")]
    public async Task<string> CreateManyToManyRelationship(
        [Description("First entity logical name (e.g., 'contact')")] string entity1,
        [Description("Second entity logical name (e.g., 'ntw_course')")] string entity2,
        [Description("Relationship schema name (e.g., 'ntw_contact_ntw_course')")] string relationshipSchemaName,
        [Description("Intersect (junction) entity schema name — leave empty to use relationship name")] string intersectSchemaName = "")
    {
        try
        {
            if (string.IsNullOrWhiteSpace(intersectSchemaName))
                intersectSchemaName = relationshipSchemaName.ToLower();

            var body = new JObject
            {
                ["@odata.type"]         = "Microsoft.Dynamics.CRM.ManyToManyRelationshipMetadata",
                ["SchemaName"]          = relationshipSchemaName,
                ["IntersectEntityName"] = intersectSchemaName,
                ["Entity1LogicalName"]  = entity1,
                ["Entity2LogicalName"]  = entity2,
                ["Entity1AssociatedMenuConfiguration"] = new JObject
                {
                    ["Behavior"] = "UseCollectionName",
                    ["Group"]    = "Details",
                    ["Order"]    = 10000,
                    ["IsCustomizable"] = true
                },
                ["Entity2AssociatedMenuConfiguration"] = new JObject
                {
                    ["Behavior"] = "UseCollectionName",
                    ["Group"]    = "Details",
                    ["Order"]    = 10000,
                    ["IsCustomizable"] = true
                }
            };

            var id = await _crm.CreateRelationshipAsync(body);
            return $"N:N relationship created!\nSchema   : {relationshipSchemaName}\nEntities : {entity1} ↔ {entity2}\nIntersect: {intersectSchemaName}\nID       : {id}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Change the Field Requirement level of an existing field on an entity (e.g., set to Optional/None, Required/ApplicationRequired, or Recommended/Recommended)")]
    public async Task<string> SetFieldRequirement(
        [Description("Entity logical name (e.g., 'ntw_emergencyexitrequest')")] string entityLogicalName,
        [Description("Field logical name (e.g., 'ntw_inmateid')")] string fieldLogicalName,
        [Description("Requirement level: 'None' (Optional), 'ApplicationRequired' (Required), or 'Recommended'")] string requirementLevel = "None")
    {
        try
        {
            var allowed = new[] { "None", "ApplicationRequired", "Recommended" };
            if (!allowed.Contains(requirementLevel))
                return $"Error: Invalid requirementLevel '{requirementLevel}'. Use: None, ApplicationRequired, or Recommended.";

            var body = new JObject
            {
                ["RequiredLevel"] = new JObject { ["Value"] = requirementLevel }
            };

            await _crm.PatchAsync(
                $"EntityDefinitions(LogicalName='{entityLogicalName}')/Attributes(LogicalName='{fieldLogicalName}')",
                body);

            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Field '{fieldLogicalName}' on '{entityLogicalName}' set to '{requirementLevel}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Set all custom (ntw_) fields on an entity to Optional (None) in a single call. Skips fields that are already optional.")]
    public async Task<string> SetAllCustomFieldsOptional(
        [Description("Entity logical name (e.g., 'ntw_region')")] string entityLogicalName)
    {
        try
        {
            var attributes = await _crm.GetEntityAttributesAsync(entityLogicalName);
            if (attributes == null || attributes.Count == 0)
                return $"Error: No attributes found for '{entityLogicalName}'.";

            var changed = new List<string>();
            var skipped = new List<string>();

            foreach (var attr in attributes)
            {
                var logicalName = attr["LogicalName"]?.ToString() ?? "";
                if (string.IsNullOrEmpty(logicalName)) continue;

                // skip system fields — only process custom attributes
                var isCustom = attr["IsCustomAttribute"]?.Value<bool>() ?? false;
                if (!isCustom) continue;

                var currentLevel = attr["RequiredLevel"]?["Value"]?.ToString();
                if (currentLevel == "None") { skipped.Add(logicalName); continue; }

                var body = new JObject
                {
                    ["RequiredLevel"] = new JObject { ["Value"] = "None" }
                };

                try
                {
                    await _crm.PatchAsync(
                        $"EntityDefinitions(LogicalName='{entityLogicalName}')/Attributes(LogicalName='{logicalName}')",
                        body);
                    changed.Add(logicalName);
                }
                catch
                {
                    skipped.Add($"{logicalName} (patch failed)");
                }
            }

            if (changed.Count > 0)
                await _crm.PublishEntityAsync(entityLogicalName);

            return $"Set {changed.Count} field(s) to Optional on '{entityLogicalName}'.\n" +
                   $"Changed : {string.Join(", ", changed)}\n" +
                   $"Skipped : {string.Join(", ", skipped)}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Set all custom fields to Optional (None) across all Phase 7 custom entities: ntw_region, ntw_prison, ntw_emergencyexitrequest, ntw_transferrequest.")]
    public async Task<string> SetAllPhase7FieldsOptional()
    {
        var results = new StringBuilder();
        results.AppendLine("=== Set all Phase 7 custom fields to Optional ===\n");

        foreach (var entity in new[]
        {
            "ntw_region", "ntw_prison",
            "ntw_emergencyexitrequest", "ntw_transferrequest"
        })
        {
            results.AppendLine($"--- {entity} ---");
            results.AppendLine(await SetAllCustomFieldsOptional(entity));
            results.AppendLine();
        }

        return results.ToString();
    }

    [McpServerTool, Description("List all fields and their requirement level (None/ApplicationRequired/Recommended) on an entity. Useful for auditing required fields.")]
    public async Task<string> ListFieldRequirements(
        [Description("Entity logical name (e.g., 'ntw_emergencyexitrequest')")] string entityLogicalName,
        [Description("Filter: 'all', 'required', 'optional', 'recommended'")] string filter = "required")
    {
        try
        {
            var attributes = await _crm.GetEntityAttributesAsync(entityLogicalName);
            if (attributes == null || attributes.Count == 0)
                return $"Error: No attributes found for '{entityLogicalName}'.";

            var rows = new List<(string name, string level, bool isCustom)>();

            foreach (var attr in attributes)
            {
                var logicalName = attr["LogicalName"]?.ToString() ?? "";
                if (string.IsNullOrEmpty(logicalName)) continue;

                var level    = attr["RequiredLevel"]?["Value"]?.ToString() ?? "Unknown";
                var isCustom = attr["IsCustomAttribute"]?.Value<bool>() ?? false;

                var include = filter.ToLower() switch
                {
                    "required"    => level == "ApplicationRequired",
                    "optional"    => level == "None",
                    "recommended" => level == "Recommended",
                    _             => true
                };

                if (include)
                    rows.Add((logicalName, level, isCustom));
            }

            if (rows.Count == 0)
                return $"No fields matching filter '{filter}' on '{entityLogicalName}'.";

            var sb = new StringBuilder();
            sb.AppendLine($"Entity  : {entityLogicalName}");
            sb.AppendLine($"Filter  : {filter}");
            sb.AppendLine($"Count   : {rows.Count}");
            sb.AppendLine();
            sb.AppendLine($"{"Field",-45} {"Level",-22} {"Custom"}");
            sb.AppendLine(new string('-', 75));

            foreach (var (name, level, isCustom) in rows.OrderBy(r => r.name))
                sb.AppendLine($"{name,-45} {level,-22} {(isCustom ? "yes" : "no")}");

            return sb.ToString();
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    // ─── Helper ───
    private static JObject CreateLabel(string text) => new JObject
    {
        ["@odata.type"] = "Microsoft.Dynamics.CRM.Label",
        ["LocalizedLabels"] = new JArray
        {
            new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.LocalizedLabel",
                ["Label"] = text,
                ["LanguageCode"] = 1033
            }
        }
    };
}
