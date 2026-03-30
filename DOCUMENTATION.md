# CrmOnPremMcp — Full Documentation

## Overview

**CrmOnPremMcp** is a Model Context Protocol (MCP) server that exposes Microsoft Dynamics CRM (On-Premise) operations as tools callable by any MCP-compatible client (e.g., Claude Desktop, Claude Code).

It communicates over **stdio** using JSON-RPC 2.0, and targets the **CRM Web API (OData v4)**.

---

## Architecture

```
MCP Client (Claude Desktop / Claude Code)
        │  JSON-RPC 2.0 over stdio
        ▼
CrmOnPremMcp.exe  (.NET 8, self-contained)
        │  HTTP + Bearer Token (ADFS) or NTLM (AD)
        ▼
Dynamics CRM On-Premise Web API
```

### Key Files

| File | Purpose |
|---|---|
| `Program.cs` | Host setup, DI registration, MCP server startup |
| `appsettings.json` | CRM connection configuration |
| `Services/CrmService.cs` | HTTP client, authentication, raw Web API calls |
| `Services/ICrmService.cs` | Service interface |
| `Tools/SolutionTools.cs` | Solution management tools |
| `Tools/EntityTools.cs` | Entity & field creation tools |
| `Tools/FormTools.cs` | Form layout management tools |
| `Tools/ViewTools.cs` | View management tools |
| `Tools/RecordTools.cs` | Record CRUD tools |
| `Tools/SecurityTools.cs` | Users & security role tools |
| `Tools/MetadataTools.cs` | Metadata & schema inspection tools |
| `publish/CrmOnPremMcp.exe` | Self-contained published executable |

---

## Configuration (`appsettings.json`)

```json
{
  "Crm": {
    "IsIfd": true,
    "ServiceUrl": "https://<org>.crm.example.com/api/data/v9.1/",
    "BaseAddress": "https://<org>.crm.example.com/XRMServices/2011/Organization.svc",
    "Domain": "yourdomain",
    "Username": "domain\\username",
    "Password": "yourpassword",
    "ClientId": "<app-registration-client-id>",
    "ClientSecret": "<app-registration-client-secret>",
    "AdfsUrl": "https://adfs.example.com/adfs/oauth2/token"
  }
}
```

### Authentication Modes

| `IsIfd` | Mode | Description |
|---|---|---|
| `true` | ADFS OAuth2 (Resource Owner Password) | Uses `ClientId`, `ClientSecret`, `Username`, `Password`, `AdfsUrl` |
| `false` | Windows AD (NTLM) | Uses `Domain`, `Username`, `Password` |

---

## Building & Publishing

```bash
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

Output: `publish/CrmOnPremMcp.exe`

---

## Running the MCP Server

The server is designed to run as a **stdio MCP server**, launched by an MCP client. It reads JSON-RPC messages from stdin and writes responses to stdout. Logs go to stderr.

### Claude Desktop Configuration

Add to your `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "crm-onprem": {
      "command": "C:\\Work\\CrmOnPremMcp\\publish\\CrmOnPremMcp.exe",
      "args": []
    }
  }
}
```

---

## MCP Protocol Handshake

All tool calls require this sequence:

1. Send `initialize`
2. Receive initialize response
3. Send `notifications/initialized`
4. Call tools via `tools/call`

> **Important:** All tool names are registered in **snake_case** by the MCP SDK (e.g., `GetSolutions` → `get_solutions`).

---

## Tools Reference

### Connection & Diagnostics

---

#### `test_connection`
Test the CRM connection by calling WhoAmI.

**Parameters:** none

**Returns:** `Connected! UserId: <guid>, OrganizationId: <guid>`

**Example:**
```json
{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"test_connection","arguments":{}}}
```

---

### Solution Tools

---

#### `get_solutions`
Get all unmanaged (visible) solutions from CRM.

**Parameters:** none

**Returns:** List of solutions with display name, unique name, version, and ID.

---

#### `create_solution`
Create a new unmanaged solution.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `uniqueName` | string | yes | Unique technical name (no spaces) |
| `displayName` | string | yes | Friendly display name |
| `description` | string | no | Description (default: empty) |
| `publisherPrefix` | string | no | Publisher prefix to look up (default: `ntw`) |

**Returns:** `Solution created successfully. ID: <guid> Unique Name: <name>`

**Example:**
```json
{
  "name": "create_solution",
  "arguments": {
    "uniqueName": "MyNewSolution",
    "displayName": "My New Solution",
    "description": "Created via MCP",
    "publisherPrefix": "ntw"
  }
}
```

---

#### `add_entity_to_solution`
Add an existing entity to a solution.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `solutionUniqueName` | string | yes | Solution unique name |
| `entityLogicalName` | string | yes | Entity logical name (e.g., `ntw_entitymcp`) |

---

#### `publish_all_customizations`
Publish all CRM customizations.

**Parameters:** none

---

#### `publish_entity`
Publish customizations for a specific entity.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entityLogicalName` | string | yes | Entity logical name |

---

### Entity & Field Tools

---

#### `create_entity`
Create a new custom entity in CRM.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `schemaName` | string | yes | — | Schema name with publisher prefix (e.g., `ntw_myentity`) |
| `displayName` | string | yes | — | Singular display name |
| `pluralName` | string | yes | — | Plural display name |
| `description` | string | no | `""` | Entity description |
| `primaryFieldDisplayName` | string | no | `"Name"` | Primary name field label |
| `primaryFieldSchemaName` | string | no | `"ntw_name"` | Primary name field schema name |
| `primaryFieldMaxLength` | int | no | `200` | Primary field max length |
| `solutionName` | string | no | `""` | Solution unique name (optional) |
| `ownershipType` | string | no | `"UserOwned"` | `"UserOwned"` (User or Team) or `"OrganizationOwned"` |

**Returns:** `Entity '<schemaName>' created successfully. MetadataId: <guid>`

**Example — User/Team owned:**
```json
{
  "name": "create_entity",
  "arguments": {
    "schemaName": "ntw_myentity",
    "displayName": "My Entity",
    "pluralName": "My Entities",
    "ownershipType": "UserOwned"
  }
}
```

**Example — Organization owned:**
```json
{
  "name": "create_entity",
  "arguments": {
    "schemaName": "ntw_myentity",
    "displayName": "My Entity",
    "pluralName": "My Entities",
    "ownershipType": "OrganizationOwned"
  }
}
```

> **Note:** Entity creation may take 30–90 seconds on the CRM server. A `CustomizationLockException` followed by a duplicate name error on retry means the entity was created successfully on the first attempt.

---

#### `create_text_field`
Create a single-line or multi-line text field on an entity.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `fieldSchemaName` | string | yes | — | Field schema name (e.g., `ntw_notes`) |
| `displayName` | string | yes | — | Display name |
| `maxLength` | int | no | `200` | Max character length |
| `isMultiLine` | bool | no | `false` | True = memo/textarea field |
| `isRequired` | bool | no | `false` | True = ApplicationRequired |

---

#### `create_integer_field`
Create a whole number field.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `fieldSchemaName` | string | yes | — | Field schema name |
| `displayName` | string | yes | — | Display name |
| `minValue` | int | no | `0` | Minimum value |
| `maxValue` | int | no | `2147483647` | Maximum value |
| `isRequired` | bool | no | `false` | Is required |

---

#### `create_date_field`
Create a date or date+time field.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `fieldSchemaName` | string | yes | — | Field schema name |
| `displayName` | string | yes | — | Display name |
| `dateOnly` | bool | no | `true` | True = date only, False = date+time |
| `isRequired` | bool | no | `false` | Is required |

---

#### `create_boolean_field`
Create a Yes/No (boolean) field.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `fieldSchemaName` | string | yes | — | Field schema name |
| `displayName` | string | yes | — | Display name |
| `defaultValue` | bool | no | `false` | Default value |

---

#### `create_option_set_field`
Create a picklist/option set field with custom options.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `fieldSchemaName` | string | yes | — | Field schema name |
| `displayName` | string | yes | — | Display name |
| `options` | string | yes | — | Comma-separated option labels (e.g., `"Low,Medium,High"`) |
| `startValue` | int | no | `100000000` | Starting integer value for options |
| `isRequired` | bool | no | `false` | Is required |

---

#### `create_lookup_field`
Create a lookup field (1:N relationship) from one entity to another.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `sourceEntity` | string | yes | Entity that gets the lookup field |
| `targetEntity` | string | yes | Entity being looked up |
| `lookupFieldSchemaName` | string | yes | Schema name of the lookup field |
| `lookupFieldDisplayName` | string | yes | Display name |
| `relationshipName` | string | yes | Relationship schema name |
| `isRequired` | bool | no | Is required |

---

#### `enable_notes_on_entity`
Enable Notes (annotations/attachments) on an entity.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entityLogicalName` | string | yes | Entity logical name |

---

### Form Tools

---

#### `get_main_form`
Get the main form structure for an entity including all tabs, sections, and fields.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entityLogicalName` | string | yes | Entity logical name |

---

#### `add_tab`
Add a new tab to an entity's main form.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `tabName` | string | yes | — | Internal tab name (e.g., `tab_details`) |
| `tabLabel` | string | yes | — | Display label (e.g., `Details`) |
| `formId` | string | no | `""` | Form GUID (uses first main form if empty) |

> Automatically creates a default section (`<tabName>_section_1`) inside the new tab.

---

#### `add_section`
Add a new section inside an existing tab.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `tabName` | string | yes | — | Tab name to add section to |
| `sectionName` | string | yes | — | Internal section name |
| `sectionLabel` | string | yes | — | Display label |
| `columns` | int | no | `2` | Number of columns (1–4) |
| `formId` | string | no | `""` | Form GUID |

---

#### `add_field_to_section`
Add a single field to a form section.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `tabName` | string | yes | — | Tab name |
| `sectionName` | string | yes | — | Section name |
| `fieldLogicalName` | string | yes | — | Field logical name |
| `readOnly` | bool | no | `false` | Render field as read-only |
| `formId` | string | no | `""` | Form GUID |

---

#### `add_fields_to_section_bulk`
Add multiple fields to a form section in one operation.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `tabName` | string | yes | — | Tab name |
| `sectionName` | string | yes | — | Section name |
| `fieldLogicalNames` | string | yes | — | Comma-separated field logical names |
| `formId` | string | no | `""` | Form GUID |

**Example:**
```json
{
  "name": "add_fields_to_section_bulk",
  "arguments": {
    "entityLogicalName": "ntw_entitymcp",
    "tabName": "tab_general",
    "sectionName": "tab_general_section_1",
    "fieldLogicalNames": "ntw_name,ntw_description,ntw_status"
  }
}
```

---

### View Tools

---

#### `get_views`
Get all system views for an entity.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entityLogicalName` | string | yes | Entity logical name |

**Returns:** List of views with name, ID, and default flag.

---

#### `get_view_details`
Get full details of a view including FetchXML and columns.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `viewId` | string | yes | View GUID |

---

#### `create_view`
Create a new system view with FetchXML and column layout.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `viewName` | string | yes | — | View display name |
| `fetchXml` | string | yes | — | FetchXML query |
| `columns` | string | yes | — | Comma-separated column field names |
| `columnWidths` | string | no | `""` | Comma-separated widths in pixels (default 150 each) |
| `isDefault` | bool | no | `false` | Set as default view |

---

#### `update_view_fetch_xml`
Update the FetchXML of an existing view.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `viewId` | string | yes | View GUID |
| `entityLogicalName` | string | yes | Entity logical name |
| `fetchXml` | string | yes | New FetchXML |

---

### Record Tools

---

#### `get_record`
Get a single record by ID.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entitySetName` | string | yes | — | Plural entity set name (e.g., `contacts`, `ntw_entitymcps`) |
| `recordId` | string | yes | — | Record GUID |
| `select` | string | no | `""` | Comma-separated fields to return |

---

#### `get_records`
Query records with OData filter, select, orderby, and top.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entitySetName` | string | yes | — | Plural entity set name |
| `select` | string | no | `""` | Comma-separated columns |
| `filter` | string | no | `""` | OData `$filter` expression |
| `orderby` | string | no | `""` | OData `$orderby` expression |
| `top` | int | no | `50` | Max records to return |

**Example:**
```json
{
  "name": "get_records",
  "arguments": {
    "entitySetName": "contacts",
    "select": "fullname,emailaddress1",
    "filter": "statecode eq 0",
    "orderby": "fullname asc",
    "top": 10
  }
}
```

---

#### `get_records_by_fetch_xml`
Query records using FetchXML.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entitySetName` | string | yes | Plural entity set name |
| `fetchXml` | string | yes | FetchXML query string |

---

#### `create_record`
Create a new record.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entitySetName` | string | yes | Plural entity set name |
| `fieldsJson` | string | yes | JSON object with field values |

**Example:**
```json
{
  "name": "create_record",
  "arguments": {
    "entitySetName": "ntw_entitymcps",
    "fieldsJson": "{\"ntw_name\": \"Test Record\", \"ntw_description\": \"Created via MCP\"}"
  }
}
```

---

#### `update_record`
Update an existing record.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entitySetName` | string | yes | Plural entity set name |
| `recordId` | string | yes | Record GUID |
| `fieldsJson` | string | yes | JSON object with fields to update |

---

#### `delete_record`
Delete a record.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entitySetName` | string | yes | Plural entity set name |
| `recordId` | string | yes | Record GUID |

---

#### `create_records_bulk`
Create multiple records in one call.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entitySetName` | string | yes | Plural entity set name |
| `recordsJson` | string | yes | JSON array of field objects |

---

### Security Tools

---

#### `get_security_roles`
Get all security roles (optionally filtered by name).

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `nameFilter` | string | no | `""` | Partial name filter |

---

#### `get_users`
Get CRM users (optionally filtered by name).

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `nameFilter` | string | no | `""` | Partial name filter on full name |
| `top` | int | no | `50` | Max records |

**Returns:** Full name, domain name, and system user ID.

---

#### `assign_role_to_user`
Assign a security role to a user.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `userId` | string | yes | System user GUID |
| `roleId` | string | yes | Role GUID |

---

#### `get_user_roles`
Get all roles assigned to a specific user.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `userId` | string | yes | System user GUID |

---

### Metadata Tools

---

#### `get_entity_schema`
Get full entity schema including all fields, types, and requirements.

| Parameter | Type | Required | Default | Description |
|---|---|---|---|---|
| `entityLogicalName` | string | yes | — | Entity logical name |
| `includeSystem` | bool | no | `false` | Include system fields (not just custom) |

**Returns:** Entity info + tabular list of fields with logical name, type, required level, and display name.

---

#### `get_all_custom_entities`
List all custom entities in the CRM organization.

**Parameters:** none

---

#### `get_entity_relationships`
Get custom 1:N and N:1 relationships for an entity.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `entityLogicalName` | string | yes | Entity logical name |

---

#### `get_solution_entities`
Get all entity components in a specific solution.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `solutionUniqueName` | string | yes | Solution unique name |

---

#### `execute_web_api_get`
Execute a raw OData GET request against the Web API.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `relativeUrl` | string | yes | Relative URL (e.g., `accounts?$top=5&$select=name`) |

**Example:**
```json
{
  "name": "execute_web_api_get",
  "arguments": {
    "relativeUrl": "contacts?$top=3&$select=fullname,emailaddress1"
  }
}
```

---

#### `execute_web_api_post`
Execute a raw OData POST request.

| Parameter | Type | Required | Description |
|---|---|---|---|
| `relativeUrl` | string | yes | Relative URL |
| `bodyJson` | string | yes | JSON body |

---

## Complete Tool List (snake_case names)

| Tool Name | Category |
|---|---|
| `test_connection` | Diagnostics |
| `get_solutions` | Solution |
| `create_solution` | Solution |
| `add_entity_to_solution` | Solution |
| `publish_all_customizations` | Solution |
| `publish_entity` | Solution |
| `create_entity` | Entity |
| `create_text_field` | Entity |
| `create_integer_field` | Entity |
| `create_date_field` | Entity |
| `create_boolean_field` | Entity |
| `create_option_set_field` | Entity |
| `create_lookup_field` | Entity |
| `enable_notes_on_entity` | Entity |
| `get_main_form` | Form |
| `add_tab` | Form |
| `add_section` | Form |
| `add_field_to_section` | Form |
| `add_fields_to_section_bulk` | Form |
| `get_views` | View |
| `get_view_details` | View |
| `create_view` | View |
| `update_view_fetch_xml` | View |
| `get_record` | Record |
| `get_records` | Record |
| `get_records_by_fetch_xml` | Record |
| `create_record` | Record |
| `update_record` | Record |
| `delete_record` | Record |
| `create_records_bulk` | Record |
| `get_security_roles` | Security |
| `get_users` | Security |
| `assign_role_to_user` | Security |
| `get_user_roles` | Security |
| `get_entity_schema` | Metadata |
| `get_all_custom_entities` | Metadata |
| `get_entity_relationships` | Metadata |
| `get_solution_entities` | Metadata |
| `execute_web_api_get` | Metadata |
| `execute_web_api_post` | Metadata |

---

## Common Patterns & Tips

### Publisher Prefix
All custom entity and field schema names must use the publisher prefix (default: `ntw_`).
- Entity: `ntw_myentity`
- Field: `ntw_myfieldname`
- Relationship: `ntw_myentity_contact`

### Entity Set Names (Plural)
Record tools require the **plural OData entity set name**, not the logical name:
- `contact` → `contacts`
- `incident` → `incidents`
- `ntw_entitymcp` → `ntw_entitymcps`

### Ownership Types
| Value | Meaning |
|---|---|
| `UserOwned` | Record has Owner field (User or Team) |
| `OrganizationOwned` | No owner field, org-wide record |

### CRM Customization Lock
CRM serializes entity creation. If you receive `CustomizationLockException`, another operation is running. Retry after 30–60 seconds. If you then receive a "schema name not unique" error, the original operation succeeded.

### Timeout Behavior
- Entity creation: 60–120 seconds
- Form/view updates: 10–30 seconds
- Record CRUD: 5–15 seconds

---

## Testing with PowerShell

Use the provided test scripts as templates for direct MCP server testing:

```
test-connection.ps1         — test_connection
test-get-solutions.ps1      — get_solutions
test-create-solution.ps1    — create_solution
test-create-entity.ps1      — create_entity (UserOwned)
test-create-entity-org.ps1  — create_entity (OrganizationOwned)
test-list-tools.ps1         — tools/list (list all registered tools)
```

All scripts follow the same pattern:
1. Start `CrmOnPremMcp.exe` as a subprocess
2. Send `initialize` → read response
3. Send `notifications/initialized`
4. Send `tools/call` with the tool name and arguments
5. Read and display the result
