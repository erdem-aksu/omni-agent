using System;
using System.Threading.Tasks;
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

        using var uow = _unitOfWorkManager.Begin(requiresNew: true);

        await _automationRunRepository.DeleteDirectAsync(x => x.StartTime < cutoffDate);

        await uow.CompleteAsync();
    }
}