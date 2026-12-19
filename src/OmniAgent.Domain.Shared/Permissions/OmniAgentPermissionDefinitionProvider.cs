using OmniAgent.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;

namespace OmniAgent.Permissions;

public class OmniAgentPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public const string ClientPermissionValueProviderName = "C";

    private static LocalizableString L(string name) => LocalizableString.Create<OmniAgentResource>(name);

    public override void Define(IPermissionDefinitionContext context)
    {
        var group = context.AddGroup(OmniAgentPermissions.GroupName);
        group.AddPermission(OmniAgentPermissions.Dashboard, L("Permission:OmniAgent.Dashboard"));
        group.AddPermission(OmniAgentPermissions.EventLogs, L("Permission:OmniAgent.EventLogs"));
        group.AddPermission(OmniAgentPermissions.AuditLogs, L("Permission:OmniAgent.AuditLogs"));
        group.AddPermission(OmniAgentPermissions.BackgroundJobs, L("Permission:OmniAgent.BackgroundJobs"));
        group.AddPermission(OmniAgentPermissions.Reports, L("Permission:OmniAgent.Reports"));

        group.AddPermission(OmniAgentPermissions.AgentApp.Default, L("Permission:OmniAgent.AgentApp"));
        group.AddPermission(OmniAgentPermissions.AgentHostAccess, L("Permission:OmniAgent.AgentHostAccess"));

        var rolesPermission = group.AddPermission(OmniAgentPermissions.Identity.Roles.Default, L("Permission:AbpIdentity.Roles"));
        rolesPermission.AddChild(OmniAgentPermissions.Identity.Roles.Create, L("Permission:AbpIdentity.Roles.Create"));
        rolesPermission.AddChild(OmniAgentPermissions.Identity.Roles.Update, L("Permission:AbpIdentity.Roles.Update"));
        rolesPermission.AddChild(OmniAgentPermissions.Identity.Roles.Delete, L("Permission:AbpIdentity.Roles.Delete"));
        rolesPermission.AddChild(OmniAgentPermissions.Identity.Roles.ManagePermissions, L("Permission:AbpIdentity.Roles.ManagePermissions"));

        var usersPermission = group.AddPermission(OmniAgentPermissions.Identity.Users.Default, L("Permission:AbpIdentity.Users"));
        usersPermission.AddChild(OmniAgentPermissions.Identity.Users.Create, L("Permission:AbpIdentity.Users.Create"));
        usersPermission.AddChild(OmniAgentPermissions.Identity.Users.Update, L("Permission:AbpIdentity.Users.Update"));
        usersPermission.AddChild(OmniAgentPermissions.Identity.Users.Delete, L("Permission:AbpIdentity.Users.Delete"));
        usersPermission.AddChild(OmniAgentPermissions.Identity.Users.ManagePermissions, L("Permission:AbpIdentity.Users.ManagePermissions"));
        usersPermission.AddChild(OmniAgentPermissions.Identity.Users.Impersonation, L("Permission:AbpIdentity.Users.Impersonation"));

        group.AddPermission(OmniAgentPermissions.Identity.UserLookup.Default, L("Permission:AbpIdentity.UserLookup"))
            .WithProviders(ClientPermissionValueProviderName);

        var featurePermission = group.AddPermission(OmniAgentPermissions.Features.Default, L("Permission:OmniAgent.Features"), MultiTenancySides.Host);
        featurePermission.AddChild(OmniAgentPermissions.Features.ManageHostFeatures, L("Permission:OmniAgent.Features.ManageHostFeatures"), MultiTenancySides.Host);

        group.AddPermission(OmniAgentPermissions.Settings.Default, L("Permission:OmniAgent.SettingManagement"));

        var filesPermission = group.AddPermission(OmniAgentPermissions.Files.Default, L("Permission:OmniAgent.Files"));
        filesPermission.AddChild(OmniAgentPermissions.Files.Save, L("Permission:OmniAgent.Files.Save"));

        var serversPermission = group.AddPermission(OmniAgentPermissions.Nodes.Default, L("Permission:OmniAgent.Nodes"));
        serversPermission.AddChild(OmniAgentPermissions.Nodes.Upsert, L("Permission:OmniAgent.Nodes.Upsert"));
        serversPermission.AddChild(OmniAgentPermissions.Nodes.Delete, L("Permission:OmniAgent.Nodes.Delete"));

        var agentPermission = group.AddPermission(OmniAgentPermissions.Agents.Default, L("Permission:OmniAgent.Agents"));
        agentPermission.AddChild(OmniAgentPermissions.Agents.Upsert, L("Permission:OmniAgent.Agents.Upsert"));
        agentPermission.AddChild(OmniAgentPermissions.Agents.Approve, L("Permission:OmniAgent.Agents.Approve"));
        agentPermission.AddChild(OmniAgentPermissions.Agents.Delete, L("Permission:OmniAgent.Agents.Delete"));
        agentPermission.AddChild(OmniAgentPermissions.Agents.ViewAllAudit, L("Permission:OmniAgent.Agents.ViewAllAudit"));
        agentPermission.AddChild(OmniAgentPermissions.Agents.TriggerShared, L("Permission:OmniAgent.Agents.TriggerShared"));

        var modelProvidersPermission = group.AddPermission(OmniAgentPermissions.ModelProviders.Default, L("Permission:OmniAgent.ModelProviders"));
        modelProvidersPermission.AddChild(OmniAgentPermissions.ModelProviders.Manage, L("Permission:OmniAgent.ModelProviders.Manage"));

        var libraryAutomationPermission = group.AddPermission(OmniAgentPermissions.LibraryAutomations.Default, L("Permission:OmniAgent.LibraryAutomations"));
        libraryAutomationPermission.AddChild(OmniAgentPermissions.LibraryAutomations.Upsert, L("Permission:OmniAgent.LibraryAutomations.Upsert"));
        libraryAutomationPermission.AddChild(OmniAgentPermissions.LibraryAutomations.Delete, L("Permission:OmniAgent.LibraryAutomations.Delete"));
    }
}