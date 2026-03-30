using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;

/// <summary>
/// Creates / customises the 4 core entities:
///   3.3  contact                     (OOB — custom fields only)
///   3.4  ntw_emergencyexitrequest    (Custom, UserOwned, Notes + Activities)
///   3.5  ntw_transferrequest         (Custom, UserOwned, Notes + Activities)
///   3.6  incident                    (OOB — custom fields only)
/// </summary>
class CreateCoreEntities
{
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

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("   Create / Customise Core Entities — Phases 3.3 → 3.6");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        var crm = new CrmService(crmConfig);
        Console.Write("Connecting... ");
        await crm.WhoAmI();
        Console.WriteLine("✓ Connected\n");

        var results = new List<(string Entity, string Status)>();

        // ── 3.3  contact ─────────────────────────────────────────────────
        results.Add(await RunSection(crm, "3.3  contact  (النزيل)",
            () => CustomiseContact(crm)));

        // ── 3.4  ntw_emergencyexitrequest ────────────────────────────────
        results.Add(await RunSection(crm, "3.4  ntw_emergencyexitrequest  (طلب خروج)",
            () => CreateEmergencyExitRequest(crm)));

        // ── 3.5  ntw_transferrequest ─────────────────────────────────────
        results.Add(await RunSection(crm, "3.5  ntw_transferrequest  (طلب نقل)",
            () => CreateTransferRequest(crm)));

        // ── 3.6  incident ────────────────────────────────────────────────
        results.Add(await RunSection(crm, "3.6  incident  (الشكاوى)",
            () => CustomiseIncident(crm)));

        // ── Summary ───────────────────────────────────────────────────────
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("   SUMMARY");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        foreach (var (entity, status) in results)
            Console.WriteLine($"  {status,-12}  {entity}");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
    }

    // ── Section runner ────────────────────────────────────────────────────
    static async Task<(string, string)> RunSection(CrmService crm, string label, Func<Task> action)
    {
        Console.WriteLine($"── {label}");
        try
        {
            await action();
            Console.WriteLine($"   ✓ Done\n");
            return (label, "✓ Done");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   ✗ FAILED: {ex.Message[..Math.Min(120, ex.Message.Length)]}\n");
            return (label, $"✗ {ex.Message[..Math.Min(60, ex.Message.Length)]}");
        }
    }

    // ════════════════════════════════════════════════════════════════════
    // 3.3  contact  — OOB entity: add custom fields only
    // ════════════════════════════════════════════════════════════════════
    static async Task CustomiseContact(CrmService crm)
    {
        const string E = "contact";

        // Text fields
        await AddAttr(crm, E, StrAttr("ntw_nationalid",      "National ID",       "رقم الهوية",           20));
        await AddAttr(crm, E, StrAttr("ntw_inmatetinnumber", "Inmate Tin Number", "رقم النزيل العشري",   20));
        await AddAttr(crm, E, StrAttr("ntw_sentenceduration","Sentence Duration", "مدة الحكم",           100));

        // Date fields
        await AddAttr(crm, E, DateAttr("ntw_arrestdate",          "Arrest Date",          "تاريخ التوقيف"));
        await AddAttr(crm, E, DateAttr("ntw_expectedreleasedate",  "Expected Release Date","التاريخ المتوقع للإفراج"));

        // Lookups
        await AddLookup(crm, targetEntity: "ntw_nationality",          referencingEntity: E,
            schema: "ntw_nationalityid",      relSchema: "ntw_nationality_contact",
            displayEn: "Nationality",         displayAr: "الجنسية");

        await AddLookup(crm, targetEntity: "ntw_prisonerstatus",        referencingEntity: E,
            schema: "ntw_prisonerstatusid",   relSchema: "ntw_prisonerstatus_contact",
            displayEn: "Prisoner Status",     displayAr: "حالة السجين");

        await AddLookup(crm, targetEntity: "ntw_primarycasecategory",   referencingEntity: E,
            schema: "ntw_maincategoryid",     relSchema: "ntw_primarycasecategory_contact",
            displayEn: "Main Category",       displayAr: "تصنيف القضية الأساسي");

        await AddLookup(crm, targetEntity: "ntw_secondarycasecategory", referencingEntity: E,
            schema: "ntw_subcategoryid",      relSchema: "ntw_secondarycasecategory_contact",
            displayEn: "Subcategory",         displayAr: "تصنيف القضية الفرعي");

        await AddLookup(crm, targetEntity: "ntw_prison",                referencingEntity: E,
            schema: "ntw_prisonid",           relSchema: "ntw_prison_contact",
            displayEn: "Prison",              displayAr: "السجن");

        await crm.PublishEntityAsync(E);
        Console.WriteLine("   ✓ contact published.");
    }

    // ════════════════════════════════════════════════════════════════════
    // 3.4  ntw_emergencyexitrequest  — Custom entity
    // ════════════════════════════════════════════════════════════════════
    static async Task CreateEmergencyExitRequest(CrmService crm)
    {
        const string E         = "ntw_emergencyexitrequest";
        const string SchemaName = "ntw_emergencyexitrequest";

        // Create entity if not exists
        await EnsureCustomEntity(crm, E, SchemaName,
            displayEn:  "Emergency Exit Request",
            displayAr:  "طلب خروج عند الضرورة",
            pluralEn:   "Emergency Exit Requests",
            primaryField: "ntw_name",
            primaryDisplayEn: "Name",
            primaryDisplayAr: "رقم الطلب",
            required: true);

        // Text fields
        await AddAttr(crm, E, StrAttr("ntw_familynationalid", "Family National ID", "رقم هوية ذوي النزيل", 20));
        await AddAttr(crm, E, StrAttr("ntw_familyname",       "Family Name",        "اسم ذوي النزيل",     200));
        await AddAttr(crm, E, StrAttr("ntw_rejectother",      "Other Rejection Reason", "سبب رفض آخر",    500));
        await AddAttr(crm, E, MemoAttr("ntw_notes",           "Notes",              "ملاحظات"));

        // Date fields
        await AddAttr(crm, E, DateAttr("ntw_submissiondate",  "Submission Date",    "تاريخ تقديم الطلب"));

        // Boolean
        await AddAttr(crm, E, BoolAttr("ntw_guaranteecompleted", "Guarantee Completed", "تم كفل النزيل"));

        // Lookups
        await AddLookup(crm, targetEntity: "contact",            referencingEntity: E,
            schema: "ntw_inmateid",          relSchema: "ntw_contact_emergencyexitrequest",
            displayEn: "Inmate",             displayAr: "النزيل");

        await AddLookup(crm, targetEntity: "ntw_exitreason",     referencingEntity: E,
            schema: "ntw_exitreasonid",      relSchema: "ntw_exitreason_emergencyexitrequest",
            displayEn: "Exit Reason",        displayAr: "سبب الخروج");

        await AddLookup(crm, targetEntity: "ntw_relationship",   referencingEntity: E,
            schema: "ntw_relationshipid",    relSchema: "ntw_relationship_emergencyexitrequest",
            displayEn: "Relationship",       displayAr: "صلة القرابة");

        await AddLookup(crm, targetEntity: "ntw_rejectreason",   referencingEntity: E,
            schema: "ntw_rejectreasonid",    relSchema: "ntw_rejectreason_emergencyexitrequest",
            displayEn: "Rejection Reason",   displayAr: "سبب الرفض");

        // Add to solution and publish
        var meta = await crm.GetEntityDefinitionAsync(E);
        var metaId = Guid.Parse(meta!["MetadataId"]!.ToString());
        await crm.AddComponentToSolutionAsync(SolutionName, 1, metaId);
        await crm.PublishEntityAsync(E);
        Console.WriteLine($"   ✓ {E} published.");
    }

    // ════════════════════════════════════════════════════════════════════
    // 3.5  ntw_transferrequest  — Custom entity
    // ════════════════════════════════════════════════════════════════════
    static async Task CreateTransferRequest(CrmService crm)
    {
        const string E          = "ntw_transferrequest";
        const string SchemaName = "ntw_transferrequest";

        await EnsureCustomEntity(crm, E, SchemaName,
            displayEn:  "Transfer Request",
            displayAr:  "طلب نقل",
            pluralEn:   "Transfer Requests",
            primaryField: "ntw_name",
            primaryDisplayEn: "Name",
            primaryDisplayAr: "رقم الطلب",
            required: false);

        // Text fields
        await AddAttr(crm, E, StrAttr("ntw_familynationalid", "Family National ID",    "رقم هوية ذوي النزيل", 20));
        await AddAttr(crm, E, StrAttr("ntw_familyname",       "Family Name",           "اسم ذوي النزيل",     200));
        await AddAttr(crm, E, StrAttr("ntw_rejectother",      "Other Rejection Reason","سبب رفض آخر",        500));
        await AddAttr(crm, E, MemoAttr("ntw_transferreason",  "Transfer Reason",       "سبب النقل"));
        await AddAttr(crm, E, MemoAttr("ntw_notes",           "Notes",                 "ملاحظات"));

        // Date fields
        await AddAttr(crm, E, DateAttr("ntw_submissiondate",  "Submission Date",       "تاريخ تقديم الطلب"));

        // Lookups
        await AddLookup(crm, targetEntity: "contact",            referencingEntity: E,
            schema: "ntw_inmateid",          relSchema: "ntw_contact_transferrequest",
            displayEn: "Inmate",             displayAr: "النزيل");

        await AddLookup(crm, targetEntity: "ntw_requestsource",  referencingEntity: E,
            schema: "ntw_requestsourceid",   relSchema: "ntw_requestsource_transferrequest",
            displayEn: "Request Source",     displayAr: "مصدر الطلب");

        await AddLookup(crm, targetEntity: "ntw_transfertype",   referencingEntity: E,
            schema: "ntw_transfertypeid",    relSchema: "ntw_transfertype_transferrequest",
            displayEn: "Transfer Type",      displayAr: "نوع النقل");

        await AddLookup(crm, targetEntity: "ntw_prison",         referencingEntity: E,
            schema: "ntw_targetprisonid",    relSchema: "ntw_prison_transferrequest",
            displayEn: "Target Prison",      displayAr: "السجن المطلوب النقل إليه");

        await AddLookup(crm, targetEntity: "ntw_relationship",   referencingEntity: E,
            schema: "ntw_relationshipid",    relSchema: "ntw_relationship_transferrequest",
            displayEn: "Relationship",       displayAr: "صلة القرابة");

        await AddLookup(crm, targetEntity: "ntw_rejectreason",   referencingEntity: E,
            schema: "ntw_rejectreasonid",    relSchema: "ntw_rejectreason_transferrequest",
            displayEn: "Rejection Reason",   displayAr: "سبب الرفض");

        var meta = await crm.GetEntityDefinitionAsync(E);
        var metaId = Guid.Parse(meta!["MetadataId"]!.ToString());
        await crm.AddComponentToSolutionAsync(SolutionName, 1, metaId);
        await crm.PublishEntityAsync(E);
        Console.WriteLine($"   ✓ {E} published.");
    }

    // ════════════════════════════════════════════════════════════════════
    // 3.6  incident  — OOB entity: add custom fields only
    // ════════════════════════════════════════════════════════════════════
    static async Task CustomiseIncident(CrmService crm)
    {
        const string E = "incident";

        // Text fields
        await AddAttr(crm, E, StrAttr("ntw_incidentlocation",      "Incident Location",        "مكان حدوث الواقعة",     200));
        await AddAttr(crm, E, StrAttr("ntw_complainantnationalid",  "Complainant National ID",  "رقم هوية مقدم الشكوى", 20));
        await AddAttr(crm, E, StrAttr("ntw_complainantname",        "Complainant Name",         "اسم مقدم الشكوى",       200));
        await AddAttr(crm, E, StrAttr("ntw_complainantphone",       "Complainant Phone",        "رقم جوال مقدم الشكوى", 20));
        await AddAttr(crm, E, MemoAttr("ntw_actiondetails",         "Action Details",           "تفاصيل الإجراء المتخذ"));

        // Date fields
        await AddAttr(crm, E, DateAttr("ntw_incidentdate",     "Incident Date",      "تاريخ حدوث الواقعة"));
        await AddAttr(crm, E, DateAttr("ntw_submissiondate",   "Submission Date",    "تاريخ تقديم الشكوى"));
        await AddAttr(crm, E, DateAttr("ntw_closingdate",      "Closing Date",       "تاريخ إغلاق الشكوى"));
        await AddAttr(crm, E, DateAttr("ntw_actiontakendate",  "Action Taken Date",  "تاريخ الإجراء المتخذ"));

        // Lookups
        await AddLookup(crm, targetEntity: "ntw_complaintsource",        referencingEntity: E,
            schema: "ntw_complaintsourceid",    relSchema: "ntw_complaintsource_incident",
            displayEn: "Complaint Source",      displayAr: "مصدر الشكوى");

        await AddLookup(crm, targetEntity: "ntw_complainttype",           referencingEntity: E,
            schema: "ntw_complainttypeid",      relSchema: "ntw_complainttype_incident",
            displayEn: "Complaint Type",        displayAr: "نوع الشكوى");

        await AddLookup(crm, targetEntity: "ntw_complaintclassification", referencingEntity: E,
            schema: "ntw_complaintclassificationid", relSchema: "ntw_complaintclassification_incident",
            displayEn: "Complaint Classification",  displayAr: "تصنيف الشكوى");

        await AddLookup(crm, targetEntity: "systemuser",                  referencingEntity: E,
            schema: "ntw_assignedofficer",      relSchema: "ntw_systemuser_incident_assignedofficer",
            displayEn: "Assigned Officer",      displayAr: "ضابط خفر السجن");

        await AddLookup(crm, targetEntity: "ntw_relationship",            referencingEntity: E,
            schema: "ntw_complainantrelationid", relSchema: "ntw_relationship_incident",
            displayEn: "Complainant Relationship", displayAr: "صلة القرابة");

        await crm.PublishEntityAsync(E);
        Console.WriteLine("   ✓ incident published.");
    }

    // ════════════════════════════════════════════════════════════════════
    // Helper — Create custom entity if not exists
    // ════════════════════════════════════════════════════════════════════
    static async Task EnsureCustomEntity(
        CrmService crm,
        string logicalName,
        string schemaName,
        string displayEn,
        string displayAr,
        string pluralEn,
        string primaryField,
        string primaryDisplayEn,
        string primaryDisplayAr,
        bool   required)
    {
        Console.Write($"   Checking '{logicalName}'... ");

        JObject? existing = null;
        try { existing = await crm.GetEntityDefinitionAsync(logicalName); }
        catch (HttpRequestException ex) when (ex.Message.Contains("NotFound") || ex.Message.Contains("404")) { }

        if (existing != null)
        {
            Console.WriteLine($"already exists — skipping creation.");
            return;
        }

        Console.WriteLine("not found — creating...");
        Console.Write("   Creating entity... ");

        var entityDef = new JObject
        {
            ["@odata.type"]           = "Microsoft.Dynamics.CRM.EntityMetadata",
            ["SchemaName"]            = schemaName,
            ["DisplayName"]           = Label(displayEn, displayAr),
            ["DisplayCollectionName"] = Label(pluralEn),
            ["Description"]           = Label(""),
            ["OwnershipType"]         = "UserOwned",
            ["HasActivities"]         = true,
            ["HasNotes"]              = true,
            ["IsActivity"]            = false,
            ["PrimaryNameAttribute"]  = primaryField,
            ["Attributes"] = new JArray
            {
                new JObject
                {
                    ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
                    ["SchemaName"]    = primaryField,
                    ["RequiredLevel"] = new JObject { ["Value"] = required ? "ApplicationRequired" : "None" },
                    ["DisplayName"]   = Label(primaryDisplayEn, primaryDisplayAr),
                    ["MaxLength"]     = 100,
                    ["IsPrimaryName"] = true
                }
            }
        };

        var id = await crm.CreateEntityAsync(entityDef)
            ?? throw new InvalidOperationException($"Entity creation returned null for '{logicalName}'");

        Console.WriteLine($"✓ [{id[..8]}...]");
    }

    // ════════════════════════════════════════════════════════════════════
    // Attribute builders
    // ════════════════════════════════════════════════════════════════════
    static JObject StrAttr(string schema, string en, string ar, int maxLen = 200) =>
        new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.StringAttributeMetadata",
            ["SchemaName"]    = schema,
            ["DisplayName"]   = Label(en, ar),
            ["MaxLength"]     = maxLen,
            ["RequiredLevel"] = new JObject { ["Value"] = "None" }
        };

    static JObject MemoAttr(string schema, string en, string ar, int maxLen = 2000) =>
        new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.MemoAttributeMetadata",
            ["SchemaName"]    = schema,
            ["DisplayName"]   = Label(en, ar),
            ["MaxLength"]     = maxLen,
            ["Format"]        = "TextArea",
            ["RequiredLevel"] = new JObject { ["Value"] = "None" }
        };

    static JObject DateAttr(string schema, string en, string ar) =>
        new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.DateTimeAttributeMetadata",
            ["SchemaName"]    = schema,
            ["DisplayName"]   = Label(en, ar),
            ["Format"]        = "DateOnly",
            ["RequiredLevel"] = new JObject { ["Value"] = "None" }
        };

    static JObject BoolAttr(string schema, string en, string ar) =>
        new JObject
        {
            ["@odata.type"]   = "Microsoft.Dynamics.CRM.BooleanAttributeMetadata",
            ["SchemaName"]    = schema,
            ["DisplayName"]   = Label(en, ar),
            ["DefaultValue"]  = false,
            ["RequiredLevel"] = new JObject { ["Value"] = "None" },
            ["OptionSet"] = new JObject
            {
                ["@odata.type"] = "Microsoft.Dynamics.CRM.BooleanOptionSetMetadata",
                ["TrueOption"]  = new JObject { ["Value"] = 1, ["Label"] = Label("Yes", "نعم") },
                ["FalseOption"] = new JObject { ["Value"] = 0, ["Label"] = Label("No",  "لا") }
            }
        };

    // ════════════════════════════════════════════════════════════════════
    // Lookup / relationship helper
    // ════════════════════════════════════════════════════════════════════
    static async Task AddLookup(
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

    // ════════════════════════════════════════════════════════════════════
    // Attribute adder (skip-if-exists)
    // ════════════════════════════════════════════════════════════════════
    static async Task AddAttr(CrmService crm, string entity, JObject attrDef)
    {
        var schema = attrDef["SchemaName"]?.ToString() ?? "?";
        Console.Write($"   + {schema}... ");
        try
        {
            await crm.CreateAttributeAsync(entity, attrDef);
            Console.WriteLine("✓");
        }
        catch (Exception ex) when (
            ex.Message.Contains("already exists") ||
            ex.Message.Contains("0x80048423")     ||
            ex.Message.Contains("0x80044002"))
        {
            Console.WriteLine("already exists — skipped.");
        }
    }

    // ════════════════════════════════════════════════════════════════════
    // Label builder (EN + AR)
    // ════════════════════════════════════════════════════════════════════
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
