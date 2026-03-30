using Microsoft.Extensions.Configuration;
using CrmOnPremMcp.Services;
using Newtonsoft.Json.Linq;
using System.IO.Packaging;

class CreateWorkflow_CaseEmail
{
    const string WorkflowName  = "Send Email on Case Create";
    const string TargetEntity  = "incident";
    const string TemplateId    = "9de6f929-bed5-40d4-a0af-d4d48b6cf29c";
    const string TemplateName  = "Case Escalation";
    const string SenderUserId  = "50aa9c8e-df16-f111-aa25-00155d00b720";
    const string SenderName    = "CRM6210admin";
    const string SolutionName  = "MVPServices";

    static async Task Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var crmConfig = new CrmConnectionConfig
        {
            IsIfd        = bool.Parse(config["Crm:IsIfd"] ?? "true"),
            ServiceUrl   = config["Crm:ServiceUrl"] ?? "",
            BaseAddress  = config["Crm:BaseAddress"] ?? "",
            Domain       = config["Crm:Domain"] ?? "",
            Username     = config["Crm:Username"] ?? "",
            Password     = config["Crm:Password"] ?? "",
            ClientId     = config["Crm:ClientId"] ?? "",
            ClientSecret = config["Crm:ClientSecret"] ?? "",
            AdfsUrl      = config["Crm:AdfsUrl"] ?? ""
        };

        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("   Generate CRM Solution ZIP");
        Console.WriteLine("   Workflow: Send Email on Case Create");
        Console.WriteLine("═══════════════════════════════════════════════════════\n");

        try
        {
            var crm = new CrmService(crmConfig);
            Console.Write("Connecting... ");
            await crm.WhoAmI();
            Console.WriteLine("✓\n");

            // ── Look up publisher info ────────────────────────────────────
            Console.Write("Looking up publisher... ");
            var solutions = await crm.GetListAsync(
                $"solutions?$filter=uniquename eq '{SolutionName}'" +
                "&$select=solutionid,publisherid" +
                "&$expand=publisherid($select=uniquename,customizationprefix,customizationoptionvalueprefix)");

            var prefix    = "ntw";
            var pubName   = "ntw";
            var optPrefix = 10000;

            if (solutions != null && solutions.Count > 0)
            {
                var pub = solutions[0]["publisherid"];
                prefix    = pub?["customizationprefix"]?.ToString() ?? prefix;
                pubName   = pub?["uniquename"]?.ToString() ?? pubName;
                optPrefix = int.TryParse(pub?["customizationoptionvalueprefix"]?.ToString(), out var o) ? o : optPrefix;
            }
            Console.WriteLine($"✓  publisher='{pubName}' prefix='{prefix}'\n");

            // ── Build ZIP ─────────────────────────────────────────────────
            var workflowId = Guid.NewGuid();
            var zipPath    = Path.GetFullPath("CaseEmailWorkflow.zip");

            Console.Write("Building solution ZIP... ");
            BuildSolutionZip(zipPath, workflowId, pubName, prefix, optPrefix);
            Console.WriteLine($"✓\n");

            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("  SOLUTION ZIP READY");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine($"  File: {zipPath}");
            Console.WriteLine($"  Workflow ID: {workflowId}");
            Console.WriteLine();
            Console.WriteLine("  Upload instructions:");
            Console.WriteLine("  1. Open CRM → Settings → Solutions");
            Console.WriteLine("  2. Click 'Import'");
            Console.WriteLine($"  3. Browse to: {zipPath}");
            Console.WriteLine("  4. Click Next → Import");
            Console.WriteLine("  5. After import, go to Settings → Processes");
            Console.WriteLine($"  6. Find '{WorkflowName}' and Activate it");
            Console.WriteLine("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n✗ FATAL: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }

    static void BuildSolutionZip(string zipPath, Guid workflowId, string pubName, string prefix, int optPrefix)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);

        var wfId = workflowId.ToString();

        using var package = Package.Open(zipPath, FileMode.Create);

        AddPart(package, "/solution.xml", "application/octet-stream", BuildSolutionXml(wfId, pubName, prefix, optPrefix));
        AddPart(package, "/customizations.xml", "application/octet-stream", BuildCustomizationsXml(wfId));
        AddPart(package, $"/Workflows/{wfId}.xaml", "application/octet-stream", BuildXaml(workflowId));
    }

    static void AddPart(Package package, string uri, string contentType, string content)
    {
        var part = package.CreatePart(new Uri(uri, UriKind.Relative), contentType);
        using var stream = part.GetStream();
        using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        writer.Write(content);
    }

    static string BuildSolutionXml(string wfId, string pubName, string prefix, int optPrefix)
    {
        return $@"<?xml version=""1.0"" encoding=""utf-8""?>
<ImportExportXml version=""9.1.0.914"" SolutionPackageVersion=""9.1""
  languagecode=""1033"" generatedBy=""CopilotScript""
  xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"">
  <SolutionManifest>
    <UniqueName>CaseEmailWorkflow</UniqueName>
    <LocalizedNames>
      <LocalizedName description=""Case Email Workflow"" languagecode=""1033"" />
    </LocalizedNames>
    <Descriptions>
      <Description description=""Send Email on Case Create workflow"" languagecode=""1033"" />
    </Descriptions>
    <Version>1.0.0.0</Version>
    <Managed>1</Managed>
    <Publisher>
      <UniqueName>{pubName}</UniqueName>
      <LocalizedNames>
        <LocalizedName description=""{pubName}"" languagecode=""1033"" />
      </LocalizedNames>
      <Descriptions />
      <EMailAddress xsi:nil=""true"" />
      <SupportingWebsiteUrl xsi:nil=""true"" />
      <CustomizationPrefix>{prefix}</CustomizationPrefix>
      <CustomizationOptionValuePrefix>{optPrefix}</CustomizationOptionValuePrefix>
      <Addresses />
    </Publisher>
    <RootComponents>
      <RootComponent type=""29"" id=""{{{wfId}}}"" behavior=""0"" />
    </RootComponents>
    <MissingDependencies />
  </SolutionManifest>
</ImportExportXml>";
    }

    static string BuildCustomizationsXml(string wfId)
    {
        return $@"<?xml version=""1.0"" encoding=""utf-8""?>
<ImportExportXml version=""9.1.0.914"" SolutionPackageVersion=""9.1""
  languagecode=""1033"" generatedBy=""CopilotScript""
  xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"">
  <Workflows>
    <Workflow WorkflowId=""{{{wfId}}}"" Name=""{WorkflowName}"">
      <XamlFileName>/Workflows/{wfId}.xaml</XamlFileName>
      <Type>1</Type>
      <Subprocess>0</Subprocess>
      <Category>0</Category>
      <Mode>0</Mode>
      <Scope>4</Scope>
      <OnDemand>0</OnDemand>
      <TriggerOnCreate>1</TriggerOnCreate>
      <TriggerOnDelete>0</TriggerOnDelete>
      <AsyncAutodelete>0</AsyncAutodelete>
      <SyncWorkflowLogOnFailure>0</SyncWorkflowLogOnFailure>
      <StateCode>0</StateCode>
      <StatusCode>1</StatusCode>
      <RunAs>1</RunAs>
      <IsTransacted>1</IsTransacted>
      <IntroducedVersion>1.0.0.0</IntroducedVersion>
      <IsCustomizable>1</IsCustomizable>
      <PrimaryEntity>{TargetEntity}</PrimaryEntity>
      <IsCustomProcessingStepAllowedForOtherPublishers>1</IsCustomProcessingStepAllowedForOtherPublishers>
      <LocalizedNames>
        <LocalizedName languagecode=""1033"" description=""{WorkflowName}"" />
      </LocalizedNames>
      <Descriptions>
        <Description languagecode=""1033"" description=""Send email using {TemplateName} template when a case is created"" />
      </Descriptions>
    </Workflow>
  </Workflows>
</ImportExportXml>";
    }

    static string BuildXaml(Guid workflowId)
    {
        // Use the exact same XAML structure as CRM 9.1 produces natively
        // (copied from the existing "Request | Add Comment" workflow output)
        var wfClass = $"XrmWorkflow{workflowId:N}";

        return $@"<?xml version=""1.0"" encoding=""utf-16""?><Activity x:Class=""{wfClass}"" xmlns=""http://schemas.microsoft.com/netfx/2009/xaml/activities"" xmlns:mva=""clr-namespace:Microsoft.VisualBasic.Activities;assembly=System.Activities, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35"" xmlns:mxs=""clr-namespace:Microsoft.Xrm.Sdk;assembly=Microsoft.Xrm.Sdk, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35"" xmlns:mxswa=""clr-namespace:Microsoft.Xrm.Sdk.Workflow.Activities;assembly=Microsoft.Xrm.Sdk.Workflow, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35"" xmlns:s=""clr-namespace:System;assembly=mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"" xmlns:scg=""clr-namespace:System.Collections.Generic;assembly=mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"" xmlns:srs=""clr-namespace:System.Runtime.Serialization;assembly=System.Runtime.Serialization, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"" xmlns:this=""clr-namespace:"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""><x:Members><x:Property Name=""InputEntities"" Type=""InArgument(scg:IDictionary(x:String, mxs:Entity))"" /><x:Property Name=""CreatedEntities"" Type=""InArgument(scg:IDictionary(x:String, mxs:Entity))"" /></x:Members><this:{wfClass}.InputEntities><InArgument x:TypeArguments=""scg:IDictionary(x:String, mxs:Entity)"" /></this:{wfClass}.InputEntities><this:{wfClass}.CreatedEntities><InArgument x:TypeArguments=""scg:IDictionary(x:String, mxs:Entity)"" /></this:{wfClass}.CreatedEntities><mva:VisualBasic.Settings>Assembly references and imported namespaces for internal implementation</mva:VisualBasic.Settings><mxswa:Workflow><Sequence DisplayName=""SendEmailStep1""><mxswa:ActivityReference AssemblyQualifiedName=""Microsoft.Crm.Workflow.Activities.SendEmail, Microsoft.Crm.Workflow, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35"" DisplayName=""SendEmailStep1: Send email""><mxswa:ActivityReference.Arguments><InArgument x:TypeArguments=""x:String"" x:Key=""TemplateId"">{TemplateId}</InArgument><InArgument x:TypeArguments=""mxs:EntityReference"" x:Key=""From"">[New Microsoft.Xrm.Sdk.EntityReference(&quot;systemuser&quot;, New System.Guid(&quot;{SenderUserId}&quot;))]</InArgument><InArgument x:TypeArguments=""mxs:Entity"" x:Key=""RegardingEntity"">[InputEntities(&quot;primaryEntity&quot;)]</InArgument></mxswa:ActivityReference.Arguments></mxswa:ActivityReference><Persist /></Sequence></mxswa:Workflow></Activity>";
    }
}
