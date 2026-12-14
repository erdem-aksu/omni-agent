using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Bot.Builder;
using Microsoft.Bot.Builder.Streaming;
using Microsoft.Bot.Connector.Authentication;
using Microsoft.Bot.Schema;
using Microsoft.SemanticKernel;
using Newtonsoft.Json;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

[Dependency(ReplaceServices = true)]
public class AgentMicrosoftTeamsPlugin : BaseAgentPlugin, IAgentMicrosoftTeamsPlugin, IAgentEventSourcePlugin
{
    public string AppId => Configuration.GetValueOrDefaultAs<string>("AppId") ?? string.Empty;

    public string AppPassword => Configuration.GetValueOrDefaultAs<string>("AppPassword") ?? string.Empty;

    public string TenantId => Configuration.GetValueOrDefaultAs<string>("TenantId") ?? string.Empty;

    private HubConnection? _hubConnection;
    private readonly SemaphoreSlim _messageSemaphore = new(10);
    private readonly ConcurrentDictionary<string, TurnContext> _activeTurnContexts = new();

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);
    }

    public async Task SendMessageAsync(string channelId, string text)
    {
        if (!_activeTurnContexts.TryGetValue(channelId, out var turnContext))
        {
            throw new InvalidOperationException($"No active conversation found for channel: {channelId}");
        }

        await turnContext.SendActivityAsync(MessageFactory.Text(text));
    }

    public async Task SendImageAsync(string channelId, byte[] imageData, string fileName)
    {
        if (!_activeTurnContexts.TryGetValue(channelId, out var turnContext))
        {
            throw new InvalidOperationException($"No active conversation found for channel: {channelId}");
        }

        var imageUri = $"data:image/png;base64,{Convert.ToBase64String(imageData)}";

        await turnContext.SendActivityAsync(
            MessageFactory.Attachment(
                new Attachment
                {
                    ContentType = "image/png",
                    ContentUrl = imageUri,
                    Name = fileName
                }
            )
        );
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(SendMessageAsync, "SendMessage", "Sends a message to a Microsoft Teams channel"),
            Kernel.CreateFunctionFromMethod(SendImageAsync, "SendImage", "Sends an image to a Microsoft Teams channel")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    public Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        if (eventPublisher is AgentHubEventPublisher agentHubPublisher)
        {
            _hubConnection = agentHubPublisher.GetHubConnection();
        }

        if (_hubConnection == null)
        {
            return Task.CompletedTask;
        }

        var adapter = new BotFrameworkHttpAdapterBase();

        BotFrameworkAuthentication? botFrameworkAuthentication;

        if (!string.IsNullOrEmpty(AppId))
        {
            var clientCredentialFactory = new PasswordServiceClientCredentialFactory(AppId, AppPassword, TenantId, null, null);
            botFrameworkAuthentication = BotFrameworkAuthenticationFactory.Create(null, false, null, null, null, null, null, null, null, clientCredentialFactory, new AuthenticationConfiguration(), null, null);
        }
        else
        {
            botFrameworkAuthentication = BotFrameworkAuthenticationFactory.Create();
        }

        var connectorFactory = botFrameworkAuthentication.CreateConnectorFactory(new ClaimsIdentity());

        _hubConnection.On<string, string>(
            "ReceiveActivity",
            async (activityJson, accessToken) =>
            {
                Activity? activity;
                try
                {
                    activity = JsonConvert.DeserializeObject<Activity>(activityJson);
                    if (activity == null)
                    {
                        return;
                    }
                }
                catch
                {
                    return;
                }

                if (!string.IsNullOrEmpty(AppId) && botFrameworkAuthentication != null)
                {
                    try
                    {
                        var authResult = await botFrameworkAuthentication.AuthenticateRequestAsync(activity, accessToken, cancellationToken);
                        if (authResult == null)
                        {
                            return;
                        }
                    }
                    catch
                    {
                        return;
                    }
                }

                if (activity.Type != "message" || string.IsNullOrWhiteSpace(activity.Text))
                {
                    return;
                }

                if (!await _messageSemaphore.WaitAsync(0, cancellationToken))
                {
                    return;
                }

                var conversationId = activity.Conversation?.Id ?? activity.ChannelId;

                if (!_activeTurnContexts.TryGetValue(conversationId, out var turnContext))
                {
                    var connectorClient = await connectorFactory.CreateAsync(
                        activity.ServiceUrl,
                        activity.ChannelId,
                        cancellationToken
                    );
                    turnContext = new TurnContext(adapter, activity);
                    turnContext.TurnState.Add(connectorClient);

                    _activeTurnContexts[conversationId] = turnContext;

                    _ = Task.Run(
                        async () =>
                        {
                            await Task.Delay(TimeSpan.FromMinutes(5), cancellationToken);
                            _activeTurnContexts.TryRemove(conversationId, out _);
                        },
                        cancellationToken
                    );
                }

                var eventData = new Dictionary<string, string?>
                {
                    { "ActivityId", activity.Id },
                    { "ConversationId", conversationId },
                    { "ChannelId", activity.ChannelId },
                    { "ServiceUrl", activity.ServiceUrl },
                    { "UserId", activity.From?.Id },
                    { "UserName", activity.From?.Name },
                    { "MessageText", activity.Text },
                    { "MessageDate", activity.Timestamp?.ToString("o", System.Globalization.CultureInfo.CurrentCulture) ?? DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.CurrentCulture) },
                    { "ChannelData", activity.ChannelData?.ToString() },
                    { "ReplyToId", activity.ReplyToId }
                };

                _ = Task.Run(
                    async () =>
                    {
                        try
                        {
                            await eventPublisher.PublishEventWithResponseAsync("TeamsMessageReceived", eventData, cancellationToken).ConfigureAwait(false);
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
                    },
                    cancellationToken
                );
            }
        );
        return Task.CompletedTask;
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        _hubConnection = null;
        _messageSemaphore.Dispose();
        await Task.CompletedTask;
    }
}