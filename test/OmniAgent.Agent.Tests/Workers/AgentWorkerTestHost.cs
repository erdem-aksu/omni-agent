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

public class AgentWorkerTestHost
{
    public AgentWorkerTestHost()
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
        FileWatchManager = new AgentFileWatchManager(Clock, lazyServiceProvider);
        Scheduler = new AgentAutomationScheduler(
            Clock,
            Substitute.For<ITimezoneProvider>(),
            Configuration,
            lazyServiceProvider
        );
        Worker = new RecordingAgentWorker(
            Configuration,
            Clock,
            new AgentResourceGuard(Configuration),
            Scheduler,
            new AgentRealTimeListenerManager(
                Configuration,
                Substitute.For<IIdentityModelAuthenticationService>(),
                Options.Create(new AbpIdentityClientOptions()),
                Clock,
                lazyServiceProvider
            ),
            FileWatchManager,
            new AgentRunCancellationRegistry()
        );

        lazyServiceProvider.LazyGetRequiredService<AgentWorker>().Returns(Worker);
    }

    public IClock Clock { get; } = Substitute.For<IClock>();

    public IConfiguration Configuration { get; }

    public AgentFileWatchManager FileWatchManager { get; }

    public AgentAutomationScheduler Scheduler { get; }

    public RecordingAgentWorker Worker { get; }

    public sealed class RecordingAgentWorker : AgentWorker
    {
        private readonly List<AutomationExecutionContext> _enqueued = [];

        public RecordingAgentWorker(
            IConfiguration configuration,
            IClock clock,
            AgentResourceGuard resourceGuard,
            AgentAutomationScheduler automationScheduler,
            AgentRealTimeListenerManager realTimeListeners,
            AgentFileWatchManager fileWatchManager,
            AgentRunCancellationRegistry runCancellations)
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
                fileWatchManager,
                runCancellations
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