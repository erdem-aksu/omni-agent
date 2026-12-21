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
    private static readonly IReadOnlyDictionary<ResourceCapability, IReadOnlyList<string>> GrantingPermissionsByCapability =
        new Dictionary<ResourceCapability, IReadOnlyList<string>>
        {
            [ResourceCapability.View] = [OmniAgentPermissions.Agents.Default],
            [ResourceCapability.ReadData] = [OmniAgentPermissions.Agents.Default],
            [ResourceCapability.Edit] = [OmniAgentPermissions.Agents.Upsert],
            [ResourceCapability.Share] = [OmniAgentPermissions.Agents.Upsert],
            [ResourceCapability.Run] = [OmniAgentPermissions.Agents.Upsert, OmniAgentPermissions.Agents.TriggerShared],
            [ResourceCapability.Delegate] = [OmniAgentPermissions.Agents.Upsert, OmniAgentPermissions.Agents.TriggerShared],
            [ResourceCapability.Approve] = [OmniAgentPermissions.Agents.Approve]
        };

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

    public IReadOnlyList<string> GrantingPermissions(ResourceCapability capability) =>
        GrantingPermissionsByCapability.TryGetValue(capability, out var permissions) ? permissions : [];
}
