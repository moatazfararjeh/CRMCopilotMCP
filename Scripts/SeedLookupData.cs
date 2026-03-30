using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class SeedLookupData
{
    record SeedRecord(string Name, string? Code, int? Order = null, string? ServiceType = null);
    record EntitySeed(string LogicalName, string EntitySetName, string DisplayName, SeedRecord[] Records);

    static readonly EntitySeed[] Seeds =
    [
        new("ntw_relationship", "ntw_relationships", "Relationship / صلة القرابة",
        [
            new("أب",          null,  1),
            new("أم",          null,  2),
            new("أخ",          null,  3),
            new("أخت",         null,  4),
            new("ابن",         null,  5),
            new("ابنة",        null,  6),
            new("زوج",         null,  7),
            new("زوجة",        null,  8),
            new("جد",          null,  9),
            new("جدة",         null, 10),
            new("عم",          null, 11),
            new("عمة",         null, 12),
            new("خال",         null, 13),
            new("خالة",        null, 14),
            new("ابن أخ",      null, 15),
            new("ابن أخت",     null, 16),
            new("ابنة أخ",     null, 17),
            new("ابنة أخت",    null, 18),
            new("قريب",        null, 19),
            new("وصي",         null, 20),
       ]),

        new("ntw_exitreason",              "ntw_exitreasons",              "Exit Reason / سبب الخروج",
        [
            new("خروج لحضور عزاء", "FUNERAL"),
            new("خروج لحضور زواج", "WEDDING"),
        ]),

        new("ntw_transfertype",            "ntw_transfertypes",            "Transfer Type / نوع النقل",
        [
            new("نقل داخل المنطقة", "INTERNAL"),
            new("نقل خارج المنطقة", "EXTERNAL"),
        ]),

        new("ntw_requestsource",           "ntw_requestsources",           "Request Source / مصدر الطلب",
        [
            new("النزيل",     "INMATE"),
            new("ذوي النزيل", "FAMILY"),
        ]),

        new("ntw_complaintsource",         "ntw_complaintsources",         "Complaint Source / مصدر الشكوى",
        [
            new("النزيل",    "INMATE"),
            new("اتصال موحد", "UNIFIED_CONTACT"),
        ]),

        new("ntw_complainttype",           "ntw_complainttypes",           "Complaint Type / نوع الشكوى",
        [
            new("استفسار عن قضية",    "CASE_INQUIRY"),
            new("احداث داخل الجناح",  "WARD_INCIDENT"),
            new("خدمات صحية وعلاجية", "HEALTH_SERVICES"),
        ]),

        new("ntw_complaintclassification", "ntw_complaintclassifications", "Complaint Classification / تصنيف الشكوى",
        [
            new("منخفض", "LOW"),
            new("عالي",  "HIGH"),
        ]),

        new("ntw_rejectreason",            "ntw_rejectreasons",            "Reject Reason / سبب الرفض",
        [
            // EXIT_FUNERAL
            new("من الفئات المستثناه من حضور العزاء", "REJ_FUN_01", ServiceType: "EXIT_FUNERAL"),
            new("عدم موافقة الوزارة",                  "REJ_FUN_02", ServiceType: "EXIT_FUNERAL"),
            new("يوجد ملاحظات أمنية",                  "REJ_FUN_03", ServiceType: "EXIT_FUNERAL"),
            new("مخالفات مرتكبة داخل السجن",           "REJ_FUN_04", ServiceType: "EXIT_FUNERAL"),
            new("محاولة هروب سابقة",                   "REJ_FUN_05", ServiceType: "EXIT_FUNERAL"),
            new("سبب الوفاة قضية جنائية",              "REJ_FUN_06", ServiceType: "EXIT_FUNERAL"),
            new("اخرى",                                 "REJ_FUN_07", ServiceType: "EXIT_FUNERAL"),

            // EXIT_WEDDING
            new("من القضايا الممنوع خروجها",            "REJ_WED_01", ServiceType: "EXIT_WEDDING"),
            new("يوجد ملاحظات أمنية",                  "REJ_WED_02", ServiceType: "EXIT_WEDDING"),
            new("مخالفات مرتكبة داخل السجن",           "REJ_WED_03", ServiceType: "EXIT_WEDDING"),
            new("محاولة هروب سابقة",                   "REJ_WED_04", ServiceType: "EXIT_WEDDING"),
            new("اخرى",                                 "REJ_WED_05", ServiceType: "EXIT_WEDDING"),

            // TRANSFER
            new("عدم موافقة امارة المنطقة",             "REJ_TRN_01", ServiceType: "TRANSFER"),
            new("عدم انتهاء الحق الخاص",               "REJ_TRN_02", ServiceType: "TRANSFER"),
            new("الطاقة الاستيعابية لا تسمح",          "REJ_TRN_03", ServiceType: "TRANSFER"),
            new("مدة السجن اكثر من 3 سنوات",           "REJ_TRN_04", ServiceType: "TRANSFER"),
            new("تم نقله سابقا",                        "REJ_TRN_05", ServiceType: "TRANSFER"),
            new("منقول تأديبيا",                        "REJ_TRN_06", ServiceType: "TRANSFER"),
            new("يوجد ملاحظة أمنية",                   "REJ_TRN_07", ServiceType: "TRANSFER"),
            new("المتبقي اقل من 3 أشهر",               "REJ_TRN_08", ServiceType: "TRANSFER"),
            new("مبنى مستأجر",                          "REJ_TRN_09", ServiceType: "TRANSFER"),
            new("اخرى",                                 "REJ_TRN_10", ServiceType: "TRANSFER"),
        ]),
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

        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   Seed Lookup Reference Data");
        Console.WriteLine($"  Entities : {Seeds.Length}   Total records : {Seeds.Sum(s => s.Records.Length)}");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            int totalCreated = 0, totalSkipped = 0, totalFailed = 0;

            foreach (var seed in Seeds)
            {
                Console.WriteLine($"── {seed.LogicalName}  ({seed.DisplayName})");

                var existing = await FetchExistingKeys(crm, seed);

                int created = 0, skipped = 0, failed = 0;

                foreach (var rec in seed.Records)
                {
                    var key = BuildKey(seed, rec);

                    if (existing.Contains(key))
                    {
                        Console.WriteLine($"   → [{key}] already exists — skipped.");
                        skipped++;
                        continue;
                    }

                    Console.Write($"   + [{key}] {rec.Name}... ");
                    try
                    {
                        var body = new JObject { ["ntw_name"] = rec.Name };

                        if (rec.Code != null)
                            body["ntw_code"] = rec.Code;

                        if (rec.Order.HasValue)
                            body["ntw_order"] = rec.Order.Value;

                        if (rec.ServiceType != null)
                            body["ntw_servicetype"] = rec.ServiceType;

                        await crm.PostAsync(seed.EntitySetName, body);
                        Console.WriteLine("✓");
                        created++;
                    }
                    catch (HttpRequestException ex) when (ex.Message.Contains("untyped value") && rec.Order.HasValue)
                    {
                        // ntw_order field not present on this entity — retry without it
                        Console.Write("(no order field, retrying)... ");
                        try
                        {
                            var body = new JObject { ["ntw_name"] = rec.Name };
                            if (rec.Code != null)      body["ntw_code"]        = rec.Code;
                            if (rec.ServiceType != null) body["ntw_servicetype"] = rec.ServiceType;
                            await crm.PostAsync(seed.EntitySetName, body);
                            Console.WriteLine("✓");
                            created++;
                        }
                        catch (Exception ex2)
                        {
                            Console.WriteLine($"✗ {ex2.Message[..Math.Min(80, ex2.Message.Length)]}");
                            failed++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"✗ {ex.Message[..Math.Min(80, ex.Message.Length)]}");
                        failed++;
                    }
                }

                Console.WriteLine($"   ─ created: {created}  skipped: {skipped}  failed: {failed}\n");
                totalCreated += created;
                totalSkipped += skipped;
                totalFailed  += failed;
            }

            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("   SUMMARY");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine($"  ✓ Created : {totalCreated}");
            Console.WriteLine($"  → Skipped : {totalSkipped}");
            Console.WriteLine($"  ✗ Failed  : {totalFailed}");
            Console.WriteLine("═══════════════════════════════════════════════════════");

            if (totalFailed > 0) Environment.Exit(1);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ── Build the dedup key for a record ──────────────────────────────────
    // ntw_relationship has no codes → use ntw_name as key
    // ntw_rejectreason → composite code|servicetype
    // everything else  → code
    static string BuildKey(EntitySeed seed, SeedRecord rec) =>
        seed.LogicalName switch
        {
            "ntw_rejectreason"  => $"{rec.Code}|{rec.ServiceType}",
            "ntw_relationship"  => rec.Name,
            _                   => rec.Code ?? rec.Name
        };

    // ── Fetch existing dedup keys from CRM ───────────────────────────────
    static async Task<HashSet<string>> FetchExistingKeys(CrmService crm, EntitySeed seed)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var selectFields = seed.LogicalName switch
            {
                "ntw_rejectreason" => "ntw_code,ntw_servicetype",
                "ntw_relationship" => "ntw_name",
                _                  => "ntw_code"
            };

            var rows = await crm.GetListAsync(
                $"{seed.EntitySetName}?$select={selectFields}&$top=500");

            if (rows == null) return set;

            foreach (var row in rows)
            {
                if (seed.LogicalName == "ntw_rejectreason")
                {
                    var code    = row["ntw_code"]?.ToString() ?? "";
                    var svcType = row["ntw_servicetype"]?.ToString() ?? "";
                    set.Add($"{code}|{svcType}");
                }
                else if (seed.LogicalName == "ntw_relationship")
                {
                    var name = row["ntw_name"]?.ToString();
                    if (!string.IsNullOrEmpty(name)) set.Add(name);
                }
                else
                {
                    var code = row["ntw_code"]?.ToString();
                    if (!string.IsNullOrEmpty(code)) set.Add(code);
                }
            }
        }
        catch { /* empty entity is fine */ }

        return set;
    }
}
