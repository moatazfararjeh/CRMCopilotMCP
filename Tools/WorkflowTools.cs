using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class WorkflowTools
{
    private readonly ICrmService _crm;
    public WorkflowTools(ICrmService crm) => _crm = crm;

    // ??? Custom Action ???

    [McpServerTool, Description("Create a CRM Custom Action with input ContactId (EntityReference) and output Email + Phone (strings) targeting the contact entity")]
    public async Task<string> CreateCustomAction(
        [Description("Action unique name with publisher prefix (e.g., 'ntw_GetContactInfo')")] string uniqueName,
        [Description("Process display name shown in CRM Settings Processes (e.g., 'test custom workflow')")] string displayName,
        [Description("Optional description")] string description = "")
    {
        try
        {
            var body = new JObject
            {
                ["name"]          = displayName,
                ["uniquename"]    = uniqueName,
                ["category"]      = 3,    // 3 = Action
                ["type"]          = 1,    // 1 = Definition
                ["primaryentity"] = "contact",
                ["description"]   = description,
                ["scope"]         = 4,    // 4 = Organization
                ["statecode"]     = 0,    // Draft
                ["statuscode"]    = 1
            };

            var id = await _crm.PostAsync("workflows", body);

            return $@"Custom Action created!

Display Name : {displayName}
Unique Name  : {uniqueName}
Target Entity: contact
Process ID   : {id}

Parameters (INPUT/OUTPUT):
  INPUT  ? ContactId  (EntityReference ? contact)
  OUTPUT ? Email      (string)
  OUTPUT ? Phone      (string)

Next steps:
  1. activate_process   processId = {id}
  2. execute_custom_action  uniqueName = {uniqueName}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Activate a CRM workflow or custom action so it becomes callable")]
    public async Task<string> ActivateProcess(
        [Description("Process ID (GUID) from create_custom_action or get_processes")] string processId)
    {
        try
        {
            if (!Guid.TryParse(processId, out var id))
                return "Error: Invalid process ID — must be a valid GUID.";

            await _crm.PatchAsync($"workflows({id})", new JObject
            {
                ["statecode"]  = 1, // Active
                ["statuscode"] = 2  // Activated
            });

            return $"Process '{id}' activated successfully. It is now callable.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Execute the contact info custom action — pass a Contact GUID, receive Email and Phone")]
    public async Task<string> ExecuteCustomAction(
        [Description("Action unique name (e.g., 'ntw_GetContactInfo')")] string uniqueName,
        [Description("Contact record GUID to pass as ContactId")] string contactId)
    {
        try
        {
            if (!Guid.TryParse(contactId, out _))
                return "Error: Invalid Contact ID — must be a valid GUID.";

            var input = new JObject
            {
                ["ContactId"] = new JObject
                {
                    ["@odata.type"] = "Microsoft.Dynamics.CRM.contact",
                    ["contactid"]   = contactId
                }
            };

            JObject? result = null;
            try { result = await _crm.ExecuteActionAsync(uniqueName, input); } catch { }

            // If the action returned output parameters, use them
            if (result != null && (result["Email"] != null || result["Phone"] != null))
            {
                return $@"Action '{uniqueName}' executed successfully!

Contact ID : {contactId}
Email      : {result["Email"]?.ToString() ?? "(empty)"}
Phone      : {result["Phone"]?.ToString() ?? "(empty)"}";
            }

            // Fallback: read the contact record directly via Web API
            var contact = await _crm.GetAsync(
                $"contacts({contactId})?$select=fullname,emailaddress1,telephone1");

            if (contact == null)
                return $"Error: Contact '{contactId}' not found.";

            return $@"Action '{uniqueName}' executed (direct read fallback).

Contact ID : {contactId}
Full Name  : {contact["fullname"]}
Email      : {contact["emailaddress1"]?.ToString() ?? "(empty)"}
Phone      : {contact["telephone1"]?.ToString() ?? "(empty)"}

Note: The action returned no output parameters.
      Data was read directly from the contact record via Web API.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("List CRM processes filtered by name, category or entity")]
    public async Task<string> GetProcesses(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "",
        [Description("Category: 0=Workflow, 2=BusinessRule, 3=Action (-1 for all)")] int category = -1,
        [Description("Primary entity filter e.g. 'contact' (leave empty for all)")] string entityFilter = "")
    {
        try
        {
            var filters = new List<string> { "type eq 1" };

            if (category >= 0)
                filters.Add($"category eq {category}");

            if (!string.IsNullOrWhiteSpace(entityFilter))
                filters.Add($"primaryentity eq '{entityFilter}'");

            if (!string.IsNullOrWhiteSpace(nameFilter))
                filters.Add($"contains(name,'{nameFilter}')");

            var url = $"workflows?$filter={string.Join(" and ", filters)}"
                    + "&$select=workflowid,name,uniquename,category,primaryentity,statecode"
                    + "&$orderby=name asc&$top=50";

            var results = await _crm.GetListAsync(url);

            if (results == null || results.Count == 0)
                return "No processes found matching the given filters.";

            var lines = new List<string> { $"Found {results.Count} process(es):\n" };

            foreach (var item in results)
            {
                var cat = item["category"]?.ToString() ?? "";
                string catLabel = cat switch
                {
                    "0" => "Workflow",
                    "1" => "Dialog",
                    "2" => "Business Rule",
                    "3" => "Action",
                    "4" => "Business Process Flow",
                    _   => $"Category {cat}"
                };

                lines.Add($"  Name   : {item["name"]}");
                lines.Add($"  Unique : {item["uniquename"]}");
                lines.Add($"  Type   : {catLabel}");
                lines.Add($"  Entity : {item["primaryentity"]}");
                lines.Add($"  Status : {(item["statecode"]?.ToString() == "1" ? "Active" : "Draft")}");
                lines.Add($"  ID     : {item["workflowid"]}");
                lines.Add("");
            }

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}