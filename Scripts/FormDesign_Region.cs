using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

class FormDesign_Region
{
    const string Entity       = "ntw_region";
    const string SolutionName = "MVPServices";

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
        Console.WriteLine("   Form Design: ntw_region — Main Form");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   Tab     : tab_general  (General / عام)");
        Console.WriteLine("   Section : section_info (Information / المعلومات)");
        Console.WriteLine("   Fields  : ntw_name, ntw_code, ntw_order");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);

            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓ Connected\n");

            Console.Write($"Fetching main form for '{Entity}'... ");
            var forms = await crm.GetSystemFormsAsync(Entity, formType: 2);
            if (forms == null || forms.Count == 0)
                throw new InvalidOperationException($"No main form found for '{Entity}'.");

            var form   = forms[0];
            var formId = Guid.Parse(form["formid"]!.ToString());
            Console.WriteLine($"✓ Found: '{form["name"]}' [{formId}]\n");

            Console.Write("Building FormXML... ");
            var formXml = BuildFormXml();
            Console.WriteLine("✓\n");

            Console.Write("Updating form... ");
            await crm.UpdateFormXmlAsync(formId, formXml);
            Console.WriteLine("✓\n");

            Console.Write("Setting form as default... ");
            await crm.PatchAsync($"systemforms({formId})", new Newtonsoft.Json.Linq.JObject
            {
                ["isdefault"] = true
            });
            Console.WriteLine("✓\n");

            Console.Write($"Publishing '{Entity}'... ");
            await crm.PublishEntityAsync(Entity);
            Console.WriteLine("✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("   DONE");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine($"  Form ID : {formId}");
            Console.WriteLine($"  Entity  : {Entity}");
            Console.WriteLine($"  Fields  : ntw_name / ntw_code / ntw_order");
            Console.WriteLine("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    static string BuildFormXml()
    {
        var tab = new XElement("tab",
            new XAttribute("name", "tab_general"),
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("expanded", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label("General", 1033),
                Label("عام", 1025)),
            new XElement("columns",
                new XElement("column",
                    new XAttribute("width", "100%"),
                    new XElement("sections",
                        BuildSectionInfo()))));

        var doc = new XDocument(
            new XElement("form",
                new XElement("tabs", tab)));

        return doc.ToString(SaveOptions.DisableFormatting);
    }

    static XElement BuildSectionInfo()
    {
        return new XElement("section",
            new XAttribute("name", "section_info"),
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XAttribute("columns", "2"),
            new XElement("labels",
                Label("Information", 1033),
                Label("المعلومات", 1025)),
            new XElement("rows",
                FieldRow("ntw_name",  "Name",  "الاسم"),
                FieldRow("ntw_code",  "Code",  "الكود"),
                FieldRow("ntw_order", "Order", "الترتيب")));
    }

    static XElement FieldRow(string field, string en, string ar)
    {
        var leftCell = new XElement("cell",
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label(en, 1033),
                Label(ar, 1025)),
            new XElement("control",
                new XAttribute("id", field),
                new XAttribute("classid", "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}"),
                new XAttribute("datafieldname", field),
                new XAttribute("disabled", "false")));

        var rightCell = new XElement("cell",
            new XAttribute("id", NewId()),
            new XAttribute("visible", "true"),
            new XAttribute("showlabel", "true"),
            new XElement("labels",
                Label("", 1033)));

        return new XElement("row", leftCell, rightCell);
    }

    static XElement Label(string text, int lcid) =>
        new XElement("label",
            new XAttribute("description", text),
            new XAttribute("languagecode", lcid.ToString()));

    static string NewId() => Guid.NewGuid().ToString("B");
}
