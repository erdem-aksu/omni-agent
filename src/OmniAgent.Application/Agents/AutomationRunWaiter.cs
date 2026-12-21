using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

/// <summary>
/// Waits for server runs to finish by polling the durable run state. An optional pump keeps the
/// dispatch loop moving while a step itself waits for runs it started (for example a delegation).
/// </summary>
public class AutomationRunWaiter : IAutomationRunWaiter, ITransientDependency
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;

    public AutomationRunWaiter(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock)
    {
        _automationRunRepository = automationRunRepository;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
    }

    public async Task<List<AutomationRun>> WaitAsync(
        IReadOnlyCollection<Guid> runIds,
        TimeSpan timeout,
        CancellationToken cancellationToken = default,
        Func<CancellationToken, Task>? pump = null)
    {
        var deadline = _clock.Now.Add(timeout);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var runs = await LoadAsync(runIds, cancellationToken);

            if ((runs.Count == runIds.Count && runs.All(x => x.IsTerminal())) || _clock.Now >= deadline)
            {
                return runs;
            }

            if (pump != null)
            {
                await pump(cancellationToken);
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private async Task<List<AutomationRun>> LoadAsync(
        IReadOnlyCollection<Guid> runIds,
        CancellationToken cancellationToken)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var runs = await _automationRunRepository.AsyncExecuter.ToListAsync(
            (await _automationRunRepository.WithDetailsAsync(x => x.Steps))
            .Where(x => runIds.Contains(x.Id)),
            cancellationToken
        );

        await unitOfWork.CompleteAsync();

        return runs;
    }
}