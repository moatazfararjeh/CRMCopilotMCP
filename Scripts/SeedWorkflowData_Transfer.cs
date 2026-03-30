using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Seeds ntw_status and ntw_action records for:
///   6.3  Transfer Request  (طلب النقل)
/// • Resolves status codes → GUIDs, then upserts action records with proper lookups.
/// </summary>
class SeedWorkflowData_Transfer
{
    // ── Status data ──────────────────────────────────────────────────────
    record StatusRec(string Code, string Name, int Order);

    // ── Action data ──────────────────────────────────────────────────────
    record ActionRec(string Code, string Name, int Order, string FromStatusCode, string NextStatusCode);

    // ── 6.3  Transfer Path ───────────────────────────────────────────────
    static readonly StatusRec[] TransferStatuses =
    [
        new("S-TRN-01", "جديد - بانتظار مدير شؤون السجناء",        1),
        new("S-TRN-02", "بانتظار مدير السجن (نقل)",                 2),
        new("S-TRN-03", "بانتظار مدير المنطقة (نقل)",               3),
        new("S-TRN-04", "مقبول - نقل داخلي",                        4),
        new("S-TRN-05", "بانتظار مدير المنطقة المنقول إليها",        5),
        new("S-TRN-06", "بانتظار إمارات المناطق (نقل)",             6),
        new("S-TRN-07", "مقبول - نقل خارجي",                        7),
        new("S-TRN-08", "مقبول - موافقة الإمارات",                  8),
        new("S-TRN-09", "مرفوض (نقل)",                              9)
    ];

    static readonly ActionRec[] TransferActions =
    [
        new("A-TRN-01", "قبول (مدير شؤون السجناء - نقل)",          1,  "S-TRN-01", "S-TRN-02"),
        new("A-TRN-02", "رفض (مدير شؤون السجناء - نقل)",           2,  "S-TRN-01", "S-TRN-09"),
        new("A-TRN-03", "قبول (مدير السجن - نقل)",                  3,  "S-TRN-02", "S-TRN-03"),
        new("A-TRN-04", "رفض (مدير السجن - نقل)",                   4,  "S-TRN-02", "S-TRN-09"),
        new("A-TRN-05", "قبول (مدير المنطقة - نقل)",                5,  "S-TRN-03", ""),
        new("A-TRN-06", "رفض (مدير المنطقة - نقل)",                 6,  "S-TRN-03", "S-TRN-09"),
        new("A-TRN-07", "قبول (مدير المنطقة المنقول إليها)",        7,  "S-TRN-05", "S-TRN-07"),
        new("A-TRN-08", "رفض (مدير المنطقة المنقول إليها)",         8,  "S-TRN-05", "S-TRN-09"),
        new("A-TRN-09", "موافقة إمارات المناطق",                    9,  "S-TRN-06", "S-TRN-08"),
        new("A-TRN-10", "رفض إمارات المناطق",                       10, "S-TRN-06", "S-TRN-09")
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
        Console.WriteLine("   Seed ntw_status & ntw_action — Transfer Request (طلب النقل)");
        Console.WriteLine($"  Statuses : {TransferStatuses.Length}   Actions : {TransferActions.Length}");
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
            Console.WriteLine($"  ntw_status  6.3 Transfer — ✓ Created: {sC}  → Skipped: {sS}  ✗ Failed: {sF}");
            Console.WriteLine($"  ntw_action  6.3 Transfer — ✓ Created: {aC}  ↻ Updated: {aU}  → Skipped: {aS}  ✗ Failed: {aF}");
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
        Console.WriteLine("── ntw_status  [6.3 Transfer]  (حالات الطلب)");

        var existing = await FetchExistingCodes(crm, "ntw_statuses");
        int created = 0, skipped = 0, failed = 0;

        foreach (var s in TransferStatuses)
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
        Console.WriteLine("── ntw_action  [6.3 Transfer]  (إجراءات الطلب)");

        var (statusNavProp, nextStatusNavProp) = await DiscoverLookupNavProps(crm);
        var existingActions = await FetchExistingActionsMap(crm);
        int created = 0, updated = 0, skipped = 0, failed = 0;

        foreach (var a in TransferActions)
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
