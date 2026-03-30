using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Fixes the "Case" form header: sets columns="2" and trims to exactly 2 cells,
/// keeping only header_ownerid. Matches the working "Case for Interactive experience"
/// pattern of an empty header rows element.
/// </summary>
class FixCaseForm_Header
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
        Console.WriteLine($"   Fix \"Case\" form header — clear rows to match working form");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            Console.Write($"Fetching forms for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml&$orderby=name asc");

            var form = forms?.FirstOrDefault(f =>
                string.Equals(f["name"]?.ToString(), TargetForm,
                    StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Form \"{TargetForm}\" not found.");

            var formId  = form["formid"]!.ToString();
            var formXml = form["formxml"]?.ToString() ?? "";
            Console.WriteLine($"✓  [{formId[..8]}...]\n");

            var doc = XDocument.Parse(formXml);

            // ── Inspect current header ────────────────────────────────────
            var header = doc.Descendants("header").FirstOrDefault();
            if (header == null)
                throw new InvalidOperationException("No <header> element found.");

            var headerCols  = header.Attribute("columns")?.Value ?? "?";
            var headerRows  = header.Element("rows");
            var cells       = headerRows?.Descendants("cell").ToList() ?? [];
            var controls    = headerRows?.Descendants("control").ToList() ?? [];

            Console.WriteLine($"Current header state:");
            Console.WriteLine($"   columns   : {headerCols}");
            Console.WriteLine($"   cell count: {cells.Count}");
            Console.WriteLine($"   controls  : {string.Join(", ", controls.Select(c => c.Attribute("id")?.Value))}");
            Console.WriteLine();

            // ── Apply fix: empty the header rows (match working form pattern) ─
            // The working "Case for Interactive experience" has <rows /> (empty).
            // The CRM workflow step editor can handle empty header rows fine.
            if (headerRows != null)
            {
                headerRows.RemoveAll(); // clear all child elements → <rows />
                Console.WriteLine("   ✓ Cleared <header><rows> content (set to empty).");
            }

            // Ensure columns="2" on header
            header.SetAttributeValue("columns", "2");
            Console.WriteLine("   ✓ Set header columns=\"2\".");
            Console.WriteLine();

            Console.Write("Updating form XML... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");

            Console.Write($"Publishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine("  ✓ \"Case\" form header fixed and published.");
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
