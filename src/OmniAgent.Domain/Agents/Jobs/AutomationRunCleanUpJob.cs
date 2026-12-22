using System;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Data;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AutomationRunCleanUpJob : IAutomationRunCleanUpJob, ITransientDependency
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;

    public AutomationRunCleanUpJob(
        IRepository<AutomationRun, Guid> automationRunRepository,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock)
    {
        _automationRunRepository = automationRunRepository;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
    }

    public async Task ExecuteAsync()
    {
        var retentionDays = await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.Automation.RunRetentionDays);

        if (retentionDays <= 0)
        {
            return;
        }

        var cutoffDate = _clock.Now.AddDays(-retentionDays);
        var terminalStatuses = new[] { AutomationRunStatus.Completed, AutomationRunStatus.Failed, AutomationRunStatus.Cancelled };
        const int batchSize = 1000;

        while (true)
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true);

            try
            {
                var runs = await _automationRunRepository.GetQueryableAsync();
                var batchDeleted = await runs
                    .Where(x => terminalStatuses.Contains(x.Status)
                                && x.EndTime < cutoffDate
                                && !runs.Any(child => child.ParentRunId == x.Id))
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