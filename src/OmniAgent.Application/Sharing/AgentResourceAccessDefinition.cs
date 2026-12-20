using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Sharing;

public class AgentResourceAccessDefinition : IResourceAccessDefinition, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;

    public AgentResourceAccessDefinition(IRepository<Agent, Guid> agentRepository)
    {
        _agentRepository = agentRepository;
    }

    public ResourceType ResourceType => ResourceType.Agent;

    public IReadOnlySet<ResourceCapability> AllowedCapabilities { get; } = new HashSet<ResourceCapability>
    {
        ResourceCapability.View,
        ResourceCapability.Run,
        ResourceCapability.Edit,
        ResourceCapability.Approve,
        ResourceCapability.Delegate,
        ResourceCapability.Share,
        ResourceCapability.ReadData
    };

    public async Task<IReadOnlySet<Guid>> GetOwnedResourceIdsAsync(Guid userId, IReadOnlyCollection<Guid> resourceIds)
    {
        var ownedIds = await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => resourceIds.Contains(x.Id) && x.UserId == userId)
            .Select(x => x.Id)
        );

        return ownedIds.ToHashSet();
    }

    public string? RequiredGlobalPermission(ResourceCapability capability) =>
        capability switch
        {
            ResourceCapability.Approve => OmniAgentPermissions.Agents.Approve,
            ResourceCapability.Edit or ResourceCapability.Share => OmniAgentPermissions.Agents.Upsert,
            ResourceCapability.Run or ResourceCapability.Delegate => OmniAgentPermissions.Agents.TriggerShared,
            _ => null
        };
}