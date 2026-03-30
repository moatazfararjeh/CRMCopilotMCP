using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class SolutionTools
{
    private readonly ICrmService _crm;
    public SolutionTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Test CRM connection by calling WhoAmI. Returns UserId and OrganizationId.")]
    public async Task<string> TestConnection()
    {
        try
        {
            return await _crm.WhoAmI();
        }
        catch (Exception ex)
        {
            return $"Connection failed: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get all unmanaged solutions from CRM")]
    public async Task<string> GetSolutions()
    {
        try
        {
            var solutions = await _crm.GetSolutionsAsync();
            if (solutions == null || solutions.Count == 0)
                return "No unmanaged solutions found.";

            var lines = new List<string> { $"Found {solutions.Count} unmanaged solutions:" };
            foreach (var sol in solutions)
            {
                var name = sol["uniquename"]?.ToString() ?? "";
                var display = sol["friendlyname"]?.ToString() ?? "";
                var version = sol["version"]?.ToString() ?? "";
                var id = sol["solutionid"]?.ToString() ?? "";
                lines.Add($"- {display} ({name}) v{version} [ID: {id}]");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get solutions created within a specific date range")]
    public async Task<string> GetSolutionsByDateRange(
        [Description("Start date in YYYY-MM-DD format")] string startDate,
        [Description("End date in YYYY-MM-DD format")] string endDate)
    {
        try
        {
            // Convert dates to ISO 8601 format for OData query
            DateTime start = DateTime.Parse(startDate);
            DateTime end = DateTime.Parse(endDate).AddDays(1).AddSeconds(-1); // Include the entire end date
            
            string startIso = start.ToString("yyyy-MM-ddTHH:mm:ss");
            string endIso = end.ToString("yyyy-MM-ddTHH:mm:ss");
            
            string query = $"solutions?$filter=ismanaged eq false and isvisible eq true and createdon ge {startIso}Z and createdon le {endIso}Z&$select=uniquename,friendlyname,version,description,solutionid,createdon&$orderby=createdon desc";
            
            var solutions = await _crm.GetListAsync(query);
            if (solutions == null || solutions.Count == 0)
                return $"No unmanaged solutions found between {startDate} and {endDate}.";

            var lines = new List<string> { $"Found {solutions.Count} unmanaged solutions created between {startDate} and {endDate}:" };
            foreach (var sol in solutions)
            {
                var name = sol["uniquename"]?.ToString() ?? "";
                var display = sol["friendlyname"]?.ToString() ?? "";
                var version = sol["version"]?.ToString() ?? "";
                var id = sol["solutionid"]?.ToString() ?? "";
                var createdOn = sol["createdon"]?.ToString() ?? "";
                lines.Add($"- {display} ({name}) v{version} [ID: {id}] - Created: {createdOn}");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Create a new unmanaged solution in CRM")]
    public async Task<string> CreateSolution(
        [Description("Unique name for the solution")] string uniqueName,
        [Description("Display name for the solution")] string displayName,
        [Description("Description of the solution")] string description = "",
        [Description("Publisher customization prefix (e.g., 'ntw')")] string publisherPrefix = "ntw")
    {
        try
        {
            var publishers = await _crm.GetListAsync(
                $"publishers?$filter=customizationprefix eq '{publisherPrefix}'&$select=publisherid");
            if (publishers == null || publishers.Count == 0)
                return $"Error: Publisher with prefix '{publisherPrefix}' not found.";

            var publisherId = publishers[0]["publisherid"]?.ToString() ?? "";
            var body = new JObject
            {
                ["uniquename"] = uniqueName,
                ["friendlyname"] = displayName,
                ["description"] = description,
                ["version"] = "1.0.0.0",
                ["publisherid@odata.bind"] = $"publishers({publisherId})"
            };

            var id = await _crm.CreateSolutionAsync(body);
            return $"Solution created successfully.\nID: {id}\nUnique Name: {uniqueName}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Add an existing entity to a solution")]
    public async Task<string> AddEntityToSolution(
        [Description("Solution unique name")] string solutionUniqueName,
        [Description("Entity logical name to add")] string entityLogicalName)
    {
        try
        {
            var entityDef = await _crm.GetEntityDefinitionAsync(entityLogicalName);
            var metadataId = entityDef?["MetadataId"]?.ToString();
            if (string.IsNullOrEmpty(metadataId))
                return $"Error: Entity '{entityLogicalName}' not found.";

            await _crm.AddComponentToSolutionAsync(solutionUniqueName, 1, Guid.Parse(metadataId));
            return $"Entity '{entityLogicalName}' added to solution '{solutionUniqueName}'.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Publish all customizations in CRM")]
    public async Task<string> PublishAllCustomizations()
    {
        try
        {
            await _crm.PublishAllCustomizationsAsync();
            return "All customizations published successfully.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Publish customizations for a specific entity")]
    public async Task<string> PublishEntity(
        [Description("Entity logical name to publish")] string entityLogicalName)
    {
        try
        {
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Entity '{entityLogicalName}' published successfully.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get count and list of solutions created in a specific month and year")]
    public async Task<string> GetSolutionsByMonth(
        [Description("Month number (1-12)")] int month,
        [Description("Year (e.g., 2024)")] int year)
    {
        try
        {
            if (month < 1 || month > 12) return "Error: Month must be between 1 and 12.";
            if (year < 1900 || year > 2100) return "Error: Year must be between 1900 and 2100.";

            DateTime startDate = new DateTime(year, month, 1);
            DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);
            string startIso = startDate.ToString("yyyy-MM-ddTHH:mm:ss");
            string endIso = endDate.ToString("yyyy-MM-ddTHH:mm:ss");
            string query = $"solutions?$filter=ismanaged eq false and isvisible eq true and createdon ge {startIso}Z and createdon le {endIso}Z&$select=uniquename,friendlyname,version,description,solutionid,createdon&$orderby=createdon desc";

            var solutions = await _crm.GetListAsync(query);
            if (solutions == null || solutions.Count == 0)
                return $"No unmanaged solutions found for {startDate:MMMM yyyy}.\nTotal count: 0";

            var lines = new List<string>
            {
                $"=== Solutions Created in {startDate:MMMM} {year} ===",
                $"Total count: {solutions.Count}", ""
            };
            foreach (var sol in solutions)
            {
                lines.Add($"- {sol["friendlyname"]} ({sol["uniquename"]}) v{sol["version"]}");
                lines.Add($"  ID: {sol["solutionid"]}");
                lines.Add($"  Created: {DateTime.Parse(sol["createdon"]!.ToString()):yyyy-MM-dd HH:mm:ss}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Export / Import ???

    [McpServerTool, Description("Export a CRM solution as a Base64-encoded zip file")]
    public async Task<string> ExportSolution(
        [Description("Solution unique name")] string solutionUniqueName,
        [Description("Export as managed? false = unmanaged")] bool managed = false)
    {
        try
        {
            var body = new JObject { ["SolutionName"] = solutionUniqueName, ["Managed"] = managed };
            var response = await _crm.ExecuteActionAsync("ExportSolution", body);
            var base64 = response?["ExportSolutionFile"]?.ToString() ?? "";

            if (string.IsNullOrEmpty(base64)) return "Error: No solution file returned.";

            var kb = base64.Length * 3 / 4 / 1024;
            return $"Solution exported!\nName    : {solutionUniqueName}\nManaged : {managed}\nSize    : ~{kb} KB\n\nBase64 preview (first 200 chars):\n{base64[..Math.Min(200, base64.Length)]}...";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Import a solution from a Base64-encoded zip string")]
    public async Task<string> ImportSolution(
        [Description("Base64-encoded .zip content")] string base64Content,
        [Description("Overwrite existing unmanaged customizations?")] bool overwriteUnmanaged = true,
        [Description("Publish all workflows after import?")] bool publishWorkflows = true)
    {
        try
        {
            var importJobId = Guid.NewGuid().ToString();
            var body = new JObject
            {
                ["OverwriteUnmanagedCustomizations"] = overwriteUnmanaged,
                ["PublishWorkflows"]                 = publishWorkflows,
                ["CustomizationFile"]                = base64Content,
                ["ImportJobId"]                      = importJobId
            };
            await _crm.ExecuteActionAsync("ImportSolution", body);
            return $"Solution import started!\nJob ID : {importJobId}\n\nTrack with execute_web_api_get:\n  importjobs({importJobId})?$select=progress,completedon,solutionname";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Sitemap ???

    [McpServerTool, Description("Get the current CRM application sitemap XML")]
    public async Task<string> GetSitemap()
    {
        try
        {
            var maps = await _crm.GetListAsync(
                "sitemaps?$filter=isappaware eq false&$select=sitemapid,sitemapnameunique&$top=1");
            if (maps == null || maps.Count == 0) return "No sitemap found.";

            var sid  = maps[0]["sitemapid"]!.ToString();
            var full = await _crm.GetAsync($"sitemaps({sid})?$select=sitemapxml");
            var xml  = full?["sitemapxml"]?.ToString() ?? "";

            return $"Sitemap ID : {sid}\n\n{xml[..Math.Min(3000, xml.Length)]}{(xml.Length > 3000 ? "\n...(truncated)" : "")}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Add an entity as a nav item to an area/group in the CRM sitemap")]
    public async Task<string> AddEntityToSitemap(
        [Description("Entity logical name (e.g., 'ntw_inmate')")] string entityLogicalName,
        [Description("Nav title shown to users (e.g., 'Inmates')")] string title,
        [Description("Sitemap Area ID (e.g., 'SFA', 'CS', 'Settings')")] string areaId,
        [Description("Sitemap Group ID inside the area")] string groupId)
    {
        try
        {
            var maps = await _crm.GetListAsync(
                "sitemaps?$filter=isappaware eq false&$select=sitemapid&$top=1");
            if (maps == null || maps.Count == 0) return "Error: No sitemap found.";

            var sid  = maps[0]["sitemapid"]!.ToString();
            var full = await _crm.GetAsync($"sitemaps({sid})?$select=sitemapxml");
            var xml  = full?["sitemapxml"]?.ToString() ?? "";
            if (string.IsNullOrEmpty(xml)) return "Error: Could not read sitemap XML.";

            var doc = System.Xml.Linq.XDocument.Parse(xml);

            var area = doc.Descendants("Area")
                .FirstOrDefault(a => a.Attribute("Id")?.Value == areaId);
            if (area == null)
            {
                var avail = string.Join(", ", doc.Descendants("Area")
                    .Select(a => a.Attribute("Id")?.Value));
                return $"Error: Area '{areaId}' not found. Available: {avail}";
            }

            var group = area.Descendants("Group")
                .FirstOrDefault(g => g.Attribute("Id")?.Value == groupId);
            if (group == null)
            {
                var avail = string.Join(", ", area.Descendants("Group")
                    .Select(g => g.Attribute("Id")?.Value));
                return $"Error: Group '{groupId}' not found in '{areaId}'. Available: {avail}";
            }

            if (group.Descendants("SubArea")
                .Any(s => s.Attribute("Entity")?.Value == entityLogicalName))
                return $"'{entityLogicalName}' already exists in group '{groupId}'.";

            group.Add(new System.Xml.Linq.XElement("SubArea",
                new System.Xml.Linq.XAttribute("Id",     $"nav_{entityLogicalName}"),
                new System.Xml.Linq.XAttribute("Entity", entityLogicalName),
                new System.Xml.Linq.XAttribute("Title",  title)));

            await _crm.PatchAsync($"sitemaps({sid})", new JObject
            {
                ["sitemapxml"] = doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting)
            });
            await _crm.PublishAllCustomizationsAsync();

            return $"'{entityLogicalName}' added to sitemap!\nArea  : {areaId}\nGroup : {groupId}\nTitle : {title}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }
}
