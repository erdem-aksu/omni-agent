using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentSlackPlugin : IAgentPlugin
{
    string AppToken { get; }

    string BotToken { get; }

    Task SendMessageAsync(string channel, string text, string? threadTs = null);

    Task UploadFileAsync(string fileName, byte[] fileData, string channel, string? threadTs = null);

    Task DeleteMessageAsync(string timestamp, string channel);

    Task<Dictionary<string, string>> GetChannelInfoAsync(string channelId);

    Task<Dictionary<string, string>> GetUserInfoAsync(string userId);

    Task<List<Dictionary<string, string>>> GetChannelMessagesAsync(string channelId, int limit = 10);

    Task InviteUserToChannelAsync(string channelId, string userId);

    Task<string> CreateChannelAsync(string channelName, bool isPrivate = false);

    Task JoinChannelAsync(string channelId);

    Task LeaveChannelAsync(string channelId);
}