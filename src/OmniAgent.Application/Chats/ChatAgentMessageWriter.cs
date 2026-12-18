using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Chats;

public class ChatAgentMessageWriter : ITransientDependency
{
    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly IRepository<ChatSessionMessage, Guid> _chatSessionMessageRepository;
    private readonly IRepository<ChatSessionParticipant, Guid> _chatSessionParticipantRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ChatAgentMessageWriter(
        IRepository<ChatSession, Guid> chatSessionRepository,
        IRepository<ChatSessionMessage, Guid> chatSessionMessageRepository,
        IRepository<ChatSessionParticipant, Guid> chatSessionParticipantRepository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _chatSessionRepository = chatSessionRepository;
        _chatSessionMessageRepository = chatSessionMessageRepository;
        _chatSessionParticipantRepository = chatSessionParticipantRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task<bool> AppendAsync(Guid sessionId, Guid agentId, ChatMessageContentType contentType, string content)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true);

        var session = await _chatSessionRepository.FindAsync(sessionId);

        if (session == null
            || (session.AgentId != agentId
                && !await _chatSessionParticipantRepository.AnyAsync(x => x.ChatSessionId == sessionId && x.AgentId == agentId)))
        {
            return false;
        }

        await _chatSessionMessageRepository.InsertAsync(
            new ChatSessionMessage
            {
                ChatSessionId = sessionId,
                AgentId = agentId,
                Role = ChatMessageRole.Assistant,
                ContentType = contentType,
                Content = content,
                DeliveredAt = DateTime.UtcNow
            }
        );

        session.LastMessageAt = DateTime.UtcNow;
        await _chatSessionRepository.UpdateAsync(session);

        await uow.CompleteAsync();

        return true;
    }
}