using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

class InspectCrm
{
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

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓\n");

        const string AdminAppId = "e28ee0b5-1a6d-4229-b2ca-3bd99c5a861c";

        // 1. Get App Module details including sitemap and components
        Console.WriteLine("=== Admin Application details ===\n");
        try
        {
            var app = await crm.GetAsync(
                $"appmodules({AdminAppId})?$select=appmoduleid,name,uniquename,clienttype,navigationtype");
            Console.WriteLine($"  name        : {app?["name"]}");
            Console.WriteLine($"  uniquename  : {app?["uniquename"]}");
            Console.WriteLine($"  clienttype  : {app?["clienttype"]}");
            Console.WriteLine($"  navtype     : {app?["navigationtype"]}");
        }
        catch (Exception ex) { Console.WriteLine($"  ERROR: {ex.Message[..Math.Min(200, ex.Message.Length)]}"); }

        Console.WriteLine();

        // 2. Get the App's SiteMap via relationship
        Console.WriteLine("=== App SiteMap (via appmodule_sitemapid) ===\n");
        try
        {
            var smap = await crm.GetAsync(
                $"appmodules({AdminAppId})/appmodule_sitemapid?$select=sitemapid,sitemapname,sitemapxml");
            Console.WriteLine($"  sitemapid   : {smap?["sitemapid"]}");
            Console.WriteLine($"  sitemapname : {smap?["sitemapname"]}");
            Console.WriteLine($"  XML:\n{smap?["sitemapxml"]}");
        }
        catch (Exception ex) { Console.WriteLine($"  appmodule_sitemapid error: {ex.Message[..Math.Min(200, ex.Message.Length)]}"); }

        // 3. Alternative — query sitemaps filtered by appmoduleid
        Console.WriteLine("\n=== SiteMaps (all, with XML) ===\n");
        try
        {
            var sitemaps = await crm.GetListAsync(
                "sitemaps?$select=sitemapid,sitemapname,componentstate,sitemapxml");
            foreach (var s in sitemaps ?? [])
            {
                Console.WriteLine($"  [{s["sitemapid"]}]  name='{s["sitemapname"]}'  state={s["componentstate"]}");
                Console.WriteLine($"  XML: {s["sitemapxml"]}");
                Console.WriteLine();
            }
        }
        catch (Exception ex) { Console.WriteLine($"  sitemaps error: {ex.Message[..Math.Min(200, ex.Message.Length)]}"); }

        // Get app-specific sitemap via appmodule components
        Console.WriteLine("=== App-specific SiteMap ===\n");
        try
        {
            // Try getting the sitemap tied to this app via its components
            var appSiteMap = await crm.GetListAsync(
                $"appmodules({AdminAppId})/appmodule_sitemapid?$select=sitemapid,sitemapname,sitemapxml");
            foreach (var s in appSiteMap ?? [])
            {
                Console.WriteLine($"  sitemapid: {s["sitemapid"]}");
                Console.WriteLine($"  name     : {s["sitemapname"]}");
                Console.WriteLine($"  XML      : {s["sitemapxml"]}");
            }
        }
        catch (Exception ex) { Console.WriteLine($"  ERROR: {ex.Message[..Math.Min(300, ex.Message.Length)]}"); }

        // Try the app module components directly
        Console.WriteLine("\n=== AppModule Components (type=62=SiteMap) ===\n");
        try
        {
            var comps = await crm.GetListAsync(
                $"appmodulecomponents?$filter=_appmoduleid_value eq {AdminAppId} and componenttype eq 62" +
                "&$select=appmodulecomponentid,componenttype,objectid");
            foreach (var c in comps ?? [])
                Console.WriteLine($"  componentid={c["appmodulecomponentid"]}  objectid={c["objectid"]}");
        }
        catch (Exception ex) { Console.WriteLine($"  ERROR: {ex.Message[..Math.Min(300, ex.Message.Length)]}"); }

        // Try appmodulecomponents for entities (type=1)
        Console.WriteLine("\n=== AppModule Entity Components (type=1) ===\n");
        try
        {
            var comps = await crm.GetListAsync(
                $"appmodulecomponents?$filter=_appmoduleid_value eq {AdminAppId} and componenttype eq 1" +
                "&$select=appmodulecomponentid,componenttype,objectid&$top=50");
            foreach (var c in comps ?? [])
                Console.WriteLine($"  componentid={c["appmodulecomponentid"]}  objectid={c["objectid"]}");
        }
        catch (Exception ex) { Console.WriteLine($"  ERROR: {ex.Message[..Math.Min(300, ex.Message.Length)]}"); }
    }
}
