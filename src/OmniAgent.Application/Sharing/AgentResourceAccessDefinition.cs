using System;
using System.Collections.Generic;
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

    public Task<bool> IsOwnerAsync(Guid resourceId, Guid userId) =>
        _agentRepository.AnyAsync(x => x.Id == resourceId && x.UserId == userId);

    public string? RequiredGlobalPermission(ResourceCapability capability) =>
        capability switch
        {
            ResourceCapability.Approve => OmniAgentPermissions.Agents.Approve,
            ResourceCapability.Edit or ResourceCapability.Share => OmniAgentPermissions.Agents.Upsert,
            ResourceCapability.Run or ResourceCapability.Delegate => OmniAgentPermissions.Agents.TriggerShared,
            _ => null
        };
}