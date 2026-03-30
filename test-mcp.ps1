$process = Start-Process -FilePath "C:\Work\CrmOnPremMcp\publish\CrmOnPremMcp.exe" `
    -NoNewWindow -PassThru -RedirectStandardInput "C:\Work\CrmOnPremMcp\test-input.txt" `
    -RedirectStandardOutput "C:\Work\CrmOnPremMcp\test-output.txt" `
    -RedirectStandardError "C:\Work\CrmOnPremMcp\test-error.txt"

Start-Sleep -Seconds 20

if (!$process.HasExited) {
    $process.Kill()
}

Write-Host "=== STDOUT ==="
Get-Content "C:\Work\CrmOnPremMcp\test-output.txt"
Write-Host ""
Write-Host "=== STDERR ==="
Get-Content "C:\Work\CrmOnPremMcp\test-error.txt"
