using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.Settings;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace OmniAgent.Agents.Approvals;

public class ApprovalChannelManager : ITransientDependency
{
    private readonly AgentPluginManager _agentPluginManager;
    private readonly ISettingManager _settingManager;
    private readonly IRepository<Setting, Guid> _settingRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly ILogger<ApprovalChannelManager> _logger;

    public IReadOnlyList<IApprovalChannel> Channels { get; }

    public ApprovalChannelManager(
        IEnumerable<IApprovalChannel> channels,
        AgentPluginManager agentPluginManager,
        ISettingManager settingManager,
        IRepository<Setting, Guid> settingRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IStringLocalizer<OmniAgentResource> localizer,
        ILogger<ApprovalChannelManager> logger)
    {
        _agentPluginManager = agentPluginManager;
        _settingManager = settingManager;
        _settingRepository = settingRepository;
        _agentPluginRepository = agentPluginRepository;
        _localizer = localizer;
        _logger = logger;

        Channels = [.. channels.Where(x => agentPluginManager.GetPluginDefinition(x.Name)?.ApprovalChannelFields.Count > 0)];
    }

    public async Task<ApprovalChannelAccount?> FindAsync(IApprovalChannel channel, Guid ownerUserId, Guid? tenantId)
    {
        if (await AreUserChannelsAllowedAsync()
            && await FindAsync(channel, UserSettingValueProvider.ProviderName, ownerUserId.ToString()) is { } userAccount)
        {
            return userAccount;
        }

        if (tenantId.HasValue
            && await FindAsync(channel, TenantSettingValueProvider.ProviderName, tenantId.Value.ToString()) is { } tenantAccount)
        {
            return tenantAccount;
        }

        return await FindAsync(channel, GlobalSettingValueProvider.ProviderName, providerKey: null);
    }

    public async Task<List<ApprovalChannelAccount>> GetListAsync()
    {
        var userChannelsAllowed = await AreUserChannelsAllowedAsync();
        var accounts = new List<ApprovalChannelAccount>();

        foreach (var channel in Channels)
        {
            var configuredAccounts = await GetConfiguredAsync(channel, userChannelsAllowed);

            if (configuredAccounts.Count == 0)
            {
                continue;
            }

            var agentAccountIds = await GetAgentAccountIdsAsync(channel);

            foreach (var account in configuredAccounts.DistinctBy(x => x.Key))
            {
                if (agentAccountIds.Contains(account.AccountId))
                {
                    _logger.LogWarning("An approval account on {Channel} is disabled because an agent uses it too", channel.Name);
                    continue;
                }

                accounts.Add(account);
            }
        }

        return accounts;
    }

    public async Task CheckSettingsAsync(SettingValueDictionary input, string providerName)
    {
        foreach (var channel in Channels)
        {
            var settings = await GetSettingsAsync(channel, providerName, providerKey: null);
            var isChanged = false;

            foreach (var field in GetFields(channel))
            {
                var value = input.GetValueOrDefaultAs<string>(OmniAgentSettings.Approval.GetChannelFieldName(channel.Name, field));

                if (!string.IsNullOrEmpty(value))
                {
                    settings[field] = value;
                    isChanged = true;
                }
            }

            if (!isChanged)
            {
                continue;
            }

            var accountId = channel.GetAccountId(settings)
                            ?? throw new UserFriendlyException(_localizer["ApprovalChannelSettingsInvalid", channel.Name]);

            if ((await GetAgentAccountIdsAsync(channel)).Contains(accountId))
            {
                throw new UserFriendlyException(_localizer["ApprovalChannelAccountInUse"]);
            }
        }
    }

    public async Task CheckPluginAsync(string pluginName, AgentPluginConfigurationDictionary configuration)
    {
        if (Channels.FirstOrDefault(x => x.Name == pluginName) is { } channel
            && channel.GetAccountId(configuration) is { } accountId
            && (await GetConfiguredAsync(channel, includeUsers: true)).Exists(x => x.AccountId == accountId))
        {
            throw new UserFriendlyException(_localizer["ApprovalChannelAccountInUse"]);
        }
    }

    private async Task<bool> AreUserChannelsAllowedAsync() =>
        bool.TryParse(await _settingManager.GetOrNullGlobalAsync(OmniAgentSettings.Approval.AllowUserChannels), out var allowed) && allowed;

    private List<string> GetFields(IApprovalChannel channel) =>
        _agentPluginManager.GetPluginDefinition(channel.Name)!.ApprovalChannelFields;

    private async Task<List<ApprovalChannelAccount>> GetConfiguredAsync(IApprovalChannel channel, bool includeUsers)
    {
        var names = GetFields(channel).ConvertAll(x => OmniAgentSettings.Approval.GetChannelFieldName(channel.Name, x));
        var places = (await _settingRepository.GetListAsync(x => names.Contains(x.Name)))
            .Where(x => includeUsers || x.ProviderName != UserSettingValueProvider.ProviderName)
            .Select(x => (x.ProviderName, x.ProviderKey))
            .Distinct();

        var accounts = new List<ApprovalChannelAccount>();

        foreach (var (providerName, providerKey) in places)
        {
            if (await FindAsync(channel, providerName!, providerKey) is { } account)
            {
                accounts.Add(account);
            }
        }

        return accounts;
    }

    private async Task<ApprovalChannelAccount?> FindAsync(IApprovalChannel channel, string providerName, string? providerKey)
    {
        var settings = await GetSettingsAsync(channel, providerName, providerKey);

        return channel.GetAccountId(settings) is { } accountId
            ? new ApprovalChannelAccount(channel, settings, accountId)
            : null;
    }

    private async Task<AgentPluginConfigurationDictionary> GetSettingsAsync(
        IApprovalChannel channel,
        string providerName,
        string? providerKey)
    {
        var settings = new AgentPluginConfigurationDictionary();

        foreach (var field in GetFields(channel))
        {
            var name = OmniAgentSettings.Approval.GetChannelFieldName(channel.Name, field);
            var value = await _settingManager.GetOrNullAsync(name, providerName, providerKey, fallback: false);

            if (!string.IsNullOrWhiteSpace(value))
            {
                settings[field] = value.Trim();
            }
        }

        return settings;
    }

    private async Task<HashSet<string>> GetAgentAccountIdsAsync(IApprovalChannel channel)
    {
        var fieldDefinitions = _agentPluginManager.GetPluginDefinition(channel.Name)!.FieldDefinitions;

        return (await _agentPluginRepository.GetListAsync(x => x.PluginName == channel.Name))
            .Select(x => channel.GetAccountId(_agentPluginManager.DecryptConfiguration(x.Configuration, fieldDefinitions)))
            .OfType<string>()
            .ToHashSet();
    }
}