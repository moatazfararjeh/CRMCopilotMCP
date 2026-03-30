using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Designs the main forms for the 4 core entities:
///   4.3  contact                    (OOB — customise existing form)
///   4.4  ntw_emergencyexitrequest   (Custom)
///   4.5  ntw_transferrequest        (Custom)
///   4.6  incident                   (OOB — customise existing form)
/// </summary>
class FormDesign_CoreEntities
{
    // ── ClassIds ──────────────────────────────────────────────────────────
    const string CLS_TEXT    = "{4273EDBD-AC1D-40d3-9FB2-095C621B552D}";
    const string CLS_LOOKUP  = "{270BD3DB-D9AF-4782-9025-509E298DEC0A}";
    const string CLS_BOOL    = "{67FAC785-CD58-4f9f-ABB3-4B7DDC6ED5ED}";
    const string CLS_DATE    = "{5B773807-9FB2-42db-97C3-7A91EFF8ADFF}"; // Date Only (on-premise)
    const string CLS_OPTSET  = "{3EF39988-22BB-4f0b-BBBE-64B5A3748AEE}";
    const string CLS_MEMO    = "{E0DECE4B-6FC8-4a8f-A065-082708572369}";
    const string CLS_NOTES   = "{5C5600E0-1D6E-4205-A272-BE80DA87FD42}"; // on-premise Notes control
    const string CLS_SUBGRID = "{E7A81278-8635-4d9e-8D4D-59480B391C5B}";

    // ── Field descriptor ─────────────────────────────────────────────────
    sealed class F
    {
        public string Id  { get; }
        public string En  { get; }
        public string Ar  { get; }
        public string Cls { get; }
        public bool   RO  { get; }

        public F(string id, string en, string ar,
                 string cls = CLS_TEXT, bool ro = false)
        {
            Id = id; En = en; Ar = ar; Cls = cls; RO = ro;
        }
    }

    // ── Section descriptor ────────────────────────────────────────────────
    sealed class Sec
    {
        public string Name    { get; }
        public string LabelEn { get; }
        public string LabelAr { get; }
        public int    Cols    { get; }
        public F[]    Fields  { get; }

        public Sec(string name, string labelEn, string labelAr, int cols, F[] fields)
        {
            Name = name; LabelEn = labelEn; LabelAr = labelAr;
            Cols = cols;  Fields  = fields;
        }
    }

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
        Console.WriteLine("   Form Design — Core Entities  4.3 → 4.6");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        var results = new List<(string, string)>();
        results.Add(await Run("4.3 contact",                  () => DesignContact(crm)));
        results.Add(await Run("4.4 ntw_emergencyexitrequest", () => DesignEmergencyExitRequest(crm)));
        results.Add(await Run("4.5 ntw_transferrequest",      () => DesignTransferRequest(crm)));
        results.Add(await Run("4.6 incident",                 () => DesignIncident(crm)));

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("   SUMMARY");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        foreach (var (label, status) in results)
            Console.WriteLine($"  {status,-14}  {label}");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
    }

    static async Task<(string, string)> Run(string label, Func<Task> fn)
    {
        Console.WriteLine($"── {label}");
        try   { await fn(); Console.WriteLine($"   ✓ Done\n"); return (label, "✓ Done"); }
        catch (Exception ex)
        {
            Console.WriteLine($"   ✗ {ex.Message[..Math.Min(120, ex.Message.Length)]}\n");
            return (label, "✗ Failed");
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4.3  contact — النزيل
    // ══════════════════════════════════════════════════════════════════════
    static async Task DesignContact(CrmService crm)
    {
        var fb = new FormBuilder();

        // tab_general
        fb.AddTab("tab_general", "General", "عام",
            new Sec("section_identity", "Identity Information", "بيانات الهوية", 2,
            [
                new F("firstname",           "First Name",        "الاسم الأول"),
                new F("lastname",            "Last Name",         "اسم العائلة"),
                new F("ntw_nationalid",      "National ID",       "رقم الهوية"),
                new F("ntw_inmatetinnumber", "Inmate Tin Number", "رقم النزيل العشري"),
                new F("gendercode",          "Gender",            "الجنس",    CLS_OPTSET),
                new F("ntw_nationalityid",   "Nationality",       "الجنسية",  CLS_LOOKUP)
            ]),
            new Sec("section_prison", "Prison Information", "بيانات السجن", 2,
            [
                new F("ntw_prisonid",        "Prison",          "السجن",       CLS_LOOKUP),
                new F("ntw_prisonerstatusid","Prisoner Status", "حالة السجين", CLS_LOOKUP)
            ]));

        // tab_inmate_info
        fb.AddTab("tab_inmate_info", "Inmate Information", "بيانات النزيل",
            new Sec("section_case", "Case Information", "بيانات القضية", 2,
            [
                new F("ntw_maincategoryid", "Main Category", "تصنيف القضية الأساسي", CLS_LOOKUP),
                new F("ntw_subcategoryid",  "Subcategory",   "تصنيف القضية الفرعي",  CLS_LOOKUP)
            ]),
            new Sec("section_sentence", "Sentence Information", "بيانات الحكم", 2,
            [
                new F("ntw_arrestdate",          "Arrest Date",           "تاريخ التوقيف",           CLS_DATE),
                new F("ntw_sentenceduration",     "Sentence Duration",     "مدة الحكم"),
                new F("ntw_expectedreleasedate",  "Expected Release Date", "التاريخ المتوقع للإفراج", CLS_DATE)
            ]));

        // tab_requests
        fb.AddTab("tab_requests", "Requests & Complaints", "الطلبات والشكاوى",
            new Sec("section_exitrequests", "Exit Requests", "طلبات الخروج", 1,
            [
                new F("ntw_emergencyexitrequest_subgrid", "Exit Requests", "طلبات الخروج", CLS_SUBGRID)
            ]),
            new Sec("section_transferrequests", "Transfer Requests", "طلبات النقل", 1,
            [
                new F("ntw_transferrequest_subgrid", "Transfer Requests", "طلبات النقل", CLS_SUBGRID)
            ]),
            new Sec("section_complaints", "Complaints", "الشكاوى", 1,
            [
                new F("incident_subgrid", "Complaints", "الشكاوى", CLS_SUBGRID)
            ]));

        await UpdateForm(crm, "contact", fb.Build());
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4.4  ntw_emergencyexitrequest
    // ══════════════════════════════════════════════════════════════════════
    static async Task DesignEmergencyExitRequest(CrmService crm)
    {
        var fb = new FormBuilder();

        fb.AddTab("tab_general", "General", "عام",
            new Sec("section_header", "Request Status", "حالة الطلب", 2,
            [
                new F("ntw_name",          "Name",            "رقم الطلب",          CLS_TEXT,   ro: true),
                new F("ntw_statusid",      "Status",          "الحالة",              CLS_LOOKUP, ro: true),
                new F("ntw_actionid",      "Action",          "الإجراء",             CLS_LOOKUP),
                new F("ntw_submissiondate","Submission Date",  "تاريخ تقديم الطلب",  CLS_DATE,   ro: true)
            ]),
            new Sec("section_inmate", "Inmate Information", "بيانات النزيل", 2,
            [
                new F("ntw_inmateid",     "Inmate",      "النزيل",      CLS_LOOKUP),
                new F("ntw_exitreasonid", "Exit Reason", "سبب الخروج", CLS_LOOKUP)
            ]),
            new Sec("section_family", "Family Information", "بيانات ذوي النزيل", 2,
            [
                new F("ntw_familynationalid","Family National ID", "رقم هوية ذوي النزيل"),
                new F("ntw_familyname",       "Family Name",       "اسم ذوي النزيل"),
                new F("ntw_relationshipid",   "Relationship",      "صلة القرابة", CLS_LOOKUP)
            ]),
            new Sec("section_decision", "Decision", "القرار", 2,
            [
                new F("ntw_rejectreasonid",    "Rejection Reason",       "سبب الرفض",    CLS_LOOKUP),
                new F("ntw_rejectother",        "Other Rejection Reason", "سبب رفض آخر"),
                new F("ntw_guaranteecompleted", "Guarantee Completed",    "تم كفل النزيل",CLS_BOOL)
            ]),
            new Sec("section_notes", "Notes", "ملاحظات", 1,
            [
                new F("ntw_notes", "Notes", "ملاحظات", CLS_MEMO)
            ]));

        fb.AddTab("tab_workflow", "Workflow", "سير العمل",
            new Sec("section_task", "Current Task", "المهمة الحالية", 1,
            [
                new F("ntw_taskid", "Current Task", "المهمة الحالية", CLS_LOOKUP, ro: true)
            ]),
            new Sec("section_timeline", "Timeline", "المخطط الزمني", 1,
            [
                new F("notescontrol", "Timeline", "المخطط الزمني", CLS_NOTES)
            ]));

        await UpdateForm(crm, "ntw_emergencyexitrequest", fb.Build());
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4.5  ntw_transferrequest
    // ══════════════════════════════════════════════════════════════════════
    static async Task DesignTransferRequest(CrmService crm)
    {
        var fb = new FormBuilder();

        fb.AddTab("tab_general", "General", "عام",
            new Sec("section_header", "Request Status", "حالة الطلب", 2,
            [
                new F("ntw_name",          "Name",           "رقم الطلب",         CLS_TEXT,   ro: true),
                new F("ntw_statusid",      "Status",         "الحالة",             CLS_LOOKUP, ro: true),
                new F("ntw_actionid",      "Action",         "الإجراء",            CLS_LOOKUP),
                new F("ntw_submissiondate","Submission Date", "تاريخ تقديم الطلب", CLS_DATE,   ro: true)
            ]),
            new Sec("section_inmate", "Inmate Information", "بيانات النزيل", 2,
            [
                new F("ntw_inmateid",        "Inmate",         "النزيل",       CLS_LOOKUP),
                new F("ntw_requestsourceid", "Request Source", "مصدر الطلب",  CLS_LOOKUP),
                new F("ntw_transfertypeid",  "Transfer Type",  "نوع النقل",   CLS_LOOKUP)
            ]),
            new Sec("section_transfer", "Transfer Information", "بيانات النقل", 2,
            [
                new F("ntw_targetprisonid", "Target Prison",  "السجن المطلوب النقل إليه", CLS_LOOKUP),
                new F("ntw_transferreason", "Transfer Reason","سبب النقل",               CLS_MEMO)
            ]),
            new Sec("section_family", "Family Information", "بيانات ذوي النزيل", 2,
            [
                new F("ntw_familynationalid","Family National ID","رقم هوية ذوي النزيل"),
                new F("ntw_familyname",       "Family Name",       "اسم ذوي النزيل"),
                new F("ntw_relationshipid",   "Relationship",      "صلة القرابة",       CLS_LOOKUP)
            ]),
            new Sec("section_decision", "Decision", "القرار", 2,
            [
                new F("ntw_rejectreasonid", "Rejection Reason",       "سبب الرفض",    CLS_LOOKUP),
                new F("ntw_rejectother",    "Other Rejection Reason", "سبب رفض آخر")
            ]),
            new Sec("section_notes", "Notes", "ملاحظات", 1,
            [
                new F("ntw_notes", "Notes", "ملاحظات", CLS_MEMO)
            ]));

        fb.AddTab("tab_workflow", "Workflow", "سير العمل",
            new Sec("section_task", "Current Task", "المهمة الحالية", 1,
            [
                new F("ntw_taskid", "Current Task", "المهمة الحالية", CLS_LOOKUP, ro: true)
            ]),
            new Sec("section_timeline", "Timeline", "المخطط الزمني", 1,
            [
                new F("notescontrol", "Timeline", "المخطط الزمني", CLS_NOTES)
            ]));

        await UpdateForm(crm, "ntw_transferrequest", fb.Build());
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4.6  incident — الشكاوى
    // ══════════════════════════════════════════════════════════════════════
    static async Task DesignIncident(CrmService crm)
    {
        var fb = new FormBuilder();

        fb.AddTab("tab_general", "General", "عام",
            new Sec("section_header", "Complaint Status", "حالة الشكوى", 2,
            [
                new F("title",             "Complaint Title", "عنوان الشكوى",      CLS_TEXT,   ro: true),
                new F("ntw_statusid",      "Status",         "الحالة",             CLS_LOOKUP, ro: true),
                new F("ntw_actionid",      "Action",         "الإجراء",            CLS_LOOKUP),
                new F("ntw_submissiondate","Submission Date", "تاريخ تقديم الشكوى",CLS_DATE,   ro: true)
            ]),
            new Sec("section_inmate", "Inmate Information", "بيانات النزيل", 2,
            [
                new F("customerid",           "Inmate",           "النزيل",       CLS_LOOKUP),
                new F("ntw_complaintsourceid", "Complaint Source", "مصدر الشكوى", CLS_LOOKUP)
            ]),
            new Sec("section_complaint", "Complaint Details", "تفاصيل الشكوى", 2,
            [
                new F("ntw_complainttypeid",          "Complaint Type",           "نوع الشكوى",   CLS_LOOKUP),
                new F("description",                   "Description",              "وصف الشكوى",   CLS_MEMO),
                new F("ntw_complaintclassificationid", "Complaint Classification", "تصنيف الشكوى", CLS_LOOKUP)
            ]),
            new Sec("section_incident", "Incident Information", "بيانات الواقعة", 2,
            [
                new F("ntw_incidentdate",     "Incident Date",     "تاريخ حدوث الواقعة", CLS_DATE),
                new F("ntw_incidentlocation", "Incident Location", "مكان حدوث الواقعة")
            ]),
            new Sec("section_complainant", "Complainant Information", "بيانات مقدم الشكوى", 2,
            [
                new F("ntw_complainantnationalid", "Complainant National ID",  "رقم هوية مقدم الشكوى"),
                new F("ntw_complainantname",        "Complainant Name",         "اسم مقدم الشكوى"),
                new F("ntw_complainantphone",       "Complainant Phone",        "رقم جوال مقدم الشكوى"),
                new F("ntw_complainantrelationid",  "Complainant Relationship", "صلة القرابة", CLS_LOOKUP)
            ]));

        fb.AddTab("tab_resolution", "Resolution", "الحل",
            new Sec("section_assignment", "Assignment", "الإسناد", 2,
            [
                new F("ntw_assignedofficer", "Assigned Officer", "ضابط خفر السجن", CLS_LOOKUP)
            ]),
            new Sec("section_action", "Action Taken", "الإجراء المتخذ", 2,
            [
                new F("ntw_actiondetails",   "Action Details",    "تفاصيل الإجراء المتخذ", CLS_MEMO),
                new F("ntw_actiontakendate", "Action Taken Date", "تاريخ الإجراء المتخذ",  CLS_DATE),
                new F("ntw_closingdate",     "Closing Date",      "تاريخ إغلاق الشكوى",    CLS_DATE, ro: true)
            ]));

        fb.AddTab("tab_workflow", "Workflow", "سير العمل",
            new Sec("section_task", "Current Task", "المهمة الحالية", 1,
            [
                new F("ntw_taskid", "Current Task", "المهمة الحالية", CLS_LOOKUP, ro: true)
            ]),
            new Sec("section_timeline", "Timeline", "المخطط الزمني", 1,
            [
                new F("notescontrol", "Timeline", "الم مخطط الزمني", CLS_NOTES)
            ]));

        await UpdateForm(crm, "incident", fb.Build());
    }

    // ══════════════════════════════════════════════════════════════════════
    // UpdateForm: fetch → patch formxml → set default → publish
    // ══════════════════════════════════════════════════════════════════════
    static async Task UpdateForm(CrmService crm, string entity, string formXml)
    {
        Console.Write($"   Fetching main form for '{entity}'... ");
        var forms = await crm.GetSystemFormsAsync(entity, formType: 2);
        if (forms == null || forms.Count == 0)
            throw new InvalidOperationException($"No main form found for '{entity}'.");

        var form   = forms[0];
        var formId = form["formid"]!.ToString();
        Console.WriteLine($"✓ [{formId[..8]}...]");

        Console.Write("   Updating FormXML... ");
        await crm.UpdateFormXmlAsync(Guid.Parse(formId), formXml);
        Console.WriteLine("✓");

        Console.Write("   Setting as default... ");
        await crm.PatchAsync($"systemforms({formId})", new JObject { ["isdefault"] = true });
        Console.WriteLine("✓");

        Console.Write($"   Publishing '{entity}'... ");
        await crm.PublishEntityAsync(entity);
        Console.WriteLine("✓");
    }

    // ══════════════════════════════════════════════════════════════════════
    // FormBuilder — fluent XML builder
    // ══════════════════════════════════════════════════════════════════════
    sealed class FormBuilder
    {
        readonly List<XElement> _tabs = [];

        public void AddTab(string tabName, string labelEn, string labelAr,
            params Sec[] sections)
        {
            _tabs.Add(new XElement("tab",
                new XAttribute("name",      tabName),
                new XAttribute("id",        NewId()),
                new XAttribute("visible",   "true"),
                new XAttribute("expanded",  "true"),
                new XAttribute("showlabel", "true"),
                new XElement("labels",
                    Lbl(labelEn, 1033),
                    Lbl(labelAr, 1025)),
                new XElement("columns",
                    new XElement("column",
                        new XAttribute("width", "100%"),
                        new XElement("sections",
                            sections.Select(BuildSection).ToArray<object>())))));
        }

        public string Build() =>
            new XDocument(
                new XElement("form",
                    new XElement("tabs", _tabs)))
            .ToString(SaveOptions.DisableFormatting);

        // ── Build one <section> ───────────────────────────────────────────
        static XElement BuildSection(Sec s)
        {
            var rows = new List<XElement>();

            if (s.Cols == 1)
            {
                foreach (var f in s.Fields)
                    rows.Add(SingleCellRow(f));
            }
            else
            {
                for (int i = 0; i < s.Fields.Length; i += 2)
                {
                    var left  = s.Fields[i];
                    var right = i + 1 < s.Fields.Length ? s.Fields[i + 1] : null;
                    rows.Add(PairedRow(left, right));
                }
            }

            return new XElement("section",
                new XAttribute("name",      s.Name),
                new XAttribute("id",        NewId()),
                new XAttribute("visible",   "true"),
                new XAttribute("showlabel", "true"),
                new XAttribute("columns",   s.Cols.ToString()),
                new XElement("labels",
                    Lbl(s.LabelEn, 1033),
                    Lbl(s.LabelAr, 1025)),
                new XElement("rows", rows));
        }

        // ── Full-width (colspan=2) single cell ───────────────────────────
        static XElement SingleCellRow(F f)
        {
            XElement ctrl = f.Cls == CLS_NOTES || f.Cls == CLS_SUBGRID
                ? new XElement("control",
                    new XAttribute("id",      f.Id),
                    new XAttribute("classid", f.Cls),
                    new XAttribute("disabled","false"))
                : FieldCtrl(f);

            return new XElement("row",
                new XElement("cell",
                    new XAttribute("id",        NewId()),
                    new XAttribute("visible",   "true"),
                    new XAttribute("showlabel", f.Cls == CLS_NOTES ? "false" : "true"),
                    new XAttribute("colspan",   "2"),
                    new XElement("labels",
                        Lbl(f.En, 1033),
                        Lbl(f.Ar, 1025)),
                    ctrl));
        }

        // ── Two-cell row (left + optional right) ─────────────────────────
        static XElement PairedRow(F left, F? right)
        {
            var leftCell = new XElement("cell",
                new XAttribute("id",        NewId()),
                new XAttribute("visible",   "true"),
                new XAttribute("showlabel", "true"),
                new XElement("labels",
                    Lbl(left.En, 1033),
                    Lbl(left.Ar, 1025)),
                FieldCtrl(left));

            var rightCell = right == null
                ? new XElement("cell",
                    new XAttribute("id",        NewId()),
                    new XAttribute("visible",   "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels", Lbl("", 1033)))
                : new XElement("cell",
                    new XAttribute("id",        NewId()),
                    new XAttribute("visible",   "true"),
                    new XAttribute("showlabel", "true"),
                    new XElement("labels",
                        Lbl(right.En, 1033),
                        Lbl(right.Ar, 1025)),
                    FieldCtrl(right));

            return new XElement("row", leftCell, rightCell);
        }

        // ── Standard <control> element ────────────────────────────────────
        static XElement FieldCtrl(F f) =>
            new XElement("control",
                new XAttribute("id",            f.Id),
                new XAttribute("classid",       f.Cls),
                new XAttribute("datafieldname", f.Id),
                new XAttribute("disabled",      f.RO ? "true" : "false"));
    }

    // ── XML helpers ────────────────────────────────────────────────────────
    static XElement Lbl(string text, int lcid) =>
        new XElement("label",
            new XAttribute("description",  text),
            new XAttribute("languagecode", lcid.ToString()));

    static string NewId() => Guid.NewGuid().ToString("B");
}
