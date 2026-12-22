using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AutomationTargetAccessChecker : IAutomationTargetAccessChecker, ITransientDependency
{
    private readonly ResourceAccessPolicy _resourceAccessPolicy;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AutomationTargetAccessChecker(
        ResourceAccessPolicy resourceAccessPolicy,
        IRepository<Agent, Guid> agentRepository,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _resourceAccessPolicy = resourceAccessPolicy;
        _agentRepository = agentRepository;
        _localizer = localizer;
    }

    // Also called by the step dispatcher, which runs in the background without a unit of work of its own.
    [UnitOfWork]
    public virtual async Task CheckAsync(Guid userId, IReadOnlyCollection<Guid> targetAgentIds)
    {
        if (targetAgentIds.Count == 0)
        {
            return;
        }

        var capabilities = await _resourceAccessPolicy.GetCapabilitiesAsync(userId, ResourceType.Agent, targetAgentIds);
        var deniedIds = targetAgentIds
            .Where(id => !capabilities[id].Contains(ResourceCapability.Run))
            .Distinct()
            .ToList();

        if (deniedIds.Count == 0)
        {
            return;
        }

        var deniedNames = (await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => deniedIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Name })
        )).ToDictionary(x => x.Id, x => x.Name);

        throw new UserFriendlyException(
            _localizer["TargetAgentAccessDenied", string.Join(", ", deniedIds.Select(id => deniedNames.GetValueOrDefault(id, id.ToString())))]
        );
    }
}