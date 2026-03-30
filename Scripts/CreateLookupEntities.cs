using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class CreateLookupEntities
{
    const string SolutionName = "MVPServices";

    // ── Entity definitions ────────────────────────────────────────────────
    record EntityDef(
        string LogicalName,
        string DisplayNameEn,
        string DisplayNameAr,
        string PluralNameEn,
        bool   HasServiceType = false,
        string? LookupTarget  = null,     // e.g. "ntw_region" for ntw_prison
        string? LookupSchema  = null,     // e.g. "ntw_regionid"
        string? LookupDisplayEn = null,
        string? LookupDisplayAr = null
    );

    static readonly EntityDef[] Entities =
    [
        // ── Phase 3 entities ──
        new("ntw_region",                  "Region",                    "المنطقة",               "Regions"),
        new("ntw_prison",                  "Prison",                    "السجن",                 "Prisons",
            LookupTarget: "ntw_region", LookupSchema: "ntw_regionid",
            LookupDisplayEn: "Region",  LookupDisplayAr: "المنطقة"),
        new("ntw_nationality",             "Nationality",               "الجنسية",               "Nationalities"),
        new("ntw_prisonerstatus",          "Prisoner Status",           "حالة النزيل",           "Prisoner Statuses"),
        new("ntw_primarycasecategory",     "Primary Case Category",     "تصنيف الشكوى الأساسي",  "Primary Case Categories"),
        new("ntw_secondarycasecategory",   "Secondary Case Category",   "تصنيف الشكوى الفرعي",   "Secondary Case Categories"),
        new("ntw_exitreason",              "Exit Reason",               "سبب الخروج",            "Exit Reasons"),
        new("ntw_relationship",            "Relationship",              "صلة القرابة",           "Relationships"),
        new("ntw_complaintsource",         "Complaint Source",          "مصدر الشكوى",           "Complaint Sources"),
        new("ntw_complainttype",           "Complaint Type",            "نوع الشكوى",            "Complaint Types"),
        new("ntw_complaintclassification", "Complaint Classification",  "تصنيف الشكوى",          "Complaint Classifications"),
        // ── Phase 5 entities ──
        new("ntw_transfertype",            "Transfer Type",             "نوع النقل",             "Transfer Types"),
        new("ntw_requestsource",           "Request Source",            "مصدر الطلب",            "Request Sources"),
        new("ntw_rejectreason",            "Reject Reason",             "سبب الرفض",             "Reject Reasons",
            HasServiceType: true),
    ];

    // ── Entry point ───────────────────────────────────────────────────────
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
        Console.WriteLine("   Phase 1 — Create Lookup Reference Entities");
        Console.WriteLine($"  Entities: {Entities.Length}   Solution: {SolutionName}");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            var results = new List<(string Name, string Id, string Status)>();

            foreach (var e in Entities)
            {
                Console.WriteLine($"── {e.LogicalName}  ({e.DisplayNameEn} / {e.DisplayNameAr})");

                try
                {
                    var entityId = await CreateOrSkipEntity(crm, e);
                    await AddStandardFields(crm, e);
                    await crm.AddComponentToSolutionAsync(SolutionName, 1, Guid.Parse(entityId));
                    Console.WriteLine($"   ✓ Added to solution '{SolutionName}'");
                    await crm.PublishEntityAsync(e.LogicalName);
                    Console.WriteLine($"   ✓ Published\n");
                    results.Add((e.LogicalName, entityId, "✓ Created"));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"   ✗ FAILED: {ex.Message}\n");
                    results.Add((e.LogicalName, "-", $"✗ {ex.Message[..Math.Min(60, ex.Message.Length)]}"));
                }
            }

            // ── Summary ───────────────────────────────────────────────────
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("   SUMMARY");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            foreach (var (name, id, status) in results)
                Console.WriteLine($"  {status,-12} {name,-35} {id[..Math.Min(8, id.Length)]}...");
            Console.WriteLine("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ── Create entity or skip if already exists ───────────────────────────
    static async Task<string> CreateOrSkipEntity(CrmService crm, EntityDef e)
    {
        Console.Write($"   Checking '{e.LogicalName}'... ");

        JObject? existing = null;
        try { existing = await crm.GetEntityDefinitionAsync(e.LogicalName); }
        catch (HttpRequestException ex) when (ex.Message.Contains("NotFound") || ex.Message.Contains("404") || ex.Message.Contains("does not exist")) { }

        if (existing != null)
        {
            var existingId = existing["MetadataId"]!.ToString();
            Console.WriteLine($"already exists [{existingId[..8]}...] — skipping creation.");
            return existingId;
        }

        Console.WriteLine("not found, creating...");
        Console.Write($"   Creating entity... ");

        var entityDef = new JObject
        {
            ["@odata.type"]           = "Microsoft.Dynamics.CRM.EntityMetadata",
            ["SchemaName"]            = e.LogicalName,
            ["DisplayName"]           = Label(e.DisplayNameEn, e.DisplayNameAr),
            ["DisplayCollectionName"] = Label(e.PluralNameEn),
            ["Description"]           = Label(""),
            ["OwnershipType"]         = "OrganizationOwned",
            ["HasActivities"]         = false,
            ["HasNotes"]              = false,
            ["IsActivity"]            = false,
            ["PrimaryNameAttribute"]  = "ntw_name",
            ["Attributes"] = new JArray
            {
                new JObject
                {
                    ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                    ["SchemaName"]    = "ntw_name",
                    ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" },
                    ["DisplayName"]   = Label("Name", "الاسم"),
                    ["MaxLength"]     = 200,
                    ["IsPrimaryName"] = true
                }
            }
        };

        var entityId = (await crm.CreateEntityAsync(entityDef))
            ?? throw new InvalidOperationException("Entity creation returned null ID.");
        Console.WriteLine($"✓ [{entityId[..8]}...]");
        return entityId;
    }

    // ── Add standard + entity-specific fields ─────────────────────────────
    static async Task AddStandardFields(CrmService crm, EntityDef e)
    {
        // ntw_code
        await TryAddAttribute(crm, e.LogicalName, new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
            ["SchemaName"]    = "ntw_code",
            ["DisplayName"]   = Label("Code", "الكود"),
            ["MaxLength"]     = 20,
            ["RequiredLevel"] = new JObject { ["Value"] = "None" }
        }, "ntw_code (Text 20)");

        // ntw_order
        await TryAddAttribute(crm, e.LogicalName, new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.IntegerAttributeMetadata",
            ["SchemaName"]    = "ntw_order",
            ["DisplayName"]   = Label("Order", "الترتيب"),
            ["MinValue"]      = 0,
            ["MaxValue"]      = 2147483647,
            ["RequiredLevel"] = new JObject { ["Value"] = "None" }
        }, "ntw_order (Integer)");

        // ntw_servicetype — only for ntw_rejectreason
        if (e.HasServiceType)
        {
            await TryAddAttribute(crm, e.LogicalName, new JObject
            {
                ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                ["SchemaName"]    = "ntw_servicetype",
                ["DisplayName"]   = Label("Service Type", "نوع الخدمة"),
                ["MaxLength"]     = 50,
                ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" }
            }, "ntw_servicetype (Text 50, Required)");
        }

        // ntw_regionid — only for ntw_prison
        if (e.LookupTarget != null)
        {
            await TryAddRelationship(crm, e);
        }
    }

    // ── Add lookup via relationship ───────────────────────────────────────
    static async Task TryAddRelationship(CrmService crm, EntityDef e)
    {
        Console.Write($"   + {e.LookupSchema} (Lookup → {e.LookupTarget})... ");
        try
        {
            var rel = new JObject
            {
                ["@odata.type"]       = "Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata",
                ["SchemaName"]        = $"{e.LookupTarget}_{e.LogicalName}",
                ["ReferencedEntity"]  = e.LookupTarget,
                ["ReferencingEntity"] = e.LogicalName,
                ["Lookup"] = new JObject
                {
                    ["@odata.type"]   = "Microsoft.Dynamics.CRM.LookupAttributeMetadata",
                    ["SchemaName"]    = e.LookupSchema,
                    ["DisplayName"]   = Label(e.LookupDisplayEn!, e.LookupDisplayAr!),
                    ["RequiredLevel"] = new JObject { ["Value"] = "None" }
                }
            };
            await crm.CreateRelationshipAsync(rel);
            Console.WriteLine("✓");
        }
        catch (Exception ex) when (
            ex.Message.Contains("already exists")  ||
            ex.Message.Contains("0x80048423")      ||
            ex.Message.Contains("0x80044002")      ||
            ex.Message.Contains("0x80072551")      ||   // NavigationPropertyName not unique
            ex.Message.Contains("not unique"))
        {
            Console.WriteLine("already exists — skipped.");
        }
    }

    // ── Add attribute, skip if already exists ─────────────────────────────
    static async Task TryAddAttribute(CrmService crm, string entity, JObject attrDef, string label)
    {
        Console.Write($"   + {label}... ");
        try
        {
            await crm.CreateAttributeAsync(entity, attrDef);
            Console.WriteLine("✓");
        }
        catch (Exception ex) when (ex.Message.Contains("already exists") || ex.Message.Contains("0x80048423") || ex.Message.Contains("0x80044002"))
        {
            Console.WriteLine("already exists — skipped.");
        }
    }

    // ── Label helpers ─────────────────────────────────────────────────────
    static JObject Label(string en, string ar = "")
    {
        var labels = new JArray
        {
            new JObject
            {
                ["@odata.type"]  = "Microsoft.Dynamics.CRM.LocalizedLabel",
                ["Label"]        = en,
                ["LanguageCode"] = 1033
            }
        };

        if (!string.IsNullOrEmpty(ar))
        {
            labels.Add(new JObject
            {
                ["@odata.type"]  = "Microsoft.Dynamics.CRM.LocalizedLabel",
                ["Label"]        = ar,
                ["LanguageCode"] = 1025
            });
        }

        return new JObject
        {
            ["@odata.type"]      = "Microsoft.Dynamics.CRM.Label",
            ["LocalizedLabels"]  = labels
        };
    }
}
