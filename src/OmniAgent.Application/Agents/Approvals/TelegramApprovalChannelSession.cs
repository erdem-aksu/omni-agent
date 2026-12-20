using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace OmniAgent.Agents.Approvals;

public class TelegramApprovalChannelSession : IApprovalChannelSession
{
    private const string CallbackPrefix = "oa";
    private const int PollTimeoutSeconds = 5;

    private readonly TelegramBotClient _client;
    private readonly string _token;
    private readonly TelegramApprovalState _state;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public TelegramApprovalChannelSession(
        TelegramBotClient client,
        string token,
        TelegramApprovalState state,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _client = client;
        _token = token;
        _state = state;
        _localizer = localizer;
    }

    public async Task<string> SendAsync(ApprovalChannelMessage message, CancellationToken cancellationToken)
    {
        var text = new StringBuilder()
            .AppendLine(_localizer["ApprovalMessageTitle"])
            .AppendLine(_localizer["ApprovalMessageAgent", message.AgentName])
            .AppendLine(_localizer["ApprovalMessagePlugin", message.PluginName ?? "-"])
            .AppendLine(_localizer["ApprovalMessageKind", message.ActionKind ?? "-"])
            .AppendLine(_localizer["ApprovalMessageExpires", message.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm:ss")])
            .Append(_localizer["ApprovalMessageDetails"]);

        if (message.DetailsUrl != null)
        {
            text.AppendLine().Append(message.DetailsUrl);
        }

        var sent = await _client.SendMessage(
            long.Parse(message.RecipientId, CultureInfo.InvariantCulture),
            text.ToString(),
            replyMarkup: new InlineKeyboardMarkup(
                InlineKeyboardButton.WithCallbackData(_localizer["Approve"], $"{CallbackPrefix}:{message.Nonce}:y"),
                InlineKeyboardButton.WithCallbackData(_localizer["Reject"], $"{CallbackPrefix}:{message.Nonce}:n")
            ),
            cancellationToken: cancellationToken
        );

        return sent.Id.ToString(CultureInfo.InvariantCulture);
    }

    public async Task<IReadOnlyList<ApprovalChannelResponse>> ReceiveAsync(CancellationToken cancellationToken)
    {
        var updates = await _client.GetUpdates(
            _state.GetOffset(_token),
            timeout: PollTimeoutSeconds,
            allowedUpdates: [UpdateType.CallbackQuery, UpdateType.Message],
            cancellationToken: cancellationToken
        );

        if (updates.Length > 0)
        {
            _state.SetOffset(_token, updates[^1].Id + 1);
        }

        return updates
            .Select(ToResponse)
            .OfType<ApprovalChannelResponse>()
            .ToList();
    }

    public async Task AnswerAsync(ApprovalChannelResponse response, ApprovalChannelOutcome outcome, CancellationToken cancellationToken)
    {
        if (response.ReplyToken != null)
        {
            await _client.AnswerCallbackQuery(
                response.ReplyToken,
                GetOutcomeText(outcome),
                cancellationToken: cancellationToken
            );
        }

        if (outcome == ApprovalChannelOutcome.AnswerRequired)
        {
            await SendAnswerPromptAsync(response, cancellationToken);
        }
        else if ((response.Answer != null || outcome is ApprovalChannelOutcome.Approved or ApprovalChannelOutcome.Rejected)
                 && response.RecipientId != null
                 && response.ExternalMessageId != null)
        {
            await _client.EditMessageText(
                long.Parse(response.RecipientId, CultureInfo.InvariantCulture),
                int.Parse(response.ExternalMessageId, CultureInfo.InvariantCulture),
                GetOutcomeText(outcome),
                cancellationToken: cancellationToken
            );
        }
    }

    private async Task SendAnswerPromptAsync(ApprovalChannelResponse response, CancellationToken cancellationToken)
    {
        if (response.Nonce == null
            || response.UserId == null
            || response.RecipientId == null
            || response.ExternalMessageId == null)
        {
            return;
        }

        var chatId = long.Parse(response.RecipientId, CultureInfo.InvariantCulture);
        var sent = await _client.SendMessage(
            chatId,
            _localizer["ApprovalMessageAnswerPrompt"],
            replyMarkup: new ForceReplyMarkup(),
            cancellationToken: cancellationToken
        );

        _state.AddAnswerPrompt(
            _token,
            chatId,
            sent.Id,
            response.Nonce,
            response.ExternalMessageId,
            long.Parse(response.UserId, CultureInfo.InvariantCulture)
        );
    }

    private string GetOutcomeText(ApprovalChannelOutcome outcome) => outcome switch
    {
        ApprovalChannelOutcome.Approved => _localizer["ApprovalMessageApproved"],
        ApprovalChannelOutcome.Rejected => _localizer["ApprovalMessageRejected"],
        ApprovalChannelOutcome.AnswerRequired => _localizer["ApprovalMessageAnswerPrompt"],
        _ => _localizer["ApprovalMessageDenied"]
    };

    private ApprovalChannelResponse? ToResponse(Update update) => update switch
    {
        { CallbackQuery: { } callback } => ToResponse(callback),
        { Message: { } message } => ToResponse(message),
        _ => null
    };

    private static ApprovalChannelResponse ToResponse(CallbackQuery callback)
    {
        if (callback.Data?.Split(':') is not [CallbackPrefix, var nonce, var answer]
            || answer is not ("y" or "n")
            || callback.Message == null
            || callback.From.IsBot)
        {
            return new ApprovalChannelResponse { ReplyToken = callback.Id };
        }

        return new ApprovalChannelResponse
        {
            ReplyToken = callback.Id,
            Nonce = nonce,
            Approved = answer == "y",
            UserId = callback.From.Id.ToString(CultureInfo.InvariantCulture),
            RecipientId = callback.Message.Chat.Id.ToString(CultureInfo.InvariantCulture),
            ExternalMessageId = callback.Message.Id.ToString(CultureInfo.InvariantCulture)
        };
    }

    private ApprovalChannelResponse? ToResponse(Message message)
    {
        var from = message.From;
        var reply = message.ReplyToMessage;

        if (from is not { IsBot: false }
            || string.IsNullOrEmpty(message.Text)
            || reply == null
            || _state.TakeAnswerPrompt(_token, message.Chat.Id, reply.Id, from.Id) is not { } prompt)
        {
            return null;
        }

        return new ApprovalChannelResponse
        {
            Nonce = prompt.Nonce,
            Approved = true,
            Answer = message.Text,
            UserId = from.Id.ToString(CultureInfo.InvariantCulture),
            RecipientId = message.Chat.Id.ToString(CultureInfo.InvariantCulture),
            ExternalMessageId = prompt.ApprovalMessageId
        };
    }
}