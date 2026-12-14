using System;
using System.Collections.Generic;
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

    public Task SendMessageAsync(string channelId, string text)
    {
        throw new NotImplementedException();
    }

    public Task SendImageAsync(string channelId, byte[] imageData, string fileName)
    {
        throw new NotImplementedException();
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

    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }
}