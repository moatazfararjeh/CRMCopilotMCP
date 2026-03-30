$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "C:\Work\MCP Copilot\CrmOnPremMcp\publish\CrmOnPremMcp.exe"
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.CreateNoWindow = $true

$process = [System.Diagnostics.Process]::Start($psi)

# Capture stderr
$errorData = New-Object System.Collections.ArrayList
$process.add_ErrorDataReceived({
    param($sender, $e)
    if ($e.Data) {
        [void]$errorData.Add($e.Data)
        Write-Host "[STDERR] $($e.Data)"
    }
})
$process.BeginErrorReadLine()

try {
    Write-Host "Sending initialize..."
    # Initialize
    $process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}')
    $process.StandardInput.Flush()
    $response1 = $process.StandardOutput.ReadLine()
    Write-Host "[Init Response] $response1"

    # Send initialized
    $process.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}')
    $process.StandardInput.Flush()
    Write-Host "Sent initialized notification, waiting..."
    Start-Sleep -Seconds 2
    
    # Call test_connection
    Write-Host "Calling test_connection..."
    $process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"test_connection","arguments":{}}}')
    $process.StandardInput.Flush()
    
    $response2 = $process.StandardOutput.ReadLine()
    Write-Host "[Test Connection Response] $response2"
    
    if ($response2) {
        $result = $response2 | ConvertFrom-Json
        if ($result.result.content[0].text) {
            Write-Host "`n[RESULT]"
            Write-Host $result.result.content[0].text
        }
    }
} catch {
    Write-Host "[EXCEPTION] $($_.Exception.Message)"
    Write-Host "[STACK] $($_.ScriptStackTrace)"
} finally {
    $process.StandardInput.Close()
    Start-Sleep -Milliseconds 500
    if (!$process.HasExited) { $process.Kill() }
    Write-Host "`nDone."
}
