using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using Telegram.Bot;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Approvals;

[ExposeServices(typeof(IApprovalChannel))]
public partial class TelegramApprovalChannel : IApprovalChannel, ITransientDependency
{
    public const string ChannelName = "Telegram";
    public const string BotTokenField = "BotToken";
    public const string HttpClientName = "TelegramApproval";

    private readonly TelegramApprovalState _state;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public TelegramApprovalChannel(
        TelegramApprovalState state,
        IHttpClientFactory httpClientFactory,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _state = state;
        _httpClientFactory = httpClientFactory;
        _localizer = localizer;
    }

    public string Name => ChannelName;

    public ILocalizableString UserIdLabel => L("TelegramUserId");

    public ILocalizableString RecipientIdLabel => L("TelegramChatId");

    public ILocalizableString? ApproversHelp => L("TelegramApproversHelp");

    [GeneratedRegex(@"^([0-9]+):[A-Za-z0-9_-]{30,}\z")]
    private static partial Regex BotTokenPattern();

    // User ids are positive. Group chat ids are negative.
    public bool IsValidApprover(string userId, string recipientId) =>
        long.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var user)
        && user > 0
        && long.TryParse(recipientId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var chat)
        && chat != 0;

    public string? GetAccountId(AgentPluginConfigurationDictionary settings) =>
        BotTokenPattern().Match(settings.GetValueOrDefaultAs<string>(BotTokenField)?.Trim() ?? string.Empty) is { Success: true } match
            ? match.Groups[1].Value
            : null;

    public IApprovalChannelSession Open(AgentPluginConfigurationDictionary settings)
    {
        var token = settings.GetValue<string>(BotTokenField);

        return new TelegramApprovalChannelSession(
            new TelegramBotClient(token, _httpClientFactory.CreateClient(HttpClientName)),
            token,
            _state,
            _localizer
        );
    }

    private static LocalizableString L(string name) => LocalizableString.Create<OmniAgentResource>(name);
}