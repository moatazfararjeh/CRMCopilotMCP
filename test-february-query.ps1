$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "C:\Work\MCP Copilot\CrmOnPremMcp\publish\CrmOnPremMcp.exe"
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.CreateNoWindow = $true

$process = [System.Diagnostics.Process]::Start($psi)

$errorOutput = New-Object System.Text.StringBuilder
$process.BeginErrorReadLine()
$process.add_ErrorDataReceived({
    param($sender, $e)
    if ($e.Data) { 
        $errorOutput.AppendLine($e.Data) | Out-Null
        Write-Host "[STDERR] $($e.Data)" 
    }
})

# Initialize
$process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}')
$process.StandardInput.Flush()
$initResponse = $process.StandardOutput.ReadLine()
Write-Host "[INIT] OK"

$process.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}')
$process.StandardInput.Flush()
Start-Sleep -Seconds 2

# Query solutions created in February 2026 using get_records tool
Write-Host "Querying solutions created in February 2026..."
$request = @{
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
} | ConvertTo-Json -Depth 10

Write-Host "[REQUEST] $request"
$process.StandardInput.WriteLine($request)
$process.StandardInput.Flush()

$task = $process.StandardOutput.ReadLineAsync()
$completed = $task.Wait(60000)
if ($completed) {
    $resultText = $task.Result
    if ($resultText) {
        Write-Host "[RAW RESPONSE] $resultText"
        $raw = $resultText | ConvertFrom-Json
        if ($raw.result -and $raw.result.content -and $raw.result.content[0]) {
            $text = $raw.result.content[0].text
            Write-Host "`n[RESULT]`n$text"
        } else {
            Write-Host "[ERROR] Unexpected response structure"
        }
    } else {
        Write-Host "[ERROR] No response received"
        Write-Host "[STDERR OUTPUT]`n$($errorOutput.ToString())" }
} else {
    Write-Host "[RESULT] TIMEOUT after 60s"
}

$process.StandardInput.Close()
if (!$process.HasExited) { $process.Kill() }
Write-Host "`nDone."
