using System.ComponentModel;
using ModelContextProtocol.Server;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class ConnectionTools
{
    private readonly ICrmService _crm;
    public ConnectionTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Test the CRM connection and return the current user information")]
    public async Task<string> TestConnection()
    {
        try
        {
            var result = await _crm.WhoAmI();
            return $"? Connection successful!\n{result}\nService URL: {_crm.ServiceUrl}";
        }
        catch (Exception ex)
        {
            return $"? Connection failed!\nError: {ex.Message}\nService URL: {_crm.ServiceUrl}\n\nDetails:\n{ex}";
        }
    }

    [McpServerTool, Description("Get basic CRM service information")]
    public Task<string> GetServiceInfo()
    {
        return Task.FromResult($"CRM Service URL: {_crm.ServiceUrl}\nStatus: Configured");
    }
}
