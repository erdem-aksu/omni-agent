using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Chats;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

public class AgentChatCommandHandler : IDistributedEventHandler<AgentChatCommandEto>, ITransientDependency
{
    private readonly AgentChatService _chatService;
    private readonly ChatHistoryService _historyService;

    public AgentChatCommandHandler(AgentChatService chatService, ChatHistoryService historyService)
    {
        _chatService = chatService;
        _historyService = historyService;
    }

    public async Task HandleEventAsync(AgentChatCommandEto eventData)
    {
        switch (eventData.Type)
        {
            case AgentChatCommandType.SendSessionMessage:
            case AgentChatCommandType.SendDirectMessage:
                await _chatService.SendChatMessageAsync(
                    eventData.AgentId,
                    eventData.SessionId,
                    eventData.Message ?? string.Empty,
                    eventData.HistoryBeforeMessageId,
                    await _historyService.GetAsync(eventData.SessionId, eventData.HistoryBeforeMessageId),
                    eventData.Attachments
                );
                break;
            case AgentChatCommandType.CancelMessage:
                await _chatService.CancelChatMessageAsync(eventData.SessionId, eventData.AgentId);
                break;
            case AgentChatCommandType.ClearSession:
                await _chatService.ClearChatSessionAsync(eventData.SessionId, eventData.AgentId);
                break;
        }
    }
}