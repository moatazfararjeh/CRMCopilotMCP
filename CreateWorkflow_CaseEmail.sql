
-- ═══════════════════════════════════════════════════════
-- Create Workflow: Send Email on Case Create
-- Run on the CRM ORG database (not MSCRM_CONFIG)
-- First find the DB: SELECT DatabaseName FROM [MSCRM_CONFIG].[dbo].[Organization]
-- ═══════════════════════════════════════════════════════

DECLARE @WorkflowId   UNIQUEIDENTIFIER = 'c7cc387c-892d-4ee7-946c-dda4c60aeb0f';
DECLARE @OwnerId      UNIQUEIDENTIFIER = '50aa9c8e-df16-f111-aa25-00155d00b720';
DECLARE @BusinessUnit UNIQUEIDENTIFIER = '5fa39c8e-df16-f111-aa25-00155d00b720';

-- Step 1: Insert the workflow as Draft
INSERT INTO [WorkflowBase] (
    WorkflowId, Name, [Description],
    Category, [Type], PrimaryEntity,
    [Scope], OnDemand, TriggerOnCreate, TriggerOnDelete,
    AsyncAutoDelete, SyncWorkflowLogOnFailure,
    StateCode, StatusCode,
    RunAs, IsTransacted, IsCustomizable,
    Mode, Rank,
    Xaml,
    CreatedOn, ModifiedOn,
    OwnerId, OwnerIdType, OwningBusinessUnit,
    SolutionId, SupportingSolutionId,
    ComponentState, OverwriteTime, IsManaged,
    IntroducedVersion
)
VALUES (
    @WorkflowId, N'Send Email on Case Create', N'Auto-created: Send email using Case Escalation template on case creation',
    0, 1, N'incident',
    4, 0, 1, 0,
    0, 0,
    0, 1,   -- Draft first
    1, 1, 1,
    0, 1,
    N'<?xml version="1.0" encoding="utf-16"?><Activity x:Class="XrmWorkflowc7cc387c892d4ee7946cdda4c60aeb0f" xmlns="http://schemas.microsoft.com/netfx/2009/xaml/activities" xmlns:mva="clr-namespace:Microsoft.VisualBasic.Activities;assembly=System.Activities, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35" xmlns:mxs="clr-namespace:Microsoft.Xrm.Sdk;assembly=Microsoft.Xrm.Sdk, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35" xmlns:mxswa="clr-namespace:Microsoft.Xrm.Sdk.Workflow.Activities;assembly=Microsoft.Xrm.Sdk.Workflow, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35" xmlns:s="clr-namespace:System;assembly=mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" xmlns:scg="clr-namespace:System.Collections.Generic;assembly=mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" xmlns:srs="clr-namespace:System.Runtime.Serialization;assembly=System.Runtime.Serialization, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" xmlns:this="clr-namespace:" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><x:Members><x:Property Name="InputEntities" Type="InArgument(scg:IDictionary(x:String, mxs:Entity))" /><x:Property Name="CreatedEntities" Type="InArgument(scg:IDictionary(x:String, mxs:Entity))" /></x:Members><this:XrmWorkflowc7cc387c892d4ee7946cdda4c60aeb0f.InputEntities><InArgument x:TypeArguments="scg:IDictionary(x:String, mxs:Entity)" /></this:XrmWorkflowc7cc387c892d4ee7946cdda4c60aeb0f.InputEntities><this:XrmWorkflowc7cc387c892d4ee7946cdda4c60aeb0f.CreatedEntities><InArgument x:TypeArguments="scg:IDictionary(x:String, mxs:Entity)" /></this:XrmWorkflowc7cc387c892d4ee7946cdda4c60aeb0f.CreatedEntities><mva:VisualBasic.Settings>Assembly references and imported namespaces for internal implementation</mva:VisualBasic.Settings><mxswa:Workflow><Sequence DisplayName="SendEmailStep1"><mxswa:ActivityReference AssemblyQualifiedName="Microsoft.Crm.Workflow.Activities.SendEmail, Microsoft.Crm.Workflow, Version=9.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35" DisplayName="SendEmailStep1: Send email"><mxswa:ActivityReference.Arguments><InArgument x:TypeArguments="x:String" x:Key="TemplateId">9de6f929-bed5-40d4-a0af-d4d48b6cf29c</InArgument><InArgument x:TypeArguments="mxs:EntityReference" x:Key="From">[New Microsoft.Xrm.Sdk.EntityReference(&quot;systemuser&quot;, New System.Guid(&quot;50aa9c8e-df16-f111-aa25-00155d00b720&quot;))]</InArgument><InArgument x:TypeArguments="mxs:Entity" x:Key="RegardingEntity">[InputEntities(&quot;primaryEntity&quot;)]</InArgument></mxswa:ActivityReference.Arguments></mxswa:ActivityReference><Persist /></Sequence></mxswa:Workflow></Activity>',
    GETUTCDATE(), GETUTCDATE(),
    @OwnerId, N'systemuser', @BusinessUnit,
    '00000000-0000-0000-0000-000000000000', NULL,
    0, '1900-01-01 00:00:00.000', 0,
    N'1.0.0.0'
);

SELECT 'Workflow inserted as Draft' AS Status, @WorkflowId AS WorkflowId;

-- Step 2: Activate the workflow
UPDATE [WorkflowBase]
SET    StateCode = 1, StatusCode = 2, ModifiedOn = GETUTCDATE()
WHERE  WorkflowId = @WorkflowId;

SELECT 'Workflow activated' AS Status;

-- Step 3: Verify
SELECT WorkflowId, Name, Category, [Type], PrimaryEntity,
       TriggerOnCreate, StateCode, StatusCode
FROM   [WorkflowBase]
WHERE  WorkflowId = @WorkflowId;
