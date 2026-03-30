$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "C:\Work\CrmOnPremMcp\publish\CrmOnPremMcp.exe"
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
$line = $process.StandardOutput.ReadLine()
Write-Host "[INIT] OK"

# Initialized notification
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}')
$process.StandardInput.Flush()
Start-Sleep -Seconds 1

# List tools
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}')
$process.StandardInput.Flush()
$line2 = $process.StandardOutput.ReadLine()
Write-Host "[TOOLS] $line2"

# TestConnection - give it 60 seconds
Write-Host "Calling TestConnection (may take up to 60s for CRM auth)..."
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"TestConnection","arguments":{}}}')
$process.StandardInput.Flush()

$task = $process.StandardOutput.ReadLineAsync()
$completed = $task.Wait(60000)
if ($completed) {
    Write-Host "[TEST] $($task.Result)"
} else {
    Write-Host "[TEST] TIMEOUT after 60 seconds - CRM may be unreachable"
}

$process.StandardInput.Close()
if (!$process.HasExited) { $process.Kill() }
Write-Host "Done."
