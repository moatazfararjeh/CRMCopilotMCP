using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class AddEntitiesToAdminApp
{
    const string AdminAppId      = "e28ee0b5-1a6d-4229-b2ca-3bd99c5a861c";
    const string AdminAppUnique  = "ntw_AdminApplication";
    const string SolutionName    = "MVPServices";

    // ── All 14 lookup entities with bilingual display names ────────────────
    record EntityDef(
        string LogicalName,
        string DisplayEn,
        string DisplayAr,
        string EntitySetName);

    static readonly EntityDef[] Entities =
    [
        new("ntw_region",                  "Region",                   "المنطقة",               "ntw_regions"),
        new("ntw_prison",                  "Prison",                   "السجن",                 "ntw_prisons"),
        new("ntw_nationality",             "Nationality",              "الجنسية",               "ntw_nationalities"),
        new("ntw_prisonerstatus",          "Prisoner Status",          "حالة النزيل",           "ntw_prisonerstatuses"),
        new("ntw_primarycasecategory",     "Primary Case Category",    "تصنيف الشكوى الأساسي",  "ntw_primarycasecategories"),
        new("ntw_secondarycasecategory",   "Secondary Case Category",  "تصنيف الشكوى الفرعي",   "ntw_secondarycasecategories"),
        new("ntw_exitreason",              "Exit Reason",              "سبب الخروج",            "ntw_exitreasons"),
        new("ntw_relationship",            "Relationship",             "صلة القرابة",           "ntw_relationships"),
        new("ntw_complaintsource",         "Complaint Source",         "مصدر الشكوى",           "ntw_complaintsources"),
        new("ntw_complainttype",           "Complaint Type",           "نوع الشكوى",            "ntw_complainttypes"),
        new("ntw_complaintclassification", "Complaint Classification", "تصنيف الشكوى",          "ntw_complaintclassifications"),
        new("ntw_transfertype",            "Transfer Type",            "نوع النقل",             "ntw_transfertypes"),
        new("ntw_requestsource",           "Request Source",           "مصدر الطلب",            "ntw_requestsources"),
        new("ntw_rejectreason",            "Reject Reason",            "سبب الرفض",             "ntw_rejectreasons"),
    ];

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

        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   Add Lookup Entities → Admin Application SiteMap");
        Console.WriteLine($"  App    : {AdminAppUnique}");
        Console.WriteLine($"  AppId  : {AdminAppId}");
        Console.WriteLine($"  Groups : Lookups (البيانات الأساسية / Basic Data)");
        Console.WriteLine($"  Entities: {Entities.Length}");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        // ── Step 1: Resolve entity MetadataIds ───────────────────────────
        Console.WriteLine("── Step 1: Resolving entity MetadataIds...");
        var entityIds = new Dictionary<string, Guid>();
        foreach (var e in Entities)
        {
            try
            {
                var def = await crm.GetEntityDefinitionAsync(e.LogicalName);
                var id  = Guid.Parse(def!["MetadataId"]!.ToString());
                entityIds[e.LogicalName] = id;
                Console.WriteLine($"   ✓ {e.LogicalName,-35} [{id}]");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ✗ {e.LogicalName,-35} ERROR: {ex.Message[..Math.Min(80, ex.Message.Length)]}");
            }
        }

        // ── Step 2: Skipped — App components managed via SiteMap on this CRM version.

        // ── Step 3: Find or create the Admin App's own sitemap ────────────
        Console.WriteLine("── Step 3: Updating App SiteMap...");
        try
        {
            // Query all app-aware sitemaps
            var sitemaps = await crm.GetListAsync(
                "sitemaps?$filter=isappaware eq true" +
                "&$select=sitemapid,sitemapname,sitemapnameunique,sitemapxml");

            // Find the Admin App's sitemap: matches by unique name or name
            var adminSm = sitemaps?.FirstOrDefault(s =>
                s["sitemapnameunique"]?.ToString()
                    ?.Contains("Admin",  StringComparison.OrdinalIgnoreCase) == true ||
                s["sitemapname"]?.ToString()
                    ?.Contains("Admin",  StringComparison.OrdinalIgnoreCase) == true ||
                s["sitemapnameunique"]?.ToString()
                    ?.Contains("ntw",    StringComparison.OrdinalIgnoreCase) == true);

            // Exclude known non-admin sitemaps
            var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Customer Service Hub", "Dynamics 365 App for Outlook",
                "Sales Team Member", "Customerservicehub",
                "AppforOutlookModule", "msdyn_TeamMember_Sales"
            };
            adminSm ??= sitemaps?.FirstOrDefault(s =>
                !exclude.Contains(s["sitemapname"]?.ToString() ?? "") &&
                !exclude.Contains(s["sitemapnameunique"]?.ToString() ?? ""));

            string sitemapId;
            string currentXml;

            if (adminSm != null)
            {
                sitemapId  = adminSm["sitemapid"]!.ToString();
                currentXml = adminSm["sitemapxml"]?.ToString() ?? "";
                Console.WriteLine($"   Found Admin SiteMap [{sitemapId}]  name='{adminSm["sitemapname"]}'  unique='{adminSm["sitemapnameunique"]}'");

                if (string.IsNullOrEmpty(currentXml))
                    currentXml = "<SiteMap><Area Id=\"ntw_admin\"><Group Id=\"placeholder\"></Group></Area></SiteMap>";

                var newXml = InjectLookupGroup(currentXml);
                Console.Write("   Injecting Lookup Entities group... ");
                await crm.PatchAsync($"sitemaps({sitemapId})", new JObject { ["sitemapxml"] = newXml });
                Console.WriteLine("✓");
            }
            else
            {
                Console.WriteLine("   ⚠ No Admin SiteMap found — creating and linking a new one...");
                sitemapId = await CreateAndLinkSiteMap(crm);
            }

            // Associate this sitemap with the Admin App module via $ref
            Console.Write($"   Associating SiteMap [{sitemapId}] with Admin App... ");
            try
            {
                await crm.PostAsync(
                    $"appmodules({AdminAppId})/appmodule_sitemapid/$ref",
                    new JObject { ["@odata.id"] = $"{crm.ServiceUrl}sitemaps({sitemapId})" });
                Console.WriteLine("✓");
            }
            catch (Exception exRef)
            {
                Console.WriteLine($"⚠ (ref link skipped: {exRef.Message[..Math.Min(80, exRef.Message.Length)]})");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ✗ SiteMap error: {ex.Message[..Math.Min(200, ex.Message.Length)]}");
        }

        // ── Step 4: Publish app ───────────────────────────────────────────
        Console.WriteLine("\n── Step 4: Publishing Admin Application...");
        try
        {
            await crm.PublishAllCustomizationsAsync();
            Console.WriteLine("   ✓ Published.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ✗ Publish error: {ex.Message[..Math.Min(100, ex.Message.Length)]}");
        }

        // ── Summary ───────────────────────────────────────────────────────
        Console.WriteLine("\n═══════════════════════════════════════════════════════");
        Console.WriteLine("   DONE");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine($"  Entities resolved : {entityIds.Count}/{Entities.Length}");
        Console.WriteLine($"  App               : Admin Application ({AdminAppId})");
        Console.WriteLine($"  SiteMap group     : Lookup Entities / الكيانات المرجعية");
        Console.WriteLine("═══════════════════════════════════════════════════════");
    }

    // ── Inject a "Lookup Entities" Group into the existing SiteMap ────────
    static string InjectLookupGroup(string sitemapXml)
    {
        var doc = XDocument.Parse(sitemapXml);

        // Remove any existing ntw_lookups group to avoid duplicates
        doc.Descendants("Group")
           .Where(g => g.Attribute("Id")?.Value == "ntw_lookups")
           .ToList()
           .ForEach(g => g.Remove());

        // Build the new Group with all 14 entities as SubAreas
        var group = new XElement("Group",
            new XAttribute("Id", "ntw_lookups"),
            new XAttribute("IsProfile", "false"),
            new XElement("Titles",
                new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", "Lookup Entities")),
                new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", "الكيانات المرجعية"))),
            Entities.Select(e =>
                new XElement("SubArea",
                    new XAttribute("Id",     $"nav_{e.LogicalName.Replace("ntw_", "ntw")}"),
                    new XAttribute("Entity", e.LogicalName),
                    new XAttribute("Title",  e.DisplayEn),
                    new XAttribute("Icon",   "/_imgs/ico_16_customentity.png"),
                    new XElement("Titles",
                        new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", e.DisplayEn)),
                        new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", e.DisplayAr)))
                )).ToArray<object>());

        // Find the first Area element; add Group inside it, or create Area if missing
        var area = doc.Descendants("Area").FirstOrDefault();
        if (area == null)
        {
            area = new XElement("Area",
                new XAttribute("Id", "ntw_admin"),
                new XElement("Titles",
                    new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", "Administration")),
                    new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", "الإدارة"))));
            doc.Root!.Add(area);
        }
        area.Add(group);

        return doc.ToString(SaveOptions.DisableFormatting);
    }

    // ── Create a brand-new SiteMap for the Admin App ──────────────────────
    static async Task<string> CreateAndLinkSiteMap(CrmService crm)
    {
        var sitemapXml = BuildFullSiteMap();
        string sitemapId = null;
        Console.Write("   Creating and linking new SiteMap record... ");
        try
        {
            // Create new SiteMap
            var id = await crm.PostAsync("sitemaps", new JObject
            {
                ["sitemapname"]       = "Admin Application SiteMap",
                ["sitemapnameunique"] = "ntw_AdminApplication_SiteMap",
                ["sitemapxml"]        = sitemapXml,
                ["isappaware"]        = true
            });
            Console.WriteLine($"✓ [{id}]");
            if (!Guid.TryParse(id, out var sitemapGuid)) throw new Exception("Invalid GUID returned");

            // Link the new SiteMap to the Admin Application
            Console.Write("   Linking SiteMap to Admin Application... ");
            await crm.PatchAsync($"appmodules({AdminAppId})", new JObject
            {
                ["sitemapid@odata.bind"] = $"/sitemaps({sitemapGuid})"
            });
            Console.WriteLine("✓");

            sitemapId = id;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ {ex.Message[..Math.Min(200, ex.Message.Length)]}");
        }
        return sitemapId;
    }

    static string BuildFullSiteMap()
    {
        var subAreas = Entities.Select(e =>
            new XElement("SubArea",
                new XAttribute("Id",     $"nav_{e.LogicalName.Replace("ntw_", "ntw")}"),
                new XAttribute("Entity", e.LogicalName),
                new XAttribute("Icon",   "/_imgs/ico_16_customentity.png"),
                new XElement("Titles",
                    new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", e.DisplayEn)),
                    new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", e.DisplayAr)))
            )).ToArray<object>();

        var doc = new XDocument(
            new XElement("SiteMap",
                new XElement("Area",
                    new XAttribute("Id", "ntw_admin"),
                    new XElement("Titles",
                        new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", "Administration")),
                        new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", "الإدارة"))),
                    new XElement("Group",
                        new XAttribute("Id", "ntw_lookups"),
                        new XAttribute("IsProfile", "false"),
                        new XElement("Titles",
                            new XElement("Title", new XAttribute("LCID", "1033"), new XAttribute("Title", "Lookup Entities")),
                            new XElement("Title", new XAttribute("LCID", "1025"), new XAttribute("Title", "الكيانات المرجعية"))),
                        subAreas))));

        return doc.ToString(SaveOptions.DisableFormatting);
    }
}
