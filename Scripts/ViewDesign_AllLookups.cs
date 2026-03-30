using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class ViewDesign_AllLookups
{
    const string SolutionName = "MVPServices";

    record ExtraCol(string Name, int Width = 125);
    record EntityDef(string LogicalName, ExtraCol[] ExtraCols);

    // Standard extra columns added to every lookup entity view
    // ntw_name is already there — we add ntw_code then ntw_order before createdon
    static readonly EntityDef[] Entities =
    [
        new("ntw_region",                  []),
        new("ntw_prison",                  [new("ntw_regionid", 150)]),
        new("ntw_nationality",             []),
        new("ntw_prisonerstatus",          []),
        new("ntw_primarycasecategory",     []),
        new("ntw_secondarycasecategory",   []),
        new("ntw_exitreason",              []),
        new("ntw_relationship",            []),
        new("ntw_complaintsource",         []),
        new("ntw_complainttype",           []),
        new("ntw_complaintclassification", []),
        new("ntw_transfertype",            []),
        new("ntw_requestsource",           []),
        new("ntw_rejectreason",            [new("ntw_servicetype", 150)]),
    ];

    static async Task Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var crmConfig = new CrmConnectionConfig
        {
            IsIfd        = bool.Parse(config["Crm:IsIfd"] ?? "true"),
            ServiceUrl   = config["Crm:ServiceUrl"] ?? "",
            BaseAddress  = config["Crm:BaseAddress"] ?? "",
            Domain       = config["Crm:Domain"] ?? "",
            Username     = config["Crm:Username"] ?? "",
            Password     = config["Crm:Password"] ?? "",
            ClientId     = config["Crm:ClientId"] ?? "",
            ClientSecret = config["Crm:ClientSecret"] ?? "",
            AdfsUrl      = config["Crm:AdfsUrl"] ?? ""
        };

        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   View Design — All Lookup Entities");
        Console.WriteLine($"  Entities : {Entities.Length}  |  Adding: ntw_code, ntw_order (+ extras)");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        var results = new List<(string Entity, int Updated, string Status)>();

        foreach (var e in Entities)
        {
            Console.WriteLine($"── {e.LogicalName}");

            try
            {
                var views = await crm.GetViewsAsync(e.LogicalName);
                if (views == null || views.Count == 0)
                {
                    Console.WriteLine("   (no views)\n");
                    results.Add((e.LogicalName, 0, "⚠ no views"));
                    continue;
                }

                int updated = 0;
                foreach (var v in views)
                {
                    var viewId   = Guid.Parse(v["savedqueryid"]!.ToString());
                    var viewName = v["name"]?.ToString() ?? viewId.ToString();

                    Console.Write($"   [{viewId.ToString()[..8]}...] '{viewName}'... ");

                    // Fetch full view to get current fetchxml + layoutxml
                    var full = await crm.GetViewAsync(viewId);
                    if (full == null) { Console.WriteLine("skipped (null)"); continue; }

                    var fetchXml  = full["fetchxml"]?.ToString()  ?? "";
                    var layoutXml = full["layoutxml"]?.ToString() ?? "";

                    if (string.IsNullOrEmpty(fetchXml) || string.IsNullOrEmpty(layoutXml))
                    {
                        Console.WriteLine("skipped (empty xml)");
                        continue;
                    }

                    var newFetch  = InjectFetchAttributes(fetchXml,  e.ExtraCols.Select(c => c.Name).ToArray());
                    var newLayout = InjectLayoutCells(layoutXml, e.ExtraCols);

                    await crm.UpdateViewAsync(viewId, new JObject
                    {
                        ["fetchxml"]  = newFetch,
                        ["layoutxml"] = newLayout
                    });

                    Console.WriteLine("✓");
                    updated++;
                }

                await crm.PublishEntityAsync(e.LogicalName);
                Console.WriteLine($"   ✓ Published ({updated} views updated)\n");
                results.Add((e.LogicalName, updated, "✓ Done"));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n   ✗ FAILED: {ex.Message[..Math.Min(120, ex.Message.Length)]}\n");
                results.Add((e.LogicalName, 0, $"✗ {ex.Message[..Math.Min(50, ex.Message.Length)]}"));
            }
        }

        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   SUMMARY");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        foreach (var (entity, cnt, status) in results)
            Console.WriteLine($"  {status,-12}  {entity,-35}  views={cnt}");
        Console.WriteLine("═══════════════════════════════════════════════════════");
    }

    // ── Inject attributes into fetchxml ──────────────────────────────────
    // Adds ntw_code, ntw_order, and any extra cols BEFORE <order> element
    // Skips attributes that are already present
    static string InjectFetchAttributes(string fetchXml, string[] extraCols)
    {
        var doc    = XDocument.Parse(fetchXml);
        var entity = doc.Descendants("entity").First();

        // Columns to ensure exist (in order after ntw_name)
        var toAdd = new[] { "ntw_code", "ntw_order" }.Concat(extraCols).ToArray();

        // Find the <order> element to insert before it
        var orderEl = entity.Elements("order").FirstOrDefault();

        foreach (var col in toAdd)
        {
            // Skip if already present
            if (entity.Elements("attribute").Any(a => a.Attribute("name")?.Value == col))
                continue;

            var attrEl = new XElement("attribute", new XAttribute("name", col));

            if (orderEl != null)
                orderEl.AddBeforeSelf(attrEl);
            else
                entity.Add(attrEl);
        }

        return doc.ToString(SaveOptions.DisableFormatting);
    }

    // ── Inject cells into layoutxml ───────────────────────────────────────
    // Adds ntw_code (100px), ntw_order (80px), and extra cols BEFORE createdon
    // Skips cells that are already present
    static string InjectLayoutCells(string layoutXml, ExtraCol[] extraCols)
    {
        var doc = XDocument.Parse(layoutXml);
        var row = doc.Descendants("row").First();

        // Standard cols to add before createdon
        var toAdd = new[]
        {
            new ExtraCol("ntw_code",  100),
            new ExtraCol("ntw_order",  80),
        }.Concat(extraCols).ToArray();

        // Find <createdon> cell to insert before it; fall back to appending
        var createdOnCell = row.Elements("cell")
            .FirstOrDefault(c => c.Attribute("name")?.Value == "createdon");

        foreach (var col in toAdd)
        {
            if (row.Elements("cell").Any(c => c.Attribute("name")?.Value == col.Name))
                continue;

            var cell = new XElement("cell",
                new XAttribute("name", col.Name),
                new XAttribute("width", col.Width.ToString()));

            if (createdOnCell != null)
                createdOnCell.AddBeforeSelf(cell);
            else
                row.Add(cell);
        }

        return doc.ToString(SaveOptions.DisableFormatting);
    }
}
