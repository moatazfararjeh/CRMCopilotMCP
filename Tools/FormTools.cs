using System.ComponentModel;
using System.Xml.Linq;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class FormTools
{
    private readonly ICrmService _crm;
    public FormTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get the main form for an entity. Returns form structure with tabs, sections, and fields.")]
    public async Task<string> GetMainForm(
        [Description("Entity logical name")] string entityLogicalName)
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            if (forms == null || forms.Count == 0)
                return $"No main form found for entity '{entityLogicalName}'.";

            var lines = new List<string>();
            foreach (var form in forms)
            {
                var formId = form["formid"]?.ToString() ?? "";
                var name = form["name"]?.ToString() ?? "";
                var formXml = form["formxml"]?.ToString() ?? "";

                lines.Add($"Form: {name} [ID: {formId}]");

                if (!string.IsNullOrEmpty(formXml))
                {
                    var doc = XDocument.Parse(formXml);
                    foreach (var tab in doc.Descendants("tab"))
                    {
                        var tabName = tab.Attribute("name")?.Value ?? "unnamed";
                        var tabLabel = tab.Descendants("label").FirstOrDefault()?.Attribute("description")?.Value ?? tabName;
                        lines.Add($"  Tab: {tabLabel} (name={tabName})");

                        foreach (var section in tab.Descendants("section"))
                        {
                            var secName = section.Attribute("name")?.Value ?? "unnamed";
                            var secLabel = section.Descendants("label").FirstOrDefault()?.Attribute("description")?.Value ?? secName;
                            var fieldCount = section.Descendants("control").Count();
                            lines.Add($"    Section: {secLabel} (name={secName}) [{fieldCount} fields]");

                            foreach (var control in section.Descendants("control"))
                            {
                                var fieldName = control.Attribute("id")?.Value ?? "";
                                lines.Add($"      - {fieldName}");
                            }
                        }
                    }
                }
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add a new tab to an entity's main form")]
    public async Task<string> AddTab(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Tab name (e.g., 'tab_details')")] string tabName,
        [Description("Tab label (e.g., 'Details')")] string tabLabel,
        [Description("Form ID (GUID). If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return $"Error: No main form found for '{entityLogicalName}'.";

            var fid = form["formid"]?.ToString() ?? "";
            var formXml = form["formxml"]?.ToString() ?? "";
            var doc = XDocument.Parse(formXml);

            var tabs = doc.Descendants("tabs").FirstOrDefault();
            if (tabs == null) { doc.Root!.Add(new XElement("tabs")); tabs = doc.Descendants("tabs").First(); }

            var newTab = new XElement("tab",
                new XAttribute("name", tabName),
                new XAttribute("id", Guid.NewGuid().ToString("B")),
                new XAttribute("visible", "true"),
                new XAttribute("expanded", "true"),
                new XAttribute("showlabel", "true"),
                new XElement("labels",
                    new XElement("label", new XAttribute("description", tabLabel), new XAttribute("languagecode", "1033"))),
                new XElement("columns",
                    new XElement("column", new XAttribute("width", "100%"),
                        new XElement("sections",
                            new XElement("section",
                                new XAttribute("name", $"{tabName}_section_1"),
                                new XAttribute("id", Guid.NewGuid().ToString("B")),
                                new XAttribute("showlabel", "true"),
                                new XAttribute("columns", "2"),
                                new XElement("labels",
                                    new XElement("label", new XAttribute("description", "General"), new XAttribute("languagecode", "1033"))),
                                new XElement("rows"))))));

            tabs.Add(newTab);

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Tab '{tabLabel}' added to form successfully.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add a new section to an existing tab")]
    public async Task<string> AddSection(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Tab name")] string tabName,
        [Description("Section name")] string sectionName,
        [Description("Section label")] string sectionLabel,
        [Description("Number of columns (1-4)")] int columns = 2,
        [Description("Form ID (GUID). If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return $"Error: No main form found.";

            var fid = form["formid"]?.ToString() ?? "";
            var doc = XDocument.Parse(form["formxml"]?.ToString() ?? "");

            var tab = doc.Descendants("tab").FirstOrDefault(t => t.Attribute("name")?.Value == tabName);
            if (tab == null) return $"Error: Tab '{tabName}' not found.";

            var sectionsContainer = tab.Descendants("sections").FirstOrDefault();
            if (sectionsContainer == null) return "Error: Tab has no sections container.";

            sectionsContainer.Add(new XElement("section",
                new XAttribute("name", sectionName),
                new XAttribute("id", Guid.NewGuid().ToString("B")),
                new XAttribute("showlabel", "true"),
                new XAttribute("columns", columns.ToString()),
                new XElement("labels",
                    new XElement("label", new XAttribute("description", sectionLabel), new XAttribute("languagecode", "1033"))),
                new XElement("rows")));

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Section '{sectionLabel}' added to tab '{tabName}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add a field to a section in an entity form")]
    public async Task<string> AddFieldToSection(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Tab name")] string tabName,
        [Description("Section name")] string sectionName,
        [Description("Field logical name")] string fieldLogicalName,
        [Description("Is read-only?")] bool readOnly = false,
        [Description("Form ID. If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return "Error: No main form found.";

            var fid = form["formid"]?.ToString() ?? "";
            var doc = XDocument.Parse(form["formxml"]?.ToString() ?? "");

            var section = doc.Descendants("tab")
                .FirstOrDefault(t => t.Attribute("name")?.Value == tabName)
                ?.Descendants("section")
                .FirstOrDefault(s => s.Attribute("name")?.Value == sectionName);
            if (section == null) return $"Error: Section '{sectionName}' not found in tab '{tabName}'.";

            var rows = section.Element("rows") ?? new XElement("rows");
            if (section.Element("rows") == null) section.Add(rows);

            rows.Add(new XElement("row",
                new XElement("cell",
                    new XAttribute("id", Guid.NewGuid().ToString("B")),
                    new XAttribute("visible", "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels",
                        new XElement("label", new XAttribute("description", ""), new XAttribute("languagecode", "1033"))),
                    new XElement("control",
                        new XAttribute("id", fieldLogicalName),
                        new XAttribute("classid", "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}"),
                        new XAttribute("disabled", readOnly.ToString().ToLower())))));

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Field '{fieldLogicalName}' added to section '{sectionName}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add multiple fields to a section in bulk")]
    public async Task<string> AddFieldsToSectionBulk(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Tab name")] string tabName,
        [Description("Section name")] string sectionName,
        [Description("Comma-separated field logical names")] string fieldLogicalNames,
        [Description("Form ID. If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return "Error: No main form found.";

            var fid = form["formid"]?.ToString() ?? "";
            var doc = XDocument.Parse(form["formxml"]?.ToString() ?? "");

            var section = doc.Descendants("tab")
                .FirstOrDefault(t => t.Attribute("name")?.Value == tabName)
                ?.Descendants("section")
                .FirstOrDefault(s => s.Attribute("name")?.Value == sectionName);
            if (section == null) return $"Error: Section '{sectionName}' not found.";

            var rows = section.Element("rows") ?? new XElement("rows");
            if (section.Element("rows") == null) section.Add(rows);

            var fields = fieldLogicalNames.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var field in fields)
            {
                rows.Add(new XElement("row",
                    new XElement("cell",
                        new XAttribute("id", Guid.NewGuid().ToString("B")),
                        new XAttribute("visible", "true"),
                        new XAttribute("showlabel", "true"),
                        new XElement("labels",
                            new XElement("label", new XAttribute("description", ""), new XAttribute("languagecode", "1033"))),
                        new XElement("control",
                            new XAttribute("id", field.Trim()),
                            new XAttribute("classid", "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}"),
                            new XAttribute("disabled", "false")))));
            }

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Added {fields.Length} fields to section '{sectionName}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add a custom button to the form ribbon/command bar")]
    public async Task<string> AddCustomButton(
        [Description("Entity logical name (e.g., 'lead')")] string entityLogicalName,
        [Description("Button label (e.g., 'Custom Action')")] string buttonLabel,
        [Description("JavaScript function name to call (e.g., 'customButtonClick')")] string jsFunctionName,
        [Description("JavaScript web resource name (e.g., 'ntw_CustomButtons.js')")] string jsWebResourceName,
        [Description("Form ID (GUID). If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return $"Error: No main form found for '{entityLogicalName}'.";

            var fid = form["formid"]?.ToString() ?? "";
            var formXml = form["formxml"]?.ToString() ?? "";
            var doc = XDocument.Parse(formXml);

            // Add form library reference
            var formLibraries = doc.Descendants("formLibraries").FirstOrDefault();
            if (formLibraries == null)
            {
                var root = doc.Root;
                formLibraries = new XElement("formLibraries");
                root?.Add(formLibraries);
            }

            // Check if library already exists
            var existingLib = formLibraries.Descendants("Library")
                .FirstOrDefault(l => l.Attribute("name")?.Value == jsWebResourceName);
            
            if (existingLib == null)
            {
                formLibraries.Add(new XElement("Library",
                    new XAttribute("name", jsWebResourceName),
                    new XAttribute("libraryUniqueId", Guid.NewGuid().ToString("B"))));
            }

            // Add event handler to form load
            var events = doc.Descendants("events").FirstOrDefault();
            if (events == null)
            {
                var root = doc.Root;
                events = new XElement("events");
                root?.Add(events);
            }

            var onLoad = events.Descendants("event")
                .FirstOrDefault(e => e.Attribute("name")?.Value == "onload" && 
                                    e.Attribute("application")?.Value == "false");
            
            if (onLoad == null)
            {
                onLoad = new XElement("event",
                    new XAttribute("name", "onload"),
                    new XAttribute("application", "false"),
                    new XAttribute("active", "true"));
                events.Add(onLoad);
            }

            var handlers = onLoad.Element("Handlers");
            if (handlers == null)
            {
                handlers = new XElement("Handlers");
                onLoad.Add(handlers);
            }

            // Add instruction comment about ribbon customization
            var message = new XElement("InstructionComment",
                new XText($@"
CUSTOM BUTTON ADDED: '{buttonLabel}'
JavaScript Function: {jsFunctionName}()
Web Resource: {jsWebResourceName}

Note: To make the button visible on the command bar/ribbon, you need to:
1. Create a web resource named '{jsWebResourceName}' with the following function:
   
   function {jsFunctionName}(primaryControl) {{
       var formContext = primaryControl;
       alert('Custom button clicked!');
       // Add your custom logic here
   }}

2. Add ribbon customization using Ribbon Workbench or manually:
   - Create a custom button in the ribbon
   - Set the Command Action to call JavaScript function: {jsFunctionName}
   - Reference the web resource: {jsWebResourceName}

The form has been updated with the library reference.
                "));

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);

            return $@"Form updated with library reference for custom button '{buttonLabel}'.

IMPORTANT: This added the web resource to the form, but to create an actual VISIBLE button on the command bar, you need to customize the ribbon using one of these methods:

METHOD 1 - Using Ribbon Workbench (Easiest):
1. Install Ribbon Workbench from https://www.develop1.net/public/rwb/ribbonworkbench.aspx
2. Add the solution to CRM
3. Open Ribbon Workbench and select the '{entityLogicalName}' entity
4. Add a new button to the ribbon
5. Configure it to call: {jsFunctionName} from {jsWebResourceName}

METHOD 2 - Manual RibbonDiffXml (Advanced):
You need to create a solution with RibbonDiffXml customization.

For now, the form library '{jsWebResourceName}' has been added to the form.
Next step: Create the web resource with your JavaScript code.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Remove all custom fields from the main form of an entity")]
    public async Task<string> RemoveAllCustomFields(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Form ID (GUID). If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return $"Error: No main form found for '{entityLogicalName}'.";

            var fid = form["formid"]?.ToString() ?? "";
            var formXml = form["formxml"]?.ToString() ?? "";
            var formName = form["name"]?.ToString() ?? "Unknown";
            var doc = XDocument.Parse(formXml);

            var customFieldsRemoved = new List<string>();
            var standardFieldsKept = new List<string>();

            // Find all controls (fields) in the form
            var allControls = doc.Descendants("control").ToList();

            foreach (var control in allControls)
            {
                var controlId = control.Attribute("id")?.Value ?? "";
                
                // Check if it's a custom field (starts with entity prefix or contains underscore)
                // Custom fields typically start with a publisher prefix like "new_", "ntw_", etc.
                if (!string.IsNullOrEmpty(controlId) && 
                    (controlId.Contains("_") && !IsStandardField(controlId)))
                {
                    // Remove the entire row containing this control
                    var row = control.Ancestors("row").FirstOrDefault();
                    if (row != null)
                    {
                        row.Remove();
                        customFieldsRemoved.Add(controlId);
                    }
                }
                else if (!string.IsNullOrEmpty(controlId))
                {
                    standardFieldsKept.Add(controlId);
                }
            }

            if (customFieldsRemoved.Count == 0)
            {
                return $"No custom fields found on form '{formName}' for entity '{entityLogicalName}'.";
            }

            // Update the form
            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);

            var result = new System.Text.StringBuilder();
            result.AppendLine($"Successfully removed {customFieldsRemoved.Count} custom field(s) from form '{formName}':");
            result.AppendLine();
            result.AppendLine("Removed fields:");
            foreach (var field in customFieldsRemoved)
            {
                result.AppendLine($"  - {field}");
            }
            result.AppendLine();
            result.AppendLine($"Standard fields kept: {standardFieldsKept.Count}");
            result.AppendLine();
            result.AppendLine("? Form updated and published successfully.");

            return result.ToString();
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Remove specific fields from a form by field names")]
    public async Task<string> RemoveFieldsFromForm(
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Comma-separated field logical names to remove")] string fieldLogicalNames,
        [Description("Form ID (GUID). If empty, uses first main form.")] string formId = "")
    {
        try
        {
            var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
            var form = FindForm(forms, formId);
            if (form == null) return $"Error: No main form found for '{entityLogicalName}'.";

            var fid = form["formid"]?.ToString() ?? "";
            var formXml = form["formxml"]?.ToString() ?? "";
            var formName = form["name"]?.ToString() ?? "Unknown";
            var doc = XDocument.Parse(formXml);

            var fieldsToRemove = fieldLogicalNames
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(f => f.Trim().ToLower())
                .ToHashSet();

            var removedFields = new List<string>();
            var notFoundFields = new List<string>();

            foreach (var fieldName in fieldsToRemove)
            {
                var control = doc.Descendants("control")
                    .FirstOrDefault(c => c.Attribute("id")?.Value.ToLower() == fieldName);

                if (control != null)
                {
                    var row = control.Ancestors("row").FirstOrDefault();
                    if (row != null)
                    {
                        row.Remove();
                        removedFields.Add(fieldName);
                    }
                }
                else
                {
                    notFoundFields.Add(fieldName);
                }
            }

            if (removedFields.Count == 0)
            {
                return $"No matching fields found to remove from form '{formName}'.";
            }

            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
            await _crm.PublishEntityAsync(entityLogicalName);

            var result = new System.Text.StringBuilder();
            result.AppendLine($"Removed {removedFields.Count} field(s) from form '{formName}':");
            foreach (var field in removedFields)
            {
                result.AppendLine($"  - {field}");
            }

            if (notFoundFields.Count > 0)
            {
                result.AppendLine();
                result.AppendLine($"Fields not found on form ({notFoundFields.Count}):");
                foreach (var field in notFoundFields)
                {
                    result.AppendLine($"  - {field}");
                }
            }

            result.AppendLine();
            result.AppendLine("? Form updated and published successfully.");

            return result.ToString();
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    private static bool IsStandardField(string fieldName)
    {
        // List of common standard/system fields that should not be removed
        var standardFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Common standard fields
            "ownerid", "statecode", "statuscode", "createdon", "modifiedon",
            "createdby", "modifiedby", "subject", "description",
            // Contact fields
            "firstname", "lastname", "fullname", "emailaddress1", "telephone1",
            "mobilephone", "jobtitle", "parentcustomerid", "address1_line1",
            // Account fields
            "name", "accountnumber", "emailaddress", "telephone", "websiteurl",
            "address1_city", "address1_stateorprovince", "address1_postalcode",
            // Lead fields
            "companyname", "industrycode", "revenue",
            // Opportunity fields
            "estimatedvalue", "estimatedclosedate", "closeprobability",
            // Case fields
            "ticketnumber", "title", "customerid", "prioritycode",
            // Common lookup fields
            "transactioncurrencyid", "owningbusinessunit", "owninguser"
        };

        return standardFields.Contains(fieldName);
    }

    private static JToken? FindForm(JArray? forms, string formId)
    {
        if (forms == null || forms.Count == 0) return null;
        if (!string.IsNullOrEmpty(formId))
            return forms.FirstOrDefault(f => f["formid"]?.ToString() == formId) ?? forms[0];
        return forms[0];
    }
}
