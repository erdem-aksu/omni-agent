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
            allowedUpdates: [UpdateType.CallbackQuery],
            cancellationToken: cancellationToken
        );

        if (updates.Length > 0)
        {
            _state.SetOffset(_token, updates[^1].Id + 1);
        }

        return updates
            .Where(x => x.CallbackQuery != null)
            .Select(x => ToResponse(x.CallbackQuery!))
            .ToList();
    }

    public async Task AnswerAsync(ApprovalChannelResponse response, ApprovalChannelOutcome outcome, CancellationToken cancellationToken)
    {
        var text = outcome switch
        {
            ApprovalChannelOutcome.Approved => _localizer["ApprovalMessageApproved"],
            ApprovalChannelOutcome.Rejected => _localizer["ApprovalMessageRejected"],
            ApprovalChannelOutcome.AnswerRequired => _localizer["ApprovalMessageAnswerFromWeb"],
            ApprovalChannelOutcome.Refused => _localizer["ApprovalMessageDenied"]
        };

        await _client.AnswerCallbackQuery(response.ReplyToken, text, cancellationToken: cancellationToken);

        if (outcome is ApprovalChannelOutcome.Approved or ApprovalChannelOutcome.Rejected
            && response.RecipientId != null
            && response.ExternalMessageId != null)
        {
            await _client.EditMessageText(
                long.Parse(response.RecipientId, CultureInfo.InvariantCulture),
                int.Parse(response.ExternalMessageId, CultureInfo.InvariantCulture),
                text,
                cancellationToken: cancellationToken
            );
        }
    }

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
}