using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentPluginAppService : OmniAgentAppService, IAgentPluginAppService
{
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly AgentPluginManager _agentPluginManager;

    public AgentPluginAppService(
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        AgentPluginManager agentPluginManager)
    {
        _agentPluginRepository = agentPluginRepository;
        _agentPluginManager = agentPluginManager;
    }

    private async Task<AgentPluginDefinition> GetUiActionPluginDefinitionAsync(ExecutePluginUiActionDto input)
    {
        var pluginDefinition = _agentPluginManager.GetPluginDefinition(input.PluginName)
                               ?? throw new UserFriendlyException(L["Validation:PluginNotFound", input.PluginName]);

        if (pluginDefinition.RequiresHostAccess && !await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.AgentHostAccess))
        {
            throw new UserFriendlyException(L["AgentHostAccessRequired", pluginDefinition.DisplayName.Localize(StringLocalizerFactory)]);
        }

        return pluginDefinition;
    }

    private async Task<AgentPluginConfigurationDictionary> ExtractPluginConfigurationAsync(
        ExecutePluginUiActionDto input,
        AgentPluginDefinition pluginDefinition)
    {
        var configuration = new AgentPluginConfigurationDictionary();
        foreach (var kvp in input.Configuration)
        {
            configuration[kvp.Key] = kvp.Value;
        }

        if (!input.PluginId.HasValue)
        {
            return configuration;
        }

        var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var agentPlugin = await AsyncExecuter.FirstOrDefaultAsync(
                              (await _agentPluginRepository.GetQueryableAsync())
                              .AsNoTracking()
                              .Where(
                                  x => x.Id == input.PluginId.Value
                                       && x.PluginName == pluginDefinition.Name
                                       && (canManageAgents || x.Agent.UserId == userId)
                              )
                          )
                          ?? throw new EntityNotFoundException(typeof(AgentPlugin), input.PluginId.Value);

        var decryptedConfig = _agentPluginManager.DecryptConfiguration(agentPlugin.Configuration, pluginDefinition.FieldDefinitions);

        foreach (var field in pluginDefinition.FieldDefinitions.Where(f => f.IsEncrypted || f.IsHiddenToClients))
        {
            if (configuration.GetValueOrDefault(field.Name) is null or ""
                && decryptedConfig.GetValueOrDefault(field.Name) is { } dbVal)
            {
                configuration[field.Name] = dbVal;
            }
        }

        return configuration;
    }

    [Authorize]
    public async Task<ExecutePluginUiActionResultDto> ExecutePluginUiActionAsync(ExecutePluginUiActionDto input)
    {
        var pluginDefinition = await GetUiActionPluginDefinitionAsync(input);

        var uiAction = pluginDefinition.UiActionDefinitions
            .FirstOrDefault(a => a is { Type: PluginUiActionType.Action } && a.Name == input.ActionName);

        if (uiAction?.ActionFactory == null)
        {
            throw new UserFriendlyException(L["Validation:PluginNotFound", input.ActionName]);
        }

        var pluginInstance = (IAgentKernelPlugin) LazyServiceProvider.LazyGetRequiredService(pluginDefinition.PluginType);

        var executionConfiguration = await ExtractPluginConfigurationAsync(input, pluginDefinition);
        var snapshot = executionConfiguration.ToDictionary(k => k.Key, v => v.Value);

        await pluginInstance.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = executionConfiguration,
                Definition = pluginDefinition
            }
        );

        var message = await uiAction.ActionFactory(pluginInstance);

        foreach (var kvp in executionConfiguration)
        {
            if (!snapshot.TryGetValue(kvp.Key, out var originalValue) || !Equals(originalValue, kvp.Value))
            {
                input.Configuration[kvp.Key] = kvp.Value;
            }
        }

        return new ExecutePluginUiActionResultDto
        {
            Configuration = input.Configuration,
            Message = message
        };
    }

    [Authorize]
    public async Task<string?> GetPluginRedirectUrlAsync(ExecutePluginUiActionDto input)
    {
        var pluginDefinition = await GetUiActionPluginDefinitionAsync(input);

        var uiAction = pluginDefinition.UiActionDefinitions
            .FirstOrDefault(a => a is { Type: PluginUiActionType.Redirect } && a.Name == input.ActionName);

        if (uiAction?.UrlFactory == null)
        {
            throw new UserFriendlyException(L["Validation:PluginNotFound", input.ActionName]);
        }

        var pluginInstance = (IAgentKernelPlugin) LazyServiceProvider.LazyGetRequiredService(pluginDefinition.PluginType);

        var configuration = await ExtractPluginConfigurationAsync(input, pluginDefinition);

        await pluginInstance.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = configuration,
                Definition = pluginDefinition
            }
        );

        return await uiAction.UrlFactory(pluginInstance);
    }
}