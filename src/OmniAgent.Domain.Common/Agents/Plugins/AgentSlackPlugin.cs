using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using SlackNet;
using SlackNet.Events;
using SlackNet.WebApi;

namespace OmniAgent.Agents.Plugins;

public class AgentSlackPlugin : BaseAgentPlugin, IAgentSlackPlugin, IAgentEventSourcePlugin
{
    public string AppToken => Configuration.GetValueOrDefaultAs<string>("AppToken") ?? string.Empty;

    public string BotToken => Configuration.GetValueOrDefaultAs<string>("BotToken") ?? string.Empty;

    private ISlackApiClient? _slackApiClient;
    private ISlackSocketModeClient? _slackSocketModeClient;
    private readonly SemaphoreSlim _messageSemaphore = new(10);

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);

        if (_slackApiClient == null && !string.IsNullOrEmpty(AppToken) && !string.IsNullOrEmpty(BotToken))
        {
            var builder = new SlackServiceBuilder()
                .UseAppLevelToken(AppToken)
                .UseApiToken(BotToken);
            _slackApiClient = builder.GetApiClient();
        }
    }

    [KernelFunction("SendMessage")]
    [HasSideEffects]
    [Description("Sends a message to a Slack channel")]
    public async Task SendMessageAsync(
        string channel,
        string text,
        [Description("Optional thread timestamp to reply in a thread.")]
        string? threadTs = null)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        await _slackApiClient.Chat.PostMessage(
            new Message
            {
                Channel = channel,
                Text = text,
                ThreadTs = threadTs
            }
        );
    }

    [KernelFunction("UploadFile")]
    [HasSideEffects]
    [Description("Uploads a file to a Slack channel")]
    public async Task UploadFileAsync(
        string fileName,
        byte[] fileData,
        string channel,
        [Description("Optional thread timestamp to reply in a thread.")]
        string? threadTs = null)
    {
        await SendMessageAsync(channel, $"[File Upload] {fileName}", threadTs);
    }

    [KernelFunction("DeleteMessage")]
    [HasSideEffects]
    [Description("Deletes a message from a Slack channel")]
    public async Task DeleteMessageAsync(string timestamp, string channel)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        await _slackApiClient.Chat.Delete(timestamp, channel);
    }

    [KernelFunction("GetChannelInfo")]
    [Description("Gets information about a Slack channel")]
    public async Task<Dictionary<string, string>> GetChannelInfoAsync(string channelId)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        var channel = await _slackApiClient.Conversations.Info(channelId);
        return new Dictionary<string, string>
        {
            { "Id", channel.Id },
            { "Name", channel.Name ?? "" },
            { "IsChannel", channel.IsChannel.ToString() },
            { "IsGroup", channel.IsGroup.ToString() },
            { "IsIm", channel.IsIm.ToString() },
            { "Created", channel.Created.ToString() },
            { "Creator", channel.Creator ?? "" },
            { "Members", channel.NumMembers.ToString() }
        };
    }

    [KernelFunction("GetUserInfo")]
    [Description("Gets information about a Slack user")]
    public async Task<Dictionary<string, string>> GetUserInfoAsync(string userId)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        var user = await _slackApiClient.Users.Info(userId);
        return new Dictionary<string, string>
        {
            { "Id", user.Id },
            { "Name", user.Name ?? "" },
            { "RealName", user.RealName ?? "" },
            { "DisplayName", user.Profile?.DisplayName ?? "" },
            { "Email", user.Profile?.Email ?? "" },
            { "IsBot", user.IsBot.ToString() },
            { "IsAdmin", user.IsAdmin.ToString() }
        };
    }

    [KernelFunction("GetChannelMessages")]
    [Description("Gets recent messages from a Slack channel")]
    public async Task<List<Dictionary<string, string>>> GetChannelMessagesAsync(string channelId, int limit = 10)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        var messages = await _slackApiClient.Conversations.History(channelId, limit: limit);
        return messages.Messages.Select(
                m => new Dictionary<string, string>
                {
                    { "Timestamp", m.Timestamp.ToString(CultureInfo.InvariantCulture) },
                    { "User", m.User ?? "" },
                    { "Text", m.Text ?? "" },
                    { "Type", m.Type ?? "" }
                }
            )
            .ToList();
    }

    [KernelFunction("InviteUserToChannel")]
    [HasSideEffects]
    [Description("Invites a user to a Slack channel")]
    public async Task InviteUserToChannelAsync(string channelId, string userId)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        await _slackApiClient.Conversations.Invite(channelId, [userId]);
    }

    [KernelFunction("CreateChannel")]
    [HasSideEffects]
    [Description("Creates a new Slack channel")]
    public async Task<string> CreateChannelAsync(string channelName, bool isPrivate = false)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        var channel = await _slackApiClient.Conversations.Create(channelName, isPrivate);
        return channel.Id;
    }

    [KernelFunction("JoinChannel")]
    [HasSideEffects]
    [Description("Joins a Slack channel")]
    public async Task JoinChannelAsync(string channelId)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        await _slackApiClient.Conversations.Join(channelId);
    }

    [KernelFunction("LeaveChannel")]
    [HasSideEffects]
    [Description("Leaves a Slack channel")]
    public async Task LeaveChannelAsync(string channelId)
    {
        if (_slackApiClient == null)
        {
            throw new InvalidOperationException("Slack client is not initialized");
        }

        await _slackApiClient.Conversations.Leave(channelId);
    }

    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(AppToken) || string.IsNullOrEmpty(BotToken))
        {
            throw new InvalidOperationException("AppToken and BotToken must be configured");
        }

        var builder = new SlackServiceBuilder()
            .UseAppLevelToken(AppToken)
            .UseApiToken(BotToken)
            .RegisterEventHandler(new SlackPluginEventHandler(eventPublisher, _messageSemaphore));

        _slackSocketModeClient = builder.GetSocketModeClient();
        await _slackSocketModeClient.Connect(cancellationToken: cancellationToken);
    }

    private class SlackPluginEventHandler : IEventHandler
    {
        private readonly IAgentEventPublisher _eventPublisher;
        private readonly SemaphoreSlim _messageSemaphore;

        public SlackPluginEventHandler(IAgentEventPublisher eventPublisher, SemaphoreSlim messageSemaphore)
        {
            _eventPublisher = eventPublisher;
            _messageSemaphore = messageSemaphore;
        }

        public async Task Handle(EventCallback eventCallback)
        {
            switch (eventCallback.Event)
            {
                case MessageEvent messageEvent:
                {
                    if (!string.IsNullOrEmpty(messageEvent.BotId) || string.IsNullOrWhiteSpace(messageEvent.Text))
                    {
                        return;
                    }

                    if (messageEvent.ChannelType == "im")
                    {
                        if (!await _messageSemaphore.WaitAsync(0))
                        {
                            return;
                        }

                        try
                        {
                            await _eventPublisher.PublishEventAsync(
                                "SlackMessageReceived",
                                new Dictionary<string, string?>
                                {
                                    ["ChannelId"] = messageEvent.Channel,
                                    ["ChannelType"] = messageEvent.ChannelType,
                                    ["UserId"] = messageEvent.User,
                                    ["MessageText"] = messageEvent.Text,
                                    ["MessageTimestamp"] = messageEvent.Ts,
                                    ["ThreadTimestamp"] = messageEvent.ThreadTs
                                }
                            );
                        }
                        finally
                        {
                            _messageSemaphore.Release();
                        }
                    }

                    break;
                }
                case AppMention appMention:
                {
                    if (string.IsNullOrWhiteSpace(appMention.Text))
                    {
                        return;
                    }

                    if (!await _messageSemaphore.WaitAsync(0))
                    {
                        return;
                    }

                    try
                    {
                        await _eventPublisher.PublishEventAsync(
                            "SlackMessageReceived",
                            new Dictionary<string, string?>
                            {
                                ["ChannelId"] = appMention.Channel,
                                ["ChannelType"] = "channel",
                                ["UserId"] = appMention.User,
                                ["MessageText"] = appMention.Text,
                                ["MessageTimestamp"] = appMention.Ts,
                                ["ThreadTimestamp"] = appMention.ThreadTs,
                                ["MessageType"] = "mention"
                            }
                        );
                    }
                    finally
                    {
                        _messageSemaphore.Release();
                    }

                    break;
                }
            }
        }
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        if (_slackSocketModeClient != null)
        {
            await _slackSocketModeClient.DisconnectAsync();
            _slackSocketModeClient.Dispose();
            _slackSocketModeClient = null;
        }

        _messageSemaphore.Dispose();
    }
}