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

# List tools
Write-Host "Listing tools..."
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}')
$process.StandardInput.Flush()

$task = $process.StandardOutput.ReadLineAsync()
$completed = $task.Wait(15000)
if ($completed) {
    $resultText = $task.Result
    if ($resultText) {
        $result = $resultText | ConvertFrom-Json
        if ($result.result -and $result.result.tools) {
            $result.result.tools | ForEach-Object { Write-Host "  Tool:" $_.name }
        } else {
            Write-Host "[ERROR] Unexpected response structure"
            Write-Host "[RAW] $resultText"
        }
    } else {
        Write-Host "[ERROR] No response received"
    }
} else {
    Write-Host "[RESULT] TIMEOUT"
}

$process.StandardInput.Close()
if (!$process.HasExited) { $process.Kill() }
Write-Host "Done."
