using System.ComponentModel;
using System.Text;
using System.Xml.Linq;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

/// <summary>
/// Phase 7 — Form Design: high-level orchestration tools that build complete
/// form layouts (tabs + sections + fields) in a single call.
/// </summary>
public class FormDesignTools
{
    private readonly ICrmService _crm;
    public FormDesignTools(ICrmService crm) => _crm = crm;

    // ?????????????????????????????????????????????????????????????????????????
    // 7.1  ntw_region
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.1 — Design the main form for ntw_region: adds tab 'tab_general' with two sections (section_info with ntw_name/ntw_code/ntw_order, and section_prisons placeholder).")]
    public async Task<string> DesignRegionForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        const string entity = "ntw_region";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                new TabSpec("tab_general", "??????? ???????", new[]
                {
                    new SectionSpec("section_info", "??????? ???????", 2,
                        new[] { "ntw_name", "ntw_code", "ntw_order" }),
                    new SectionSpec("section_prisons", "??????", 1, Array.Empty<string>())
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Region form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.2  ntw_prison
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.2 — Design the main form for ntw_prison: tab 'tab_general' with section_info (ntw_name, ntw_code, ntw_order, ntw_regionid) and section_inmates placeholder.")]
    public async Task<string> DesignPrisonForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        const string entity = "ntw_prison";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                new TabSpec("tab_general", "??????? ?????", new[]
                {
                    new SectionSpec("section_info", "??????? ?????", 2,
                        new[] { "ntw_name", "ntw_code", "ntw_order", "ntw_regionid" }),
                    new SectionSpec("section_inmates", "???????", 1, Array.Empty<string>())
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Prison form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.3  contact (customize existing main form)
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.3 — Customize the Contact main form: adds sections to tab_general (section_identity, section_prison) and new tabs tab_inmateinfo and tab_requests with their sections and fields.")]
    public async Task<string> DesignContactForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        const string entity = "contact";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                // Existing tab_general — add custom sections
                new TabSpec("tab_general", "General", new[]
                {
                    new SectionSpec("section_identity", "?????? ??????", 2,
                        new[] { "firstname", "lastname", "ntw_nationalid", "ntw_tinnumber", "gendercode", "ntw_nationality" }),
                    new SectionSpec("section_prison", "?????? ?????", 2,
                        new[] { "ntw_prisonid", "ntw_prisonerstatus" })
                }),
                new TabSpec("tab_inmateinfo", "Inmate Info", new[]
                {
                    new SectionSpec("section_case", "?????? ??????", 2,
                        new[] { "ntw_primarycasecategory", "ntw_secondarycasecategory" }),
                    new SectionSpec("section_sentence", "?????? ?????", 2,
                        new[] { "ntw_arrestdate", "ntw_sentenceduration", "ntw_expectedreleasedate" })
                }),
                new TabSpec("tab_requests", "???????", new[]
                {
                    new SectionSpec("section_exitreq",     "????? ??????",  1, Array.Empty<string>()),
                    new SectionSpec("section_transferreq", "????? ?????",   1, Array.Empty<string>()),
                    new SectionSpec("section_complaints",  "???????",       1, Array.Empty<string>())
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Contact form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.4  ntw_emergencyexitrequest
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.4 — Design the main form for ntw_emergencyexitrequest with tab_general (sections: status, inmate, family, decision, notes) and tab_workflow (section_task).")]
    public async Task<string> DesignEmergencyExitRequestForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        const string entity = "ntw_emergencyexitrequest";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                new TabSpec("tab_general", "General", new[]
                {
                    new SectionSpec("section_status", "???? ?????", 2,
                        new[] { "ntw_name", "ntw_statusid", "ntw_actionid", "ntw_submissiondate" }),
                    new SectionSpec("section_inmate", "?????? ??????", 2,
                        new[] { "ntw_inmateid", "ntw_exitreasonid" }),
                    new SectionSpec("section_family", "?????? ??? ??????", 2,
                        new[] { "ntw_familynationalid", "ntw_familyname", "ntw_relationship" }),
                    new SectionSpec("section_decision", "??????", 2,
                        new[] { "ntw_rejectreasonid", "ntw_rejectother", "ntw_guaranteecompleted" }),
                    new SectionSpec("section_notes", "???????", 1,
                        new[] { "ntw_notes" })
                }),
                new TabSpec("tab_workflow", "Workflow", new[]
                {
                    new SectionSpec("section_task", "?????? ???????", 1,
                        new[] { "ntw_taskid" })
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Emergency Exit Request form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.5  ntw_transferrequest
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.5 — Design the main form for ntw_transferrequest with tab_general (status, inmate, transfer, family, decision, notes sections) and tab_workflow (section_task).")]
    public async Task<string> DesignTransferRequestForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        const string entity = "ntw_transferrequest";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                new TabSpec("tab_general", "General", new[]
                {
                    new SectionSpec("section_status", "???? ?????", 2,
                        new[] { "ntw_name", "ntw_statusid", "ntw_actionid", "ntw_submissiondate" }),
                    new SectionSpec("section_inmate", "?????? ??????", 2,
                        new[] { "ntw_inmateid", "ntw_requestsourceid", "ntw_transfertypeid" }),
                    new SectionSpec("section_transfer", "?????? ?????", 2,
                        new[] { "ntw_targetprisonid", "ntw_transferreason" }),
                    new SectionSpec("section_family", "?????? ??? ??????", 2,
                        new[] { "ntw_familynationalid", "ntw_familyname", "ntw_relationship" }),
                    new SectionSpec("section_decision", "??????", 2,
                        new[] { "ntw_rejectreasonid", "ntw_rejectother" }),
                    new SectionSpec("section_notes", "???????", 1,
                        new[] { "ntw_notes" })
                }),
                new TabSpec("tab_workflow", "Workflow", new[]
                {
                    new SectionSpec("section_task", "?????? ???????", 1,
                        new[] { "ntw_taskid" })
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Transfer Request form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.6  incident (complaints — customize existing)
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7.6 — Customize the Incident (complaints) main form: adds sections to tab_general (status, inmate, complaint, incident, complainant), tab_resolution (assign, action), and tab_workflow (task).")]
    public async Task<string> DesignIncidentForm(
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = ""
    )
    {
        const string entity = "incident";
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entity, formId);
            if (fid == null) return $"Error: No main form found for '{entity}'.";

            await ApplyFormLayout(entity, fid, new[]
            {
                new TabSpec("tab_general", "General", new[]
                {
                    new SectionSpec("section_status", "???? ??????", 2,
                        new[] { "ntw_statusid", "ntw_actionid", "ntw_submissiondate" }),
                    new SectionSpec("section_inmate", "?????? ??????", 2,
                        new[] { "customerid", "ntw_complaintsourceid" }),
                    new SectionSpec("section_complaint", "?????? ??????", 2,
                        new[] { "ntw_complainttypeid", "ntw_complaintclassificationid" }),
                    new SectionSpec("section_incident", "?????? ???????", 2,
                        new[] { "ntw_incidentdate", "ntw_incidentlocation" }),
                    new SectionSpec("section_complainant", "?????? ???? ??????", 2,
                        new[] { "ntw_complainantnationalid", "ntw_complainantname", "ntw_complainantphone", "ntw_complainantrelation" })
                }),
                new TabSpec("tab_resolution", "Resolution", new[]
                {
                    new SectionSpec("section_assign", "???????", 2,
                        new[] { "ntw_assignedofficer" }),
                    new SectionSpec("section_action", "??????? ??????", 2,
                        new[] { "ntw_actiondetails", "ntw_actiontakendate", "ntw_closingdate" })
                }),
                new TabSpec("tab_workflow", "Workflow", new[]
                {
                    new SectionSpec("section_task", "?????? ???????", 1,
                        new[] { "ntw_taskid" })
                })
            }, sb);

            await _crm.PublishEntityAsync(entity);
            return $"Incident form designed.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // 7.ALL  Run all Phase 7 form designs in sequence
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Phase 7 (ALL) — Run all form design steps in sequence: ntw_region, ntw_prison, contact, ntw_emergencyexitrequest, ntw_transferrequest, incident.")]
    public async Task<string> DesignAllForms()
    {
        var results = new StringBuilder();
        results.AppendLine("=== Phase 7 — Form Design (all entities) ===\n");

        results.AppendLine("--- 7.1 ntw_region ---");
        results.AppendLine(await DesignRegionForm());

        results.AppendLine("--- 7.2 ntw_prison ---");
        results.AppendLine(await DesignPrisonForm());

        results.AppendLine("--- 7.3 contact ---");
        results.AppendLine(await DesignContactForm());

        results.AppendLine("--- 7.4 ntw_emergencyexitrequest ---");
        results.AppendLine(await DesignEmergencyExitRequestForm());

        results.AppendLine("--- 7.5 ntw_transferrequest ---");
        results.AppendLine(await DesignTransferRequestForm());

        results.AppendLine("--- 7.6 incident ---");
        results.AppendLine(await DesignIncidentForm());

        return results.ToString();
    }

    // ?????????????????????????????????????????????????????????????????????????
    // CLEAR — remove all fields from every section in a single entity's form
    // ?????????????????????????????????????????????????????????????????????????

    [McpServerTool, Description("Remove all fields (rows) from every section in an entity's main form. Tabs and sections themselves are preserved; only field controls are cleared.")]
    public async Task<string> ClearFormFields(
        [Description("Entity logical name (e.g., 'ntw_region')")] string entityLogicalName,
        [Description("Form ID (GUID). Leave empty to use the first main form.")] string formId = "")
    {
        var sb = new StringBuilder();
        try
        {
            var fid = await EnsureFormId(entityLogicalName, formId);
            if (fid == null) return $"Error: No main form found for '{entityLogicalName}'.";

            var total = await ClearSectionRows(fid, sb);
            await _crm.PublishEntityAsync(entityLogicalName);
            return $"Cleared {total} row(s) from '{entityLogicalName}' form.\n{sb}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Remove all fields (rows) from every section across all Phase 7 forms: ntw_region, ntw_prison, contact, ntw_emergencyexitrequest, ntw_transferrequest, incident.")]
    public async Task<string> ClearAllFormsFields()
    {
        var results = new StringBuilder();
        results.AppendLine("=== Clear all Phase 7 form fields ===\n");

        foreach (var entity in new[]
        {
            "ntw_region", "ntw_prison", "contact",
            "ntw_emergencyexitrequest", "ntw_transferrequest", "incident"
        })
        {
            results.AppendLine($"--- {entity} ---");
            results.AppendLine(await ClearFormFields(entity));
        }

        return results.ToString();
    }

    // ?????????????????????????????????????????????????????????????????????????
    // Private helpers
    // ?????????????????????????????????????????????????????????????????????????

    /// <summary>
    /// Removes all &lt;row&gt; elements from every &lt;section&gt; in the form XML.
    /// Tabs, sections, labels and attributes are left intact.
    /// Returns the total number of rows removed.
    /// </summary>
    private async Task<int> ClearSectionRows(string fid, StringBuilder log)
    {
        var (doc, _) = await FetchFormXmlAsync(fid);

        int total = 0;
        foreach (var section in doc.Descendants("section"))
        {
            var sectionName = section.Attribute("name")?.Value ?? "(unnamed)";
            var rowsEl = section.Element("rows");
            if (rowsEl == null) continue;

            var count = rowsEl.Elements("row").Count();
            if (count == 0) continue;

            rowsEl.RemoveAll();          // removes all <row> children; keeps <rows> element itself
            total += count;
            log.AppendLine($"  cleared {count,3} row(s) from section '{sectionName}'");
        }

        if (total > 0)
            await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
        else
            log.AppendLine("  (no rows found — nothing to clear)");

        return total;
    }

    private async Task<string?> EnsureFormId(string entityLogicalName, string formId)
    {
        // If a specific GUID was supplied, use it directly — no need to validate
        // against the fetched list (the list may be filtered by form type).
        if (!string.IsNullOrWhiteSpace(formId))
            return formId;

        var forms = await _crm.GetSystemFormsAsync(entityLogicalName);
        if (forms == null || forms.Count == 0) return null;

        return forms[0]["formid"]?.ToString();
    }

    private async Task<(XDocument doc, string rawXml)> FetchFormXmlAsync(string formId)
    {
        var form = await _crm.GetAsync($"systemforms({formId})?$select=formid,name,formxml");
        if (form == null)
            throw new InvalidOperationException($"Form '{formId}' not found.");

        var rawXml = form["formxml"]?.ToString() ?? "<form/>";
        return (XDocument.Parse(rawXml), rawXml);
    }

    private async Task ApplyFormLayout(
        string entityLogicalName,
        string fid,
        TabSpec[] tabs,
        StringBuilder log)
    {
        var (doc, _) = await FetchFormXmlAsync(fid);

        var tabsElement = doc.Descendants("tabs").FirstOrDefault();
        if (tabsElement == null)
        {
            doc.Root!.Add(new XElement("tabs"));
            tabsElement = doc.Descendants("tabs").First();
        }

        foreach (var tabSpec in tabs)
        {
            var tabEl = tabsElement.Elements("tab")
                .FirstOrDefault(t => t.Attribute("name")?.Value == tabSpec.Name);

            if (tabEl == null)
            {
                tabEl = new XElement("tab",
                    new XAttribute("name", tabSpec.Name),
                    new XAttribute("id", Guid.NewGuid().ToString("B")),
                    new XAttribute("visible", "true"),
                    new XAttribute("expanded", "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels",
                        new XElement("label",
                            new XAttribute("description", tabSpec.Label),
                            new XAttribute("languagecode", "1033"))),
                    new XElement("columns",
                        new XElement("column",
                            new XAttribute("width", "100%"),
                            new XElement("sections"))));

                tabsElement.Add(tabEl);
                log.AppendLine($"  + Tab created: {tabSpec.Name} ({tabSpec.Label})");
            }
            else
            {
                log.AppendLine($"  ~ Tab exists:  {tabSpec.Name}");
            }

            var sectionsEl = tabEl.Descendants("sections").FirstOrDefault();
            if (sectionsEl == null)
            {
                var col = tabEl.Descendants("column").FirstOrDefault();
                if (col == null)
                {
                    var cols = tabEl.Element("columns") ?? new XElement("columns");
                    if (tabEl.Element("columns") == null) tabEl.Add(cols);
                    col = new XElement("column", new XAttribute("width", "100%"));
                    cols.Add(col);
                }
                sectionsEl = new XElement("sections");
                col.Add(sectionsEl);
            }

            foreach (var secSpec in tabSpec.Sections)
            {
                var secEl = sectionsEl.Elements("section")
                    .FirstOrDefault(s => s.Attribute("name")?.Value == secSpec.Name);

                if (secEl == null)
                {
                    secEl = new XElement("section",
                        new XAttribute("name", secSpec.Name),
                        new XAttribute("id", Guid.NewGuid().ToString("B")),
                        new XAttribute("showlabel", "true"),
                        new XAttribute("columns", secSpec.Columns.ToString()),
                        new XElement("labels",
                            new XElement("label",
                                new XAttribute("description", secSpec.Label),
                                new XAttribute("languagecode", "1033"))),
                        new XElement("rows"));

                    sectionsEl.Add(secEl);
                    log.AppendLine($"    + Section created: {secSpec.Name} ({secSpec.Label})");
                }
                else
                {
                    // Remove all existing rows so fields are re-added cleanly
                    var existingRows = secEl.Element("rows");
                    if (existingRows != null)
                    {
                        var removedCount = existingRows.Elements("row").Count();
                        existingRows.RemoveAll();
                        log.AppendLine($"    ~ Section exists: {secSpec.Name} — cleared {removedCount} row(s)");
                    }
                    else
                    {
                        secEl.Add(new XElement("rows"));
                        log.AppendLine($"    ~ Section exists: {secSpec.Name}");
                    }
                }

                if (secSpec.Fields.Length == 0) continue;

                var rowsEl = secEl.Element("rows")!;

                foreach (var field in secSpec.Fields)
                {
                    rowsEl.Add(new XElement("row",
                        new XElement("cell",
                            new XAttribute("id", Guid.NewGuid().ToString("B")),
                            new XAttribute("visible", "true"),
                            new XAttribute("showlabel", "true"),
                            new XElement("labels",
                                new XElement("label",
                                    new XAttribute("description", ""),
                                    new XAttribute("languagecode", "1033"))),
                            new XElement("control",
                                new XAttribute("id", field),
                                new XAttribute("classid", "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}"),
                                new XAttribute("disabled", "false")))));

                    log.AppendLine($"      + Field added: {field}");
                }
            }
        }

        await _crm.UpdateFormXmlAsync(Guid.Parse(fid), doc.ToString(SaveOptions.DisableFormatting));
    }

    // ??? Spec records ????????????????????????????????????????????????????????

    private sealed record TabSpec(string Name, string Label, SectionSpec[] Sections);
    private sealed record SectionSpec(string Name, string Label, int Columns, string[] Fields);
}
