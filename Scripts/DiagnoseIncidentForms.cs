using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Diagnoses why the workflow Update Step editor still crashes on the "Case" form.
/// Prints full details of all incident main forms: DisplayConditions, FallbackForm,
/// Order, and any remaining problematic elements.
/// </summary>
class DiagnoseIncidentForms
{
    const string EntityName = "incident";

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
        Console.WriteLine("   Diagnose incident forms for workflow Update Step crash");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // Fetch ALL forms (type 0 = undefined, grab everything)
            Console.Write("Fetching ALL systemforms for incident... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}'" +
                "&$select=formid,name,type,formxml,isdefault,isdesktopenabled&$orderby=type asc,name asc");

            Console.WriteLine($"✓ ({forms?.Count ?? 0} found)\n");

            foreach (var form in forms ?? [])
            {
                var formId      = form["formid"]?.ToString() ?? "";
                var formName    = form["name"]?.ToString() ?? "Unknown";
                var formType    = form["type"]?.ToString() ?? "?";
                var isDefault   = form["isdefault"]?.ToString() ?? "?";
                var isDesktop   = form["isdesktopenabled"]?.ToString() ?? "?";
                var formXml     = form["formxml"]?.ToString() ?? "";

                Console.WriteLine($"── [{formName}]  type={formType}  isdefault={isDefault}  desktop={isDesktop}  [{formId[..8]}...]");

                if (string.IsNullOrEmpty(formXml)) { Console.WriteLine("   (no XML)\n"); continue; }

                var doc = XDocument.Parse(formXml);

                // DisplayConditions
                var dc = doc.Descendants("DisplayConditions").FirstOrDefault();
                if (dc != null)
                {
                    var fallback = dc.Attribute("FallbackForm")?.Value ?? "false";
                    var order    = dc.Attribute("Order")?.Value ?? "?";
                    Console.WriteLine($"   DisplayConditions: FallbackForm={fallback}  Order={order}");
                    foreach (var child in dc.Elements())
                        Console.WriteLine($"     <{child.Name}> {string.Join(" ", child.Attributes().Select(a => $"{a.Name}=\"{a.Value}\""))}");
                }

                // All controls with classid
                var controls = doc.Descendants("control")
                    .Where(c => c.Attribute("classid") != null)
                    .Select(c => new {
                        Id      = c.Attribute("id")?.Value ?? "",
                        ClassId = c.Attribute("classid")?.Value ?? ""
                    })
                    .ToList();

                Console.WriteLine($"   Controls ({controls.Count}): {string.Join(", ", controls.Select(c => c.Id))}");

                // Flag any unusual classids
                var knownSafe = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}", // Text
                    "{270BD3DB-D9AF-4782-9025-509E298DEC0A}", // Lookup
                    "{67FAC785-CD58-4f9f-ABB3-4B7DDC6ED5ED}", // Boolean
                    "{5D68B988-0661-4db2-BC3E-17598AD3BE6C}", // DateTime
                    "{3EF39988-22BB-4f0b-BBBE-64B5A3748AEE}", // OptionSet
                    "{E0DECE4B-6FC8-4a8f-A065-082708572369}", // Memo
                    "{B0C6723A-8503-4fd7-BB28-C8A06AC933C2}", // CheckBox (bool)
                    "{AE5B8C7D-6E7E-4C75-B60B-7B0A7CF07C28}", // Number
                };

                foreach (var c in controls)
                {
                    if (!knownSafe.Contains(c.ClassId))
                        Console.WriteLine($"   ⚠  UNUSUAL classid [{c.Id}]  classid={c.ClassId}");
                }

                Console.WriteLine();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }
}
