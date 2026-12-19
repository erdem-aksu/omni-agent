using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using OmniAgent.Data;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentLogCleanUpJob : IAgentLogCleanUpJob, ITransientDependency
{
    private readonly IRepository<AgentLog> _agentLogRepository;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;

    public AgentLogCleanUpJob(
        IRepository<AgentLog> agentLogRepository,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock)
    {
        _agentLogRepository = agentLogRepository;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
    }

    public async Task ExecuteAsync()
    {
        var retentionDays = await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.LogRetentionDays);
        var auditRetentionDays = await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.AuditLogRetentionDays);

        if (retentionDays > 0)
        {
            var cutoffDate = _clock.Now.AddDays(-retentionDays);

            await DeleteAsync(x => x.CreationTime < cutoffDate && !x.Message.StartsWith(AgentLogAuditPrefix.Value));
        }

        if (auditRetentionDays > 0)
        {
            var auditCutoffDate = _clock.Now.AddDays(-auditRetentionDays);

            await DeleteAsync(x => x.CreationTime < auditCutoffDate && x.Message.StartsWith(AgentLogAuditPrefix.Value));
        }
    }

    private async Task DeleteAsync(Expression<Func<AgentLog, bool>> predicate)
    {
        const int batchSize = 50000;

        while (true)
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true);

            try
            {
                var batchDeleted = await (await _agentLogRepository.GetQueryableAsync())
                    .Where(predicate)
                    .Take(batchSize)
                    .ExecuteDeleteAsync();

                if (batchDeleted == 0)
                {
                    break;
                }

                await uow.CompleteAsync();
            }
            catch (Exception)
            {
                await uow.RollbackAsync();
                throw;
            }
        }
    }
}