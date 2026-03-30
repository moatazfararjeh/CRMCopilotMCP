using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Inspects the workflow 06cc7fca-f72d-4df0-a26c-11f2f2871d7a
/// and diagnoses why the Update Step editor crashes on the incident form.
/// Also strips unsupported controls (web resources, subgrids) from a
/// lightweight "workflow-safe" copy of the Case form.
/// </summary>
class FixWorkflow_IncidentUpdateStep
{
    const string EntityName  = "incident";
    const string WorkflowId  = "06cc7fca-f72d-4df0-a26c-11f2f2871d7a";
    const string TargetForm  = "Case";

    // ClassIds that are NOT supported in the workflow Update Step editor
    static readonly HashSet<string> UnsupportedClassIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "{9FDF5F91-88B1-47f4-AD53-C11EFC01A01D}",  // Web Resource
        "{E7A81278-8635-4d9e-8D4D-59480B391C5B}",  // Subgrid
        "{5C5600E0-1D6E-4205-A272-BE80DA87FD42}",  // Notes (on-premise)
        "{5F5EB9F4-C5FF-4165-B4F4-BE8E23C9D43B}",  // Timeline (UCI)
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
        Console.WriteLine("   Fix incident \"Case\" form for workflow Update Step editor");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── 1. Inspect workflow ───────────────────────────────────────
            Console.Write($"Fetching workflow {WorkflowId}... ");
            var wf = await crm.GetAsync(
                $"workflows({WorkflowId})?$select=name,xaml,primaryentity,statecode");
            if (wf != null)
            {
                Console.WriteLine($"✓");
                Console.WriteLine($"   Name   : {wf["name"]}");
                Console.WriteLine($"   Entity : {wf["primaryentity"]}");
                Console.WriteLine($"   State  : {wf["statecode"]}");

                var xaml = wf["xaml"]?.ToString() ?? "";
                if (!string.IsNullOrEmpty(xaml))
                {
                    // Find UpdateStep1 in the XAML
                    var stepIdx = xaml.IndexOf("UpdateStep1", StringComparison.OrdinalIgnoreCase);
                    if (stepIdx >= 0)
                    {
                        var snippet = xaml[Math.Max(0, stepIdx - 100)..Math.Min(xaml.Length, stepIdx + 300)];
                        Console.WriteLine($"\n   UpdateStep1 context:\n   ...{snippet}...\n");
                    }
                }
            }
            else
            {
                Console.WriteLine("not found");
            }

            // ── 2. Fetch all incident main forms ──────────────────────────
            Console.Write($"\nFetching all main forms for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml&$orderby=name asc");

            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException("No main forms found.");

            Console.WriteLine($"✓ ({forms.Count} found)");

            int totalFixed = 0;

            foreach (var form in forms)
            {
                var formId   = form["formid"]!.ToString();
                var formName = form["name"]?.ToString() ?? "Unknown";
                var formXml  = form["formxml"]?.ToString() ?? "";

                Console.WriteLine($"\n── [{formName}]  [{formId[..8]}...]");

                if (string.IsNullOrEmpty(formXml)) { Console.WriteLine("   (no XML)"); continue; }

                var doc = XDocument.Parse(formXml);
                int removed = 0;

                // Remove rows containing unsupported controls entirely
                var unsupportedControls = doc.Descendants("control")
                    .Where(c => UnsupportedClassIds.Contains(
                        c.Attribute("classid")?.Value ?? ""))
                    .ToList();

                foreach (var ctrl in unsupportedControls)
                {
                    var classId  = ctrl.Attribute("classid")?.Value ?? "";
                    var ctrlId   = ctrl.Attribute("id")?.Value ?? "";

                    // Walk up: control → cell → row → rows (remove the row)
                    var row = ctrl.Ancestors("row").FirstOrDefault();
                    if (row != null)
                    {
                        Console.WriteLine($"   ✗ Removing row with unsupported control [{ctrlId}] classid={classId}");
                        row.Remove();
                        removed++;
                    }
                    // Also remove empty sections/tabs that held only this control
                }

                // Remove sections that are now empty (no rows with cells that have controls)
                var emptySections = doc.Descendants("section")
                    .Where(s => !s.Descendants("control").Any())
                    .ToList();
                foreach (var sec in emptySections)
                {
                    Console.WriteLine($"   ✗ Removing empty section [{sec.Attribute("name")?.Value}]");
                    sec.Remove();
                    removed++;
                }

                // Remove tabs that are now empty
                var emptyTabs = doc.Descendants("tab")
                    .Where(t => !t.Descendants("section").Any())
                    .ToList();
                foreach (var tab in emptyTabs)
                {
                    Console.WriteLine($"   ✗ Removing empty tab [{tab.Attribute("name")?.Value}]");
                    tab.Remove();
                    removed++;
                }

                if (removed == 0)
                {
                    Console.WriteLine("   ✓ No unsupported controls found.");
                    continue;
                }

                Console.Write($"   Pushing {removed} removal(s)... ");
                await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                    doc.ToString(SaveOptions.DisableFormatting));
                Console.WriteLine("✓");

                Console.Write("   Publishing... ");
                await crm.PublishEntityAsync(EntityName);
                Console.WriteLine("✓");

                totalFixed++;
            }

            Console.WriteLine("\n═══════════════════════════════════════════════════════════════");
            Console.WriteLine(totalFixed == 0
                ? "  ✓ No unsupported controls found — forms are already clean."
                : $"  ✓ Cleaned {totalFixed} form(s). Retry the workflow Update Step editor.");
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
