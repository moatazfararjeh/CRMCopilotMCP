# Custom Field Removal Feature

## Overview
Added functionality to remove custom fields from Dynamics CRM forms via the MCP server.

## Files Modified

### 1. `Tools/FormTools.cs`
Added two new MCP tools:

#### `RemoveAllCustomFields`
- Automatically removes all custom fields from an entity's main form
- Preserves standard/system fields (e.g., name, ownerid, statecode)
- Returns detailed report of removed fields

**Parameters:**
- `entityLogicalName` - Entity to modify (e.g., "contact", "ntw_prison")
- `formId` - Optional form GUID (uses first main form if empty)

**Returns:** List of removed custom fields and count of preserved standard fields

#### `RemoveFieldsFromForm`
- Remove specific fields by name
- Comma-separated list of field logical names
- Reports which fields were removed and which weren't found

**Parameters:**
- `entityLogicalName` - Entity to modify
- `fieldLogicalNames` - Comma-separated field names (e.g., "ntw_field1,ntw_field2")
- `formId` - Optional form GUID

**Returns:** Summary of removed and not-found fields

### 2. `QuickTest/Program.cs`
Enhanced with interactive form operations menu:
- Option 1: View form structure (shows all tabs, sections, fields)
- Option 2: Remove all custom fields
- Option 3: Remove specific fields
- Option 4: Remove fields by prefix (e.g., ntw_, old_, new_) **NEW**
- Option 5: Remove ntw_ fields from ALL custom entities **NEW**
- Interactive prompts with confirmation before making changes

### 3. `README.md`
Updated with comprehensive documentation on:
- How to use the form field removal tools
- Interactive menu guide
- MCP client usage examples
- Troubleshooting tips

## How It Works

### Custom Field Detection
The tools identify custom fields using these criteria:
1. Field name contains underscore (`_`)
2. Field is NOT in the standard fields list

### Standard Fields Preserved
- System fields: `ownerid`, `statecode`, `statuscode`, `createdon`, `modifiedon`, etc.
- Contact fields: `firstname`, `lastname`, `fullname`, `emailaddress1`, `telephone1`
- Account fields: `name`, `accountnumber`, `websiteurl`
- Other common fields: `transactioncurrencyid`, `parentcustomerid`

### Process Flow
1. Retrieve form XML via CRM Web API
2. Parse XML to find all `<control>` elements
3. Identify custom fields based on naming convention
4. Remove parent `<row>` elements for matched fields
5. Update form XML via Web API
6. Publish entity to apply changes

## Usage Examples

### Via QuickTest (Interactive) - RECOMMENDED

#### Remove NTW_ Fields from ALL Entities ? NEW
```bash
dotnet run --project QuickTest

# Select option 5
# Automatically processes all ntw_ entities
# Removes all ntw_ fields from all their forms
# Publishes changes
```

#### Remove Fields by Prefix (Single Entity) ? NEW
```bash
dotnet run --project QuickTest

# Select option 4
# Enter entity name: ntw_prison
# Enter prefix: ntw_
# Confirm removal
```

#### Remove All Custom Fields
```bash
dotnet run --project QuickTest

# Select option 2 for removing all custom fields
# Or option 3 for removing specific fields
# Enter entity name when prompted (e.g., "ntw_prison")
# Confirm the operation
```

### Via Dedicated Script ? NEW
```bash
# Run the specialized bulk removal script
dotnet run --project Scripts/RemoveNtwFields.csproj

# Automatically finds and processes all ntw_ entities
# Provides detailed progress reporting
```

### Via MCP Client
```javascript
// Remove all custom fields from ntw_prison entity
const result = await mcpClient.callTool("RemoveAllCustomFields", {
  entityLogicalName: "ntw_prison"
});

// Remove specific fields
const result = await mcpClient.callTool("RemoveFieldsFromForm", {
  entityLogicalName: "ntw_prison",
  fieldLogicalNames: "ntw_oldfield1,ntw_oldfield2,ntw_deprecated"
});
```

### Via C# (Direct Service Call)
```csharp
var crmService = new CrmService(config);
var forms = await crmService.GetSystemFormsAsync("ntw_prison");
var form = forms[0];
var formId = form["formid"].ToString();

// Modify form XML (example in FormTools.cs)
// ... remove custom fields ...

await crmService.UpdateFormXmlAsync(Guid.Parse(formId), modifiedXml);
await crmService.PublishEntityAsync("ntw_prison");
```

## Testing

? Build successful  
? Connection test passed  
? All tools registered in MCP server

To test the new functionality:
```bash
# Run the interactive test
dotnet run --project QuickTest

# Follow the prompts to:
# 1. View a form's structure
# 2. Remove custom fields from a test entity
# 3. Verify changes in CRM
```

## Notes

?? **Important:**
- Changes are immediate and automatically published
- Always test on a development environment first
- The QuickTest tool includes confirmation prompts to prevent accidental changes
- Backup your form customizations before bulk removal

? **Benefits:**
- Quickly clean up old/unused custom fields from forms
- Maintain standard CRM functionality
- Reduce form complexity and improve user experience
- Automate form cleanup during solution migrations

## Future Enhancements (Optional)

Possible additions:
- Remove custom fields from ALL forms for an entity
- Preview mode (show what would be removed without making changes)
- Backup form XML before modifications
- Restore previous form version
- Remove fields matching specific patterns (e.g., all fields starting with "old_")
- Export/import form field configurations
