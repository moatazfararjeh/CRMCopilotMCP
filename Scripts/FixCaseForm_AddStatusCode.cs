using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Adds the required statuscode field back to the "Case" form.
/// The workflow Update Step editor (entityform.aspx) requires statuscode
/// to be present in the form as a PicklistStatusControl — its absence
/// causes a NullReferenceException in PicklistStatusControl.SetOptions().
/// </summary>
class FixCaseForm_AddStatusCode
{
    const string EntityName = "incident";
    const string TargetForm = "Case";

    // correct classid for statuscode/statecode as used in all working incident forms
    const string CLS_STATUS = "{5D68B988-0661-4db2-BC3E-17598AD3BE6C}";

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
        Console.WriteLine("   Fix \"Case\" form — add statuscode field (required by workflow)");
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

            var doc = XDocument.Parse(formXml);

            // Check which system fields are already present
            var existingControls = doc.Descendants("control")
                .Select(c => c.Attribute("datafieldname")?.Value ?? c.Attribute("id")?.Value ?? "")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            Console.WriteLine("Existing fields: " + string.Join(", ", existingControls));
            Console.WriteLine();

            // Fix classid on any statuscode/statecode controls already present with wrong classid
            int patched = 0;
            foreach (var ctrl in doc.Descendants("control").ToList())
            {
                var df  = ctrl.Attribute("datafieldname")?.Value ?? "";
                var id  = ctrl.Attribute("id")?.Value ?? "";
                var cls = ctrl.Attribute("classid")?.Value ?? "";

                bool isStatusField = df.Equals("statuscode", StringComparison.OrdinalIgnoreCase)
                                  || df.Equals("statecode",  StringComparison.OrdinalIgnoreCase)
                                  || id.Equals("statuscode", StringComparison.OrdinalIgnoreCase)
                                  || id.Equals("statecode",  StringComparison.OrdinalIgnoreCase);

                // statuscode/statecode must use {5D68B988} — revert if incorrectly set to {5B773807}
                if (isStatusField && cls.Equals("{5B773807-9FB2-42db-97C3-7A91EFF8ADFF}",
                        StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"   ✎ Reverting [{id}]  {cls} → {CLS_STATUS}");
                    ctrl.SetAttributeValue("classid", CLS_STATUS);
                    patched++;
                }
            }

            if (patched > 0)
                Console.WriteLine();

            // Fields required by the workflow Update Step editor
            var required = new[]
            {
                ("statuscode", "Status Reason", CLS_STATUS),
                ("statecode",  "Status",        CLS_STATUS),
            };

            var firstSection = doc.Descendants("section").FirstOrDefault()
                ?? throw new InvalidOperationException("No sections found in form.");

            var rows = firstSection.Element("rows")
                ?? throw new InvalidOperationException("No rows element found.");

            int added = 0;
            foreach (var (field, label, cls) in required)
            {
                if (existingControls.Contains(field))
                {
                    Console.WriteLine($"   ✓ [{field}] already present.");
                    continue;
                }

                Console.WriteLine($"   + Adding [{field}] ({label}) to first section.");

                rows.Add(new XElement("row",
                    new XElement("cell",
                        new XAttribute("id",        Guid.NewGuid().ToString("B")),
                        new XAttribute("visible",   "true"),
                        new XAttribute("showlabel", "true"),
                        new XElement("labels",
                            new XElement("label",
                                new XAttribute("description",  label),
                                new XAttribute("languagecode", "1033"))),
                        new XElement("control",
                            new XAttribute("id",            field),
                            new XAttribute("classid",       cls),
                            new XAttribute("datafieldname", field),
                            new XAttribute("disabled",      "false"))),
                    new XElement("cell",
                        new XAttribute("id",        Guid.NewGuid().ToString("B")),
                        new XAttribute("visible",   "true"),
                        new XAttribute("showlabel", "true"),
                        new XElement("labels",
                            new XElement("label",
                                new XAttribute("description",  ""),
                                new XAttribute("languagecode", "1033"))))));

                added++;
            }

            if (added == 0 && patched == 0)
            {
                Console.WriteLine("\n✓ All required fields already present with correct classid — no changes needed.");
                return;
            }

            Console.Write($"\nUpdating form XML ({added} added, {patched} patched)... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");

            Console.Write($"Publishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ Added {added} field(s) to \"{TargetForm}\" and published.");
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
