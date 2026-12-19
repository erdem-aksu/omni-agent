using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Planning;
using OmniAgent.Agents.Plugins;
using OmniAgent.Nodes;
using Volo.Abp.DependencyInjection;
using Volo.Abp.IdentityModel;
using Volo.Abp.Timing;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerTestHost
{
    public UniversalAgentWorkerTestHost()
    {
        Configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Agent:WorkerPeriod"] = "1000",
                    ["Agent:MaxConcurrentAutomations"] = "2"
                }
            )
            .Build();

        var lazyServiceProvider = Substitute.For<IAbpLazyServiceProvider>();
        FileWatchManager = new UniversalAgentWorkerFileWatchManager(Clock, lazyServiceProvider);
        Scheduler = new UniversalAgentWorkerAutomationScheduler(
            Clock,
            Substitute.For<ITimezoneProvider>(),
            Configuration,
            lazyServiceProvider
        );
        Worker = new RecordingUniversalAgentWorker(
            Configuration,
            Clock,
            new UniversalAgentWorkerResourceGuard(Configuration),
            Scheduler,
            new UniversalAgentWorkerRealTimeListenerManager(
                Configuration,
                Substitute.For<IIdentityModelAuthenticationService>(),
                Options.Create(new AbpIdentityClientOptions()),
                Clock,
                lazyServiceProvider
            ),
            FileWatchManager
        );

        lazyServiceProvider.LazyGetRequiredService<UniversalAgentWorker>().Returns(Worker);
    }

    public IClock Clock { get; } = Substitute.For<IClock>();

    public IConfiguration Configuration { get; }

    public UniversalAgentWorkerFileWatchManager FileWatchManager { get; }

    public UniversalAgentWorkerAutomationScheduler Scheduler { get; }

    public RecordingUniversalAgentWorker Worker { get; }

    public sealed class RecordingUniversalAgentWorker : UniversalAgentWorker
    {
        private readonly List<AutomationExecutionContext> _enqueued = [];

        public RecordingUniversalAgentWorker(
            IConfiguration configuration,
            IClock clock,
            UniversalAgentWorkerResourceGuard resourceGuard,
            UniversalAgentWorkerAutomationScheduler automationScheduler,
            UniversalAgentWorkerRealTimeListenerManager realTimeListeners,
            UniversalAgentWorkerFileWatchManager fileWatchManager)
            : base(
                Substitute.For<IAgentAppService>(),
                Substitute.For<INodeAppService>(),
                null!,
                null!,
                Substitute.For<IAgentLogAppService>(),
                Substitute.For<IAutomationAppService>(),
                Substitute.For<IAutomationRunAppService>(),
                new AutomationEscalationService(Substitute.For<IAgentApprovalGate>(), new AutomationStepPromptBuilder()),
                Substitute.For<IAutomationExecutionEngine>(),
                Substitute.For<IAutomationPlanningService>(),
                null!,
                configuration,
                clock,
                resourceGuard,
                automationScheduler,
                realTimeListeners,
                fileWatchManager
            )
        {
        }

        public IReadOnlyList<AutomationExecutionContext> Enqueued
        {
            get
            {
                lock (_enqueued)
                {
                    return [.. _enqueued];
                }
            }
        }

        internal override Task<AutomationExecutionResult> EnqueueAutomationAsync(
            AutomationExecutionContext context,
            CancellationToken cancellationToken)
        {
            lock (_enqueued)
            {
                _enqueued.Add(context);
            }

            return base.EnqueueAutomationAsync(context, cancellationToken);
        }
    }
}