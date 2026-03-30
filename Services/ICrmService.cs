using Newtonsoft.Json.Linq;

namespace CrmOnPremMcp.Services;

public class CrmConnectionConfig
{
    public bool IsIfd { get; set; } = true;
    public string ServiceUrl { get; set; } = "";
    public string BaseAddress { get; set; } = "";
    public string Domain { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string AdfsUrl { get; set; } = "";
    /// <summary>
    /// ADFS resource identifier. Defaults to ServiceUrl when not set.
    /// Override per-environment when the ADFS relying party trust uses a different identifier.
    /// </summary>
    public string ResourceUrl { get; set; } = "";
}

public interface ICrmService
{
    // ─── Connection ───
    string ServiceUrl { get; }
    Task<string> WhoAmI();

    // ─── Generic CRUD (Web API) ───
    Task<JObject?> GetAsync(string relativeUrl);
    Task<JArray?> GetListAsync(string relativeUrl);
    Task<string?> PostAsync(string relativeUrl, JObject body);
    Task PatchAsync(string relativeUrl, JObject body);
    Task DeleteAsync(string relativeUrl);

    // ─── Metadata Web API ───
    Task<JObject?> GetEntityDefinitionAsync(string logicalName);
    Task<JArray?> GetEntityAttributesAsync(string logicalName);
    Task<JArray?> GetAllCustomEntitiesAsync();
    Task<string?> CreateEntityAsync(JObject entityDefinition);
    Task<string?> CreateAttributeAsync(string entityLogicalName, JObject attributeDefinition);
    Task<string?> CreateRelationshipAsync(JObject relationshipDefinition);

    // ─── Solution ───
    Task<JArray?> GetSolutionsAsync();
    Task<string?> CreateSolutionAsync(JObject solutionData);
    Task AddComponentToSolutionAsync(string solutionUniqueName, int componentType, Guid componentId);

    // ─── Publish ───
    Task PublishAllCustomizationsAsync();
    Task PublishEntityAsync(string entityLogicalName);

    // ─── Forms ───
    Task<JArray?> GetSystemFormsAsync(string entityLogicalName, int formType = 2);
    Task UpdateFormXmlAsync(Guid formId, string formXml);

    // ─── Views ───
    Task<JArray?> GetViewsAsync(string entityLogicalName);
    Task<JObject?> GetViewAsync(Guid viewId);
    Task<string?> CreateViewAsync(JObject viewData);
    Task UpdateViewAsync(Guid viewId, JObject viewData);

    // ─── Actions ───
    Task<JObject?> ExecuteActionAsync(string actionUniqueName, JObject inputParameters);
}
