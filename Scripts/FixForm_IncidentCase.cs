using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Scans ALL main forms on the incident entity and fixes any
/// invalid columns attribute values (must be 1–4).
/// Fixes both &lt;section&gt; and &lt;header&gt; elements.
/// </summary>
class FixForm_IncidentCase
{
    const string EntityName = "incident";
    const string TargetForm = "Case";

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
        Console.WriteLine($"   Fix ALL incident forms — invalid columns attribute");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── Fetch ALL main forms (type=2) for incident ────────────────
            Console.Write($"Fetching all main forms for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml&$orderby=name asc");

            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException($"No main forms found for '{EntityName}'.");

            Console.WriteLine($"✓ ({forms.Count} found)\n");

            int totalFormsFixed = 0;

            foreach (var form in forms)
            {
                var formId   = form["formid"]!.ToString();
                var formName = form["name"]?.ToString() ?? "Unknown";
                var formXml  = form["formxml"]?.ToString() ?? "";

                Console.WriteLine($"── [{formName}]  [{formId[..8]}...]");

                if (string.IsNullOrEmpty(formXml))
                {
                    Console.WriteLine("   (no formxml — skipped)\n");
                    continue;
                }

                var doc = XDocument.Parse(formXml);
                int fixedCount = 0;

                // Fix all <section> elements
                foreach (var el in doc.Descendants("section").ToList())
                    fixedCount += FixColumns(el);

                // Fix all <header> elements
                foreach (var el in doc.Descendants("header").ToList())
                    fixedCount += FixColumns(el);

                if (fixedCount == 0)
                {
                    Console.WriteLine("   ✓ All valid — no changes needed.\n");
                    continue;
                }

                Console.Write($"   Pushing {fixedCount} fix(es)... ");
                await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                    doc.ToString(SaveOptions.DisableFormatting));
                Console.WriteLine("✓");

                Console.Write($"   Publishing... ");
                await crm.PublishEntityAsync(EntityName);
                Console.WriteLine("✓\n");

                totalFormsFixed++;
            }

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            if (totalFormsFixed == 0)
                Console.WriteLine("  ✓ All forms were already valid — nothing changed.");
            else
                Console.WriteLine($"  ✓ Fixed and published {totalFormsFixed} form(s).");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    static int FixColumns(XElement element)
    {
        var colAttr = element.Attribute("columns");
        if (colAttr == null) return 0;

        var current = colAttr.Value;
        if (int.TryParse(current, out int cv) && cv >= 1 && cv <= 4) return 0;

        var name = element.Attribute("name")?.Value
                ?? element.Attribute("id")?.Value
                ?? element.Name.LocalName;

        Console.WriteLine($"   ✗ <{element.Name.LocalName} name=\"{name}\">  columns=\"{current}\" → \"2\"");
        colAttr.Value = "2";
        return 1;
    }
}
