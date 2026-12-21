using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Blazor.Services;

/// <summary>
/// Runs the stdio test on the agent host, because the process belongs to the agent's machine, and waits for its answer.
/// </summary>
[ExposeServices(typeof(IAgentMcpStdioTester), IncludeSelf = true)]
public class AgentMcpStdioTestBridge :
    IAgentMcpStdioTester,
    IDistributedEventHandler<AgentMcpStdioTestResponseEto>,
    ISingletonDependency
{
    private static readonly TimeSpan Timeout = McpConnectionTester.DefaultTimeout + TimeSpan.FromSeconds(15);

    private readonly IDistributedEventBus _eventBus;
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<McpServerTestResultDto?>> _pending = new();

    public AgentMcpStdioTestBridge(IDistributedEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task<McpServerTestResultDto?> TestAsync(Guid agentId, McpStdioTestDto input)
    {
        var requestId = Guid.NewGuid();
        var completion = new TaskCompletionSource<McpServerTestResultDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[requestId] = completion;

        try
        {
            await _eventBus.PublishAsync(
                new AgentMcpStdioTestRequestEto
                {
                    RequestId = requestId,
                    AgentId = agentId,
                    Input = input
                }
            );

            return await completion.Task.WaitAsync(Timeout);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    public Task HandleEventAsync(AgentMcpStdioTestResponseEto eventData)
    {
        if (_pending.TryGetValue(eventData.RequestId, out var completion))
        {
            completion.TrySetResult(eventData.Result);
        }

        return Task.CompletedTask;
    }
}