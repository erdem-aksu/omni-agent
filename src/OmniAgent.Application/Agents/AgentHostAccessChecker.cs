using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.PermissionManagement;

namespace OmniAgent.Agents;

public class AgentHostAccessChecker : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private IStringLocalizer<OmniAgentResource> L =>
        LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>();

    private readonly AgentPluginManager _agentPluginManager;

    public AgentHostAccessChecker(AgentPluginManager agentPluginManager)
    {
        _agentPluginManager = agentPluginManager;
    }

    public bool RequiresHostAccess(string pluginName) =>
        _agentPluginManager.GetPluginDefinition(pluginName)?.RequiresHostAccess == true;

    public async Task<bool> IsGrantedForUserAsync(Guid userId)
    {
        var permissionManager = LazyServiceProvider.LazyGetRequiredService<IPermissionManager>();
        var grant = await permissionManager.GetAsync(
            OmniAgentPermissions.AgentHostAccess,
            UserPermissionValueProvider.ProviderName,
            userId.ToString()
        );

        return grant.IsGranted;
    }

    public bool IntroducesHostAccess(AgentUpsertDto input, Agent entity) =>
        input.Plugins.Any(x => x.IsEnabled && RequiresHostAccess(x.PluginName) && !IsEnabledOn(entity, x.PluginName))
        || input.McpServers.Any(x => x.TransportType == AgentMcpTransportType.Stdio && !IsUnchangedStdio(x, entity.McpServers));

    public void EnsureMcpServersAllowed(IEnumerable<AgentMcpServerUpsertDto> input, ICollection<AgentMcpServer> existing)
    {
        if (input.Any(x => x.TransportType == AgentMcpTransportType.Stdio && !IsUnchangedStdio(x, existing)))
        {
            throw new UserFriendlyException(L["AgentStdioMcpHostAccessRequired"]);
        }
    }

    public bool ApplyRestrictedPlugin(
        AgentPluginDefinition definition,
        AgentPluginUpsertDto input,
        AgentPlugin? existing)
    {
        if (!definition.RequiresHostAccess)
        {
            return false;
        }

        if (input.IsEnabled && existing is not { IsEnabled: true })
        {
            var stringLocalizerFactory = LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

            throw new UserFriendlyException(L["AgentHostAccessRequired", definition.DisplayName.Localize(stringLocalizerFactory)]);
        }

        existing?.IsEnabled = input.IsEnabled;

        return true;
    }

    public void EnsureTemplateAllowed(LibraryAutomation template)
    {
        if (template.Plugins.Any(x => RequiresHostAccess(x.PluginName))
            || template.McpServers.Any(x => x.TransportType == AgentMcpTransportType.Stdio))
        {
            throw new UserFriendlyException(L["LibraryAutomationHostAccessRequired"]);
        }
    }

    public void RemoveHostAccess(AgentDto agent)
    {
        agent.Plugins.RemoveAll(x => RequiresHostAccess(x.PluginName));
        agent.McpServers.RemoveAll(x => x.TransportType == AgentMcpTransportType.Stdio);
    }

    private static bool IsEnabledOn(Agent entity, string pluginName) =>
        entity.Plugins.Any(x => x.IsEnabled && x.PluginName == pluginName);

    private static bool IsUnchangedStdio(AgentMcpServerUpsertDto input, IEnumerable<AgentMcpServer> existing) =>
        input.Id.HasValue
        && existing.Any(
            x => x.Id == input.Id.Value
                 && x.TransportType == AgentMcpTransportType.Stdio
                 && x.Endpoint == input.Endpoint
        );
}