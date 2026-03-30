using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CrmOnPremMcp.Services;

public class CrmService : ICrmService
{
    private readonly CrmConnectionConfig _config;
    private HttpClient? _client;
    private readonly object _lock = new();

    public CrmService(CrmConnectionConfig config)
    {
        _config = config;
    }

    public string ServiceUrl => _config.ServiceUrl;

    // ─── Authentication ───

    private HttpClient GetClient()
    {
        if (_client != null) return _client;

        lock (_lock)
        {
            if (_client != null) return _client;

            _client = _config.IsIfd
                ? BuildClientAdfs()
                : BuildClientAd();

            _client.DefaultRequestHeaders.Add(
                "Prefer",
                "odata.include-annotations=\"OData.Community.Display.V1.FormattedValue\"");
            _client.DefaultRequestHeaders.Add("OData-MaxVersion", "4.0");
            _client.DefaultRequestHeaders.Add("OData-Version", "4.0");
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            Console.Error.WriteLine("CRM HttpClient created successfully.");
        }

        return _client;
    }

    private HttpClient BuildClientAdfs()
    {
        Console.Error.WriteLine($"Authenticating via ADFS: {_config.AdfsUrl}");

        // Use explicit ResourceUrl if provided, otherwise fall back to ServiceUrl
        var resource = !string.IsNullOrEmpty(_config.ResourceUrl)
            ? _config.ResourceUrl
            : _config.ServiceUrl;

        using var tempClient = new HttpClient();
        var dict = new Dictionary<string, string>
        {
            { "client_id",     _config.ClientId     },
            { "client_secret", _config.ClientSecret },
            { "resource",      resource             },
            { "username",      _config.Username     },
            { "password",      _config.Password     },
            { "grant_type",    "password"           }
        };

        var req = new HttpRequestMessage(HttpMethod.Post, _config.AdfsUrl)
        {
            Content = new FormUrlEncodedContent(dict)
        };

        var res = tempClient.SendAsync(req).GetAwaiter().GetResult();

        if (!res.IsSuccessStatusCode)
        {
            var errorBody = res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            throw new InvalidOperationException($"ADFS token request failed ({res.StatusCode}): {errorBody}");
        }

        var body = JObject.Parse(res.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var accessToken = (string)body["access_token"]!;

        Console.Error.WriteLine("ADFS token acquired successfully.");

        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.BaseAddress = new Uri(_config.ServiceUrl);
        client.Timeout = TimeSpan.FromMinutes(5);
        return client;
    }

    private HttpClient BuildClientAd()
    {
        var handler = new HttpClientHandler
        {
            Credentials = new System.Net.NetworkCredential(_config.Username, _config.Password, _config.Domain)
        };
        var client = new HttpClient(handler);
        client.BaseAddress = new Uri(_config.ServiceUrl);
        client.Timeout = TimeSpan.FromMinutes(5);
        return client;
    }

    // ─── Connection Test ───

    public async Task<string> WhoAmI()
    {
        var client = GetClient();
        var response = await client.GetAsync(_config.ServiceUrl + "WhoAmI");

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"WhoAmI failed ({response.StatusCode}): {error}");
        }

        var content = await response.Content.ReadAsStringAsync();
        var obj = JObject.Parse(content);
        var userId = obj["UserId"]?.ToString() ?? "Unknown";
        var orgId = obj["OrganizationId"]?.ToString() ?? "Unknown";

        return $"Connected! UserId: {userId}, OrganizationId: {orgId}";
    }

    // ─── Generic CRUD ───

    public async Task<JObject?> GetAsync(string relativeUrl)
    {
        var client = GetClient();
        var url = relativeUrl.StartsWith("http") ? relativeUrl : _config.ServiceUrl + relativeUrl;
        var response = await client.GetAsync(url);
        await EnsureSuccess(response, "GET", relativeUrl);
        var content = await response.Content.ReadAsStringAsync();
        return string.IsNullOrEmpty(content) ? null : JObject.Parse(content);
    }

    public async Task<JArray?> GetListAsync(string relativeUrl)
    {
        var result = await GetAsync(relativeUrl);
        return result?["value"] as JArray;
    }

    public async Task<string?> PostAsync(string relativeUrl, JObject body)
    {
        var client = GetClient();
        var url = relativeUrl.StartsWith("http") ? relativeUrl : _config.ServiceUrl + relativeUrl;
        var content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
        var response = await client.PostAsync(url, content);
        await EnsureSuccess(response, "POST", relativeUrl);

        // Return the entity ID from OData-EntityId header
        if (response.Headers.TryGetValues("OData-EntityId", out var vals))
        {
            var entityUrl = vals.FirstOrDefault() ?? "";
            // Extract GUID from URL like .../entities(guid)
            var match = System.Text.RegularExpressions.Regex.Match(entityUrl, @"\(([0-9a-fA-F-]+)\)");
            if (match.Success) return match.Groups[1].Value;
            return entityUrl;
        }

        // Try to get ID from response body
        var responseContent = await response.Content.ReadAsStringAsync();
        if (!string.IsNullOrEmpty(responseContent))
        {
            try
            {
                var obj = JObject.Parse(responseContent);
                return obj["id"]?.ToString() ?? obj.Properties().FirstOrDefault()?.Value?.ToString();
            }
            catch { }
        }

        return null;
    }

    public async Task PatchAsync(string relativeUrl, JObject body)
    {
        var client = GetClient();
        var url = relativeUrl.StartsWith("http") ? relativeUrl : _config.ServiceUrl + relativeUrl;
        var content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
        var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = content };
        var response = await client.SendAsync(request);
        await EnsureSuccess(response, "PATCH", relativeUrl);
    }

    public async Task PutAsync(string relativeUrl, JObject body)
    {
        var client = GetClient();
        var url = relativeUrl.StartsWith("http") ? relativeUrl : _config.ServiceUrl + relativeUrl;
        var content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
        var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = content };
        var response = await client.SendAsync(request);
        await EnsureSuccess(response, "PUT", relativeUrl);
    }

    public async Task DeleteAsync(string relativeUrl)
    {
        var client = GetClient();
        var url = relativeUrl.StartsWith("http") ? relativeUrl : _config.ServiceUrl + relativeUrl;
        var response = await client.DeleteAsync(url);
        await EnsureSuccess(response, "DELETE", relativeUrl);
    }

    // ─── Metadata ───

    public async Task<JObject?> GetEntityDefinitionAsync(string logicalName)
    {
        return await GetAsync($"EntityDefinitions(LogicalName='{logicalName}')");
    }

    public async Task<JArray?> GetEntityAttributesAsync(string logicalName)
    {
        return await GetListAsync($"EntityDefinitions(LogicalName='{logicalName}')/Attributes?$select=LogicalName,SchemaName,RequiredLevel,IsCustomAttribute,AttributeType,MetadataId");
    }

    public async Task<Dictionary<string, string>> GetAttributeDisplayNamesAsync(string logicalName)
    {
        var attrs = await GetListAsync(
            $"EntityDefinitions(LogicalName='{logicalName}')/Attributes?$select=LogicalName,DisplayName");

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (attrs == null) return map;

        foreach (var attr in attrs)
        {
            var key = attr["LogicalName"]?.ToString() ?? "";
            if (string.IsNullOrEmpty(key)) continue;

            // DisplayName can be null/JValue for system attributes — guard with safe cast
            var label = (attr["DisplayName"] as JObject)
                        ?["UserLocalizedLabel"] as JObject;
            var displayLabel = label?["Label"]?.ToString() ?? "";

            if (!string.IsNullOrEmpty(displayLabel))
                map[key] = displayLabel;
        }
        return map;
    }

    public async Task<JArray?> GetAllCustomEntitiesAsync()
    {
        return await GetListAsync("EntityDefinitions?$filter=IsCustomEntity eq true and IsIntersect eq false&$select=LogicalName,DisplayName,SchemaName,ObjectTypeCode,MetadataId");
    }

    public async Task<string?> CreateEntityAsync(JObject entityDefinition)
    {
        return await PostAsync("EntityDefinitions", entityDefinition);
    }

    public async Task<string?> CreateAttributeAsync(string entityLogicalName, JObject attributeDefinition)
    {
        return await PostAsync($"EntityDefinitions(LogicalName='{entityLogicalName}')/Attributes", attributeDefinition);
    }

    public async Task<string?> CreateRelationshipAsync(JObject relationshipDefinition)
    {
        return await PostAsync("RelationshipDefinitions", relationshipDefinition);
    }

    // ─── Solution ───

    public async Task<JArray?> GetSolutionsAsync()
    {
        return await GetListAsync("solutions?$filter=ismanaged eq false and isvisible eq true&$select=uniquename,friendlyname,version,description,solutionid&$orderby=friendlyname asc");
    }

    public async Task<string?> CreateSolutionAsync(JObject solutionData)
    {
        return await PostAsync("solutions", solutionData);
    }

    public async Task AddComponentToSolutionAsync(string solutionUniqueName, int componentType, Guid componentId)
    {
        var body = new JObject
        {
            ["ComponentId"] = componentId.ToString(),
            ["ComponentType"] = componentType,
            ["SolutionUniqueName"] = solutionUniqueName,
            ["AddRequiredComponents"] = false
        };
        await PostAsync("AddSolutionComponent", body);
    }

    // ─── Publish ───

    public async Task PublishAllCustomizationsAsync()
    {
        await PostAsync("PublishAllXml", new JObject());
    }

    public async Task PublishEntityAsync(string entityLogicalName)
    {
        var body = new JObject
        {
            ["ParameterXml"] = $"<importexportxml><entities><entity>{entityLogicalName}</entity></entities></importexportxml>"
        };
        await PostAsync("PublishXml", body);
    }

    // ─── Forms ───

    public async Task<JArray?> GetSystemFormsAsync(string entityLogicalName, int formType = 2)
    {
        return await GetListAsync(
            $"systemforms?$filter=objecttypecode eq '{entityLogicalName}' and type eq {formType}&$select=formid,name,formxml&$orderby=name asc");
    }

    public async Task UpdateFormXmlAsync(Guid formId, string formXml)
    {
        var body = new JObject { ["formxml"] = formXml };
        await PatchAsync($"systemforms({formId})", body);
    }

    // ─── Views ───

    public async Task<JArray?> GetViewsAsync(string entityLogicalName)
    {
        return await GetListAsync(
            $"savedqueries?$filter=returnedtypecode eq '{entityLogicalName}' and querytype eq 0&$select=savedqueryid,name,fetchxml,layoutxml,isdefault&$orderby=name asc");
    }

    public async Task<JObject?> GetViewAsync(Guid viewId)
    {
        return await GetAsync($"savedqueries({viewId})?$select=savedqueryid,name,fetchxml,layoutxml,returnedtypecode,isdefault");
    }

    public async Task<string?> CreateViewAsync(JObject viewData)
    {
        return await PostAsync("savedqueries", viewData);
    }

    public async Task UpdateViewAsync(Guid viewId, JObject viewData)
    {
        await PatchAsync($"savedqueries({viewId})", viewData);
    }

    // ─── Actions ───

    public async Task<JObject?> ExecuteActionAsync(string actionUniqueName, JObject inputParameters)
    {
        var client = GetClient();
        var url = _config.ServiceUrl + actionUniqueName;
        var content = new StringContent(inputParameters.ToString(Formatting.None), Encoding.UTF8, "application/json");
        var response = await client.PostAsync(url, content);
        await EnsureSuccess(response, "POST (Action)", actionUniqueName);
        var responseContent = await response.Content.ReadAsStringAsync();
        return string.IsNullOrEmpty(responseContent) ? null : JObject.Parse(responseContent);
    }

    // ─── Helper ───

    private static async Task EnsureSuccess(HttpResponseMessage response, string method, string url)
    {
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"{method} {url} failed ({response.StatusCode}): {error}");
        }
    }
}
