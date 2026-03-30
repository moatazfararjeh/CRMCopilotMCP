# Remove NTW_ Prefixed Fields - Quick Guide

## Overview
This guide shows you how to remove all fields starting with `ntw_` from your CRM forms.

## ? Quick Start - Remove NTW_ Fields from All Entities

### Method 1: Using QuickTest (Interactive - Recommended)

```bash
# Run the QuickTest tool
dotnet run --project QuickTest

# When prompted, select option 5
# This will automatically:
# 1. Find all entities starting with 'ntw_'
# 2. Scan their main forms
# 3. Remove all fields starting with 'ntw_'
# 4. Publish changes
```

**Example Output:**
```
???????????????????????????????????????????
   Form Operations
???????????????????????????????????????????

Would you like to test form operations?
1. View main form structure
2. Remove all custom fields from a form
3. Remove specific fields from a form
4. Remove all fields with prefix (e.g., ntw_)
5. Remove ntw_ fields from ALL custom entities    ? SELECT THIS
0. Skip form operations

Enter your choice (0-5): 5

???????????????????????????????????????????????????????
   Remove NTW_ Fields from ALL Custom Entities
???????????????????????????????????????????????????????

Found 8 entity/entities with 'ntw_' prefix:

  - Prison (ntw_prison)
  - Inmate (ntw_inmate)
  - Officer (ntw_officer)
  ...

Do you want to proceed? (yes/no): yes

Processing: Prison (ntw_prison)
???????????????????????????????????????????????????????
  Form: Information
    Found 12 ntw_ field(s)
    ? Removed 12 field(s)
  ? Published!

...

???????????????????????????????????????????????????????
   SUMMARY
???????????????????????????????????????????????????????
Entities processed:     8/8
Forms modified:         12
Total fields removed:   156
???????????????????????????????????????????????????????

? Operation completed successfully!
```

### Method 2: Using Dedicated Script

```bash
# Run the specialized removal script
dotnet run --project Scripts/RemoveNtwFields.csproj

# This script:
# - Automatically finds all ntw_ entities
# - Removes all ntw_ fields from their forms
# - Provides detailed progress and summary
```

## ?? Remove NTW_ Fields from a Single Entity

### Using QuickTest:

```bash
dotnet run --project QuickTest

# Select option 4: "Remove all fields with prefix"
# Enter entity name: ntw_prison
# Enter prefix: ntw_
# Confirm: yes
```

## ?? Step-by-Step Process

### What Happens:

1. **Discovery Phase**
   - Connects to CRM
   - Retrieves all custom entities starting with `ntw_`
   - Lists entities for confirmation

2. **Analysis Phase**
   - For each entity, retrieves main form(s)
   - Scans form XML for controls starting with `ntw_`
   - Lists all fields that will be removed

3. **Removal Phase**
   - Removes rows containing `ntw_` fields
   - Updates form XML via Web API
   - Publishes entity to apply changes

4. **Summary**
   - Shows total entities processed
   - Shows total forms modified
   - Shows total fields removed

## ?? Available Options

### Option 1: View Form Structure
Preview fields before removal:
```bash
# Choice: 1
# Enter entity: ntw_prison
# Shows all tabs, sections, and fields
```

### Option 2: Remove All Custom Fields
Remove ALL custom fields (any with `_`):
```bash
# Choice: 2
# Enter entity: ntw_prison
# Removes all custom fields, keeps standard ones
```

### Option 3: Remove Specific Fields
Remove only named fields:
```bash
# Choice: 3
# Enter entity: ntw_prison
# Enter fields: ntw_field1,ntw_field2,ntw_oldfield
```

### Option 4: Remove Fields by Prefix
Remove all fields with a specific prefix:
```bash
# Choice: 4
# Enter entity: ntw_prison
# Enter prefix: ntw_
# Removes all fields starting with ntw_
```

### Option 5: Remove NTW_ from All Entities ?
Bulk remove from all ntw_ entities:
```bash
# Choice: 5
# Automatically processes all ntw_ entities
# Removes all ntw_ fields from all their forms
```

## ??? Safety Features

? **Confirmation Prompts**
- Always asks for confirmation before removing fields
- Shows preview of what will be removed
- Lists all entities and fields affected

? **Detailed Logging**
- Shows progress for each entity
- Reports success/failure for each operation
- Provides final summary

? **Error Handling**
- Continues processing even if one entity fails
- Shows detailed error messages
- Doesn't stop entire operation on single failure

## ?? Example Output

```
Processing: Prison (ntw_prison)
???????????????????????????????????????????????????????
  Form: Information
    Found 12 ntw_ field(s)
      - ntw_name
      - ntw_location
      - ntw_capacity
      - ntw_warden
      - ntw_securitylevel
      - ntw_established
      - ntw_region
      - ntw_type
      - ntw_status
      - ntw_notes
      - ntw_budget
      - ntw_inmates
    Updating form...
    ? Removed 12 field(s) from 'Information'
  Publishing entity 'ntw_prison'...
  ? Published successfully!
```

## ?? Important Notes

?? **Before You Start:**
1. **Backup First** - This operation modifies forms directly
2. **Test Environment** - Always test in a development environment first
3. **Check Dependencies** - Ensure removed fields aren't used in:
   - Business rules
   - Workflows
   - Plugins
   - JavaScript
   - Views

?? **What Gets Removed:**
- ? All fields starting with `ntw_` (case-insensitive)
- ? From main forms only (formType = 2)
- ? The entire row containing the field

?? **What Stays:**
- ? Standard system fields
- ? Fields on other form types (quick create, quick view, etc.)
- ? Field definitions in database (only removed from forms)

## ?? Rollback

If you need to undo changes:

1. **Restore from Backup** (if you created one)
2. **Manually Add Fields Back** using FormTools:
   ```bash
   # Use AddFieldToSection or AddFieldsToSectionBulk
   ```
3. **Import Previous Solution** (if changes were in a solution)

## ?? Post-Removal Checklist

After removing fields:

- [ ] Test forms in CRM to ensure they load correctly
- [ ] Check for JavaScript errors in browser console
- [ ] Test business rules and workflows
- [ ] Verify data entry/edit functionality
- [ ] Check related views and dashboards
- [ ] Test mobile app forms (if applicable)
- [ ] Document removed fields for reference

## ?? Troubleshooting

### "No main forms found"
- Entity might not have a main form
- Check form type (script only processes type = 2)

### "Error updating form"
- Check user permissions
- Ensure form isn't locked by another user
- Verify entity isn't part of a managed solution

### "Publish failed"
- Check for other pending customizations
- Ensure no validation errors exist
- Try publishing manually from CRM

### Connection Issues
- Verify `appsettings.json` is correct
- Check network connectivity
- Confirm credentials are valid

## ?? Pro Tips

1. **Preview First**: Always use Option 1 to view form structure before removing
2. **Single Entity Test**: Test with one entity before running bulk operation
3. **Document Changes**: Keep a log of removed fields for reference
4. **Solution Export**: Export solution before major changes
5. **Staged Approach**: Process entities in batches rather than all at once

## ?? Advanced Usage

### Customize Field Prefix

To remove fields with a different prefix (e.g., `old_`):
- Use Option 4: "Remove all fields with prefix"
- Enter your custom prefix

### Process Specific Entities Only

Modify `RemoveNtwFields.cs` to filter entities:
```csharp
var ntwEntities = customEntities
    .Where(e => 
    {
        var name = e["LogicalName"]?.ToString() ?? "";
        return name == "ntw_prison" || name == "ntw_inmate";
    })
    .ToList();
```

### Skip Specific Forms

Add form name filtering:
```csharp
if (formName.Contains("Mobile") || formName.Contains("Quick"))
{
    Console.WriteLine("    ? Skipping form type...");
    continue;
}
```

## ?? Need Help?

If you encounter issues:
1. Check the error message in console
2. Verify CRM permissions
3. Review the troubleshooting section above
4. Check appsettings.json configuration
5. Test connection using Option 0 first

---

**Ready to clean up your forms? Run the tool now!**

```bash
dotnet run --project QuickTest
# Select option 5 for bulk removal
# Or option 4 for single entity with prefix
```
