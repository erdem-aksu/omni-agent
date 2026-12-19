using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Chats;

public class ChatSessionAgentAccessChecker : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly AgentShareAccessChecker _agentShareAccessChecker;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ChatSessionAgentAccessChecker(
        IRepository<Agent, Guid> agentRepository,
        IRepository<ChatSession, Guid> chatSessionRepository,
        AgentShareAccessChecker agentShareAccessChecker,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _agentRepository = agentRepository;
        _chatSessionRepository = chatSessionRepository;
        _agentShareAccessChecker = agentShareAccessChecker;
        _unitOfWorkManager = unitOfWorkManager;
    }

    /// <summary>
    /// Agents the user does not own and may no longer use through a role share.
    /// </summary>
    public async Task<HashSet<Guid>> GetBlockedAgentIdsAsync(IEnumerable<Guid> agentIds, Guid userId)
    {
        var ids = agentIds.Distinct().ToList();
        var foreignAgents = await _agentRepository.GetListAsync(x => ids.Contains(x.Id) && x.UserId != userId);

        if (foreignAgents.Count == 0)
        {
            return [];
        }

        var sharedAgentIds = await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId);

        return foreignAgents.Select(x => x.Id).Except(sharedAgentIds).ToHashSet();
    }

    public async Task<bool> IsAgentUsableInSessionAsync(Guid sessionId, Guid agentId)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true);

        var session = await _chatSessionRepository.FindAsync(sessionId);

        return session != null && (await GetBlockedAgentIdsAsync([agentId], session.UserId)).Count == 0;
    }
}