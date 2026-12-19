using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentDiscordPlugin : IAgentPlugin
{
    string BotToken { get; }

    bool AllowPrivateMessages { get; }

    List<string> AllowedGuilds { get; }

    List<string> AllowedChannels { get; }

    List<string> AllowedUsers { get; }

    Task SendMessageAsync(ulong channelId, string text, ulong? replyToMessageId = null);

    Task<string> BanUserAsync(ulong guildId, ulong userId, string reason);

    Task<string> KickUserAsync(ulong guildId, ulong userId, string reason);

    Task<string> MuteUserAsync(ulong guildId, ulong userId, int minutes, string reason);

    Task<string> DeleteMessageAsync(ulong guildId, ulong channelId, ulong messageId, string reason);

    Task<string> WarnUserAsync(ulong guildId, ulong channelId, ulong userId, string message, string reason);

    Task<List<Dictionary<string, string>>> GetChannelMessagesAsync(ulong channelId, int limit = 10);

    Task<Dictionary<string, string>> GetUserInfoAsync(ulong userId);

    Task<ulong> CreateChannelAsync(ulong guildId, string channelName, string channelType = "text");

    Task AddRoleAsync(ulong userId, ulong roleId);

    Task RemoveRoleAsync(ulong userId, ulong roleId);
}