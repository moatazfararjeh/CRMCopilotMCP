using System.ComponentModel;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;
using CrmOnPremMcp.Services;

namespace CrmOnPremMcp.Tools;

public class SecurityTools
{
    private readonly ICrmService _crm;
    public SecurityTools(ICrmService crm) => _crm = crm;

    [McpServerTool, Description("Get all security roles")]
    public async Task<string> GetSecurityRoles(
        [Description("Filter by name (optional)")] string nameFilter = "")
    {
        try
        {
            var filter = "parentroleid eq null";
            if (!string.IsNullOrEmpty(nameFilter))
                filter += $" and contains(name,'{nameFilter}')";

            var roles = await _crm.GetListAsync($"roles?$filter={filter}&$select=roleid,name&$orderby=name asc");
            if (roles == null || roles.Count == 0)
                return "No security roles found.";

            var lines = new List<string> { $"Found {roles.Count} security roles:" };
            foreach (var role in roles)
                lines.Add($"  - {role["name"]} [ID: {role["roleid"]}]");

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get all users (or filter by name)")]
    public async Task<string> GetUsers(
        [Description("Filter by name (optional)")] string nameFilter = "",
        [Description("Max records")] int top = 50)
    {
        try
        {
            var filter = "isdisabled eq false";
            if (!string.IsNullOrEmpty(nameFilter))
                filter += $" and contains(fullname,'{nameFilter}')";

            var users = await _crm.GetListAsync(
                $"systemusers?$filter={filter}&$select=systemuserid,fullname,domainname&$top={top}&$orderby=fullname asc");
            if (users == null || users.Count == 0)
                return "No users found.";

            var lines = new List<string> { $"Found {users.Count} users:" };
            foreach (var user in users)
                lines.Add($"  - {user["fullname"]} ({user["domainname"]}) [ID: {user["systemuserid"]}]");

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Assign a security role to a user")]
    public async Task<string> AssignRoleToUser(
        [Description("User ID (GUID)")] string userId,
        [Description("Role ID (GUID)")] string roleId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var uid)) return "Error: Invalid user ID.";
            if (!Guid.TryParse(roleId, out var rid)) return "Error: Invalid role ID.";

            var body = new JObject
            {
                ["@odata.id"] = $"{_crm.ServiceUrl}roles({rid})"
            };
            await _crm.PostAsync($"systemusers({uid})/systemuserroles_association/$ref", body);
            return $"Role {rid} assigned to user {uid} successfully.";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool, Description("Get roles assigned to a user")]
    public async Task<string> GetUserRoles(
        [Description("User ID (GUID)")] string userId)
    {
        try
        {
            if (!Guid.TryParse(userId, out var uid)) return "Error: Invalid user ID.";

            var roles = await _crm.GetListAsync(
                $"systemusers({uid})/systemuserroles_association?$select=roleid,name");
            if (roles == null || roles.Count == 0)
                return "No roles assigned.";

            var lines = new List<string> { $"Roles ({roles.Count}):" };
            foreach (var role in roles)
                lines.Add($"  - {role["name"]} [ID: {role["roleid"]}]");

            return string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    // ??? Teams ???

    [McpServerTool, Description("Get all owner teams in CRM")]
    public async Task<string> GetTeams(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "")
    {
        try
        {
            var filter = "teamtype eq 0";
            if (!string.IsNullOrWhiteSpace(nameFilter))
                filter += $" and contains(name,'{nameFilter}')";

            var teams = await _crm.GetListAsync(
                $"teams?$filter={filter}&$select=teamid,name,description&$orderby=name asc&$top=50");

            if (teams == null || teams.Count == 0) return "No teams found.";

            var lines = new List<string> { $"Found {teams.Count} team(s):\n" };
            foreach (var t in teams)
            {
                lines.Add($"  Name : {t["name"]}");
                lines.Add($"  Desc : {t["description"]}");
                lines.Add($"  ID   : {t["teamid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a new owner team in the root business unit")]
    public async Task<string> CreateTeam(
        [Description("Team name")] string name,
        [Description("Description (optional)")] string description = "")
    {
        try
        {
            var bus = await _crm.GetListAsync(
                "businessunits?$filter=parentbusinessunitid eq null&$select=businessunitid&$top=1");
            if (bus == null || bus.Count == 0) return "Error: No root business unit found.";
            var buId = bus[0]["businessunitid"]!.ToString();

            var body = new JObject
            {
                ["name"]        = name,
                ["description"] = description,
                ["teamtype"]    = 0,
                ["businessunitid@odata.bind"] = $"businessunits({buId})"
            };

            var id = await _crm.PostAsync("teams", body);
            return $"Team created!\nName : {name}\nID   : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Add a user to a team")]
    public async Task<string> AddUserToTeam(
        [Description("Team ID (GUID)")] string teamId,
        [Description("User ID (GUID)")] string userId)
    {
        try
        {
            if (!Guid.TryParse(teamId, out var tid)) return "Error: Invalid team ID.";
            if (!Guid.TryParse(userId, out var uid)) return "Error: Invalid user ID.";

            var body = new JObject { ["@odata.id"] = $"{_crm.ServiceUrl}systemusers({uid})" };
            await _crm.PostAsync($"teams({tid})/teammembership_association/$ref", body);
            return $"User '{uid}' added to team '{tid}'.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Assign a security role to a team")]
    public async Task<string> AssignRoleToTeam(
        [Description("Team ID (GUID)")] string teamId,
        [Description("Role ID (GUID)")] string roleId)
    {
        try
        {
            if (!Guid.TryParse(teamId, out var tid)) return "Error: Invalid team ID.";
            if (!Guid.TryParse(roleId, out var rid)) return "Error: Invalid role ID.";

            var body = new JObject { ["@odata.id"] = $"{_crm.ServiceUrl}roles({rid})" };
            await _crm.PostAsync($"teams({tid})/teamroles_association/$ref", body);
            return $"Role '{rid}' assigned to team '{tid}'.";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    // ??? Field Security Profiles ???

    [McpServerTool, Description("Get all field security profiles")]
    public async Task<string> GetFieldSecurityProfiles(
        [Description("Partial name filter (leave empty for all)")] string nameFilter = "")
    {
        try
        {
            var qs = string.IsNullOrWhiteSpace(nameFilter) ? "" : $"?$filter=contains(name,'{nameFilter}')&";
            qs = string.IsNullOrWhiteSpace(qs) ? "?" : qs;

            var results = await _crm.GetListAsync(
                $"fieldsecurityprofiles{qs}$select=fieldsecurityprofileid,name,description&$orderby=name asc");

            if (results == null || results.Count == 0) return "No field security profiles found.";

            var lines = new List<string> { $"Found {results.Count} profile(s):\n" };
            foreach (var p in results)
            {
                lines.Add($"  Name : {p["name"]}");
                lines.Add($"  Desc : {p["description"]}");
                lines.Add($"  ID   : {p["fieldsecurityprofileid"]}");
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Create a new field security profile")]
    public async Task<string> CreateFieldSecurityProfile(
        [Description("Profile name")] string name,
        [Description("Description (optional)")] string description = "")
    {
        try
        {
            var id = await _crm.PostAsync("fieldsecurityprofiles",
                new JObject { ["name"] = name, ["description"] = description });
            return $"Field security profile created!\nName : {name}\nID   : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }

    [McpServerTool, Description("Set read/create/update permission for a field on a field security profile")]
    public async Task<string> SetFieldPermission(
        [Description("Field security profile ID (GUID)")] string profileId,
        [Description("Entity logical name")] string entityLogicalName,
        [Description("Field logical name")] string fieldLogicalName,
        [Description("Allow read?")] bool canRead = true,
        [Description("Allow create?")] bool canCreate = true,
        [Description("Allow update?")] bool canUpdate = true)
    {
        try
        {
            if (!Guid.TryParse(profileId, out _)) return "Error: Invalid profile ID.";

            var body = new JObject
            {
                ["fieldsecurityprofileid@odata.bind"] = $"fieldsecurityprofiles({profileId})",
                ["entityname"]           = entityLogicalName,
                ["attributelogicalname"] = fieldLogicalName,
                ["canread"]   = canRead   ? 4 : 1,
                ["cancreate"] = canCreate ? 4 : 1,
                ["canupdate"] = canUpdate ? 4 : 1
            };

            var id = await _crm.PostAsync("fieldpermissions", body);
            return $"Field permission set!\nProfile : {profileId}\nField   : {entityLogicalName}.{fieldLogicalName}\nRead={canRead}  Create={canCreate}  Update={canUpdate}\nID      : {id}";
        }
        catch (Exception ex) { return $"Error: {ex.Message}"; }
    }
}
