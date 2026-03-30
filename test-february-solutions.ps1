$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "C:\Work\MCP Copilot\CrmOnPremMcp\publish\CrmOnPremMcp.exe"
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.CreateNoWindow = $true

$process = [System.Diagnostics.Process]::Start($psi)

$process.BeginErrorReadLine()
$process.add_ErrorDataReceived({
    param($sender, $e)
    if ($e.Data) { Write-Host "[STDERR] $($e.Data)" }
})

# Initialize
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}')
$process.StandardInput.Flush()
$null = $process.StandardOutput.ReadLine()
Write-Host "[INIT] OK"

$process.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}')
$process.StandardInput.Flush()
Start-Sleep -Seconds 1

# Get solutions created in February 2026
Write-Host "Checking solutions created in February 2026..."
$request = @{
    jsonrpc = "2.0"
    id = 2
    method = "tools/call"
    params = @{
        name = "GetSolutionsByDateRange"
        arguments = @{
            startDate = "2026-02-01"
            endDate = "2026-02-28"
        }
    }
} | ConvertTo-Json -Depth 10

$process.StandardInput.WriteLine($request)
$process.StandardInput.Flush()

$task = $process.StandardOutput.ReadLineAsync()
$completed = $task.Wait(60000)
if ($completed) {
    $result = $task.Result
    if ($result) {
        Write-Host "[RAW] $result"
        $raw = $result | ConvertFrom-Json
        if ($raw.result -and $raw.result.content -and $raw.result.content[0]) {
            $text = $raw.result.content[0].text
            Write-Host "`n[RESULT]`n$text"
        } else {
            Write-Host "[ERROR] Unexpected response structure"
        }
    } else {
        Write-Host "[ERROR] No response received"
    }
} else {
    Write-Host "[RESULT] TIMEOUT after 60s"
}

$process.StandardInput.Close()
if (!$process.HasExited) { $process.Kill() }
Write-Host "Done."
