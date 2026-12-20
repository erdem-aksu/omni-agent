using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OmniAgent.Settings;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentAutoUpdateJob : IAgentAutoUpdateJob, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentUpgradeManager _agentUpgradeManager;
    private readonly ISettingProvider _settingProvider;
    private readonly IDataFilter _dataFilter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<AgentAutoUpdateJob> _logger;

    public AgentAutoUpdateJob(
        IRepository<Agent, Guid> agentRepository,
        AgentUpgradeManager agentUpgradeManager,
        ISettingProvider settingProvider,
        IDataFilter dataFilter,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<AgentAutoUpdateJob> logger)
    {
        _agentRepository = agentRepository;
        _agentUpgradeManager = agentUpgradeManager;
        _settingProvider = settingProvider;
        _dataFilter = dataFilter;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        if (!await _settingProvider.GetAsync<bool>(OmniAgentSettings.Agent.AutoUpdateEnabled))
        {
            return;
        }

        var latestVersion = await _agentUpgradeManager.GetLatestVersionAsync();

        if (string.IsNullOrEmpty(latestVersion))
        {
            return;
        }

        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var agents = await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync())
                .Where(x => x.Version != latestVersion
                            && x.Status != AgentStatus.Draft
                            && x.Status != AgentStatus.Suspended)
                .OrderBy(x => x.CreationTime)
                .Take(AgentAutoUpdateJobConsts.BatchSize)
        );

        var upgradedCount = 0;

        foreach (var agent in agents)
        {
            var version = agent.Version;
            var status = agent.Status;

            try
            {
                await _agentUpgradeManager.UpgradeAsync(agent, latestVersion);
                upgradedCount++;
            }
            catch (Exception ex)
            {
                agent.Version = version;
                agent.Status = status;

                _logger.LogError(ex, "Failed to auto-update agent {AgentId}", agent.Id);
            }
        }

        await unitOfWork.CompleteAsync();

        _logger.LogInformation(
            "Auto-updated {UpgradedCount} of {EligibleCount} agent(s) to version {LatestVersion}",
            upgradedCount,
            agents.Count,
            latestVersion
        );
    }
}