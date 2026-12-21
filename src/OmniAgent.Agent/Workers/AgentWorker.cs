using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Nodes;
using OmniAgent.ObjectExtending;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Data;
using Volo.Abp.Localization;
using Volo.Abp.Threading;

namespace OmniAgent.Workers;

/// <summary>
/// Hosts one agent container: keeps its kernel, plugins and server connection alive. Automation
/// steps are executed only when the server dispatches them to this worker.
/// </summary>
public class AgentWorker : BackgroundWorkerBase
{
    private readonly IAgentAppService _agentAppService;
    private readonly INodeAppService _nodeAppService;
    private readonly NodeTokenProvider _nodeTokenProvider;
    private readonly AgentPluginManager _pluginManager;
    private readonly IAgentLogAppService _agentLogAppService;
    private readonly AgentKernelBuilder _kernelBuilder;
    private readonly IConfiguration _configuration;
    private readonly AgentRealTimeListenerManager _realTimeListeners;

    private AgentDto _agent = null!;
    private Kernel _kernel = null!;
    internal AgentDto Agent => _agent;

    internal Kernel Kernel => _kernel;

    internal CancellationToken WorkerStoppingToken => StoppingToken;

    private readonly AgentRunCancellationRegistry _runCancellations;
    private readonly List<Kernel> _retiredKernels = [];
    private readonly Lock _kernelLock = new();

    private Guid _agentId;
    private volatile bool _isPaused;
    private string? _configFingerprint;
    private AbpAsyncTimer? _reloadTimer;
    private AbpAsyncTimer? _heartbeatTimer;
    private string? _nodeToken;
    private bool _heartbeatFailureLogged;

    public AgentWorker(
        IAgentAppService agentAppService,
        INodeAppService nodeAppService,
        NodeTokenProvider nodeTokenProvider,
        AgentPluginManager pluginManager,
        IAgentLogAppService agentLogAppService,
        AgentKernelBuilder kernelBuilder,
        IConfiguration configuration,
        AgentRealTimeListenerManager realTimeListeners,
        AgentRunCancellationRegistry runCancellations)
    {
        _agentAppService = agentAppService;
        _nodeAppService = nodeAppService;
        _nodeTokenProvider = nodeTokenProvider;
        _pluginManager = pluginManager;
        _agentLogAppService = agentLogAppService;
        _kernelBuilder = kernelBuilder;
        _configuration = configuration;
        _realTimeListeners = realTimeListeners;
        _runCancellations = runCancellations;
        _realTimeListeners.StoppingToken = StoppingToken;
    }

    public override async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var agentId = Guid.TryParse(_configuration["Agent:Id"], out var id) ? id : Guid.Empty;
        _agentId = agentId;
        _agent = await _agentAppService.GetForClientAsync(agentId);

        if (_agent.Status == AgentStatus.Suspended)
        {
            throw new Exception("Agent is suspended");
        }

        try
        {
            _nodeToken = await _nodeTokenProvider.GetAsync();
        }
        catch (Exception e)
        {
            await CreateAgentLogAsync(
                "Node enrollment failed",
                p => p.AddProperty("Exception", e.Message)
            );
        }

        if (!string.IsNullOrWhiteSpace(_nodeToken))
        {
            try
            {
                var nodeInfo = await _nodeAppService.RegisterNodeAsync(
                    new NodeRegisterDto
                    {
                        Token = _nodeToken,
                        Version = _configuration["Agent:Version"],
                        Capabilities = BuildCapabilities()
                    }
                );

                if (_agent.NodeId != nodeInfo.NodeId)
                {
                    await CreateAgentLogAsync(
                        $"Node registration mismatch: worker registered to node '{nodeInfo.NodeName}' ({nodeInfo.NodeId}) but agent is assigned to node {_agent.NodeId}."
                    );
                }
            }
            catch (Exception e)
            {
                await CreateAgentLogAsync(
                    "Node registration failed",
                    p => p.AddProperty("Exception", e.Message)
                );
            }
        }

        _isPaused = _agent.Status != AgentStatus.Running;

        try
        {
            ProtectApprovalDirectories(_agent);
            _kernel = await _kernelBuilder.BuildKernelAsync(_agent, cancellationToken: cancellationToken);
            _kernel.FunctionInvocationFilters.Add(new ToolAuditFilter(_agentLogAppService, _agent.Id));
        }
        catch (Exception e)
        {
            await CreateAgentLogAsync(
                L("AgentLog.FailedToInitializeKernel"),
                p => p.AddProperty("Exception", e.Message)
            );
            throw;
        }

        await CreateAgentLogAsync($"Agent started with {_agent.Plugins.Count(x => x.IsEnabled)} enabled plugin(s)");

        _configFingerprint = BuildFingerprint(_agent);

        await _realTimeListeners.InitializeRealTimeListenersAsync(cancellationToken);
        await _realTimeListeners.StartPluginEventListenersAsync(cancellationToken);

        var reloadPeriodSeconds = Math.Clamp(_configuration.GetValue<int?>("Agent:ReloadPeriodSeconds") ?? 30, 5, 3600);
        _reloadTimer = new AbpAsyncTimer
        {
            Period = reloadPeriodSeconds * 1000,
            Elapsed = async _ => await RefreshAgentAsync(StoppingToken)
        };
        _reloadTimer.Start(StoppingToken);

        if (!string.IsNullOrWhiteSpace(_nodeToken))
        {
            var heartbeatPeriodSeconds = Math.Clamp(_configuration.GetValue<int?>("Agent:HeartbeatPeriodSeconds") ?? 30, 10, 300);
            _heartbeatTimer = new AbpAsyncTimer
            {
                Period = heartbeatPeriodSeconds * 1000,
                Elapsed = async _ => await SendHeartbeatAsync()
            };
            _heartbeatTimer.Start(StoppingToken);
        }
    }

    private List<string> BuildCapabilities()
    {
        var capabilities = new List<string>
        {
            OperatingSystem.IsWindows() ? "os:windows" : OperatingSystem.IsLinux() ? "os:linux" : "os:other",
            $"arch:{System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}"
        };

        var definitions = _pluginManager.GetAllPluginDefinitions();
        if (definitions.Count == 0)
        {
            capabilities.Add("plugins:unknown");
        }
        else
        {
            capabilities.AddRange(
                definitions
                    .Where(x => x.SupportsNodeKind(_agent.NodeKind))
                    .Select(x => x.Name.ToLowerInvariant())
            );
        }

        return capabilities;
    }

    private async Task SendHeartbeatAsync()
    {
        if (string.IsNullOrWhiteSpace(_nodeToken))
        {
            return;
        }

        try
        {
            await _nodeAppService.HeartbeatAsync(
                new NodeHeartbeatDto
                {
                    Token = _nodeToken,
                    Version = _configuration["Agent:Version"]
                }
            );

            _heartbeatFailureLogged = false;
        }
        catch (Exception e)
        {
            if (_heartbeatFailureLogged)
            {
                return;
            }

            _heartbeatFailureLogged = true;

            await CreateAgentLogAsync(
                "Node heartbeat failed",
                p => p.AddProperty("Exception", e.Message)
            );
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await StoppingTokenSource.CancelAsync();

        await DisposeKernelsAsync();

        await _realTimeListeners.StopAsync(cancellationToken);

        StoppingTokenSource.Dispose();
    }

    private async Task DisposeKernelsAsync()
    {
        List<Kernel> retiredKernels;

        using (_kernelLock.EnterScope())
        {
            retiredKernels = [.. _retiredKernels];
            _retiredKernels.Clear();
        }

        foreach (var kernel in retiredKernels)
        {
            await AgentKernelBuilder.DisposeMcpClientsAsync(kernel);
        }

        if (_kernel != null)
        {
            await AgentKernelBuilder.DisposeMcpClientsAsync(_kernel);
        }
    }

    // Marks every approval folder before any tool can run, so the file plugins refuse to touch them.
    private static void ProtectApprovalDirectories(AgentDto agent)
    {
        foreach (var plugin in agent.Plugins)
        {
            LocalAccessGuard.ProtectApprovalDirectory(plugin.Configuration, writeMarker: true);
        }
    }

    private async Task RefreshAgentAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ReportCurrentActivityAsync();

            var freshAgent = await _agentAppService.GetForClientAsync(_agentId);
            var shouldPause = freshAgent.Status != AgentStatus.Running;
            var fingerprint = BuildFingerprint(freshAgent);

            if (shouldPause && !_isPaused)
            {
                _isPaused = true;
                await CreateAgentLogAsync($"Agent paused (status: {freshAgent.Status})");
            }
            else if (!shouldPause && _isPaused)
            {
                _isPaused = false;
                await CreateAgentLogAsync("Agent resumed");
            }

            if (fingerprint == _configFingerprint)
            {
                return;
            }

            _configFingerprint = fingerprint;
            _agent = freshAgent;

            ProtectApprovalDirectories(_agent);
            var newKernel = await _kernelBuilder.BuildKernelAsync(_agent, cancellationToken: cancellationToken);
            newKernel.FunctionInvocationFilters.Add(new ToolAuditFilter(_agentLogAppService, _agent.Id));

            using (_kernelLock.EnterScope())
            {
                if (_kernel != null)
                {
                    _retiredKernels.Add(_kernel);
                }

                _kernel = newKernel;
            }

            await _realTimeListeners.StopPluginEventListenersAsync(cancellationToken);
            await _realTimeListeners.StartPluginEventListenersAsync(cancellationToken);

            await CreateAgentLogAsync("Agent configuration reloaded");
        }
        catch (Exception ex)
        {
            try
            {
                await CreateAgentLogAsync($"Agent configuration reload failed: {ex.Message}");
            }
            catch
            {
                // ignore
            }
        }
    }

    private static string BuildFingerprint(AgentDto agent)
    {
        var sb = new StringBuilder();
        sb.Append(agent.Status).Append('|').Append(agent.Name).Append('|').Append(agent.AllowSkillProposals);

        if (agent.ModelConfig is { } modelConfig)
        {
            sb.Append('|').Append(modelConfig.ConcurrencyStamp);
        }

        foreach (var plugin in agent.Plugins.OrderBy(p => p.PluginName))
        {
            sb.Append('|').Append(plugin.PluginName).Append(':').Append(plugin.IsEnabled).Append(':').Append(plugin.ConcurrencyStamp);
        }

        foreach (var mcpServer in agent.McpServers.OrderBy(m => m.Id))
        {
            sb.Append('|').Append(mcpServer.Id).Append(':').Append(mcpServer.ConcurrencyStamp);
        }

        foreach (var skill in agent.Skills.OrderBy(s => s.SkillId))
        {
            sb.Append('|').Append(skill.SkillId).Append(':').Append(skill.Version);
        }

        return sb.ToString();
    }

    internal void CancelRuns(Guid? runId) => _runCancellations.Cancel(runId);

    private async Task ReportCurrentActivityAsync()
    {
        await _realTimeListeners.ReportActivityAsync(
            new AgentActivityDto
            {
                AgentId = _agentId,
                State = _isPaused ? AgentActivityState.Idle : AgentActivityState.Listening,
                Title = _isPaused ? null : "Waiting for dispatched steps",
                SinceUtc = DateTime.UtcNow,
                LastSeenUtc = DateTime.UtcNow
            });
    }

    internal async Task CreateAgentLogAsync(string message, Action<ExtraPropertyDictionary>? configureProperties = null)
    {
        var log = new AgentLogUpsertDto
        {
            AgentId = _agent.Id,
            Message = message
        };

        configureProperties?.Invoke(log.ExtraProperties);

        await _agentLogAppService.CreateAgentLogForClientAsync(log);
    }

    private static string L(string name)
    {
        return new FixedLocalizableString(name).Value;
    }
}