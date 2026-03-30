using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

/// <summary>
/// Prints the exact classid used for statuscode/statecode in every incident form.
/// </summary>
class InspectStatusCodeClassId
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

        var crm = new CrmService(crmConfig);
        await crm.WhoAmI();

        var forms = await crm.GetListAsync(
            $"systemforms?$filter=objecttypecode eq '{EntityName}'" +
            "&$select=formid,name,type,formxml&$orderby=type asc,name asc");

        foreach (var form in forms ?? [])
        {
            var formXml = form["formxml"]?.ToString() ?? "";
            if (string.IsNullOrEmpty(formXml)) continue;

            var doc = XDocument.Parse(formXml);
            var targets = doc.Descendants("control")
                .Where(c =>
                {
                    var id = c.Attribute("id")?.Value ?? "";
                    var df = c.Attribute("datafieldname")?.Value ?? "";
                    return id.Equals("statuscode", StringComparison.OrdinalIgnoreCase)
                        || id.Equals("statecode",  StringComparison.OrdinalIgnoreCase)
                        || df.Equals("statuscode", StringComparison.OrdinalIgnoreCase)
                        || df.Equals("statecode",  StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (!targets.Any()) continue;

            Console.WriteLine($"[{form["name"]}]  type={form["type"]}");
            foreach (var c in targets)
                Console.WriteLine($"   id={c.Attribute("id")?.Value,-20} datafieldname={c.Attribute("datafieldname")?.Value,-20} classid={c.Attribute("classid")?.Value}");
            Console.WriteLine();
        }
    }
}
