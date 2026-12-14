using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

[Dependency(ReplaceServices = true)]
public class AgentLogPlugin : BaseAgentPlugin, IAgentLogPlugin
{
    private IAgentLogAppService AgentLogAppService => LazyServiceProvider.LazyGetRequiredService<IAgentLogAppService>();

    private Guid AgentId => Kernel.Data.TryGetValue("AgentId", out var id) && id is Guid guid ? guid : Guid.Empty;

    private const int MaxLogsPerHour = 100;
    private const int MaxMessageLength = 2000;

    private DateTime WindowStart = DateTime.MinValue;
    private int WindowCount;
    private readonly SemaphoreSlim RateLimitSemaphore = new(1, 1);

    public async Task LogMessageAsync(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Message cannot be empty");
        }

        message = message.Trim();

        if (message.Length > MaxMessageLength)
        {
            throw new ArgumentException($"Message length exceeds maximum allowed length of {MaxMessageLength} characters");
        }

        var now = DateTime.UtcNow;

        await RateLimitSemaphore.WaitAsync();
        try
        {
            if ((now - WindowStart).TotalHours >= 1)
            {
                WindowStart = now;
                WindowCount = 0;
            }

            if (WindowCount >= MaxLogsPerHour)
            {
                throw new InvalidOperationException($"Rate limit exceeded. Maximum {MaxLogsPerHour} logs per hour allowed.");
            }

            WindowCount++;
        }
        finally
        {
            RateLimitSemaphore.Release();
        }

        var logMessage = $"[Agent Custom Log] {message}";
        var log = new AgentLogUpsertDto
        {
            AgentId = AgentId,
            Message = logMessage
        };

        await AgentLogAppService.CreateAgentLogForClientAsync(log);
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(LogMessageAsync, "LogMessage", "Logs a custom message for the agent.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}