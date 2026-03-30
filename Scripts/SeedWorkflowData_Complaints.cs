using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Seeds ntw_status and ntw_action records for:
///   6.4  Complaints / Incident  (الشكاوى)
/// • Resolves status codes → GUIDs, then upserts action records with proper lookups.
/// </summary>
class SeedWorkflowData_Complaints
{
    // ── Status data ──────────────────────────────────────────────────────
    record StatusRec(string Code, string Name, int Order);

    // ── Action data ──────────────────────────────────────────────────────
    record ActionRec(string Code, string Name, int Order, string FromStatusCode, string NextStatusCode);

    // ── 6.4  Complaints Path ─────────────────────────────────────────────
    static readonly StatusRec[] ComplaintStatuses =
    [
        new("S-CMP-01", "جديد - من النزيل",            1),
        new("S-CMP-02", "جديد - اتصال موحد",           2),
        new("S-CMP-03", "بانتظار إسناد - منخفض",       3),
        new("S-CMP-04", "بانتظار إسناد - عالي",        4),
        new("S-CMP-05", "تحت المراجعة",                5),
        new("S-CMP-06", "تمت المعالجة",                6)
    ];

    static readonly ActionRec[] ComplaintActions =
    [
        new("A-CMP-01", "تصنيف منخفض (نزيل)",          1, "S-CMP-01", "S-CMP-03"),
        new("A-CMP-02", "تصنيف عالي (نزيل)",           2, "S-CMP-01", "S-CMP-04"),
        new("A-CMP-03", "رفع شكوى - منخفض (اتصال)",   3, "S-CMP-02", "S-CMP-03"),
        new("A-CMP-04", "رفع شكوى - عالي (اتصال)",    4, "S-CMP-02", "S-CMP-04"),
        new("A-CMP-05", "إسناد لضابط الخفر",           5, "S-CMP-03", "S-CMP-05"),
        new("A-CMP-06", "إسناد لضابط الخفر (عالي)",   6, "S-CMP-04", "S-CMP-05"),
        new("A-CMP-07", "إغلاق الشكوى",                7, "S-CMP-05", "S-CMP-06")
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

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("   Seed ntw_status & ntw_action — Complaints / Incident (الشكاوى)");
        Console.WriteLine($"  Statuses : {ComplaintStatuses.Length}   Actions : {ComplaintActions.Length}");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            // ── 1. Seed ntw_status records ────────────────────────────────
            var (sC, sS, sF) = await SeedStatuses(crm);

            // ── 2. Build code → GUID map ──────────────────────────────────
            var statusMap = await BuildStatusCodeMap(crm);

            // ── 3. Upsert ntw_action records with lookup bindings ─────────
            var (aC, aU, aS, aF) = await UpsertActions(crm, statusMap);

            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine("   SUMMARY");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");
            Console.WriteLine($"  ntw_status  6.4 Complaints — ✓ Created: {sC}  → Skipped: {sS}  ✗ Failed: {sF}");
            Console.WriteLine($"  ntw_action  6.4 Complaints — ✓ Created: {aC}  ↻ Updated: {aU}  → Skipped: {aS}  ✗ Failed: {aF}");
            Console.WriteLine("═══════════════════════════════════════════════════════════════");

            if (sF + aF > 0) Environment.Exit(1);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ── Seed ntw_status records ───────────────────────────────────────────
    static async Task<(int created, int skipped, int failed)> SeedStatuses(CrmService crm)
    {
        Console.WriteLine("── ntw_status  [6.4 Complaints]  (حالات الطلب)");

        var existing = await FetchExistingCodes(crm, "ntw_statuses");
        int created = 0, skipped = 0, failed = 0;

        foreach (var s in ComplaintStatuses)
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

    // ── Build ntw_code → GUID map from ntw_status ────────────────────────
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

    // ── Upsert ntw_action records with status lookups ─────────────────────
    static async Task<(int created, int updated, int skipped, int failed)> UpsertActions(
        CrmService crm, Dictionary<string, string> statusMap)
    {
        Console.WriteLine("── ntw_action  [6.4 Complaints]  (إجراءات الطلب)");

        var (statusNavProp, nextStatusNavProp) = await DiscoverLookupNavProps(crm);
        var existingActions = await FetchExistingActionsMap(crm);
        int created = 0, updated = 0, skipped = 0, failed = 0;

        foreach (var a in ComplaintActions)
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
}
