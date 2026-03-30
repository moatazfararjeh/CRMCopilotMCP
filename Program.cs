using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using CrmOnPremMcp.Services;
using CrmOnPremMcp.Tools;

var builder = Host.CreateEmptyApplicationBuilder(settings: null);

// Logging → stderr only (stdout reserved for MCP JSON-RPC)
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

// Configuration
builder.Configuration.AddJsonFile("appsettings.json", optional: true);

// Register CRM service (singleton – one connection for the session)
builder.Services.AddSingleton<ICrmService>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var crmConfig = new CrmConnectionConfig
    {
        IsIfd        = config.GetValue<bool>("Crm:IsIfd", true),
        ServiceUrl   = config["Crm:ServiceUrl"]   ?? "",
        BaseAddress  = config["Crm:BaseAddress"]  ?? "",
        Domain       = config["Crm:Domain"]       ?? "",
        Username     = config["Crm:Username"]     ?? "",
        Password     = config["Crm:Password"]     ?? "",
        ClientId     = config["Crm:ClientId"]     ?? "",
        ClientSecret = config["Crm:ClientSecret"] ?? "",
        AdfsUrl      = config["Crm:AdfsUrl"]      ?? "",
        ResourceUrl  = config["Crm:ResourceUrl"]  ?? ""
    };
    return new CrmService(crmConfig);
});

// Register MCP server with all tool classes
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<ConnectionTools>()
    .WithTools<SolutionTools>()
    .WithTools<EntityTools>()
    .WithTools<FormTools>()
    .WithTools<ViewTools>()
    .WithTools<RecordTools>()
    .WithTools<SecurityTools>()
    .WithTools<MetadataTools>()
    .WithTools<BusinessRuleTools>()
    .WithTools<WorkflowTools>()
    .WithTools<WebResourceTools>()
    .WithTools<OptionSetTools>()
    .WithTools<ChartTools>()
    .WithTools<DashboardTools>()
    .WithTools<TemplateTools>()
    .WithTools<PluginTools>();

var app = builder.Build();

Console.Error.WriteLine("CRM On-Premise MCP Server (.NET 8) running on stdio");
Console.Error.WriteLine("Target CRM: " + (builder.Configuration["Crm:ServiceUrl"] ?? "not configured"));

try
{
    await app.RunAsync();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Fatal error: {ex.Message}");
    Console.Error.WriteLine(ex.StackTrace);
    Environment.Exit(1);
}
