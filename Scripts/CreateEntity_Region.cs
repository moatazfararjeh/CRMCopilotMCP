using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class CreateEntity_Region
{
    // ── Config ────────────────────────────────────────────────────────────
    const string EntityLogicalName   = "ntw_region";
    const string EntitySchemaName    = "ntw_region";
    const string EntityDisplayName   = "Region";
    const string EntityDisplayNameAr = "\u0627\u0644\u0645\u0646\u0632\u0642\u0629";  // المنطقة
    const string EntityPluralName    = "Regions";
    const string PrimaryAttrSchema   = "ntw_name";
    const string SolutionUniqueName  = "MVPServices";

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
        Console.WriteLine("   Create Entity: ntw_region  (Region / المنطقة)");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine($"  Solution : {SolutionUniqueName}");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);

            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── Step 1: Create entity (skip if already exists) ────────────
            Console.Write($"Checking if entity '{EntityLogicalName}' already exists... ");
            var existingDef = await crm.GetEntityDefinitionAsync(EntityLogicalName);
            string entityId;
            if (existingDef != null)
            {
                entityId = existingDef["MetadataId"]!.ToString();
                Console.WriteLine($"✓ Already exists [{entityId}] — skipping creation.\n");
            }
            else
            {
                Console.WriteLine("Not found, creating...");
                Console.Write($"Creating entity '{EntityLogicalName}'... ");

                var entityDef = new JObject
                {
                    ["@odata.type"]          = "Microsoft.Dynamics.CRM.EntityMetadata",
                    ["SchemaName"]           = EntitySchemaName,
                    ["DisplayName"]          = Label(EntityDisplayName),
                    ["DisplayCollectionName"] = Label(EntityPluralName),
                    ["Description"]          = Label(""),
                    ["OwnershipType"]        = "UserOwned",
                    ["HasActivities"]        = false,
                    ["HasNotes"]             = false,
                    ["IsActivity"]           = false,
                    ["PrimaryNameAttribute"] = PrimaryAttrSchema,
                    ["Attributes"] = new JArray
                    {
                        new JObject
                        {
                            ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                            ["SchemaName"]    = PrimaryAttrSchema,
                            ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" },
                            ["DisplayName"]   = Label("Name"),
                            ["MaxLength"]     = 200,
                            ["IsPrimaryName"] = true
                        }
                    }
                };

                entityId = (await crm.CreateEntityAsync(entityDef))
                    ?? throw new InvalidOperationException("Entity creation returned null ID.");
                Console.WriteLine($"✓  ID: {entityId}\n");
            }

            // ── Step 2: Add ntw_code ───────────────────────────────────────
            Console.Write("  + ntw_code   (Code)  Text, Required... ");
            await crm.CreateAttributeAsync(EntityLogicalName, new JObject
            {
                ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                ["SchemaName"]    = "ntw_code",
                ["DisplayName"]   = Label("Code"),
                ["MaxLength"]     = 100,
                ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" }
            });
            Console.WriteLine("✓");

            // ── Step 3: Add ntw_order ──────────────────────────────────────
            Console.Write("  + ntw_order  (Order)  Integer, Required... ");
            await crm.CreateAttributeAsync(EntityLogicalName, new JObject
            {
                ["@odata.type"]   = "Microsoft.Dynamics.CRM.IntegerAttributeMetadata",
                ["SchemaName"]    = "ntw_order",
                ["DisplayName"]   = Label("Order"),
                ["MinValue"]      = 0,
                ["MaxValue"]      = 2147483647,
                ["RequiredLevel"] = new JObject { ["Value"] = "ApplicationRequired" }
            });
            Console.WriteLine("✓\n");

            // ── Step 4: Add to solution ────────────────────────────────────
            Console.Write($"Adding entity to solution '{SolutionUniqueName}'... ");
            await crm.AddComponentToSolutionAsync(SolutionUniqueName, 1, Guid.Parse(entityId));
            Console.WriteLine("✓\n");

            // ── Step 5: Publish ────────────────────────────────────────────
            Console.Write($"Publishing '{EntityLogicalName}'... ");
            await crm.PublishEntityAsync(EntityLogicalName);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("   DONE");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine($"  Entity      : {EntityLogicalName}");
            Console.WriteLine($"  Entity ID   : {entityId}");
            Console.WriteLine($"  Fields      : ntw_name (Primary), ntw_code, ntw_order");
            Console.WriteLine($"  Solution    : {SolutionUniqueName}");
            Console.WriteLine("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    static JObject Label(string en) => new()
    {
        ["@odata.type"] = "Microsoft.Dynamics.CRM.Label",
        ["LocalizedLabels"] = new JArray
        {
            new JObject
            {
                ["@odata.type"]  = "Microsoft.Dynamics.CRM.LocalizedLabel",
                ["Label"]        = en,
                ["LanguageCode"] = 1033
            }
        }
    };
}
