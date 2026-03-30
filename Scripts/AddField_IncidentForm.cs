using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Adds ntw_complaintclassificationid (Lookup) to the "New Case" form on the incident entity.
/// </summary>
class AddField_IncidentForm
{
    const string EntityName   = "incident";
    const string TargetForm   = "New Form";
    const string FieldId      = "ntw_complaintclassificationid";
    const string LabelEn      = "Complaint Classification";
    const string LabelAr      = "تصنيف الشكوى";
    const string CLS_LOOKUP   = "{270BD3DB-D9AF-4782-9025-509E298DEC0A}";

    static async Task Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var crmConfig = new CrmConnectionConfig
        {
            IsIfd        = bool.Parse(config["Crm:IsIfd"] ?? "true"),
            ServiceUrl   = config["Crm:ServiceUrl"]   ?? "",
            BaseAddress  = config["Crm:BaseAddress"]  ?? "",
            Domain       = config["Crm:Domain"]       ?? "",
            Username     = config["Crm:Username"]     ?? "",
            Password     = config["Crm:Password"]     ?? "",
            ClientId     = config["Crm:ClientId"]     ?? "",
            ClientSecret = config["Crm:ClientSecret"] ?? "",
            AdfsUrl      = config["Crm:AdfsUrl"]      ?? "",
            ResourceUrl  = config["Crm:ResourceUrl"]  ?? ""
        };

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine($"   Add '{FieldId}' → incident form \"{TargetForm}\"");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── 1. Fetch all main forms for incident ──────────────────────
            Console.Write($"Fetching main forms for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                $"&$select=formid,name,formxml&$orderby=name asc");

            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException($"No main forms found for '{EntityName}'.");

            Console.WriteLine($"✓ ({forms.Count} form(s) found)");
            foreach (var f in forms)
                Console.WriteLine($"   • [{f["formid"]}]  {f["name"]}");
            Console.WriteLine();

            // ── 2. Find "New Case" ────────────────────────────────────────
            var form = forms.FirstOrDefault(f =>
                string.Equals(f["name"]?.ToString(), TargetForm, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Form \"{TargetForm}\" not found.");

            var formId  = form["formid"]!.ToString();
            var formXml = form["formxml"]?.ToString() ?? "";
            Console.WriteLine($"Using form: \"{TargetForm}\" [{formId[..8]}...]\n");

            // ── 3. Parse and inspect ──────────────────────────────────────
            var doc = XDocument.Parse(formXml);

            // Guard: already on form?
            var existing = doc.Descendants("control")
                .FirstOrDefault(c => string.Equals(
                    c.Attribute("id")?.Value, FieldId,
                    StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                Console.WriteLine($"✓ Field '{FieldId}' is already present on the form — nothing to do.");
                return;
            }

            // ── 4. Find best section to insert into ───────────────────────
            // Prefer a section that already has complaint-related fields, then
            // fall back to the first section of the first tab.
            var allSections = doc.Descendants("section").ToList();

            XElement? targetSection = allSections.FirstOrDefault(s =>
                s.Descendants("control").Any(c =>
                {
                    var id = c.Attribute("id")?.Value ?? "";
                    return id.StartsWith("ntw_complaint", StringComparison.OrdinalIgnoreCase)
                        || id.StartsWith("ntw_status",    StringComparison.OrdinalIgnoreCase);
                }))
                ?? allSections.FirstOrDefault();

            if (targetSection == null)
                throw new InvalidOperationException("No sections found in form XML.");

            var sectionName  = targetSection.Attribute("name")?.Value ?? "first section";
            var sectionLabel = targetSection.Descendants("label").FirstOrDefault()
                                            ?.Attribute("description")?.Value ?? sectionName;
            Console.WriteLine($"Inserting into section: \"{sectionLabel}\" (name={sectionName})");

            // ── 5. Build the new <row> ────────────────────────────────────
            var newRow = new XElement("row",
                new XElement("cell",
                    new XAttribute("id",        Guid.NewGuid().ToString("B")),
                    new XAttribute("visible",   "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels",
                        new XElement("label",
                            new XAttribute("description",  LabelEn),
                            new XAttribute("languagecode", "1033")),
                        new XElement("label",
                            new XAttribute("description",  LabelAr),
                            new XAttribute("languagecode", "1025"))),
                    new XElement("control",
                        new XAttribute("id",            FieldId),
                        new XAttribute("classid",       CLS_LOOKUP),
                        new XAttribute("datafieldname", FieldId),
                        new XAttribute("disabled",      "false"))),
                // empty right cell to keep 2-column layout balanced
                new XElement("cell",
                    new XAttribute("id",        Guid.NewGuid().ToString("B")),
                    new XAttribute("visible",   "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels",
                        new XElement("label",
                            new XAttribute("description",  ""),
                            new XAttribute("languagecode", "1033")))));

            // Append to <rows> of the target section
            var rows = targetSection.Element("rows");
            if (rows == null)
            {
                rows = new XElement("rows");
                targetSection.Add(rows);
            }
            rows.Add(newRow);

            // ── 6. Push updated form XML ──────────────────────────────────
            Console.Write("Updating form XML... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");

            Console.Write($"Publishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ '{FieldId}' added to form \"{TargetForm}\" and published.");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }
}
