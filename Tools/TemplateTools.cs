using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class TemplateTools
{
    private readonly ICrmService _crm;
    public TemplateTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get email templates, optionally filtered by name or target entity")]
    public async Task<string> GetEmailTemplates(
        [Description("Partial title filter (leave empty for all)")] string nameFilter = "",
        [Description("Target entity logical name (leave empty for all)")] string entityFilter = "",
        [Description("Max records")] int top = 50)
    {
        try
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(nameFilter))
                parts.Add($"contains(title,'{nameFilter}')");
            if (!string.IsNullOrWhiteSpace(entityFilter))
                parts.Add($"templatetypecode eq '{entityFilter}'");

            var qs = parts.Count > 0 ? "?$filter=" + string.Join(" and ", parts) + "&" : "?";
            var url = $"templates{qs}$select=templateid,title,subject,templatetypecode"
                    + $"&$orderby=title asc&$top={top}";

            var results = await _crm.GetListAsync(url);
            if (results == null || results.Count == 0) return "No email templates found.";

            var lines = new List<string> { $"Found {results.Count} template(s):\n" };
            foreach (var t in results)
            {
                lines.Add($"  Title   : {t["title"]}");
                lines.Add($"  Subject : {t["subject"]}");
                lines.Add($"  Entity  : {t["templatetypecode"]}");
                lines.Add($"  ID      : {t["templateid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a new email template for a CRM entity")]
    public async Task<string> CreateEmailTemplate(
        [Description("Template title")] string title,
        [Description("Email subject (supports CRM tokens e.g. {!contact:fullname;})")] string subject,
        [Description("Email body in plain text")] string bodyText,
        [Description("Email body in HTML (leave empty to auto-wrap bodyText in <html><body>)")] string bodyHtml = "",
        [Description("Target entity logical name (e.g., 'contact', 'lead'). Use 'none' for global.")] string entityLogicalName = "none",
        [Description("Description (optional)")] string description = "")
    {
        try
        {
            if (string.IsNullOrWhiteSpace(bodyHtml))
                bodyHtml = $"<html><body>{System.Net.WebUtility.HtmlEncode(bodyText)}</body></html>";

            var body = new JObject
            {
                ["title"]            = title,
                ["subject"]          = subject,
                ["body"]             = bodyText,
                ["presentationxml"]  = bodyHtml,
                ["templatetypecode"] = entityLogicalName,
                ["description"]      = description,
                ["languagecode"]     = 1033
            };

            var id = await _crm.PostAsync("templates", body);
            return $"Email template created!\nTitle  : {title}\nEntity : {entityLogicalName}\nID     : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Update the subject and/or body of an existing email template")]
    public async Task<string> UpdateEmailTemplate(
        [Description("Template ID (GUID)")] string templateId,
        [Description("New subject (leave empty to keep current)")] string subject = "",
        [Description("New plain text body (leave empty to keep current)")] string bodyText = "",
        [Description("New HTML body (leave empty to auto-wrap bodyText)")] string bodyHtml = "")
    {
        try
        {
            if (!Guid.TryParse(templateId, out var id)) return "Error: Invalid template ID.";

            var patch = new JObject();
            if (!string.IsNullOrWhiteSpace(subject))
                patch["subject"] = subject;
            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                patch["body"] = bodyText;
                patch["presentationxml"] = string.IsNullOrWhiteSpace(bodyHtml)
                    ? $"<html><body>{System.Net.WebUtility.HtmlEncode(bodyText)}</body></html>"
                    : bodyHtml;
            }

            if (patch.Count == 0) return "Nothing to update — provide subject or bodyText.";

            await _crm.PatchAsync($"templates({id})", patch);
            return $"Email template '{id}' updated.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Delete an email template by ID")]
    public async Task<string> DeleteEmailTemplate(
        [Description("Template ID (GUID)")] string templateId)
    {
        try
        {
            if (!Guid.TryParse(templateId, out var id)) return "Error: Invalid template ID.";
            await _crm.DeleteAsync($"templates({id})");
            return $"Email template '{id}' deleted.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }
}
