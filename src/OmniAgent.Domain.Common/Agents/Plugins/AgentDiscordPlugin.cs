using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentDiscordPlugin : BaseAgentPlugin, IAgentDiscordPlugin, IAgentEventSourcePlugin
{
    public string BotToken => Configuration.GetValueOrDefaultAs<string>("BotToken") ?? string.Empty;
    public bool AllowPrivateMessages => Configuration.GetValueOrDefaultAs<bool>("AllowPrivateMessages");
    public List<string> AllowedGuilds => Configuration.GetValueOrDefaultAs<List<string>>("AllowedGuilds") ?? [];
    public List<string> AllowedChannels => Configuration.GetValueOrDefaultAs<List<string>>("AllowedChannels") ?? [];

    private DiscordSocketClient? _discordClient;
    private readonly SemaphoreSlim _messageSemaphore = new(10);

    public async Task SendMessageAsync(
        ulong channelId,
        string text,
        [Description("Optional message ID to reply to.")]
        ulong? replyToMessageId = null)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var channel = await _discordClient.GetChannelAsync(channelId);
        if (channel is not IMessageChannel messageChannel)
        {
            throw new Exception("Channel is not a message channel");
        }

        await messageChannel.SendMessageAsync(
            text,
            messageReference: replyToMessageId.HasValue ? new MessageReference(replyToMessageId.Value) : null
        );
    }

    public async Task<string> BanUserAsync(ulong guildId, ulong userId, string reason)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var guild = _discordClient.GetGuild(guildId);
        if (guild == null)
        {
            throw new Exception("Guild not found");
        }

        var user = guild.GetUser(userId);
        if (user == null)
        {
            throw new Exception("User not found in guild");
        }

        await guild.AddBanAsync(user, reason: reason);

        return $"{user.Mention} has been banned from the server\nReason: {reason}";
    }

    public async Task<string> KickUserAsync(ulong guildId, ulong userId, string reason)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var guild = _discordClient.GetGuild(guildId);
        if (guild == null)
        {
            throw new Exception("Guild not found");
        }

        var user = guild.GetUser(userId);
        if (user == null)
        {
            throw new Exception("User not found in guild");
        }

        await user.KickAsync(reason);

        return $"{user.Mention} has been kicked from the server\nReason: {reason}";
    }

    public async Task<string> MuteUserAsync(
        ulong guildId,
        ulong userId,
        [Description("The duration in minutes to mute the user (1-40320).")]
        int minutes,
        string reason)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        minutes = Math.Clamp(minutes, 1, 40320);

        var guild = _discordClient.GetGuild(guildId);
        if (guild == null)
        {
            throw new Exception("Guild not found");
        }

        var user = guild.GetUser(userId);
        if (user == null)
        {
            throw new Exception("User not found in guild");
        }

        var duration = TimeSpan.FromMinutes(minutes);
        await user.SetTimeOutAsync(duration, new RequestOptions { AuditLogReason = reason });

        return $"{user.Mention} has been muted for {minutes} minutes\nReason: {reason}";
    }

    public async Task<string> DeleteMessageAsync(ulong guildId, ulong channelId, ulong messageId, string reason)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var channel = await _discordClient.GetChannelAsync(channelId);
        if (channel is not IMessageChannel messageChannel)
        {
            throw new Exception("Channel is not a message channel");
        }

        await messageChannel.DeleteMessageAsync(messageId, new RequestOptions { AuditLogReason = reason });

        return $"Message has been deleted\nReason: {reason}";
    }

    public async Task<string> WarnUserAsync(
        ulong guildId,
        ulong channelId,
        ulong userId,
        [Description("The warning message text.")]
        string message,
        [Description("The reason for the warning.")]
        string reason)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var channel = await _discordClient.GetChannelAsync(channelId);
        if (channel is not IMessageChannel messageChannel)
        {
            throw new Exception("Channel is not a message channel");
        }

        var warningMessage = $"⚠️ **WARNING**: <@{userId}>, {message}";

        await messageChannel.SendMessageAsync(warningMessage);

        return $"<@{userId}> has been warned\nReason: {reason}";
    }

    public async Task<List<Dictionary<string, string>>> GetChannelMessagesAsync(ulong channelId, int limit = 10)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var channel = await _discordClient.GetChannelAsync(channelId);
        if (channel is not IMessageChannel messageChannel)
        {
            throw new Exception("Channel is not a message channel");
        }

        var messages = await messageChannel.GetMessagesAsync(limit).FlattenAsync();
        return messages.Select(
                m => new Dictionary<string, string>
                {
                    { "MessageId", m.Id.ToString() },
                    { "UserId", m.Author.Id.ToString() },
                    { "Username", m.Author.Username },
                    { "Content", m.Content },
                    { "Timestamp", m.Timestamp.UtcDateTime.ToString("o") }
                }
            )
            .ToList();
    }

    public async Task<Dictionary<string, string>> GetUserInfoAsync(ulong userId)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var user = await _discordClient.GetUserAsync(userId);
        return new Dictionary<string, string>
        {
            { "UserId", user.Id.ToString() },
            { "Username", user.Username },
            { "Discriminator", user.Discriminator },
            { "GlobalName", user.GlobalName ?? "" },
            { "IsBot", user.IsBot.ToString() },
            { "CreatedAt", user.CreatedAt.UtcDateTime.ToString("o") }
        };
    }

    public async Task<ulong> CreateChannelAsync(
        ulong guildId,
        string channelName,
        [Description("The type of channel: 'text' or 'voice'.")]
        string channelType = "text")
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var guild = _discordClient.GetGuild(guildId);
        if (guild == null)
        {
            throw new Exception("Guild not found");
        }

        IChannel channel;
        if (channelType.Equals("voice", StringComparison.InvariantCultureIgnoreCase))
        {
            channel = await guild.CreateVoiceChannelAsync(channelName);
        }
        else
        {
            channel = await guild.CreateTextChannelAsync(channelName);
        }

        return channel.Id;
    }

    public async Task AddRoleAsync(ulong userId, ulong roleId)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var user = await _discordClient.GetUserAsync(userId);
        if (user is SocketGuildUser guildUser)
        {
            var role = guildUser.Guild.GetRole(roleId);
            if (role != null)
            {
                await guildUser.AddRoleAsync(role);
            }
            else
            {
                throw new Exception("Role not found");
            }
        }
        else
        {
            throw new Exception("Cannot add role - user not in a guild");
        }
    }

    public async Task RemoveRoleAsync(ulong userId, ulong roleId)
    {
        if (_discordClient == null)
        {
            throw new InvalidOperationException("Discord client is not initialized");
        }

        var user = await _discordClient.GetUserAsync(userId);
        if (user is SocketGuildUser guildUser)
        {
            var role = guildUser.Guild.GetRole(roleId);
            if (role != null)
            {
                await guildUser.RemoveRoleAsync(role);
            }
            else
            {
                throw new Exception("Role not found");
            }
        }
        else
        {
            throw new Exception("Cannot remove role - user not in a guild");
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(SendMessageAsync, "SendMessage", "Sends a message to a Discord channel, optionally replying to a specific message"),
            Kernel.CreateFunctionFromMethod(BanUserAsync, "BanUser", "Bans a user from the server"),
            Kernel.CreateFunctionFromMethod(KickUserAsync, "KickUser", "Kicks a user from the server"),
            Kernel.CreateFunctionFromMethod(MuteUserAsync, "MuteUser", "Mutes a user for a specified duration"),
            Kernel.CreateFunctionFromMethod(DeleteMessageAsync, "DeleteMessage", "Deletes a message"),
            Kernel.CreateFunctionFromMethod(WarnUserAsync, "WarnUser", "Warns a user"),
            Kernel.CreateFunctionFromMethod(GetChannelMessagesAsync, "GetChannelMessages", "Gets recent messages from a Discord channel"),
            Kernel.CreateFunctionFromMethod(GetUserInfoAsync, "GetUserInfo", "Gets information about a Discord user"),
            Kernel.CreateFunctionFromMethod(CreateChannelAsync, "CreateChannel", "Creates a new Discord channel"),
            Kernel.CreateFunctionFromMethod(AddRoleAsync, "AddRole", "Adds a role to a user"),
            Kernel.CreateFunctionFromMethod(RemoveRoleAsync, "RemoveRole", "Removes a role from a user")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(BotToken))
        {
            throw new InvalidOperationException("BotToken is not configured");
        }

        _discordClient = new DiscordSocketClient();

        await _discordClient.LoginAsync(TokenType.Bot, BotToken);

        await _discordClient.StartAsync();

        _discordClient.MessageReceived += async message =>
        {
            if (message.Author.IsBot || message is not SocketUserMessage userMessage || string.IsNullOrWhiteSpace(userMessage.Content))
            {
                return;
            }

            if (message.Channel is IDMChannel && !AllowPrivateMessages)
            {
                return;
            }

            if (message.Channel is IGuildChannel guildChannel && AllowedGuilds.Count > 0 && !AllowedGuilds.Contains(guildChannel.GuildId.ToString()))
            {
                return;
            }

            if (AllowedChannels.Count > 0 && !AllowedChannels.Contains(message.Channel.Id.ToString()))
            {
                return;
            }

            if (!await _messageSemaphore.WaitAsync(0, cancellationToken))
            {
                return;
            }

            var bot = _discordClient.CurrentUser;

            var eventData = new Dictionary<string, string?>
            {
                { "BotId", bot.Id.ToString() },
                { "BotUsername", bot.Username },
                { "BotDiscriminator", bot.Discriminator },
                { "BotIsBot", bot.IsBot.ToString() },
                { "BotCreatedAt", bot.CreatedAt.UtcDateTime.ToString("o") },
                { "MessageId", message.Id.ToString() },
                { "ChannelId", message.Channel.Id.ToString() },
                { "ChannelName", message.Channel.Name },
                { "ChannelType", message.Channel is IGuildChannel ? "Guild" : "DM" },
                { "GuildId", (message.Channel as IGuildChannel)?.GuildId.ToString() },
                { "GuildName", (message.Channel as IGuildChannel)?.Guild.Name },
                { "ChannelTopic", (message.Channel as ITextChannel)?.Topic ?? "" },
                { "GuildIconUrl", (message.Channel as IGuildChannel)?.Guild?.IconUrl ?? "" },
                { "GuildOwnerId", (message.Channel as IGuildChannel)?.Guild?.OwnerId.ToString() },
                { "UserId", message.Author.Id.ToString() },
                { "Username", message.Author.Username },
                { "UserGlobalName", message.Author.GlobalName ?? "" },
                { "UserDiscriminator", message.Author.Discriminator },
                { "UserIsBot", message.Author.IsBot.ToString() },
                {
                    "UserIsAdmin",
                    ((message.Author as SocketGuildUser)?.GuildPermissions.Administrator == true
                     || (message.Author as SocketGuildUser)?.GuildPermissions.BanMembers == true
                     || ((message.Author as SocketGuildUser)?.Roles.Any(r => r.Permissions.Administrator || r.Permissions.BanMembers) ?? false))
                    .ToString()
                },
                { "UserAvatarUrl", message.Author.GetAvatarUrl() ?? "" },
                { "UserRoles", string.Join(",", (message.Author as SocketGuildUser)?.Roles.Select(r => r.Name) ?? []) },
                { "Content", userMessage.Content },
                { "MessageType", "Text" },
                { "Timestamp", message.Timestamp.UtcDateTime.ToString("o") },
                { "EditedTimestamp", userMessage.EditedTimestamp?.UtcDateTime.ToString("o") ?? "" },
                { "RepliedToMessageId", userMessage.ReferencedMessage?.Id.ToString() ?? "" },
                { "RepliedToUserId", userMessage.ReferencedMessage?.Author.Id.ToString() ?? "" },
                { "RepliedToUsername", userMessage.ReferencedMessage?.Author.Username ?? "" },
                { "RepliedToGlobalName", userMessage.ReferencedMessage?.Author.GlobalName ?? "" },
                { "RepliedToMessageType", userMessage.ReferencedMessage != null ? "Text" : "" },
                { "RepliedToMessageText", userMessage.ReferencedMessage?.Content ?? "" },
                { "RepliedToUserIsBot", userMessage.ReferencedMessage?.Author.IsBot.ToString() ?? "" },
                { "MentionedUsers", string.Join(",", userMessage.MentionedUsers.Select(u => $"{u.Username} ({u.Id})")) },
                { "MentionedRoles", string.Join(",", userMessage.MentionedRoles.Select(r => $"{r.Name} ({r.Id})")) },
                { "MentionedChannels", string.Join(",", userMessage.MentionedChannels.Select(c => $"{c.Name} ({c.Id})")) },
                { "Attachments", string.Join(",", userMessage.Attachments.Select(a => $"{a.Filename} ({a.Size} bytes, {a.ContentType}): {a.Url}")) },
                { "EmbedTitles", string.Join(",", userMessage.Embeds.Select(e => e.Title ?? "")) },
                { "EmbedDescriptions", string.Join(",", userMessage.Embeds.Select(e => e.Description ?? "")) },
                { "StickerNames", string.Join(",", userMessage.Stickers?.Select(s => s.Name) ?? []) },
                { "MessageReactionCounts", string.Join(",", userMessage.Reactions.Select(r => $"{r.Key.Name}:{r.Value.ReactionCount}")) }
            };

            try
            {
                await eventPublisher.PublishEventWithResponseAsync("DiscordMessageReceived", eventData, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    _messageSemaphore.Release();
                }
                catch
                {
                    // ignore
                }
            }
        };
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        if (_discordClient != null)
        {
            await _discordClient.LogoutAsync();
            await _discordClient.StopAsync();
            await _discordClient.DisposeAsync();
            _discordClient = null;
        }

        _messageSemaphore.Dispose();
    }
}