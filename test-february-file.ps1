# Simple test using file-based I/O
$inputFile = Join-Path $PSScriptRoot "test-feb-input.txt"
$outputFile = Join-Path $PSScriptRoot "test-feb-output.txt"
$errorFile = Join-Path $PSScriptRoot "test-feb-error.txt"

# Create the input JSON commands
$init = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}'
$initialized = '{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}'
$query = @{
    jsonrpc = "2.0"
    id = 2
    method = "tools/call"
    params = @{
        name = "get_records"
        arguments = @{
            entitySetName = "solutions"
            select = "uniquename,friendlyname,version,solutionid,createdon"
            filter = "ismanaged eq false and isvisible eq true and createdon ge 2026-02-01T00:00:00Z and createdon le 2026-02-28T23:59:59Z"
            orderby = "createdon desc"
            top = 100
        }
    }
} | ConvertTo-Json -Depth 10 -Compress

@($init, $initialized, $query) -join "`n" | Out-File -FilePath $inputFile -Encoding UTF8

Write-Host "Starting CRM MCP Server..."
$exePath = Join-Path $PSScriptRoot "publish\CrmOnPremMcp.exe"
$process = Start-Process -FilePath $exePath `
    -NoNewWindow -PassThru `
    -RedirectStandardInput $inputFile `
    -RedirectStandardOutput $outputFile `
    -RedirectStandardError $errorFile

Write-Host "Waiting for response..."
Start-Sleep -Seconds 10

if (!$process.HasExited) {
    $process.Kill()
}

Write-Host "`n=== STDOUT ==="
if (Test-Path $outputFile) {
    $output = Get-Content $outputFile -Raw
    Write-Host $output
    
    # Parse and pretty-print the result
    $lines = $output -split "`n"
    foreach ($line in $lines) {
        if ($line.Trim() -ne "") {
            try {
                $json = $line | ConvertFrom-Json
                if ($json.result.content[0].text) {
                    Write-Host "`n=== FORMATTED RESULT ==="
                    Write-Host $json.result.content[0].text
                }
            } catch {
                # Not JSON or not the result we're looking for
            }
        }
    }
} else {
    Write-Host "(No output)"
}

Write-Host "`n=== STDERR ==="
if (Test-Path $errorFile) {
    Get-Content $errorFile
} else {
    Write-Host "(No errors)"
}

Write-Host "`nDone."
