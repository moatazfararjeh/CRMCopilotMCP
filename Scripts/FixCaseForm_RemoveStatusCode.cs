using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Removes statuscode and statecode controls from the "Case" form.
/// The workflow Update Step editor crashes (PicklistStatusControl.SetOptions NullRef)
/// when these fields are present on the form in workflow context.
/// "Case for Interactive experience" (which works) has neither of these fields.
/// </summary>
class FixCaseForm_RemoveStatusCode
{
    const string EntityName = "incident";
    const string TargetForm = "Case";

    static readonly HashSet<string> FieldsToRemove = new(StringComparer.OrdinalIgnoreCase)
    {
        "statuscode", "statecode"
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
        Console.WriteLine("   Fix \"Case\" — remove statuscode/statecode (crash in workflow)");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            Console.Write($"Fetching \"{TargetForm}\" form... ");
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

            var doc     = XDocument.Parse(formXml);
            int removed = 0;

            foreach (var field in FieldsToRemove)
            {
                var ctrl = doc.Descendants("control").FirstOrDefault(c =>
                    string.Equals(c.Attribute("datafieldname")?.Value, field,
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Attribute("id")?.Value, field,
                        StringComparison.OrdinalIgnoreCase));

                if (ctrl == null)
                {
                    Console.WriteLine($"   ℹ  [{field}] not found — already absent.");
                    continue;
                }

                // Remove the entire row containing this control
                var row = ctrl.Ancestors("row").FirstOrDefault();
                if (row != null)
                {
                    Console.WriteLine($"   ✗ Removing row containing [{field}]");
                    row.Remove();
                    removed++;
                }
            }

            if (removed == 0)
            {
                Console.WriteLine("\n✓ Fields already absent — nothing to do.");
                return;
            }

            Console.Write($"\nUpdating form XML ({removed} removal(s))... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");

            Console.Write($"Publishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ Removed statuscode/statecode from \"{TargetForm}\".");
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
