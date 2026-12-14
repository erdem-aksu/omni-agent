using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.Settings;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Localization;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

/// <summary>
/// One cycle of the server side approval bot. Agents never see the bot token, so they can neither
/// receive nor fabricate the button presses read here.
/// </summary>
public class TelegramApprovalProcessor : ITransientDependency
{
    public const string HttpClientName = "TelegramApproval";

    private const string CallbackPrefix = "oa";
    private const int MaxMessagesPerCycle = 20;
    private const int PollTimeoutSeconds = 5;

    private static readonly string[] KnownActions = ["Delete", "Move", "Overwrite", "Run"];

    private readonly IRepository<ApprovalRequest, Guid> _approvalRequestRepository;
    private readonly IRepository<ApprovalTelegramMessage, Guid> _messageRepository;
    private readonly IRepository<AgentApprover, Guid> _approverRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly ApprovalDecisionManager _decisionManager;
    private readonly TelegramApprovalBotManager _botManager;
    private readonly TelegramApprovalState _state;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ISettingProvider _settingProvider;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly IConfiguration _configuration;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;
    private readonly ILogger<TelegramApprovalProcessor> _logger;

    public TelegramApprovalProcessor(
        IRepository<ApprovalRequest, Guid> approvalRequestRepository,
        IRepository<ApprovalTelegramMessage, Guid> messageRepository,
        IRepository<AgentApprover, Guid> approverRepository,
        IRepository<Agent, Guid> agentRepository,
        ApprovalDecisionManager decisionManager,
        TelegramApprovalBotManager botManager,
        TelegramApprovalState state,
        AgentPluginManager agentPluginManager,
        IHttpClientFactory httpClientFactory,
        IUnitOfWorkManager unitOfWorkManager,
        ISettingProvider settingProvider,
        IStringLocalizer<OmniAgentResource> localizer,
        IConfiguration configuration,
        IGuidGenerator guidGenerator,
        IClock clock,
        ILogger<TelegramApprovalProcessor> logger)
    {
        _approvalRequestRepository = approvalRequestRepository;
        _messageRepository = messageRepository;
        _approverRepository = approverRepository;
        _agentRepository = agentRepository;
        _decisionManager = decisionManager;
        _botManager = botManager;
        _state = state;
        _agentPluginManager = agentPluginManager;
        _httpClientFactory = httpClientFactory;
        _unitOfWorkManager = unitOfWorkManager;
        _settingProvider = settingProvider;
        _localizer = localizer;
        _configuration = configuration;
        _guidGenerator = guidGenerator;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Returns false when the bot is not configured or must not be used.
    /// </summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        string? token;
        string? language;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            token = await _botManager.GetTokenAsync();

            if (token == null)
            {
                return false;
            }

            if (await _botManager.IsUsedByAgentAsync(token))
            {
                _logger.LogWarning("The Telegram approval bot is disabled because an agent uses the same bot");
                return false;
            }

            language = await _settingProvider.GetOrNullAsync(OmniAgentSettings.Localization.DefaultLanguage);
            await unitOfWork.CompleteAsync(cancellationToken);
        }

        using var culture = CultureHelper.Use(string.IsNullOrWhiteSpace(language) ? "en" : language);

        var client = new TelegramBotClient(token, _httpClientFactory.CreateClient(HttpClientName), cancellationToken);

        await SendPendingAsync(client, cancellationToken);

        var updates = await client.GetUpdates(
            _state.GetOffset(token),
            timeout: PollTimeoutSeconds,
            allowedUpdates: [UpdateType.CallbackQuery],
            cancellationToken: cancellationToken
        );

        foreach (var update in updates)
        {
            _state.SetOffset(token, update.Id + 1);

            if (update.CallbackQuery != null)
            {
                await HandleCallbackAsync(client, update.CallbackQuery, cancellationToken);
            }
        }

        return true;
    }

    private async Task SendPendingAsync(TelegramBotClient client, CancellationToken cancellationToken)
    {
        var outbox = await GetOutboxAsync();

        foreach (var (request, agentName, chatId) in outbox)
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

            var message = new ApprovalTelegramMessage(_guidGenerator.Create())
            {
                ApprovalRequestId = request.Id,
                AgentId = request.AgentId!.Value,
                NonceHash = Hash(nonce),
                ChatId = chatId
            };

            await SaveAsync(() => _messageRepository.InsertAsync(message));

            try
            {
                var sent = await client.SendMessage(
                    chatId,
                    BuildText(request, agentName),
                    replyMarkup: new InlineKeyboardMarkup(
                        InlineKeyboardButton.WithCallbackData(_localizer["Approve"], $"{CallbackPrefix}:{nonce}:y"),
                        InlineKeyboardButton.WithCallbackData(_localizer["Reject"], $"{CallbackPrefix}:{nonce}:n")
                    ),
                    cancellationToken: cancellationToken
                );

                message.MessageId = sent.Id;
                await SaveAsync(() => _messageRepository.UpdateAsync(message));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Only the type is logged: request errors can carry the bot token in their details.
                _logger.LogWarning("Could not send a Telegram approval message: {Error}", ex.GetType().Name);
                await SaveAsync(() => _messageRepository.DeleteAsync(message.Id));
            }
        }
    }

    private async Task<List<(ApprovalRequest Request, string AgentName, long ChatId)>> GetOutboxAsync()
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var now = _clock.Now;
        var approvers = await _approverRepository.GetListAsync();

        if (approvers.Count == 0)
        {
            return [];
        }

        var chats = approvers.ToLookup(x => x.AgentId, x => x.TelegramChatId);
        var agentIds = chats.Select(x => x.Key).ToList();
        var agentNames = (await _agentRepository.GetListAsync(x => agentIds.Contains(x.Id)))
            .ToDictionary(x => x.Id, x => x.Name);

        var requests = await _approvalRequestRepository.GetListAsync(
            x => x.Status == ApprovalRequestStatus.Pending
                 && x.ExpiresAtUtc > now
                 && x.AgentId != null
                 && agentIds.Contains(x.AgentId.Value)
        );

        var requestIds = requests.Select(x => x.Id).ToList();
        var sent = (await _messageRepository.GetListAsync(x => requestIds.Contains(x.ApprovalRequestId)))
            .Select(x => (x.ApprovalRequestId, x.ChatId))
            .ToHashSet();

        var outbox = requests
            .Where(x => agentNames.ContainsKey(x.AgentId!.Value))
            .OrderBy(x => x.RequestedAtUtc)
            .SelectMany(
                x => chats[x.AgentId!.Value]
                    .Distinct()
                    .Where(chatId => !sent.Contains((x.Id, chatId)))
                    .Select(chatId => (x, agentNames[x.AgentId!.Value], chatId))
            )
            .Take(MaxMessagesPerCycle)
            .ToList();

        await unitOfWork.CompleteAsync();

        return outbox;
    }

    // Never includes the action's arguments. The verb and plugin name come from the agent, so only known values pass.
    private string BuildText(ApprovalRequest request, string agentName)
    {
        var verb = request.Action.Split(' ', 2)[0];
        var pluginName = request.PluginName == null
            ? null
            : _agentPluginManager.GetPluginDefinition(request.PluginName)?.Name;

        var text = new StringBuilder()
            .AppendLine(_localizer["TelegramApprovalTitle"])
            .AppendLine(_localizer["TelegramApprovalAgent", agentName])
            .AppendLine(_localizer["TelegramApprovalPlugin", pluginName ?? "-"])
            .AppendLine(_localizer["TelegramApprovalKind", KnownActions.Contains(verb) ? verb : "-"])
            .AppendLine(_localizer["TelegramApprovalExpires", request.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm:ss")])
            .Append(_localizer["TelegramApprovalDetails"]);

        var selfUrl = _configuration["App:SelfUrl"];

        if (!string.IsNullOrWhiteSpace(selfUrl))
        {
            text.AppendLine().Append($"{selfUrl.TrimEnd('/')}/approvals");
        }

        return text.ToString();
    }

    private async Task HandleCallbackAsync(
        TelegramBotClient client,
        CallbackQuery callback,
        CancellationToken cancellationToken)
    {
        var approved = await TryDecideAsync(callback);

        try
        {
            // Every refusal gets the same answer, so a stranger learns nothing about the request.
            var text = approved switch
            {
                true => _localizer["TelegramApprovalApproved"],
                false => _localizer["TelegramApprovalRejected"],
                null => _localizer["TelegramApprovalDenied"]
            };

            await client.AnswerCallbackQuery(callback.Id, text, cancellationToken: cancellationToken);

            if (approved != null && callback.Message != null)
            {
                await client.EditMessageText(
                    callback.Message.Chat.Id,
                    callback.Message.Id,
                    text,
                    cancellationToken: cancellationToken
                );
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Could not answer a Telegram approval button: {Error}", ex.GetType().Name);
        }
    }

    // Returns the saved decision, or null when the press was refused.
    private async Task<bool?> TryDecideAsync(CallbackQuery callback)
    {
        var parts = callback.Data?.Split(':');

        if (parts is not [CallbackPrefix, var nonce, "y" or "n"]
            || callback.Message == null
            || callback.From.IsBot)
        {
            return null;
        }

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var nonceHash = Hash(nonce);
        var chatId = callback.Message.Chat.Id;
        var userId = callback.From.Id;
        var message = await _messageRepository.FindAsync(x => x.NonceHash == nonceHash);

        if (message == null || message.ChatId != chatId || message.MessageId != callback.Message.Id)
        {
            return null;
        }

        var request = await _decisionManager.FindAsync(x => x.Id == message.ApprovalRequestId);

        if (request == null
            || request.AgentId != message.AgentId
            || !await _agentRepository.AnyAsync(x => x.Id == message.AgentId)
            || !await _approverRepository.AnyAsync(
                x => x.AgentId == message.AgentId && x.TelegramUserId == userId && x.TelegramChatId == chatId
            ))
        {
            _logger.LogWarning("Refused a Telegram approval button press from user {UserId}", userId);
            return null;
        }

        var approved = parts[2] == "y";
        var decided = await _decisionManager.TryDecideAsync(request, approved, null, $"telegram:{userId}");

        await unitOfWork.CompleteAsync();

        return decided ? approved : null;
    }

    private async Task SaveAsync(Func<Task> change)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);
        await change();
        await unitOfWork.CompleteAsync();
    }

    private static string Hash(string nonce) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(nonce)));
}