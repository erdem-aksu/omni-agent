using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentTelegramPlugin : IAgentPlugin
{
    string BotToken { get; }

    public bool AllowPrivateMessages { get; }

    public List<string> AllowedGroups { get; }

    public List<string> AllowedUsers { get; }

    Task SendMessageAsync(long chatId, string text, int? replyToMessageId = null, string parseMode = "none");

    Task SendMediaAsync(long chatId, string mediaSource, string mediaSourceType, string mediaType, string? fileName = null, string? caption = null, int? replyToMessageId = null, string parseMode = "none");

    Task SendMediaStreamAsync(long chatId, byte[] mediaBytes, string mediaType, string? fileName = null, string? caption = null, int? replyToMessageId = null, string parseMode = "none");

    Task SendChatActionAsync(long chatId, string action);

    Task<string> BanUserAsync(long chatId, long userId, string reason, string? userMention = null);

    Task<string> KickUserAsync(long chatId, long userId, string reason, string? userMention = null);

    Task<string> MuteUserAsync(long chatId, long userId, int minutes, string reason, string? userMention = null);

    Task<string> DeleteMessageAsync(long chatId, long messageId, string reason, string? userMention = null);

    Task<string> WarnUserAsync(long chatId, long userId, string message, string reason, string parseMode = "none", string? userMention = null);

    Task<Dictionary<string, string>> GetChatInfoAsync(long chatId);

    Task<Dictionary<string, string>> GetUserInfoAsync(long userId);

    Task<List<Dictionary<string, string>>> GetChatMembersAsync(long chatId);

    Task PinMessageAsync(long chatId, long messageId);

    Task UnpinMessageAsync(long chatId, long messageId);

    Task LeaveChatAsync(long chatId);
}