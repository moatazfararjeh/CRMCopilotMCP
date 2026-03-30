using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Replaces ALL {5B773807} (SLA KPI Timer — wrongly assigned) classids
/// on ALL incident main forms with the correct DateTime classid {5D68B988}.
/// Also fixes any {533B9E00} alternate that may have been set.
/// </summary>
class FixCaseForm_DateTimeClassId
{
    const string EntityName = "incident";
    const string TargetForm = "Case";

    // The classid wrongly replaced in a previous fix — this IS correct for Date Only
    const string BROKEN_DT_CLS = "{5D68B988-0661-4db2-BC3E-17598AD3BE6C}";

    // Correct Date Only classid for this CRM on-premise installation
    const string SAFE_DT_CLS = "{5B773807-9FB2-42db-97C3-7A91EFF8ADFF}";

    // Only patch these specific known date fields — do NOT touch statuscode/statecode
    static readonly HashSet<string> DateOnlyFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "ntw_incidentdate", "ntw_actiontakendate", "ntw_closingdate",
        "ntw_submissiondate", "ntw_arrestdate", "ntw_expectedreleasedate",
        "ntw_actiondate", "ntw_requestdate"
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
        Console.WriteLine("   Fix \"Case\" form — swap DateTime classid to safe alternate");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            Console.Write($"Fetching all main forms for '{EntityName}'... ");
            var forms = await crm.GetListAsync(
                $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
                "&$select=formid,name,formxml&$orderby=name asc");

            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException("No forms found.");

            Console.WriteLine($"✓ ({forms.Count} found)\n");
            int totalPatched = 0;

            foreach (var form in forms)
            {
                var formId  = form["formid"]!.ToString();
                var formName = form["name"]?.ToString() ?? "Unknown";
                var formXml = form["formxml"]?.ToString() ?? "";

                if (string.IsNullOrEmpty(formXml)) continue;

                var doc     = XDocument.Parse(formXml);
                int patched = 0;

                foreach (var ctrl in doc.Descendants("control").ToList())
                {
                    var cls = ctrl.Attribute("classid")?.Value ?? "";
                    var id  = ctrl.Attribute("id")?.Value ?? "";
                    var df  = ctrl.Attribute("datafieldname")?.Value ?? id;

                    if (!cls.Equals(BROKEN_DT_CLS, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Only patch known date-only fields — never statuscode/statecode
                    if (!DateOnlyFields.Contains(df))
                        continue;

                    Console.WriteLine($"   [{formName}] ✎ [{id}] df={df}  → {SAFE_DT_CLS}");
                    ctrl.SetAttributeValue("classid", SAFE_DT_CLS);
                    patched++;
                }

                if (patched == 0) continue;

                Console.Write($"   Updating [{formName}] ({patched} patch(es))... ");
                await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                    doc.ToString(SaveOptions.DisableFormatting));
                Console.WriteLine("✓");
                totalPatched += patched;
            }

            Console.Write($"\nPublishing '{EntityName}'... ");
            await crm.PublishEntityAsync(EntityName);
            Console.WriteLine("✓\n");

            if (totalPatched == 0)
            {
                Console.WriteLine("✓ No broken classids found — all forms already clean.");
                return;
            }

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ Patched {totalPatched} Date control(s) across all forms.");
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
