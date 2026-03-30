using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Fixes ALL incident main forms by removing every control whose classid
/// is not in the safe-list supported by the CRM workflow Update Step editor.
/// Only touches the incident entity. Only patches forms that actually need changes.
/// </summary>
class FixAllIncidentForms_UnsupportedControls
{
    const string EntityName = "incident";

    // classids that ARE safe for the workflow Update Step editor
    static readonly HashSet<string> SafeClassIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}", // Text / SingleLine
        "{270BD3DB-D9AF-4782-9025-509E298DEC0A}", // Lookup
        "{67FAC785-CD58-4f9f-ABB3-4B7DDC6ED5ED}", // Boolean
        "{5D68B988-0661-4db2-BC3E-17598AD3BE6C}", // DateTime (Date+Time)
        "{5B773807-9FB2-42db-97C3-7A91EFF8ADFF}", // DateOnly (this CRM on-premise)
        "{3EF39988-22BB-4f0b-BBBE-64B5A3748AEE}", // OptionSet / Picklist
        "{E0DECE4B-6FC8-4a8f-A065-082708572369}", // Memo
        "{B0C6723A-8503-4fd7-BB28-C8A06AC933C2}", // CheckBox
        "{AE5B8C7D-6E7E-4C75-B60B-7B0A7CF07C28}", // Integer
        "{C6D124CA-7EDA-4a60-AEA9-7FB8D318B68F}", // Currency
    };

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
        Console.WriteLine("   Fix ALL incident main forms — remove unsupported controls");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            Console.Write("Fetching all main forms (type=2) for incident... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml,isdefault&$orderby=name asc");

            Console.WriteLine($"✓ ({forms?.Count ?? 0} found)\n");

            int totalFormsFixed = 0;

            foreach (var form in forms ?? [])
            {
                var formId   = form["formid"]!.ToString();
                var formName = form["name"]?.ToString() ?? "Unknown";
                var formXml  = form["formxml"]?.ToString() ?? "";
                var isDef    = form["isdefault"]?.ToString();

                Console.WriteLine($"── [{formName}]  isdefault={isDef}  [{formId[..8]}...]");

                if (string.IsNullOrEmpty(formXml)) { Console.WriteLine("   (no XML)\n"); continue; }

                var doc      = XDocument.Parse(formXml);
                int removed  = 0;

                var unsafeControls = doc.Descendants("control")
                    .Where(c =>
                    {
                        var cls = c.Attribute("classid")?.Value ?? "";
                        return !string.IsNullOrEmpty(cls) && !SafeClassIds.Contains(cls);
                    })
                    .ToList();

                foreach (var ctrl in unsafeControls)
                {
                    var ctrlId = ctrl.Attribute("id")?.Value ?? "";
                    var cls    = ctrl.Attribute("classid")?.Value ?? "";

                    // Remove enclosing <row> if present, otherwise just the control
                    var row = ctrl.Ancestors("row").FirstOrDefault();
                    if (row != null)
                    {
                        Console.WriteLine($"   ✗ Removing row [{ctrlId}]  classid={cls}");
                        row.Remove();
                    }
                    else
                    {
                        Console.WriteLine($"   ✗ Removing control [{ctrlId}]  classid={cls}");
                        ctrl.Remove();
                    }
                    removed++;
                }

                // Clean up sections and tabs that are now completely empty
                bool cleanedAgain = true;
                while (cleanedAgain)
                {
                    cleanedAgain = false;

                    foreach (var sec in doc.Descendants("section")
                        .Where(s => !s.Descendants("control").Any()).ToList())
                    {
                        Console.WriteLine($"   ✗ Removing empty section [{sec.Attribute("name")?.Value}]");
                        sec.Remove(); removed++; cleanedAgain = true;
                    }

                    foreach (var tab in doc.Descendants("tab")
                        .Where(t => !t.Descendants("section").Any()).ToList())
                    {
                        Console.WriteLine($"   ✗ Removing empty tab [{tab.Attribute("name")?.Value}]");
                        tab.Remove(); removed++; cleanedAgain = true;
                    }
                }

                if (removed == 0)
                {
                    Console.WriteLine("   ✓ All controls safe — no changes needed.\n");
                    continue;
                }

                // Ensure at least one tab remains — add a minimal placeholder if all were removed
                if (!doc.Descendants("tab").Any())
                {
                    Console.WriteLine("   ⚠  All tabs removed — adding minimal placeholder tab.");
                    var tabs = doc.Descendants("tabs").FirstOrDefault();
                    tabs?.Add(new XElement("tab",
                        new XAttribute("name",      "tab_placeholder"),
                        new XAttribute("id",        Guid.NewGuid().ToString("B")),
                        new XAttribute("visible",   "true"),
                        new XAttribute("expanded",  "true"),
                        new XAttribute("showlabel", "true"),
                        new XElement("labels",
                            new XElement("label",
                                new XAttribute("description",  "General"),
                                new XAttribute("languagecode", "1033"))),
                        new XElement("columns",
                            new XElement("column",
                                new XAttribute("width", "100%"),
                                new XElement("sections",
                                    new XElement("section",
                                        new XAttribute("name",      "section_placeholder"),
                                        new XAttribute("id",        Guid.NewGuid().ToString("B")),
                                        new XAttribute("showlabel", "true"),
                                        new XAttribute("columns",   "2"),
                                        new XElement("labels",
                                            new XElement("label",
                                                new XAttribute("description",  "General"),
                                                new XAttribute("languagecode", "1033"))),
                                        new XElement("rows")))))));
                }

                Console.Write($"   Pushing {removed} change(s)... ");
                await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                    doc.ToString(SaveOptions.DisableFormatting));
                Console.WriteLine("✓");

                Console.Write("   Publishing... ");
                await crm.PublishEntityAsync(EntityName);
                Console.WriteLine("✓\n");

                totalFormsFixed++;
            }

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine(totalFormsFixed == 0
                ? "  ✓ All forms were already clean."
                : $"  ✓ Fixed and published {totalFormsFixed} form(s).");
            Console.WriteLine("  Retry the workflow Update Step editor.");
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
