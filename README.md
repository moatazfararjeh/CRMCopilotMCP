# CRM On-Premise MCP Server (.NET 8)

This project provides a Model Context Protocol (MCP) server for Microsoft Dynamics CRM On-Premise environments, targeting .NET 8.

## Features
- MCP server with stdio transport
- CRM connection via singleton service
- Tool classes for CRM operations (Connection, Solution, Entity, Form, View, Record, Security, Metadata)
- Interactive form field management (view, add, remove custom fields)
- **Bulk removal of ntw_ prefixed fields from all entities** ?
- **Phase 7: Automated form design with all tabs, sections, and fields** ? NEW
- Logging to stderr (stdout reserved for MCP JSON-RPC)

## Quick Starts

### Remove NTW_ Fields

**To remove all ntw_ fields from all custom entities:**

```bash
dotnet run --project QuickTest

# Select option 5: "Remove ntw_ fields from ALL custom entities"
# Confirm when prompted
# Done! All ntw_ fields removed and published
```

See [REMOVE_NTW_FIELDS_GUIDE.md](REMOVE_NTW_FIELDS_GUIDE.md) for detailed instructions.

### Phase 7: Design Forms ? NEW

**To design all forms with tabs, sections, and fields:**

```bash
dotnet run --project Scripts/Phase7_FormDesign.csproj

# Confirm when prompted
# Done! All 6 forms designed and published
```

See [PHASE7_FORM_DESIGN_GUIDE.md](PHASE7_FORM_DESIGN_GUIDE.md) for detailed instructions.

## Getting Started

### Prerequisites
- .NET 8 SDK
- Microsoft Dynamics CRM On-Premise instance

### Configuration
Edit `appsettings.json` to provide CRM connection details:
```json
{
  "Crm": {
    "IsIfd": true,
    "ServiceUrl": "https://your.crm.server/api/data/v9.1/",
    "BaseAddress": "https://your.crm.server/XRMServices/2011/Organization.svc",
    "Domain": "DOMAIN",
    "Username": "DOMAIN\\username",
    "Password": "password",
    "ClientId": "your-client-id",
    "ClientSecret": "your-client-secret",
    "AdfsUrl": "https://adfs.yourserver.com/adfs/oauth2/token"
  }
}
```

**Configuration Notes:**
- Set `IsIfd` to `true` for ADFS (IFD) authentication, `false` for Windows AD authentication
- For ADFS authentication, provide `ClientId`, `ClientSecret`, and `AdfsUrl`
- For Windows AD authentication, provide `Domain`, `Username`, and `Password`

### Build & Run
```sh
# Build
dotnet build

# Run the MCP Server
dotnet run --project CrmOnPremMcp

# Run interactive test tool
dotnet run --project QuickTest
```

## Testing the Connection & Form Operations

A QuickTest console application is included to verify your CRM connection and manage form fields:

```sh
dotnet run --project QuickTest
```

### Interactive Menu Options:

1. **View main form structure** - Display all tabs, sections, and fields on an entity's main form
2. **Remove all custom fields from a form** - Automatically remove all custom fields (keeps standard fields)
3. **Remove specific fields from a form** - Remove selected fields by name

**Example Workflow:**
```
???????????????????????????????????????????
   CRM Connection & Form Test
???????????????????????????????????????????

Service URL: https://pgd.netways1.com/api/data/v9.1/
Authentication: ADFS (IFD)
Username: netwaysdev\CRM6210admin

? SUCCESS!
Connected! UserId: 1c8ce6c1-..., OrganizationId: 9aad7ea2-...

???????????????????????????????????????????
   Form Operations
???????????????????????????????????????????

Would you like to test form operations?
1. View main form structure
2. Remove all custom fields from a form
3. Remove specific fields from a form
0. Skip form operations

Enter your choice (0-3): 2
Enter entity logical name (e.g., 'contact', 'account', 'ntw_prison'): ntw_prison

Retrieving main form for 'ntw_prison'...
Form: Information [ID: a1b2c3d4-...]
Found 15 custom field(s) on the form.

Custom fields to be removed:
  - ntw_field1
  - ntw_field2
  - ntw_customfield
  ...

Are you sure you want to remove these fields? (yes/no): yes

? Successfully removed 15 custom field(s) from form 'Information'!
? Changes published.
```

## Logging
All logs are written to stderr. MCP JSON-RPC communication uses stdout.

## Tool Classes

### ConnectionTools
- `TestConnection` - Test the CRM connection and return user information
- `GetServiceInfo` - Get basic CRM service information

### FormTools
Form customization and field management operations:
- `GetMainForm` - Retrieve form structure with tabs, sections, and fields
- `AddTab` - Add a new tab to a form
- `AddSection` - Add a new section to an existing tab
- `AddFieldToSection` - Add a single field to a section
- `AddFieldsToSectionBulk` - Add multiple fields at once
- `RemoveAllCustomFields` - **NEW**: Remove all custom fields from a form (keeps standard fields)
- `RemoveFieldsFromForm` - **NEW**: Remove specific fields by name
- `AddCustomButton` - Add custom button with JavaScript handler

### RecordTools
- CRUD operations on records
- `CreateRecord` - Create a new record
- `UpdateRecord` - Update an existing record
- `DeleteRecord` - Delete a record
- `GetRecord` - Retrieve a single record by ID
- `GetRecords` - Query records with OData filters
- `GetRecordsByFetchXml` - Query using FetchXML
- `CreateRecordsBulk` - Create multiple records

### SolutionTools
- Solution management operations

### EntityTools
- Entity metadata operations

### ViewTools
- View management operations

### SecurityTools
- Security and role management

### MetadataTools
- CRM metadata operations

## Custom Field Removal

The form field removal tools intelligently distinguish between:

**Custom Fields** (removed):
- Fields with custom prefixes (e.g., `ntw_`, `new_`, `cr123_`)
- Any field containing underscore that's not in the standard fields list

**Standard Fields** (preserved):
- System fields: `ownerid`, `statecode`, `statuscode`, `createdon`, `modifiedon`
- Common entity fields: `name`, `firstname`, `lastname`, `emailaddress1`, `telephone1`
- Standard lookups: `transactioncurrencyid`, `parentcustomerid`

### Using MCP Tools (via MCP Client)

```javascript
// Remove all custom fields
await mcpClient.callTool("RemoveAllCustomFields", {
  entityLogicalName: "ntw_prison"
});

// Remove specific fields
await mcpClient.callTool("RemoveFieldsFromForm", {
  entityLogicalName: "ntw_prison",
  fieldLogicalNames: "ntw_field1,ntw_field2,ntw_oldfield"
});

// View form structure first
await mcpClient.callTool("GetMainForm", {
  entityLogicalName: "ntw_prison"
});
```

## Architecture

### Services
- **ICrmService** - Interface for CRM operations
- **CrmService** - Implementation with support for:
  - ADFS (IFD) authentication
  - Windows AD authentication
  - Web API calls (GET, POST, PATCH, DELETE)
  - Metadata operations
  - Solution management
  - Form and view operations

### Authentication
The service supports two authentication modes:
1. **ADFS (IFD)** - OAuth2 token-based authentication for Internet-Facing Deployments
2. **Windows AD** - Network credential-based authentication for on-premise deployments

## Troubleshooting

### Connection Errors
1. Verify `ServiceUrl` is correct and includes the API path (`/api/data/v9.1/`)
2. Check network connectivity to the CRM server
3. Ensure credentials are correct
4. For ADFS: Verify `ClientId`, `ClientSecret`, and `AdfsUrl` are configured
5. For Windows AD: Verify `Domain`, `Username`, and `Password` are correct

### Form Modification Errors
1. Ensure you have sufficient privileges to modify forms
2. Check that the entity logical name is correct (e.g., use `contact` not `contacts`)
3. Verify the form exists (use option 1 to view form structure first)
4. Forms are automatically published after modification

### Build Errors
Run `dotnet build` to check for compilation errors.

### Runtime Errors
Check stderr output for detailed error messages and stack traces.

## License
Specify your license here.

---
For more details, see the source code and comments in `Program.cs` and the `Services` and `Tools` directories.