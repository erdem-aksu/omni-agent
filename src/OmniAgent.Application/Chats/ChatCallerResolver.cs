using System;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Chats;

public class ChatCallerResolver : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly IRepository<ChatSessionParticipant, Guid> _chatSessionParticipantRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ChatCallerResolver(
        IRepository<Agent, Guid> agentRepository,
        IRepository<ChatSession, Guid> chatSessionRepository,
        IRepository<ChatSessionParticipant, Guid> chatSessionParticipantRepository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _agentRepository = agentRepository;
        _chatSessionRepository = chatSessionRepository;
        _chatSessionParticipantRepository = chatSessionParticipantRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    /// <summary>
    /// The user an agent may run management queries, actions and delegations for, or null when it may not.
    /// A conversation held by anyone but the agent's owner never acts as the owner.
    /// Only a call without any session (the owner's own automations) acts as the owner; external channel turns and unknown session ids do not.
    /// </summary>
    public async Task<Guid?> ResolveUserIdAsync(Guid callerAgentId, string? sessionId)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true);

        var callerAgent = await _agentRepository.FirstOrDefaultAsync(x => x.Id == callerAgentId);

        if (callerAgent == null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return callerAgent.UserId;
        }

        if (!Guid.TryParse(sessionId, out var sessionGuid) || sessionGuid == Guid.Empty)
        {
            return null;
        }

        var session = await _chatSessionRepository.FirstOrDefaultAsync(x => x.Id == sessionGuid);

        if (session == null || callerAgent.UserId != session.UserId)
        {
            return null;
        }

        if (callerAgentId != session.AgentId
            && !await _chatSessionParticipantRepository.AnyAsync(x => x.ChatSessionId == session.Id && x.AgentId == callerAgentId))
        {
            return null;
        }

        return session.UserId;
    }
}