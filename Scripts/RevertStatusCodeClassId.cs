using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Reverts statuscode on all incident forms back to {5D68B988} (correct for status picklist).
/// {5B773807} was incorrectly applied to statuscode by FixCaseForm_DateTimeClassId.
/// </summary>
class RevertStatusCodeClassId
{
    const string EntityName      = "incident";
    const string STATUS_CLS      = "{5D68B988-0661-4db2-BC3E-17598AD3BE6C}"; // correct for statuscode
    const string WRONG_DATE_CLS  = "{5B773807-9FB2-42db-97C3-7A91EFF8ADFF}"; // Date Only — wrong for statuscode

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
        Console.WriteLine("   Revert statuscode classid — all incident forms");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        var forms = await crm.GetListAsync(
            $"systemforms?$filter=objecttypecode eq '{EntityName}' and type eq 2" +
            "&$select=formid,name,formxml&$orderby=name asc");

        int totalFixed = 0;

        foreach (var form in forms ?? [])
        {
            var formId  = form["formid"]!.ToString();
            var formName = form["name"]?.ToString() ?? "";
            var formXml = form["formxml"]?.ToString() ?? "";
            if (string.IsNullOrEmpty(formXml)) continue;

            var doc     = XDocument.Parse(formXml);
            int patched = 0;

            foreach (var ctrl in doc.Descendants("control").ToList())
            {
                var df  = ctrl.Attribute("datafieldname")?.Value ?? "";
                var id  = ctrl.Attribute("id")?.Value ?? "";
                var cls = ctrl.Attribute("classid")?.Value ?? "";

                bool isStatus = df.Equals("statuscode", StringComparison.OrdinalIgnoreCase)
                             || df.Equals("statecode",  StringComparison.OrdinalIgnoreCase);

                if (isStatus && cls.Equals(WRONG_DATE_CLS, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"   [{formName}] ✎ [{id}]  {WRONG_DATE_CLS} → {STATUS_CLS}");
                    ctrl.SetAttributeValue("classid", STATUS_CLS);
                    patched++;
                }
            }

            if (patched == 0) continue;

            Console.Write($"   Updating [{formName}]... ");
            await crm.UpdateFormXmlAsync(Guid.Parse(formId),
                doc.ToString(SaveOptions.DisableFormatting));
            Console.WriteLine("✓");
            totalFixed++;
        }

        Console.Write($"\nPublishing '{EntityName}'... ");
        await crm.PublishEntityAsync(EntityName);
        Console.WriteLine("✓\n");

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine(totalFixed == 0
            ? "  ✓ All statuscode classids already correct."
            : $"  ✓ Fixed statuscode on {totalFixed} form(s).");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
    }
}
