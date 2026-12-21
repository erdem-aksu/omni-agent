using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationRunWaiter
{
    Task<List<AutomationRun>> WaitAsync(
        IReadOnlyCollection<Guid> runIds,
        TimeSpan timeout,
        CancellationToken cancellationToken = default,
        Func<CancellationToken, Task>? pump = null);
}