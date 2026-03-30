using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

class FormDesign_AllLookups
{
    const string SolutionName = "MVPServices";

    // classid for standard text / number / lookup fields
    const string TextClassId   = "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}";
    const string LookupClassId = "{270BD3DB-D9AF-4782-9025-509E298DEC0A}";

    // ── Entity definitions ─────────────────────────────────────────────────
    record FieldDef(string LogicalName, string LabelEn, string LabelAr, string ClassId = TextClassId);
    record EntityDef(string LogicalName, string DisplayEn, string DisplayAr, FieldDef[] ExtraFields);

    // Standard fields every lookup entity has
    static FieldDef[] StandardFields =>
    [
        new("ntw_name",  "Name",  "الاسم"),
        new("ntw_code",  "Code",  "الكود"),
        new("ntw_order", "Order", "الترتيب"),
    ];

    static readonly EntityDef[] Entities =
    [
        new("ntw_region",
            "Region",                   "المنطقة",
            []),

        new("ntw_prison",
            "Prison",                   "السجن",
            [new("ntw_regionid", "Region", "المنطقة", LookupClassId)]),

        new("ntw_nationality",
            "Nationality",              "الجنسية",
            []),

        new("ntw_prisonerstatus",
            "Prisoner Status",          "حالة النزيل",
            []),

        new("ntw_primarycasecategory",
            "Primary Case Category",    "تصنيف الشكوى الأساسي",
            []),

        new("ntw_secondarycasecategory",
            "Secondary Case Category",  "تصنيف الشكوى الفرعي",
            []),

        new("ntw_exitreason",
            "Exit Reason",              "سبب الخروج",
            []),

        new("ntw_relationship",
            "Relationship",             "صلة القرابة",
            []),

        new("ntw_complaintsource",
            "Complaint Source",         "مصدر الشكوى",
            []),

        new("ntw_complainttype",
            "Complaint Type",           "نوع الشكوى",
            []),

        new("ntw_complaintclassification",
            "Complaint Classification", "تصنيف الشكوى",
            []),

        new("ntw_transfertype",
            "Transfer Type",            "نوع النقل",
            []),

        new("ntw_requestsource",
            "Request Source",           "مصدر الطلب",
            []),

        new("ntw_rejectreason",
            "Reject Reason",            "سبب الرفض",
            [new("ntw_servicetype", "Service Type", "نوع الخدمة")]),
    ];

    // ── Entry point ────────────────────────────────────────────────────────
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
        Console.WriteLine("   Form Design — All Lookup Entities");
        Console.WriteLine($"  Entities : {Entities.Length}");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        var results = new List<(string Entity, string FormId, string Status)>();

        foreach (var e in Entities)
        {
            Console.WriteLine($"── {e.LogicalName}  ({e.DisplayEn} / {e.DisplayAr})");

            try
            {
                // Fetch main form
                Console.Write("   Fetching main form... ");
                var forms = await crm.GetSystemFormsAsync(e.LogicalName, formType: 2);
                if (forms == null || forms.Count == 0)
                    throw new InvalidOperationException("No main form found.");

                var form   = forms[0];
                var formId = form["formid"]!.ToString();
                Console.WriteLine($"✓ [{formId[..8]}...]");

                // Build + update form XML
                Console.Write("   Updating form XML... ");
                var allFields = StandardFields.Concat(e.ExtraFields).ToArray();
                await crm.UpdateFormXmlAsync(Guid.Parse(formId), BuildFormXml(allFields));
                Console.WriteLine("✓");

                // Set as default
                Console.Write("   Setting as default... ");
                await crm.PatchAsync($"systemforms({formId})", new JObject { ["isdefault"] = true });
                Console.WriteLine("✓");

                // Publish
                Console.Write($"   Publishing... ");
                await crm.PublishEntityAsync(e.LogicalName);
                Console.WriteLine("✓\n");

                results.Add((e.LogicalName, formId[..8], "✓ Done"));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n   ✗ FAILED: {ex.Message[..Math.Min(100, ex.Message.Length)]}\n");
                results.Add((e.LogicalName, "-", $"✗ {ex.Message[..Math.Min(60, ex.Message.Length)]}"));
            }
        }

        // ── Summary ────────────────────────────────────────────────────────
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   SUMMARY");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        foreach (var (entity, formId, status) in results)
            Console.WriteLine($"  {status,-12}  {entity,-35}  {formId}");
        Console.WriteLine("═══════════════════════════════════════════════════════");
    }

    // ── FormXML builder ────────────────────────────────────────────────────

    static string BuildFormXml(FieldDef[] fields)
    {
        var tab = new XElement("tab",
            new XAttribute("name", "tab_general"),
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("expanded", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label("General",  1033),
                Label("عام",      1025)),
            new XElement("columns",
                new XElement("column",
                    new XAttribute("width", "100%"),
                    new XElement("sections",
                        BuildSection(fields)))));

        return new XDocument(
            new XElement("form",
                new XElement("tabs", tab)))
            .ToString(SaveOptions.DisableFormatting);
    }

    static XElement BuildSection(FieldDef[] fields)
    {
        var rows = fields.Select(f => FieldRow(f)).ToArray();

        return new XElement("section",
            new XAttribute("name", "section_info"),
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XAttribute("columns", "2"),
            new XElement("labels",
                Label("Information", 1033),
                Label("المعلومات",   1025)),
            new XElement("rows", rows));
    }

    static XElement FieldRow(FieldDef f)
    {
        var leftCell = new XElement("cell",
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label(f.LabelEn, 1033),
                Label(f.LabelAr, 1025)),
            new XElement("control",
                new XAttribute("id", f.LogicalName),
                new XAttribute("classid", f.ClassId),
                new XAttribute("datafieldname", f.LogicalName),
                new XAttribute("disabled", "false")));

        var rightCell = new XElement("cell",
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label("", 1033)));

        return new XElement("row", leftCell, rightCell);
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    static XElement Label(string text, int lcid) =>
        new XElement("label",
            new XAttribute("description", text),
            new XAttribute("languagecode", lcid.ToString()));

    static string NewId() => Guid.NewGuid().ToString("B");
}
