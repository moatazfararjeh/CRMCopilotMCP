using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Makes "Case for Interactive experience" (Order=5, already working) take
/// priority over "Case" (Order=3) in the workflow Update Step editor by
/// setting "Case" Order to 99 and FallbackForm=false, and setting
/// "Case for Interactive experience" as FallbackForm=true Order=1.
/// This bypasses the IIS cache problem entirely.
/// </summary>
class SwapFormPriority
{
    const string EntityName  = "incident";
    const string FormToLower = "Case";                          // broken in workflow editor
    const string FormToRaise = "Case for Interactive experience"; // works in workflow editor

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
        Console.WriteLine("   Swap form priority: raise \"Case for Interactive experience\"");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml,isdefault&$orderby=name asc");

            if (forms == null) throw new Exception("No forms returned.");

            foreach (var form in forms)
            {
                var name    = form["name"]?.ToString() ?? "";
                var formId  = form["formid"]!.ToString();
                var formXml = form["formxml"]?.ToString() ?? "";

                bool isTarget = string.Equals(name, FormToLower, StringComparison.OrdinalIgnoreCase)
                             || string.Equals(name, FormToRaise, StringComparison.OrdinalIgnoreCase);
                if (!isTarget || string.IsNullOrEmpty(formXml)) continue;

                var doc = XDocument.Parse(formXml);
                var dc  = doc.Descendants("DisplayConditions").FirstOrDefault();

                string oldFallback = dc?.Attribute("FallbackForm")?.Value ?? "?";
                string oldOrder    = dc?.Attribute("Order")?.Value ?? "?";

                if (string.Equals(name, FormToLower, StringComparison.OrdinalIgnoreCase))
                {
                    // "Case" → deprioritise: FallbackForm=false, Order=99
                    if (dc == null)
                    {
                        doc.Root!.Add(new XElement("DisplayConditions",
                            new XAttribute("FallbackForm", "false"),
                            new XAttribute("Order", "99"),
                            new XElement("Everyone")));
                        dc = doc.Descendants("DisplayConditions").First();
                    }
                    dc.SetAttributeValue("FallbackForm", "false");
                    dc.SetAttributeValue("Order", "99");
                    Console.WriteLine($"   [{name}]  FallbackForm: {oldFallback}→false  Order: {oldOrder}→99");
                }
                else
                {
                    // "Case for Interactive experience" → prioritise: FallbackForm=true, Order=1
                    if (dc == null)
                    {
                        doc.Root!.Add(new XElement("DisplayConditions",
                            new XAttribute("FallbackForm", "true"),
                            new XAttribute("Order", "1"),
                            new XElement("Everyone")));
                        dc = doc.Descendants("DisplayConditions").First();
                    }
                    dc.SetAttributeValue("FallbackForm", "true");
                    dc.SetAttributeValue("Order", "1");
                    // Ensure <Everyone /> is present so all users see this form
                    if (!dc.Elements("Everyone").Any())
                        dc.Add(new XElement("Everyone"));
                    Console.WriteLine($"   [{name}]  FallbackForm: {oldFallback}→true  Order: {oldOrder}→1");
                }

                Console.Write($"   Pushing [{name}]... ");
                await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                    doc.ToString(SaveOptions.DisableFormatting));
                Console.WriteLine("✓");
            }

            Console.Write($"\nPublishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine("  ✓ Form priority updated.");
            Console.WriteLine("  \"Case for Interactive experience\" is now the fallback form.");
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
