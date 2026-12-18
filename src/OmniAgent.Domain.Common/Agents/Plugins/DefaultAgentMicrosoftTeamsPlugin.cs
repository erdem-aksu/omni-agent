using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class DefaultAgentMicrosoftTeamsPlugin : BaseAgentPlugin, IAgentMicrosoftTeamsPlugin, IAgentEventSourcePlugin
{
    public string AppId => Configuration.GetValueOrDefaultAs<string>("AppId") ?? string.Empty;

    public string AppPassword => Configuration.GetValueOrDefaultAs<string>("AppPassword") ?? string.Empty;

    public string TenantId => Configuration.GetValueOrDefaultAs<string>("TenantId") ?? string.Empty;

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);
    }

    [KernelFunction("SendMessage")]
    [Description("Sends a message to a Microsoft Teams channel")]
    public Task SendMessageAsync(string channelId, string text)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendImage")]
    [Description("Sends an image to a Microsoft Teams channel")]
    public Task SendImageAsync(string channelId, byte[] imageData, string fileName)
    {
        throw new NotImplementedException();
    }

    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }
}