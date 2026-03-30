# =============================================================================
# Phase 7 — Form Design
# Drives: get_main_form, add_tab, add_section, add_fields_to_section_bulk
# Entities: ntw_region, ntw_prison, contact,
#           ntw_emergencyexitrequest, ntw_transferrequest, incident
# =============================================================================

param(
    [string]$McpServerExe = "",   # path to CrmOnPremMcp.exe; leave empty to auto-detect
    [switch]$DryRun               # print steps without calling the server
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ?? Locate the compiled MCP server ???????????????????????????????????????????
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not $McpServerExe) {
    $candidates = @(
        (Join-Path $scriptDir "bin\Release\net8.0\CrmOnPremMcp.exe"),
        (Join-Path $scriptDir "bin\Debug\net8.0\CrmOnPremMcp.exe"),
        (Join-Path $scriptDir "CrmOnPremMcp\bin\Release\net8.0\CrmOnPremMcp.exe"),
        (Join-Path $scriptDir "CrmOnPremMcp\bin\Debug\net8.0\CrmOnPremMcp.exe")
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) { $McpServerExe = $c; break }
    }
}

# ?? Helpers ???????????????????????????????????????????????????????????????????

$global:RequestId = 1

function Write-Step([string]$msg) {
    Write-Host "  ? $msg" -ForegroundColor Cyan
}

function Write-Ok([string]$msg) {
    Write-Host "    ? $msg" -ForegroundColor Green
}

function Write-Err([string]$msg) {
    Write-Host "    ? $msg" -ForegroundColor Red
}

function Write-Banner([string]$title) {
    Write-Host ""
    Write-Host ("?" * 70) -ForegroundColor DarkGray
    Write-Host "  $title" -ForegroundColor Yellow
    Write-Host ("?" * 70) -ForegroundColor DarkGray
}

# Send a single MCP JSON-RPC tool call via stdin/stdout of the server process.
# Returns the parsed result string, or throws on error.
function Invoke-McpTool {
    param(
        [System.Diagnostics.Process]$proc,
        [string]$toolName,
        [hashtable]$toolArgs = @{}
    )

    $id = $global:RequestId++

    $request = [ordered]@{
        jsonrpc = "2.0"
        id      = $id
        method  = "tools/call"
        params  = [ordered]@{
            name      = $toolName
            arguments = $toolArgs
        }
    }

    $json = ($request | ConvertTo-Json -Depth 10 -Compress)

    if ($DryRun) {
        Write-Host "    [DRY-RUN] $json" -ForegroundColor DarkGray
        return "[dry-run]"
    }

    $proc.StandardInput.WriteLine($json)
    $proc.StandardInput.Flush()

    # Read lines until we get our response id back
    $deadline = (Get-Date).AddSeconds(60)
    while ((Get-Date) -lt $deadline) {
        $line = $proc.StandardOutput.ReadLine()
        if ($null -eq $line) { Start-Sleep -Milliseconds 50; continue }

        try {
            $resp = $line | ConvertFrom-Json
        } catch { continue }

        if ($resp.id -ne $id) { continue }

        if ($resp.error) {
            throw "MCP error ($($resp.error.code)): $($resp.error.message)"
        }

        # result.content is an array of {type,text} objects
        $text = ($resp.result.content | Where-Object { $_.type -eq "text" } | Select-Object -First 1).text
        return $text
    }
    throw "Timeout waiting for response to request $id ($toolName)"
}

# ?? Start MCP server process ??????????????????????????????????????????????????

$proc = $null

if (-not $DryRun) {
    if (-not $McpServerExe -or -not (Test-Path $McpServerExe)) {
        Write-Host "?  MCP server executable not found. Building first …" -ForegroundColor Yellow
        Push-Location $scriptDir
        dotnet build --configuration Release --verbosity quiet
        Pop-Location
        foreach ($c in $candidates) {
            if (Test-Path $c) { $McpServerExe = $c; break }
        }
        if (-not $McpServerExe) {
            Write-Error "Could not locate CrmOnPremMcp.exe after build."
        }
    }

    Write-Host "?? Starting MCP server: $McpServerExe" -ForegroundColor DarkGray

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName               = $McpServerExe
    $psi.WorkingDirectory       = Split-Path $McpServerExe
    $psi.UseShellExecute        = $false
    $psi.RedirectStandardInput  = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError  = $false   # let stderr go to console

    $proc = [System.Diagnostics.Process]::Start($psi)

    # Send MCP initialize handshake
    $initReq = '{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"Phase7Script","version":"1.0"}}}'
    $proc.StandardInput.WriteLine($initReq)
    $proc.StandardInput.Flush()

    # Drain until we get id=0 back
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline) {
        $line = $proc.StandardOutput.ReadLine()
        if ($null -eq $line) { Start-Sleep -Milliseconds 50; continue }
        try { $r = $line | ConvertFrom-Json; if ($r.id -eq 0) { break } } catch {}
    }

    # Send initialized notification
    $proc.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}')
    $proc.StandardInput.Flush()
}

# ?? Utility wrappers ??????????????????????????????????????????????????????????

function Get-MainForm([string]$entity) {
    Write-Step "get_main_form  ?  $entity"
    $result = Invoke-McpTool $proc "GetMainForm" @{ entityLogicalName = $entity }
    Write-Ok  "form info retrieved"
    return $result
}

function Add-Tab([string]$entity, [string]$tabName, [string]$tabLabel, [string]$formId = "") {
    Write-Step "add_tab  ?  $entity / $tabName ('$tabLabel')"
    $a = @{ entityLogicalName = $entity; tabName = $tabName; tabLabel = $tabLabel }
    if ($formId) { $a["formId"] = $formId }
    $result = Invoke-McpTool $proc "AddTab" $a
    Write-Ok  $result
}

function Add-Section([string]$entity, [string]$tabName, [string]$sectionName,
                     [string]$sectionLabel, [int]$columns = 2, [string]$formId = "") {
    Write-Step "add_section  ?  $entity / $tabName / $sectionName ('$sectionLabel', ${columns}col)"
    $a = @{
        entityLogicalName = $entity
        tabName           = $tabName
        sectionName       = $sectionName
        sectionLabel      = $sectionLabel
        columns           = $columns
    }
    if ($formId) { $a["formId"] = $formId }
    $result = Invoke-McpTool $proc "AddSection" $a
    Write-Ok  $result
}

function Add-Fields([string]$entity, [string]$tabName, [string]$sectionName,
                    [string[]]$fields, [string]$formId = "") {
    $joined = $fields -join ","
    Write-Step "add_fields_bulk  ?  $sectionName  [$joined]"
    $a = @{
        entityLogicalName = $entity
        tabName           = $tabName
        sectionName       = $sectionName
        fieldLogicalNames = $joined
    }
    if ($formId) { $a["formId"] = $formId }
    $result = Invoke-McpTool $proc "AddFieldsToSectionBulk" $a
    Write-Ok  $result
}

# ?? Phase 7 steps ?????????????????????????????????????????????????????????????

try {

    # ?????????????????????????????????????????????????????????????????????????
    # 7.1  ntw_region
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.1 — Region Form  (ntw_region)"

    Get-MainForm "ntw_region"

    Add-Tab     "ntw_region" "tab_general" "??????? ???????"

    Add-Section "ntw_region" "tab_general" "section_info"   "??????? ???????" 2
    Add-Fields  "ntw_region" "tab_general" "section_info"   @("ntw_name","ntw_code","ntw_order")

    # section_prisons: sub-grid — create section only (no fields added via API)
    Add-Section "ntw_region" "tab_general" "section_prisons" "??????" 1
    Write-Host "    ?  section_prisons — sub-grid must be added manually" -ForegroundColor DarkYellow

    # ?????????????????????????????????????????????????????????????????????????
    # 7.2  ntw_prison
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.2 — Prison Form  (ntw_prison)"

    Get-MainForm "ntw_prison"

    Add-Tab     "ntw_prison" "tab_general" "??????? ?????"

    Add-Section "ntw_prison" "tab_general" "section_info"    "??????? ?????" 2
    Add-Fields  "ntw_prison" "tab_general" "section_info"    @("ntw_name","ntw_code","ntw_order","ntw_regionid")

    Add-Section "ntw_prison" "tab_general" "section_inmates" "???????" 1
    Write-Host "    ?  section_inmates — sub-grid must be added manually" -ForegroundColor DarkYellow

    # ?????????????????????????????????????????????????????????????????????????
    # 7.3  contact  (customize existing main form)
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.3 — Contact Form  (contact)"

    Get-MainForm "contact"

    # tab_general already exists — add two new sections to it
    Add-Section "contact" "tab_general" "section_identity" "?????? ??????" 2
    Add-Fields  "contact" "tab_general" "section_identity" @("firstname","lastname","ntw_nationalid","ntw_tinnumber","gendercode","ntw_nationality")

    Add-Section "contact" "tab_general" "section_prison"   "?????? ?????" 2
    Add-Fields  "contact" "tab_general" "section_prison"   @("ntw_prisonid","ntw_prisonerstatus")

    # New tab: Inmate Info
    Add-Tab     "contact" "tab_inmateinfo" "Inmate Info"

    Add-Section "contact" "tab_inmateinfo" "section_case"     "?????? ??????" 2
    Add-Fields  "contact" "tab_inmateinfo" "section_case"     @("ntw_primarycasecategory","ntw_secondarycasecategory")

    Add-Section "contact" "tab_inmateinfo" "section_sentence" "?????? ?????" 2
    Add-Fields  "contact" "tab_inmateinfo" "section_sentence" @("ntw_arrestdate","ntw_sentenceduration","ntw_expectedreleasedate")

    # New tab: Requests (sub-grid sections only)
    Add-Tab     "contact" "tab_requests" "???????"

    Add-Section "contact" "tab_requests" "section_exitreq"     "????? ??????" 1
    Write-Host "    ?  section_exitreq — sub-grid must be added manually" -ForegroundColor DarkYellow

    Add-Section "contact" "tab_requests" "section_transferreq" "????? ?????" 1
    Write-Host "    ?  section_transferreq — sub-grid must be added manually" -ForegroundColor DarkYellow

    Add-Section "contact" "tab_requests" "section_complaints"  "???????" 1
    Write-Host "    ?  section_complaints — sub-grid must be added manually" -ForegroundColor DarkYellow

    # ?????????????????????????????????????????????????????????????????????????
    # 7.4  ntw_emergencyexitrequest
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.4 — Emergency Exit Request Form  (ntw_emergencyexitrequest)"

    Get-MainForm "ntw_emergencyexitrequest"

    Add-Tab     "ntw_emergencyexitrequest" "tab_general"  "General"

    Add-Section "ntw_emergencyexitrequest" "tab_general" "section_status"   "???? ?????" 2
    Add-Fields  "ntw_emergencyexitrequest" "tab_general" "section_status"   @("ntw_name","ntw_statusid","ntw_actionid","ntw_submissiondate")

    Add-Section "ntw_emergencyexitrequest" "tab_general" "section_inmate"   "?????? ??????" 2
    Add-Fields  "ntw_emergencyexitrequest" "tab_general" "section_inmate"   @("ntw_inmateid","ntw_exitreasonid")

    Add-Section "ntw_emergencyexitrequest" "tab_general" "section_family"   "?????? ??? ??????" 2
    Add-Fields  "ntw_emergencyexitrequest" "tab_general" "section_family"   @("ntw_familynationalid","ntw_familyname","ntw_relationship")

    Add-Section "ntw_emergencyexitrequest" "tab_general" "section_decision" "??????" 2
    Add-Fields  "ntw_emergencyexitrequest" "tab_general" "section_decision" @("ntw_rejectreasonid","ntw_rejectother","ntw_guaranteecompleted")

    Add-Section "ntw_emergencyexitrequest" "tab_general" "section_notes"    "???????" 1
    Add-Fields  "ntw_emergencyexitrequest" "tab_general" "section_notes"    @("ntw_notes")

    Add-Tab     "ntw_emergencyexitrequest" "tab_workflow" "Workflow"

    Add-Section "ntw_emergencyexitrequest" "tab_workflow" "section_task"    "?????? ???????" 1
    Add-Fields  "ntw_emergencyexitrequest" "tab_workflow" "section_task"    @("ntw_taskid")

    # ?????????????????????????????????????????????????????????????????????????
    # 7.5  ntw_transferrequest
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.5 — Transfer Request Form  (ntw_transferrequest)"

    Get-MainForm "ntw_transferrequest"

    Add-Tab     "ntw_transferrequest" "tab_general"  "General"

    Add-Section "ntw_transferrequest" "tab_general" "section_status"   "???? ?????" 2
    Add-Fields  "ntw_transferrequest" "tab_general" "section_status"   @("ntw_name","ntw_statusid","ntw_actionid","ntw_submissiondate")

    Add-Section "ntw_transferrequest" "tab_general" "section_inmate"   "?????? ??????" 2
    Add-Fields  "ntw_transferrequest" "tab_general" "section_inmate"   @("ntw_inmateid","ntw_requestsourceid","ntw_transfertypeid")

    Add-Section "ntw_transferrequest" "tab_general" "section_transfer" "?????? ?????" 2
    Add-Fields  "ntw_transferrequest" "tab_general" "section_transfer" @("ntw_targetprisonid","ntw_transferreason")

    Add-Section "ntw_transferrequest" "tab_general" "section_family"   "?????? ??? ??????" 2
    Add-Fields  "ntw_transferrequest" "tab_general" "section_family"   @("ntw_familynationalid","ntw_familyname","ntw_relationship")

    Add-Section "ntw_transferrequest" "tab_general" "section_decision" "??????" 2
    Add-Fields  "ntw_transferrequest" "tab_general" "section_decision" @("ntw_rejectreasonid","ntw_rejectother")

    Add-Section "ntw_transferrequest" "tab_general" "section_notes"    "???????" 1
    Add-Fields  "ntw_transferrequest" "tab_general" "section_notes"    @("ntw_notes")

    Add-Tab     "ntw_transferrequest" "tab_workflow" "Workflow"

    Add-Section "ntw_transferrequest" "tab_workflow" "section_task"    "?????? ???????" 1
    Add-Fields  "ntw_transferrequest" "tab_workflow" "section_task"    @("ntw_taskid")

    # ?????????????????????????????????????????????????????????????????????????
    # 7.6  incident  (complaints — customize existing)
    # ?????????????????????????????????????????????????????????????????????????
    Write-Banner "7.6 — Incident Form  (incident)"

    Get-MainForm "incident"

    # tab_general already exists
    Add-Section "incident" "tab_general" "section_status"      "???? ??????" 2
    Add-Fields  "incident" "tab_general" "section_status"      @("ntw_statusid","ntw_actionid","ntw_submissiondate")

    Add-Section "incident" "tab_general" "section_inmate"      "?????? ??????" 2
    Add-Fields  "incident" "tab_general" "section_inmate"      @("customerid","ntw_complaintsourceid")

    Add-Section "incident" "tab_general" "section_complaint"   "?????? ??????" 2
    Add-Fields  "incident" "tab_general" "section_complaint"   @("ntw_complainttypeid","ntw_complaintclassificationid")

    Add-Section "incident" "tab_general" "section_incident"    "?????? ???????" 2
    Add-Fields  "incident" "tab_general" "section_incident"    @("ntw_incidentdate","ntw_incidentlocation")

    Add-Section "incident" "tab_general" "section_complainant" "?????? ???? ??????" 2
    Add-Fields  "incident" "tab_general" "section_complainant" @("ntw_complainantnationalid","ntw_complainantname","ntw_complainantphone","ntw_complainantrelation")

    Add-Tab     "incident" "tab_resolution" "Resolution"

    Add-Section "incident" "tab_resolution" "section_assign" "???????" 2
    Add-Fields  "incident" "tab_resolution" "section_assign" @("ntw_assignedofficer")

    Add-Section "incident" "tab_resolution" "section_action" "??????? ??????" 2
    Add-Fields  "incident" "tab_resolution" "section_action" @("ntw_actiondetails","ntw_actiontakendate","ntw_closingdate")

    Add-Tab     "incident" "tab_workflow" "Workflow"

    Add-Section "incident" "tab_workflow" "section_task" "?????? ???????" 1
    Add-Fields  "incident" "tab_workflow" "section_task" @("ntw_taskid")

    # ?????????????????????????????????????????????????????????????????????????
    Write-Host ""
    Write-Host ("?" * 70) -ForegroundColor DarkGray
    Write-Host "  ?  Phase 7 — Form Design completed successfully." -ForegroundColor Green
    Write-Host ("?" * 70) -ForegroundColor DarkGray
    Write-Host ""
    Write-Host "  Manual follow-up steps required:" -ForegroundColor Yellow
    Write-Host "    • ntw_region   ? add Prisons sub-grid to section_prisons" -ForegroundColor White
    Write-Host "    • ntw_prison   ? add Inmates sub-grid to section_inmates" -ForegroundColor White
    Write-Host "    • contact      ? add sub-grids to section_exitreq, section_transferreq, section_complaints" -ForegroundColor White
    Write-Host ""

}
finally {
    if ($proc -and -not $proc.HasExited) {
        $proc.StandardInput.Close()
        $proc.WaitForExit(5000) | Out-Null
        if (-not $proc.HasExited) { $proc.Kill() }
    }
}
