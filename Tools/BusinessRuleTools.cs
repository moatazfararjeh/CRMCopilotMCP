using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class BusinessRuleTools
{
    private readonly ICrmService _crm;
    public BusinessRuleTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Create a business rule to show/hide a field based on a condition")]
    public async Task<string> CreateShowHideFieldRule(
        [Description("Entity logical name (e.g., 'account', 'ntw_test02')")] string entityLogicalName,
        [Description("Business rule name")] string ruleName,
        [Description("Field to check (e.g., 'ntw_value')")] string conditionField,
        [Description("Value to compare (e.g., '10')")] string conditionValue,
        [Description("Field to show/hide (e.g., 'ntw_show')")] string targetField,
        [Description("Action: 'Show' or 'Hide'")] string action = "Show",
        [Description("Scope: 'Entity' or 'All Forms'")] string scope = "Entity")
    {
        try
        {
            // Note: Business Rules in Dynamics CRM are complex and typically created through UI
            // This creates a simplified version that needs manual activation
            
            var clientData = GenerateBusinessRuleClientData(
                conditionField,
                conditionValue,
                targetField,
                action);

            // Create workflow record (business rules are workflows with category=2)
            var body = new JObject
            {
                ["name"] = ruleName,
                ["type"] = 2, // Business Rule
                ["category"] = 2, // Business Rule category
                ["primaryentity"] = entityLogicalName,
                ["scope"] = scope == "All Forms" ? 2 : 1, // 1=Entity, 2=All Forms
                ["clientdata"] = clientData,
                ["statuscode"] = 1, // Draft
                ["statecode"] = 0 // Inactive (draft)
            };

            var id = await _crm.PostAsync("workflows", body);
            
            return $@"Business Rule created successfully!

Name: {ruleName}
ID: {id}
Entity: {entityLogicalName}
Rule: IF {conditionField} = {conditionValue} THEN {action} '{targetField}'

IMPORTANT NEXT STEPS:
1. The rule is currently in DRAFT state
2. You MUST configure it through the CRM UI:
   
   a) Open CRM ? Settings ? Processes
   b) Find '{ruleName}' in the list
   c) Open the business rule
   d) The rule designer will show the logic
   e) Add/modify conditions and actions as needed
   f) Click 'Activate' to enable the rule
   g) Publish the '{entityLogicalName}' entity

Manual Configuration Guide:
- Condition: {conditionField} equals {conditionValue}
- Action: Set visibility of {targetField} to {(action == "Show" ? "true" : "false")}

Once activated, the rule will automatically:
  • {(action == "Hide" ? "Hide" : "Show")} '{targetField}' by default
  • {action} '{targetField}' when {conditionField} = {conditionValue}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Activate a business rule")]
    public async Task<string> ActivateBusinessRule(
        [Description("Business rule ID (GUID)")] string ruleId)
    {
        try
        {
            if (!Guid.TryParse(ruleId, out var id))
                return "Error: Invalid business rule ID.";

            // Activate the workflow using SetState action
            var activateBody = new JObject
            {
                ["EntityMoniker"] = new JObject
                {
                    ["@odata.type"] = "Microsoft.Dynamics.CRM.workflow",
                    ["workflowid"] = id.ToString()
                },
                ["State"] = 1, // Active
                ["Status"] = 2  // Activated
            };

            await _crm.PostAsync("SetState", activateBody);
            
            return $@"Business Rule activated successfully!
ID: {id}

The rule is now ACTIVE and will run automatically.
Remember to publish the entity customizations to apply changes.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get all business rules for an entity")]
    public async Task<string> GetBusinessRules(
        [Description("Entity logical name")] string entityLogicalName)
    {
        try
        {
            var rules = await _crm.GetListAsync(
                $"workflows?$filter=primaryentity eq '{entityLogicalName}' and category eq 2&$select=workflowid,name,statecode,statuscode,scope&$orderby=name asc");

            if (rules == null || rules.Count == 0)
                return $"No business rules found for '{entityLogicalName}'.";

            var lines = new List<string> { $"Found {rules.Count} business rule(s) for '{entityLogicalName}':" };
            foreach (var rule in rules)
            {
                var id = rule["workflowid"]?.ToString() ?? "";
                var name = rule["name"]?.ToString() ?? "";
                var state = rule["statecode"]?.ToString() == "1" ? "Active" : "Draft";
                var scopeVal = rule["scope"]?.ToString();
                var scopeText = scopeVal == "2" ? "All Forms" : "Entity";
                
                lines.Add($"  - {name}");
                lines.Add($"    Status: {state}");
                lines.Add($"    Scope: {scopeText}");
                lines.Add($"    ID: {id}");
                lines.Add("");
            }

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    // Generate client data for business rule (simplified JSON format)
    private static string GenerateBusinessRuleClientData(
        string conditionField,
        string conditionValue,
        string targetField,
        string action)
    {
        var showValue = action.Equals("Show", StringComparison.OrdinalIgnoreCase);
        
        var clientData = new
        {
            Description = $"IF {conditionField} = {conditionValue} THEN {action} {targetField}",
            Conditions = new[]
            {
                new
                {
                    Field = conditionField,
                    Operator = "Equals",
                    Value = conditionValue
                }
            },
            Actions = new[]
            {
                new
                {
                    Type = "SetVisibility",
                    Field = targetField,
                    Visible = showValue
                }
            }
        };

        return JsonConvert.SerializeObject(clientData);
    }
}
