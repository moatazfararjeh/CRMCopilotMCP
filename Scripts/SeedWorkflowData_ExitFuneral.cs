using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Seeds ntw_status and ntw_action records for:
///   6.1  Emergency Exit — Funeral Path  (خروج لحضور عزاء)
///   6.2  Emergency Exit — Wedding Path  (خروج لحضور زواج)
/// • Creates ntw_statusid / ntw_nextstatusid lookups on ntw_action if missing.
/// • Resolves status codes → GUIDs, then upserts action records with proper lookups.
/// </summary>
class SeedWorkflowData_ExitFuneral
{
    const string SolutionName = "MVPServices";

    // ── Status data ──────────────────────────────────────────────────────
    record StatusRec(string Code, string Name, int Order);

    // ── Action data ──────────────────────────────────────────────────────
    record ActionRec(string Code, string Name, int Order, string FromStatusCode, string NextStatusCode);

    // ── 6.1  Funeral Path ────────────────────────────────────────────────
    static readonly StatusRec[] FuneralStatuses =
    [
        new("S-EXIT-01", "جديد - بانتظار مدير السجن",      1),
        new("S-EXIT-02", "بانتظار مدير المنطقة (عزاء)",    2),
        new("S-EXIT-03", "مقبول - قضية عادية",              3),
        new("S-EXIT-04", "بانتظار وزارة الداخلية",         4),
        new("S-EXIT-05", "مقبول - موافقة الوزارة",          5),
        new("S-EXIT-06", "مرفوض",                           6),
        new("S-EXIT-07", "بانتظار الكفالة",                7),
        new("S-EXIT-08", "مغلق - تم الكفل",                8)
    ];

    static readonly ActionRec[] FuneralActions =
    [
        new("A-EXIT-01", "قبول (مدير السجن - عزاء)",      1, "S-EXIT-01", "S-EXIT-02"),
        new("A-EXIT-02", "رفض (مدير السجن - عزاء)",       2, "S-EXIT-01", "S-EXIT-06"),
        new("A-EXIT-03", "قبول (مدير المنطقة - عزاء)",    3, "S-EXIT-02", ""),
        new("A-EXIT-04", "رفض (مدير المنطقة - عزاء)",     4, "S-EXIT-02", "S-EXIT-06"),
        new("A-EXIT-05", "موافقة وزارة الداخلية",          5, "S-EXIT-04", "S-EXIT-05"),
        new("A-EXIT-06", "رفض وزارة الداخلية",            6, "S-EXIT-04", "S-EXIT-06"),
        new("A-EXIT-07", "تم كفل النزيل",                 7, "S-EXIT-07", "S-EXIT-08")
    ];

    // ── 6.2  Wedding Path ────────────────────────────────────────────────
    static readonly StatusRec[] WeddingStatuses =
    [
        new("S-WED-01", "جديد - بانتظار مدير شؤون السجناء",  1),
        new("S-WED-02", "بانتظار مدير السجن (زواج)",          2),
        new("S-WED-03", "بانتظار مدير المنطقة (زواج)",        3),
        new("S-WED-04", "بانتظار وزارة الداخلية (زواج)",      4),
        new("S-WED-05", "بانتظار إمارة المنطقة (زواج)",       5),
        new("S-WED-06", "مقبول - موافقة الوزارة (زواج)",      6),
        new("S-WED-07", "مقبول - موافقة الإمارة (زواج)",      7),
        new("S-WED-08", "مرفوض (زواج)",                       8),
        new("S-WED-09", "بانتظار الكفالة (زواج)",             9),
        new("S-WED-10", "مغلق (زواج)",                        10)
    ];

    static readonly ActionRec[] WeddingActions =
    [
        new("A-WED-01", "قبول (مدير شؤون السجناء)",           1,  "S-WED-01", "S-WED-02"),
        new("A-WED-02", "رفض (مدير شؤون السجناء)",            2,  "S-WED-01", "S-WED-08"),
        new("A-WED-03", "قبول (مدير السجن - زواج)",           3,  "S-WED-02", "S-WED-03"),
        new("A-WED-04", "رفض (مدير السجن - زواج)",            4,  "S-WED-02", "S-WED-08"),
        new("A-WED-05", "قبول (مدير المنطقة - زواج)",         5,  "S-WED-03", ""),
        new("A-WED-06", "رفض (مدير المنطقة - زواج)",          6,  "S-WED-03", "S-WED-08"),
        new("A-WED-07", "موافقة وزارة الداخلية (زواج)",       7,  "S-WED-04", "S-WED-06"),
        new("A-WED-08", "رفض وزارة الداخلية (زواج)",          8,  "S-WED-04", "S-WED-08"),
        new("A-WED-09", "موافقة إمارة المنطقة (زواج)",        9,  "S-WED-05", "S-WED-07"),
        new("A-WED-10", "رفض إمارة المنطقة (زواج)",           10, "S-WED-05", "S-WED-08"),
        new("A-WED-11", "تم كفل النزيل (زواج)",               11, "S-WED-09", "S-WED-10")
    ];

    // ═════════════════════════════════════════════════════════════════════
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

        int totalStatuses = FuneralStatuses.Length + WeddingStatuses.Length;
        int totalActions  = FuneralActions.Length  + WeddingActions.Length;

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("   Seed ntw_status & ntw_action — Emergency Exit Requests");
        Console.WriteLine($"  6.1 Funeral : {FuneralStatuses.Length} statuses, {FuneralActions.Length} actions");
        Console.WriteLine($"  6.2 Wedding : {WeddingStatuses.Length} statuses, {WeddingActions.Length} actions");
        Console.WriteLine($"  Total       : {totalStatuses} statuses, {totalActions} actions");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── 1. Ensure ntw_action has status lookup fields ────────────
            await EnsureActionLookups(crm);

            // ── 2. Seed all ntw_status records ───────────────────────────
            var (fsC, fsS, fsF) = await SeedStatuses(crm, "6.1 Funeral", FuneralStatuses);
            var (wsC, wsS, wsF) = await SeedStatuses(crm, "6.2 Wedding", WeddingStatuses);

            // ── 3. Build code → GUID map (all statuses) ──────────────────
            var statusMap = await BuildStatusCodeMap(crm);

            // ── 4. Upsert all ntw_action records with lookup bindings ────
            var (faC, faU, faS, faF) = await UpsertActions(crm, "6.1 Funeral", FuneralActions, statusMap);
            var (waC, waU, waS, waF) = await UpsertActions(crm, "6.2 Wedding", WeddingActions, statusMap);

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine("   SUMMARY");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ntw_status  6.1 Funeral — ✓ Created: {fsC}  → Skipped: {fsS}  ✗ Failed: {fsF}");
            Console.WriteLine($"  ntw_status  6.2 Wedding — ✓ Created: {wsC}  → Skipped: {wsS}  ✗ Failed: {wsF}");
            Console.WriteLine($"  ntw_action  6.1 Funeral — ✓ Created: {faC}  ↻ Updated: {faU}  → Skipped: {faS}  ✗ Failed: {faF}");
            Console.WriteLine($"  ntw_action  6.2 Wedding — ✓ Created: {waC}  ↻ Updated: {waU}  → Skipped: {waS}  ✗ Failed: {waF}");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");

            if (fsF + wsF + faF + waF > 0) Environment.Exit(1);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ── Ensure ntw_action has ntw_statusid + ntw_nextstatusid lookups ────
    static async Task EnsureActionLookups(CrmService crm)
    {
        Console.WriteLine("── Ensuring ntw_action lookup fields");

        await TryAddLookup(crm,
            targetEntity:      "ntw_status",
            referencingEntity: "ntw_action",
            schema:            "ntw_statusid",
            relSchema:         "ntw_status_action_status",
            displayEn:         "Status",
            displayAr:         "الحالة");

        await TryAddLookup(crm,
            targetEntity:      "ntw_status",
            referencingEntity: "ntw_action",
            schema:            "ntw_nextstatusid",
            relSchema:         "ntw_status_action_nextstatus",
            displayEn:         "Next Status",
            displayAr:         "الحالة التالية");

        Console.Write("   Publishing ntw_action... ");
        await crm.PublishEntityAsync("ntw_action");
        Console.WriteLine("✓\n");
    }

    // ── Seed a batch of ntw_status records ───────────────────────────────
    static async Task<(int created, int skipped, int failed)> SeedStatuses(
        CrmService crm, string label, StatusRec[] statuses)
    {
        Console.WriteLine($"── ntw_status  [{label}]  (حالات الطلب)");

        var existing = await FetchExistingCodes(crm, "ntw_statuses");
        int created = 0, skipped = 0, failed = 0;

        foreach (var s in statuses)
        {
            if (existing.Contains(s.Code))
            {
                Console.WriteLine($"   → [{s.Code}] already exists — skipped.");
                skipped++;
                continue;
            }

            Console.Write($"   + [{s.Code}] {s.Name}... ");
            try
            {
                var body = new JObject
                {
                    ["ntw_name"] = s.Name,
                    ["ntw_code"] = s.Code
                };
                try
                {
                    body["ntw_order"] = s.Order;
                    await crm.PostAsync("ntw_statuses", body);
                }
                catch (HttpRequestException ex) when (ex.Message.Contains("untyped value"))
                {
                    body.Remove("ntw_order");
                    await crm.PostAsync("ntw_statuses", body);
                }
                Console.WriteLine("✓");
                created++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ {ex.Message[..Math.Min(120, ex.Message.Length)]}");
                failed++;
            }
        }

        Console.WriteLine($"   ─ created: {created}  skipped: {skipped}  failed: {failed}\n");
        return (created, skipped, failed);
    }

    // ── Build ntw_code → GUID map from all ntw_status records ────────────
    static async Task<Dictionary<string, string>> BuildStatusCodeMap(CrmService crm)
    {
        Console.Write("── Building status code → GUID map... ");
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var rows = await crm.GetListAsync(
            "ntw_statuses?$select=ntw_statusid,ntw_code&$top=500");

        if (rows != null)
        {
            foreach (var row in rows)
            {
                var code = row["ntw_code"]?.ToString();
                var id   = row["ntw_statusid"]?.ToString();
                if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(id))
                    map[code] = id;
            }
        }

        Console.WriteLine($"✓ ({map.Count} statuses mapped)\n");
        return map;
    }

    // ── Upsert a batch of ntw_action records with status lookups ─────────
    static async Task<(int created, int updated, int skipped, int failed)> UpsertActions(
        CrmService crm, string label, ActionRec[] actions,
        Dictionary<string, string> statusMap)
    {
        Console.WriteLine($"── ntw_action  [{label}]  (إجراءات الطلب)");

        var (statusNavProp, nextStatusNavProp) = await DiscoverLookupNavProps(crm);
        var existingActions = await FetchExistingActionsMap(crm);
        int created = 0, updated = 0, skipped = 0, failed = 0;

        foreach (var a in actions)
        {
            Console.Write($"   {(existingActions.ContainsKey(a.Code) ? "↻" : "+")} [{a.Code}] {a.Name}... ");
            try
            {
                var body = new JObject
                {
                    ["ntw_name"] = a.Name,
                    ["ntw_code"] = a.Code
                };

                if (!string.IsNullOrEmpty(a.FromStatusCode)
                    && statusMap.TryGetValue(a.FromStatusCode, out var fromId)
                    && !string.IsNullOrEmpty(statusNavProp))
                {
                    body[$"{statusNavProp}@odata.bind"] = $"/ntw_statuses({fromId})";
                }

                if (!string.IsNullOrEmpty(a.NextStatusCode)
                    && statusMap.TryGetValue(a.NextStatusCode, out var toId)
                    && !string.IsNullOrEmpty(nextStatusNavProp))
                {
                    body[$"{nextStatusNavProp}@odata.bind"] = $"/ntw_statuses({toId})";
                }

                if (existingActions.TryGetValue(a.Code, out var existingId))
                {
                    await crm.PatchAsync($"ntw_actions({existingId})", body);
                    Console.WriteLine("✓ (updated)");
                    updated++;
                }
                else
                {
                    await crm.PostAsync("ntw_actions", body);
                    Console.WriteLine("✓ (created)");
                    created++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ {ex.Message[..Math.Min(150, ex.Message.Length)]}");
                failed++;
            }
        }

        Console.WriteLine($"   ─ created: {created}  updated: {updated}  skipped: {skipped}  failed: {failed}\n");
        return (created, updated, skipped, failed);
    }

    // ── Discover navigation property names for the two ntw_status lookups ─
    static async Task<(string statusNav, string nextStatusNav)> DiscoverLookupNavProps(CrmService crm)
    {
        Console.Write("   Discovering lookup navigation properties... ");

        string statusNav = "", nextStatusNav = "";

        var rels = await crm.GetListAsync(
            "RelationshipDefinitions/Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata" +
            "?$filter=ReferencedEntity eq 'ntw_status' and ReferencingEntity eq 'ntw_action'" +
            "&$select=SchemaName,ReferencingEntityNavigationPropertyName,ReferencingAttribute");

        if (rels != null)
        {
            foreach (var rel in rels)
            {
                var navProp = rel["ReferencingEntityNavigationPropertyName"]?.ToString() ?? "";
                var refAttr = rel["ReferencingAttribute"]?.ToString() ?? "";

                if (refAttr == "ntw_statusid")
                    statusNav = navProp;
                else if (refAttr == "ntw_nextstatusid")
                    nextStatusNav = navProp;
            }
        }

        Console.WriteLine($"status=\"{statusNav}\"  nextStatus=\"{nextStatusNav}\"");
        return (statusNav, nextStatusNav);
    }

    // ── Fetch existing action records: code → actionid ────────────────────
    static async Task<Dictionary<string, string>> FetchExistingActionsMap(CrmService crm)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var rows = await crm.GetListAsync(
                "ntw_actions?$select=ntw_actionid,ntw_code&$top=500");

            if (rows != null)
            {
                foreach (var row in rows)
                {
                    var code = row["ntw_code"]?.ToString();
                    var id   = row["ntw_actionid"]?.ToString();
                    if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(id))
                        map[code] = id;
                }
            }
        }
        catch { /* entity may be empty */ }

        return map;
    }

    // ── Fetch existing codes from an entity set ───────────────────────────
    static async Task<HashSet<string>> FetchExistingCodes(CrmService crm, string entitySetName)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var rows = await crm.GetListAsync(
                $"{entitySetName}?$select=ntw_code&$top=500");

            if (rows == null) return set;

            foreach (var row in rows)
            {
                var code = row["ntw_code"]?.ToString();
                if (!string.IsNullOrEmpty(code))
                    set.Add(code);
            }
        }
        catch { /* entity may be empty */ }

        return set;
    }

    // ── Add lookup relationship, skip if already exists ───────────────────
    static async Task TryAddLookup(
        CrmService crm,
        string targetEntity,
        string referencingEntity,
        string schema,
        string relSchema,
        string displayEn,
        string displayAr)
    {
        Console.Write($"   + {schema} (Lookup → {targetEntity})... ");
        try
        {
            var rel = new JObject
            {
                ["@odata.type"]       = "Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata",
                ["SchemaName"]        = relSchema,
                ["ReferencedEntity"]  = targetEntity,
                ["ReferencingEntity"] = referencingEntity,
                ["Lookup"] = new JObject
                {
                    ["@odata.type"]   = "Microsoft.Dynamics.CRM.LookupAttributeMetadata",
                    ["SchemaName"]    = schema,
                    ["DisplayName"]   = Label(displayEn, displayAr),
                    ["RequiredLevel"] = new JObject { ["Value"] = "None" }
                }
            };
            await crm.CreateRelationshipAsync(rel);
            Console.WriteLine("✓");
        }
        catch (Exception ex) when (
            ex.Message.Contains("already exists") ||
            ex.Message.Contains("0x80048423")     ||
            ex.Message.Contains("0x80044002")     ||
            ex.Message.Contains("0x80072551")     ||
            ex.Message.Contains("not unique"))
        {
            Console.WriteLine("already exists — skipped.");
        }
    }

    // ── Label helper ──────────────────────────────────────────────────────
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
            ["@odata.type"]     = "Microsoft.Dynamics.CRM.Label",
            ["LocalizedLabels"] = labels
        };
    }
}
