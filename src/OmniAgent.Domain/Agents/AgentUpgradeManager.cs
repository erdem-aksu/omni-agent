using System;
using System.Threading.Tasks;
using OmniAgent.Agents.Jobs;
using OmniAgent.BackgroundJobs;
using OmniAgent.Settings;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AgentUpgradeManager : DomainService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public AgentUpgradeManager(
        IRepository<Agent, Guid> agentRepository,
        IHangfireJobManager hangfireJobManager,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _agentRepository = agentRepository;
        _hangfireJobManager = hangfireJobManager;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public Task<string?> GetLatestVersionAsync() =>
        _settingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion);

    public async Task UpgradeAsync(Agent agent, string latestVersion)
    {
        var shouldStart = agent.Status != AgentStatus.Stopped;

        agent.Version = latestVersion;
        agent.Status = AgentStatus.Creating;

        await _agentRepository.UpdateAsync(agent);

        // The create job reads the agent back, so the new version must be committed before it can run.
        await _unitOfWorkManager.Current!.SaveChangesAsync();

        await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id, shouldStart));
    }
}