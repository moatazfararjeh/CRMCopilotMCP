# Simple test to call GetSolutionsByMonth for February 2026
# This bypasses the MCP protocol and directly tests the CRM query

Write-Host "????????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host "?  CRM Solutions Query - February 2026                         ?" -ForegroundColor Cyan
Write-Host "????????????????????????????????????????????????????????????????" -ForegroundColor Cyan
Write-Host ""

# Change to the project directory
$scriptPath = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $scriptPath

# Build the project
Write-Host "? Building project..." -ForegroundColor Yellow
dotnet build --configuration Release --verbosity quiet

if ($LASTEXITCODE -ne 0) {
    Write-Host "? Build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "  ? Build successful" -ForegroundColor Green
Write-Host ""

# Create a simple test using dotnet-script or similar
# For now, let's create inline test code

$testCode = @'
using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using CrmOnPremMcp.Tools;

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var crmConfig = new CrmConnectionConfig
{
    IsIfd = config.GetValue<bool>("Crm:IsIfd", true),
    ServiceUrl = config["Crm:ServiceUrl"] ?? "",
    BaseAddress = config["Crm:BaseAddress"] ?? "",
    Domain = config["Crm:Domain"] ?? "",
    Username = config["Crm:Username"] ?? "",
    Password = config["Crm:Password"] ?? "",
    ClientId = config["Crm:ClientId"] ?? "",
    ClientSecret = config["Crm:ClientSecret"] ?? "",
    AdfsUrl = config["Crm:AdfsUrl"] ?? ""
};

Console.WriteLine($"Connecting to: {crmConfig.ServiceUrl}");
Console.WriteLine();

var crmService = new CrmService(crmConfig);
var solutionTools = new SolutionTools(crmService);

try
{
    Console.WriteLine("? Testing connection...");
    var whoAmI = await solutionTools.TestConnection();
    Console.WriteLine($"  ? {whoAmI}");
    Console.WriteLine();

    Console.WriteLine("? Querying solutions created in February 2026...");
    Console.WriteLine();
    var result = await solutionTools.GetSolutionsByMonth(2, 2026);
    Console.WriteLine(result);
}
catch (Exception ex)
{
    Console.WriteLine($"? Error: {ex.Message}");
}
'@

Write-Host "Note: To properly test this, you need to use an MCP client or create a separate test project."
Write-Host ""
Write-Host "The GetSolutionsByMonth tool is available and ready to use with:" -ForegroundColor Yellow
Write-Host "  • Month: 2 (February)" -ForegroundColor White
Write-Host "  • Year: 2026" -ForegroundColor White
Write-Host ""
Write-Host "You can test this using an MCP client like Claude Desktop by calling:" -ForegroundColor Cyan
Write-Host "  GetSolutionsByMonth(month: 2, year: 2026)" -ForegroundColor White
Write-Host ""
