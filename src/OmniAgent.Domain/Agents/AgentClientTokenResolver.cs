using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AgentClientTokenResolver : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IAsyncQueryableExecuter _asyncExecuter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public AgentClientTokenResolver(
        IRepository<Agent, Guid> agentRepository,
        IAsyncQueryableExecuter asyncExecuter,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _agentRepository = agentRepository;
        _asyncExecuter = asyncExecuter;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task<AgentClientIdentity?> FindByTokenAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = AgentClientTokens.Hash(token);

        using var unitOfWork = _unitOfWorkManager.Begin();

        var identity = await _asyncExecuter.FirstOrDefaultAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => x.ClientTokenHash == tokenHash)
            .Select(x => new AgentClientIdentity(x.Id, x.UserId))
        );

        await unitOfWork.CompleteAsync();

        return identity;
    }
}