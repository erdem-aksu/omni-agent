using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

public class AgentMcpStdioTestRequestHandler : IDistributedEventHandler<AgentMcpStdioTestRequestEto>, ITransientDependency
{
    private readonly IAgentMcpStdioTester _tester;
    private readonly IDistributedEventBus _eventBus;

    public AgentMcpStdioTestRequestHandler(IAgentMcpStdioTester tester, IDistributedEventBus eventBus)
    {
        _tester = tester;
        _eventBus = eventBus;
    }

    public async Task HandleEventAsync(AgentMcpStdioTestRequestEto eventData)
    {
        var result = await _tester.TestAsync(eventData.AgentId, eventData.Input);

        await _eventBus.PublishAsync(
            new AgentMcpStdioTestResponseEto
            {
                RequestId = eventData.RequestId,
                Result = result
            }
        );
    }
}