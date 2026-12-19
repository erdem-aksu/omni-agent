using System;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Data;
using OmniAgent.Extensions;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents.Jobs;

public static class AgentJobRepositoryExtensions
{
    // A missing agent throws so the job is retried (its creating transaction may not be visible yet);
    // a deleted agent or one in another status needs nothing done and returns null.
    public static async Task<Agent?> FindForJobAsync(
        this IRepository<Agent, Guid> repository,
        IDataFilter<ISoftDelete> softDeleteFilter,
        Guid id,
        params AgentStatus[] statuses)
    {
        using var disableSoftDelete = softDeleteFilter.Disable();

        var agent = await repository.FindAsync(a => a.Id == id, q => q.Include(a => a.Node))
                    ?? throw new EntityNotFoundException(typeof(Agent), id);

        return !agent.IsDeleted && statuses.Contains(agent.Status) ? agent : null;
    }
}