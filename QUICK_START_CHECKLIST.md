# ?? NTW_ Field Removal - Quick Start Checklist

## ? Pre-Flight Checklist

- [ ] **Backup your CRM**
  - Export solution with all ntw_ entities
  - Document current form configurations
  
- [ ] **Verify Connection**
  ```bash
  dotnet run --project QuickTest
  # Verify connection succeeds
  ```

- [ ] **Review What Will Be Removed**
  ```bash
  dotnet run --project QuickTest
  # Select Option 1 (View form structure)
  # Enter: ntw_prison (or any ntw_ entity)
  # Review the fields marked as [CUSTOM]
  ```

## ?? Execution Steps

### Step 1: Test with One Entity First

```bash
dotnet run --project QuickTest
```

Select: **4** (Remove all fields with prefix)
- Enter entity: `ntw_prison` (or your test entity)
- Enter prefix: `ntw_`
- Review the list
- Type: `yes`
- ? Verify in CRM that it worked

### Step 2: Run Bulk Removal (When Ready)

```bash
dotnet run --project QuickTest
```

Select: **5** (Remove ntw_ fields from ALL custom entities)
- Review the list of entities
- Type: `yes` to confirm
- Wait for processing
- ? Review the summary

## ?? Expected Results

You should see:
```
???????????????????????????????????????????????????????
   SUMMARY
???????????????????????????????????????????????????????
Entities processed:     X/X
Forms modified:         XX
Total fields removed:   XXX
???????????????????????????????????????????????????????

? Operation completed successfully!
```

## ?? Post-Execution Verification

- [ ] **Check CRM Forms**
  - Open a few ntw_ entity forms
  - Verify ntw_ fields are removed
  - Verify standard fields are still present
  - Test form load time and functionality

- [ ] **Test Business Logic**
  - Test any workflows using these entities
  - Check business rules still work
  - Verify JavaScript doesn't have errors

- [ ] **Check for Errors**
  - Review browser console for JavaScript errors
  - Test data entry/updates
  - Verify relationships and lookups work

## ?? Commands Cheat Sheet

```bash
# Connect to CRM and view menu
dotnet run --project QuickTest

# Run standalone bulk removal script
dotnet run --project Scripts/RemoveNtwFields.csproj

# Build project (if needed)
dotnet build

# Clean and rebuild (if issues)
dotnet clean
dotnet build
```

## ?? If Something Goes Wrong

1. **Forms won't open**
   - Check browser console for errors
   - Republish entity manually
   - Import backup solution

2. **Publish failed**
   - Try manual publish from CRM
   - Check for validation errors
   - Ensure no other pending customizations

3. **Connection errors**
   - Verify appsettings.json
   - Check network/VPN
   - Confirm credentials

## ?? Quick Help

**Stuck?** Check these files:
- `REMOVE_NTW_FIELDS_GUIDE.md` - Full guide
- `NTW_REMOVAL_COMPLETE.md` - Implementation details
- `README.md` - General project info

## ? Final Checklist

After successful removal:

- [ ] All ntw_ fields removed from forms
- [ ] Forms load correctly in CRM
- [ ] No JavaScript errors
- [ ] Business logic still works
- [ ] Changes documented
- [ ] Backup created
- [ ] Team notified of changes

---

## ?? Ready? Run This Now:

```bash
cd "C:\Work\MCP Copilot\CrmOnPremMcp"
dotnet run --project QuickTest
```

**Then select option 5 when you're ready for bulk removal!**

Good luck! ??
