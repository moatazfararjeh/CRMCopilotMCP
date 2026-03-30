using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Fixes ONLY the "Case" form on incident.
/// Removes the two web resource controls (WebResource_Action, WebResource_TaskList)
/// that cause the workflow Update Step editor to crash, while keeping all
/// other tabs, sections, and fields intact.
/// </summary>
class FixCaseForm_WebResources
{
    const string EntityName = "incident";
    const string TargetForm = "Case";

    // Only remove these specific unsupported control IDs from the Case form
    static readonly HashSet<string> ControlsToRemove = new(StringComparer.OrdinalIgnoreCase)
    {
        "WebResource_Action",
        "WebResource_TaskList"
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
        Console.WriteLine("   Fix \"Case\" form — remove web resource controls only");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── Fetch only the "Case" form ────────────────────────────────
            Console.Write($"Fetching \"{TargetForm}\" form for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml&$orderby=name asc");

            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException("No main forms found.");

            var form = forms.FirstOrDefault(f =>
                string.Equals(f["name"]?.ToString(), TargetForm,
                    StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Form \"{TargetForm}\" not found.");

            var formId   = form["formid"]!.ToString();
            var formXml  = form["formxml"]?.ToString() ?? "";
            Console.WriteLine($"✓  [{formId[..8]}...]\n");

            // ── Parse and report current state ────────────────────────────
            var doc = XDocument.Parse(formXml);

            Console.WriteLine("Current tabs in form:");
            foreach (var tab in doc.Descendants("tab"))
                Console.WriteLine($"   • tab name=\"{tab.Attribute("name")?.Value}\"");
            Console.WriteLine();

            // ── Remove ONLY the specific web resource controls ─────────────
            int removed = 0;
            foreach (var ctrlId in ControlsToRemove)
            {
                var ctrl = doc.Descendants("control")
                    .FirstOrDefault(c => string.Equals(
                        c.Attribute("id")?.Value, ctrlId,
                        StringComparison.OrdinalIgnoreCase));

                if (ctrl == null)
                {
                    Console.WriteLine($"   ℹ  [{ctrlId}] not found — already removed or not present.");
                    continue;
                }

                // Remove the row that contains this control
                var row = ctrl.Ancestors("row").FirstOrDefault();
                if (row != null)
                {
                    Console.WriteLine($"   ✗ Removing row containing [{ctrlId}]");
                    row.Remove();
                    removed++;
                }
            }

            Console.WriteLine();

            if (removed == 0)
            {
                Console.WriteLine("✓ No web resource controls found — form already clean.");
                Console.WriteLine("\nNote: The workflow Update Step error may have a different cause.");
                Console.WriteLine("Try clearing the CRM server cache or IIS reset.");
                return;
            }

            // ── Report remaining tabs ──────────────────────────────────────
            Console.WriteLine("Remaining tabs after fix:");
            foreach (var tab in doc.Descendants("tab"))
                Console.WriteLine($"   • tab name=\"{tab.Attribute("name")?.Value}\"");
            Console.WriteLine();

            // ── Push updated form XML ──────────────────────────────────────
            Console.Write($"Updating form XML ({removed} removal(s))... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");

            Console.Write($"Publishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ Removed {removed} web resource control(s) from \"{TargetForm}\".");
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
