using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.QuickTest;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("???????????????????????????????????????????");
        Console.WriteLine("   CRM Connection & Form Test");
        Console.WriteLine("???????????????????????????????????????????\n");

        try
        {
            // Load configuration
            var config = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: false)
                .Build();

            var crmConfig = new CrmConnectionConfig
            {
                IsIfd = bool.Parse(config["Crm:IsIfd"] ?? "true"),
                ServiceUrl = config["Crm:ServiceUrl"] ?? "",
                BaseAddress = config["Crm:BaseAddress"] ?? "",
                Domain = config["Crm:Domain"] ?? "",
                Username = config["Crm:Username"] ?? "",
                Password = config["Crm:Password"] ?? "",
                ClientId = config["Crm:ClientId"] ?? "",
                ClientSecret = config["Crm:ClientSecret"] ?? "",
                AdfsUrl = config["Crm:AdfsUrl"] ?? ""
            };

            Console.WriteLine($"Service URL: {crmConfig.ServiceUrl}");
            Console.WriteLine($"Authentication: {(crmConfig.IsIfd ? "ADFS (IFD)" : "AD (Windows)")}:");
            Console.WriteLine($"Username: {crmConfig.Username}");
            Console.WriteLine();

            // Create CRM service
            Console.WriteLine("Initializing CRM service...");
            var crmService = new CrmService(crmConfig);

            // Test connection
            Console.WriteLine("Testing connection (WhoAmI)...\n");
            var result = await crmService.WhoAmI();
            
            Console.WriteLine("? SUCCESS!");
            Console.WriteLine(result);
            Console.WriteLine();

            // Additional test - get solutions
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine("Testing API call: Getting solutions...");
            var solutions = await crmService.GetSolutionsAsync();
            
            if (solutions != null && solutions.Count > 0)
            {
                Console.WriteLine($"? Found {solutions.Count} solution(s):");
                foreach (var sol in solutions.Take(5))
                {
                    var name = sol["friendlyname"]?.ToString() ?? "Unknown";
                    var uniqueName = sol["uniquename"]?.ToString() ?? "";
                    Console.WriteLine($"  - {name} ({uniqueName})");
                }
                if (solutions.Count > 5)
                    Console.WriteLine($"  ... and {solutions.Count - 5} more");
            }
            else
            {
                Console.WriteLine("? API call successful (no solutions found)");
            }

            // Interactive menu for form operations
            Console.WriteLine();
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine("   Form Operations");
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine();
            Console.WriteLine("Would you like to test form operations?");
            Console.WriteLine("1. View main form structure");
            Console.WriteLine("2. Remove all custom fields from a form");
            Console.WriteLine("3. Remove specific fields from a form");
            Console.WriteLine("4. Remove all fields with prefix (e.g., ntw_)");
            Console.WriteLine("5. Remove ntw_ fields from ALL custom entities");
            Console.WriteLine("6. Design forms - Phase 7 (Add all fields)");
            Console.WriteLine("0. Skip form operations");
            Console.WriteLine();
            Console.Write("Enter your choice (0-6): ");
            
            var choice = Console.ReadLine()?.Trim() ?? "0";

            if (choice != "0")
            {
                if (choice == "5")
                {
                    await RemoveNtwFieldsFromAllEntities(crmService);
                }
                else if (choice == "6")
                {
                    await Phase7_DesignForms(crmService);
                }
                else
                {
                    Console.Write("\nEnter entity logical name (e.g., 'contact', 'account', 'ntw_prison'): ");
                    var entityName = Console.ReadLine()?.Trim() ?? "";

                    if (!string.IsNullOrEmpty(entityName))
                    {
                        switch (choice)
                        {
                            case "1":
                                await ViewFormStructure(crmService, entityName);
                                break;
                            case "2":
                                await RemoveAllCustomFields(crmService, entityName);
                                break;
                            case "3":
                                await RemoveSpecificFields(crmService, entityName);
                                break;
                            case "4":
                                await RemoveFieldsByPrefix(crmService, entityName);
                                break;
                        }
                    }
                }
            }

            Console.WriteLine();
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine("   All tests completed! ?");
            Console.WriteLine("???????????????????????????????????????????");
        }
        catch (Exception ex)
        {
            Console.WriteLine();
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine("   ? ERROR");
            Console.WriteLine("???????????????????????????????????????????");
            Console.WriteLine($"Type: {ex.GetType().Name}");
            Console.WriteLine($"Message: {ex.Message}");
            Console.WriteLine();
            Console.WriteLine("Stack Trace:");
            Console.WriteLine(ex.StackTrace);
            Console.WriteLine("???????????????????????????????????????????");
            Environment.Exit(1);
        }
    }

    static async Task ViewFormStructure(CrmService crmService, string entityName)
    {
        Console.WriteLine($"\nRetrieving main form for '{entityName}'...");
        var forms = await crmService.GetSystemFormsAsync(entityName);
        
        if (forms == null || forms.Count == 0)
        {
            Console.WriteLine($"No main form found for '{entityName}'.");
            return;
        }

        var form = forms[0];
        var formName = form["name"]?.ToString() ?? "Unknown";
        var formId = form["formid"]?.ToString() ?? "";
        
        Console.WriteLine($"\n? Form: {formName} [ID: {formId}]");
        Console.WriteLine("\nForm Structure:");
        
        var formXml = form["formxml"]?.ToString() ?? "";
        if (!string.IsNullOrEmpty(formXml))
        {
            var doc = System.Xml.Linq.XDocument.Parse(formXml);
            foreach (var tab in doc.Descendants("tab"))
            {
                var tabName = tab.Attribute("name")?.Value ?? "unnamed";
                var tabLabel = tab.Descendants("label").FirstOrDefault()?.Attribute("description")?.Value ?? tabName;
                Console.WriteLine($"\n  Tab: {tabLabel} (name={tabName})");

                foreach (var section in tab.Descendants("section"))
                {
                    var secName = section.Attribute("name")?.Value ?? "unnamed";
                    var secLabel = section.Descendants("label").FirstOrDefault()?.Attribute("description")?.Value ?? secName;
                    Console.WriteLine($"    Section: {secLabel} (name={secName})");

                    var controls = section.Descendants("control").ToList();
                    var customFields = controls.Where(c => 
                    {
                        var id = c.Attribute("id")?.Value ?? "";
                        return !string.IsNullOrEmpty(id) && id.Contains("_") && !IsStandardField(id);
                    }).ToList();

                    Console.WriteLine($"      Fields: {controls.Count} total, {customFields.Count} custom");
                    
                    foreach (var control in controls.Take(10))
                    {
                        var fieldName = control.Attribute("id")?.Value ?? "";
                        var isCustom = !string.IsNullOrEmpty(fieldName) && fieldName.Contains("_") && !IsStandardField(fieldName);
                        var marker = isCustom ? "[CUSTOM]" : "[SYSTEM]";
                        Console.WriteLine($"        {marker} {fieldName}");
                    }
                    if (controls.Count > 10)
                        Console.WriteLine($"        ... and {controls.Count - 10} more fields");
                }
            }
        }
    }

    static async Task RemoveAllCustomFields(CrmService crmService, string entityName)
    {
        Console.WriteLine($"\nRetrieving main form for '{entityName}'...");
        var forms = await crmService.GetSystemFormsAsync(entityName);
        
        if (forms == null || forms.Count == 0)
        {
            Console.WriteLine($"No main form found for '{entityName}'.");
            return;
        }

        var form = forms[0];
        var formName = form["name"]?.ToString() ?? "Unknown";
        var formId = form["formid"]?.ToString() ?? "";
        var formXml = form["formxml"]?.ToString() ?? "";
        
        Console.WriteLine($"Form: {formName} [ID: {formId}]");
        
        // Count custom fields
        var doc = System.Xml.Linq.XDocument.Parse(formXml);
        var allControls = doc.Descendants("control").ToList();
        var customFields = allControls.Where(c => 
        {
            var id = c.Attribute("id")?.Value ?? "";
            return !string.IsNullOrEmpty(id) && id.Contains("_") && !IsStandardField(id);
        }).ToList();

        Console.WriteLine($"Found {customFields.Count} custom field(s) on the form.");
        
        if (customFields.Count == 0)
        {
            Console.WriteLine("No custom fields to remove.");
            return;
        }

        Console.WriteLine("\nCustom fields to be removed:");
        foreach (var field in customFields)
        {
            Console.WriteLine($"  - {field.Attribute("id")?.Value}");
        }

        Console.Write("\nAre you sure you want to remove these fields? (yes/no): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();

        if (confirm != "yes" && confirm != "y")
        {
            Console.WriteLine("Operation cancelled.");
            return;
        }

        Console.WriteLine("\nRemoving custom fields...");
        
        var removedCount = 0;
        foreach (var control in customFields)
        {
            var row = control.Ancestors("row").FirstOrDefault();
            if (row != null)
            {
                row.Remove();
                removedCount++;
            }
        }

        Console.WriteLine($"Updating form XML...");
        await crmService.UpdateFormXmlAsync(Guid.Parse(formId), doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting));
        
        Console.WriteLine($"Publishing entity '{entityName}'...");
        await crmService.PublishEntityAsync(entityName);
        
        Console.WriteLine($"\n? Successfully removed {removedCount} custom field(s) from form '{formName}'!");
        Console.WriteLine("? Changes published.");
    }

    static async Task RemoveSpecificFields(CrmService crmService, string entityName)
    {
        Console.Write("\nEnter comma-separated field names to remove (e.g., 'ntw_field1,ntw_field2'): ");
        var fieldNames = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrEmpty(fieldNames))
        {
            Console.WriteLine("No field names provided.");
            return;
        }

        Console.WriteLine($"\nRetrieving main form for '{entityName}'...");
        var forms = await crmService.GetSystemFormsAsync(entityName);
        
        if (forms == null || forms.Count == 0)
        {
            Console.WriteLine($"No main form found for '{entityName}'.");
            return;
        }

        var form = forms[0];
        var formName = form["name"]?.ToString() ?? "Unknown";
        var formId = form["formid"]?.ToString() ?? "";
        var formXml = form["formxml"]?.ToString() ?? "";
        
        var doc = System.Xml.Linq.XDocument.Parse(formXml);
        var fieldsToRemove = fieldNames.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Trim().ToLower())
            .ToList();

        var removedFields = new List<string>();
        var notFoundFields = new List<string>();

        foreach (var fieldName in fieldsToRemove)
        {
            var control = doc.Descendants("control")
                .FirstOrDefault(c => c.Attribute("id")?.Value.ToLower() == fieldName);

            if (control != null)
            {
                var row = control.Ancestors("row").FirstOrDefault();
                if (row != null)
                {
                    row.Remove();
                    removedFields.Add(fieldName);
                }
            }
            else
            {
                notFoundFields.Add(fieldName);
            }
        }

        if (removedFields.Count == 0)
        {
            Console.WriteLine("No matching fields found on the form.");
            return;
        }

        Console.WriteLine($"\nRemoving {removedFields.Count} field(s):");
        foreach (var field in removedFields)
        {
            Console.WriteLine($"  - {field}");
        }

        if (notFoundFields.Count > 0)
        {
            Console.WriteLine($"\nFields not found on form ({notFoundFields.Count}):");
            foreach (var field in notFoundFields)
            {
                Console.WriteLine($"  - {field}");
            }
        }

        Console.Write("\nProceed with removal? (yes/no): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();

        if (confirm != "yes" && confirm != "y")
        {
            Console.WriteLine("Operation cancelled.");
            return;
        }

        await crmService.UpdateFormXmlAsync(Guid.Parse(formId), doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting));
        await crmService.PublishEntityAsync(entityName);
        
        Console.WriteLine($"\n? Successfully removed {removedFields.Count} field(s) from form '{formName}'!");
        Console.WriteLine("? Changes published.");
    }

    static async Task RemoveFieldsByPrefix(CrmService crmService, string entityName)
    {
        Console.Write("\nEnter field prefix to remove (e.g., 'ntw_', 'old_', 'new_'): ");
        var prefix = Console.ReadLine()?.Trim().ToLower() ?? "";

        if (string.IsNullOrEmpty(prefix))
        {
            Console.WriteLine("No prefix provided.");
            return;
        }

        Console.WriteLine($"\nRetrieving main form for '{entityName}'...");
        var forms = await crmService.GetSystemFormsAsync(entityName);
        
        if (forms == null || forms.Count == 0)
        {
            Console.WriteLine($"No main form found for '{entityName}'.");
            return;
        }

        var form = forms[0];
        var formName = form["name"]?.ToString() ?? "Unknown";
        var formId = form["formid"]?.ToString() ?? "";
        var formXml = form["formxml"]?.ToString() ?? "";
        
        Console.WriteLine($"Form: {formName} [ID: {formId}]");
        
        var doc = System.Xml.Linq.XDocument.Parse(formXml);
        var allControls = doc.Descendants("control").ToList();
        
        var matchingFields = allControls.Where(c => 
        {
            var id = c.Attribute("id")?.Value?.ToLower() ?? "";
            return id.StartsWith(prefix);
        }).ToList();

        if (matchingFields.Count == 0)
        {
            Console.WriteLine($"No fields found with prefix '{prefix}'.");
            return;
        }

        Console.WriteLine($"\nFound {matchingFields.Count} field(s) with prefix '{prefix}':");
        foreach (var field in matchingFields)
        {
            Console.WriteLine($"  - {field.Attribute("id")?.Value}");
        }

        Console.Write($"\nAre you sure you want to remove all fields starting with '{prefix}'? (yes/no): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();

        if (confirm != "yes" && confirm != "y")
        {
            Console.WriteLine("Operation cancelled.");
            return;
        }

        Console.WriteLine("\nRemoving fields...");
        
        var removedCount = 0;
        foreach (var control in matchingFields)
        {
            var row = control.Ancestors("row").FirstOrDefault();
            if (row != null)
            {
                row.Remove();
                removedCount++;
            }
        }

        Console.WriteLine($"Updating form XML...");
        await crmService.UpdateFormXmlAsync(Guid.Parse(formId), doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting));
        
        Console.WriteLine($"Publishing entity '{entityName}'...");
        await crmService.PublishEntityAsync(entityName);
        
        Console.WriteLine($"\n? Successfully removed {removedCount} field(s) with prefix '{prefix}'!");
        Console.WriteLine("? Changes published.");
    }

    static async Task RemoveNtwFieldsFromAllEntities(CrmService crmService)
    {
        Console.WriteLine("\n???????????????????????????????????????????????????????");
        Console.WriteLine("   Remove NTW_ Fields from ALL Custom Entities");
        Console.WriteLine("???????????????????????????????????????????????????????\n");

        Console.WriteLine("Retrieving custom entities...");
        var customEntities = await crmService.GetAllCustomEntitiesAsync();

        if (customEntities == null || customEntities.Count == 0)
        {
            Console.WriteLine("No custom entities found.");
            return;
        }

        var ntwEntities = customEntities
            .Where(e => e["LogicalName"]?.ToString()?.StartsWith("ntw_", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();

        Console.WriteLine($"\nFound {ntwEntities.Count} entity/entities with 'ntw_' prefix:\n");
        foreach (var entity in ntwEntities)
        {
            var logicalName = entity["LogicalName"]?.ToString() ?? "";
            var displayName = entity["DisplayName"]?["UserLocalizedLabel"]?["Label"]?.ToString() ?? logicalName;
            Console.WriteLine($"  - {displayName} ({logicalName})");
        }

        Console.WriteLine("\n" + new string('?', 59));
        Console.WriteLine("This will:");
        Console.WriteLine("1. Scan all main forms for the entities listed above");
        Console.WriteLine("2. Remove ALL fields starting with 'ntw_' from those forms");
        Console.WriteLine("3. Automatically publish the changes");
        Console.WriteLine(new string('?', 59));

        Console.Write("\nDo you want to proceed? (yes/no): ");
        var proceed = Console.ReadLine()?.Trim().ToLower();

        if (proceed != "yes" && proceed != "y")
        {
            Console.WriteLine("\nOperation cancelled.");
            return;
        }

        Console.WriteLine("\n" + new string('?', 59));

        var totalEntitiesProcessed = 0;
        var totalFormsModified = 0;
        var totalFieldsRemoved = 0;

        foreach (var entity in ntwEntities)
        {
            var logicalName = entity["LogicalName"]?.ToString() ?? "";
            var displayName = entity["DisplayName"]?["UserLocalizedLabel"]?["Label"]?.ToString() ?? logicalName;

            Console.WriteLine($"\nProcessing: {displayName} ({logicalName})");
            Console.WriteLine(new string('?', 59));

            try
            {
                var forms = await crmService.GetSystemFormsAsync(logicalName);

                if (forms == null || forms.Count == 0)
                {
                    Console.WriteLine("  ? No main forms found. Skipping...");
                    continue;
                }

                foreach (var form in forms)
                {
                    var formId = form["formid"]?.ToString() ?? "";
                    var formName = form["name"]?.ToString() ?? "Unknown";
                    var formXml = form["formxml"]?.ToString() ?? "";

                    Console.WriteLine($"  Form: {formName}");

                    if (string.IsNullOrEmpty(formXml))
                    {
                        Console.WriteLine("    ? No form XML found. Skipping...");
                        continue;
                    }

                    var doc = System.Xml.Linq.XDocument.Parse(formXml);
                    var allControls = doc.Descendants("control").ToList();

                    var ntwFields = allControls
                        .Where(c => c.Attribute("id")?.Value?.StartsWith("ntw_", StringComparison.OrdinalIgnoreCase) == true)
                        .ToList();

                    if (ntwFields.Count == 0)
                    {
                        Console.WriteLine("    ? No ntw_ fields found.");
                        continue;
                    }

                    Console.WriteLine($"    Found {ntwFields.Count} ntw_ field(s)");

                    var removedCount = 0;
                    foreach (var control in ntwFields)
                    {
                        var row = control.Ancestors("row").FirstOrDefault();
                        if (row != null)
                        {
                            row.Remove();
                            removedCount++;
                        }
                    }

                    Console.WriteLine($"    Updating form...");
                    await crmService.UpdateFormXmlAsync(Guid.Parse(formId), doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting));
                    
                    totalFormsModified++;
                    totalFieldsRemoved += removedCount;
                    
                    Console.WriteLine($"    ? Removed {removedCount} field(s)");
                }

                Console.WriteLine($"  Publishing entity '{logicalName}'...");
                await crmService.PublishEntityAsync(logicalName);
                Console.WriteLine($"  ? Published!");

                totalEntitiesProcessed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ? Error: {ex.Message}");
            }
        }

        Console.WriteLine("\n" + new string('?', 59));
        Console.WriteLine("   SUMMARY");
        Console.WriteLine(new string('?', 59));
        Console.WriteLine($"Entities processed:     {totalEntitiesProcessed}/{ntwEntities.Count}");
        Console.WriteLine($"Forms modified:         {totalFormsModified}");
        Console.WriteLine($"Total fields removed:   {totalFieldsRemoved}");
        Console.WriteLine(new string('?', 59));
        Console.WriteLine("\n? Operation completed successfully!");
    }

    static async Task Phase7_DesignForms(CrmService crmService)
    {
        Console.WriteLine("\n???????????????????????????????????????????????????????");
        Console.WriteLine("   Phase 7: Design Forms - Add All Fields");
        Console.WriteLine("???????????????????????????????????????????????????????\n");

        Console.WriteLine("This will run the Phase 7 form design script.");
        Console.WriteLine("For full control, use: dotnet run --project Scripts/Phase7_FormDesign.csproj");
        Console.WriteLine("\nQuick note: The full script is recommended for complete control.");
        Console.WriteLine();
        
        Console.Write("Continue with Quick Test version? (yes/no): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();

        if (confirm != "yes" && confirm != "y")
        {
            Console.WriteLine("\nOperation cancelled.");
            Console.WriteLine("Run: dotnet run --project Scripts/Phase7_FormDesign.csproj");
            return;
        }

        Console.WriteLine("\n? To design all forms, please run the standalone script:");
        Console.WriteLine("  dotnet run --project Scripts/Phase7_FormDesign.csproj");
        Console.WriteLine();
        Console.WriteLine("This script will:");
        Console.WriteLine("  1. Design Region form (ntw_region)");
        Console.WriteLine("  2. Design Prison form (ntw_prison)");
        Console.WriteLine("  3. Design Contact form (contact)");
        Console.WriteLine("  4. Design Emergency Exit Request form");
        Console.WriteLine("  5. Design Transfer Request form");
        Console.WriteLine("  6. Design Incident/Complaint form");
        Console.WriteLine();
        Console.WriteLine("Press any key to continue...");
        Console.ReadKey();
    }

    static bool IsStandardField(string fieldName)
    {
        var standardFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ownerid", "statecode", "statuscode", "createdon", "modifiedon",
            "createdby", "modifiedby", "subject", "description",
            "firstname", "lastname", "fullname", "emailaddress1", "telephone1",
            "mobilephone", "jobtitle", "parentcustomerid", "address1_line1",
            "name", "accountnumber", "emailaddress", "telephone", "websiteurl",
            "address1_city", "address1_stateorprovince", "address1_postalcode",
            "companyname", "industrycode", "revenue",
            "estimatedvalue", "estimatedclosedate", "closeprobability",
            "ticketnumber", "title", "customerid", "prioritycode",
            "transactioncurrencyid", "owningbusinessunit", "owninguser"
        };

        return standardFields.Contains(fieldName);
    }
}
