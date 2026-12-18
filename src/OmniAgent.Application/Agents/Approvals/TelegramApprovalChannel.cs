using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using Telegram.Bot;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Approvals;

[ExposeServices(typeof(IApprovalChannel), typeof(TelegramApprovalChannel))]
public partial class TelegramApprovalChannel : IApprovalChannel, ITransientDependency
{
    public const string ChannelName = "Telegram";
    public const string BotTokenSetting = "BotToken";
    public const string HttpClientName = "TelegramApproval";

    private const string TelegramPluginName = "Telegram";

    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly ApprovalChannelSettingManager _settingManager;
    private readonly TelegramApprovalState _state;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly ILogger<TelegramApprovalChannel> _logger;

    public TelegramApprovalChannel(
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        AgentPluginManager agentPluginManager,
        ApprovalChannelSettingManager settingManager,
        TelegramApprovalState state,
        IHttpClientFactory httpClientFactory,
        IStringLocalizer<OmniAgentResource> localizer,
        ILogger<TelegramApprovalChannel> logger)
    {
        _agentPluginRepository = agentPluginRepository;
        _agentPluginManager = agentPluginManager;
        _settingManager = settingManager;
        _state = state;
        _httpClientFactory = httpClientFactory;
        _localizer = localizer;
        _logger = logger;
    }

    public string Name => ChannelName;

    public ILocalizableString DisplayName => L("ApprovalChannel:Telegram");

    public ILocalizableString? Description => L("TelegramApprovalsHelp");

    public ILocalizableString UserIdLabel => L("TelegramUserId");

    public ILocalizableString RecipientIdLabel => L("TelegramChatId");

    public ILocalizableString? ApproversHelp => L("TelegramApproversHelp");

    public IReadOnlyList<ApprovalChannelSettingDefinition> Settings { get; } =
        [new(BotTokenSetting, L("TelegramBotToken"), IsSecret: true)];

    [GeneratedRegex(@"^\d+:[A-Za-z0-9_-]{30,}$")]
    private static partial Regex BotTokenPattern();

    // Tokens of the same bot share the numeric prefix, also after the secret part has been rotated.
    private static bool IsSameBot(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && left.Trim().Split(':')[0] == right.Trim().Split(':')[0];

    public async Task<bool> IsApprovalBotAsync(string? token) =>
        IsSameBot(token, await _settingManager.GetOrNullAsync(ChannelName, BotTokenSetting));

    public async Task ValidateSettingsAsync(IReadOnlyDictionary<string, string> values)
    {
        var token = values.GetValueOrDefault(BotTokenSetting);

        if (token == null || !BotTokenPattern().IsMatch(token))
        {
            throw new UserFriendlyException(_localizer["TelegramApprovalBotTokenInvalid"]);
        }

        if (await IsUsedByAgentAsync(token))
        {
            throw new UserFriendlyException(_localizer["TelegramApprovalBotTokenInUse"]);
        }
    }

    // User ids are positive. Group chat ids are negative.
    public bool IsValidApprover(string userId, string recipientId) =>
        long.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var user)
        && user > 0
        && long.TryParse(recipientId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var chat)
        && chat != 0;

    public async Task<IApprovalChannelSession?> OpenAsync(
        IReadOnlyDictionary<string, string> settings,
        CancellationToken cancellationToken)
    {
        var token = settings.GetValueOrDefault(BotTokenSetting);

        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (await IsUsedByAgentAsync(token))
        {
            _logger.LogWarning("The Telegram approval bot is disabled because an agent uses the same bot");
            return null;
        }

        var client = new TelegramBotClient(token, _httpClientFactory.CreateClient(HttpClientName), cancellationToken);

        return new TelegramApprovalChannelSession(client, token, _state, _localizer);
    }

    private async Task<bool> IsUsedByAgentAsync(string token)
    {
        var definition = _agentPluginManager.GetPluginDefinition(TelegramPluginName);

        if (definition == null)
        {
            return false;
        }

        var plugins = await _agentPluginRepository.GetListAsync(x => x.PluginName == TelegramPluginName);

        return plugins.Any(
            plugin => IsSameBot(
                token,
                _agentPluginManager.DecryptConfiguration(plugin.Configuration, definition.FieldDefinitions)
                    .GetValueOrDefaultAs<string>("BotToken")
            )
        );
    }

    private static LocalizableString L(string name) => LocalizableString.Create<OmniAgentResource>(name);
}