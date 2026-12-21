using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.ObjectExtending;
using Volo.Abp.DependencyInjection;
using Volo.Abp.IdentityModel;
using Volo.Abp.Localization;

namespace OmniAgent.Workers;

/// <summary>
/// Owns the agent's connection to the internal hub and the plugin event sources running on the
/// worker. Event sources only report that something happened; the server decides which
/// automation runs.
/// </summary>
public class AgentRealTimeListenerManager : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private readonly IConfiguration _configuration;
    private readonly IIdentityModelAuthenticationService _authenticationService;
    private readonly AbpIdentityClientOptions _identityClientOptions;

    private HubConnection? _hubConnection;
    private volatile bool _stopping;
    private readonly List<IAgentEventSourcePlugin> _eventSourcePlugins = [];

    public AgentRealTimeListenerManager(
        IConfiguration configuration,
        IIdentityModelAuthenticationService authenticationService,
        IOptions<AbpIdentityClientOptions> identityClientOptions,
        IAbpLazyServiceProvider lazyServiceProvider)
    {
        _configuration = configuration;
        _authenticationService = authenticationService;
        _identityClientOptions = identityClientOptions.Value;
        LazyServiceProvider = lazyServiceProvider;
    }

    internal CancellationToken StoppingToken { get; set; }

    private AgentWorker Worker => LazyServiceProvider.LazyGetRequiredService<AgentWorker>();

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping = true;

        if (_hubConnection != null)
        {
            try
            {
                await _hubConnection.StopAsync(cancellationToken);
            }
            catch
            {
                // ignored
            }
        }

        await StopPluginEventListenersAsync(cancellationToken);
    }

    public async Task StopPluginEventListenersAsync(CancellationToken cancellationToken)
    {
        foreach (var plugin in _eventSourcePlugins.ToList())
        {
            try
            {
                await plugin.StopListeningAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                await Worker.CreateAgentLogAsync(
                    L("AgentLog.ErrorStoppingPluginEventListener"),
                    p => p.AddProperty("PluginName", plugin.Definition.Name)
                        .AddProperty("Exception", ex.Message)
                );
            }
        }

        _eventSourcePlugins.Clear();
    }

    public async Task StartPluginEventListenersAsync(CancellationToken cancellationToken)
    {
        if (_hubConnection == null)
        {
            return;
        }

        try
        {
            var hubPublisher = new AgentHubEventPublisher(_hubConnection);

            var plugins = Worker.Kernel.Data.TryGetValue("Plugins", out var pluginsObj) && pluginsObj is List<IAgentKernelPlugin> pluginList
                ? pluginList
                : [];

            foreach (var plugin in plugins.OfType<IAgentEventSourcePlugin>())
            {
                try
                {
                    await plugin.StartListeningAsync(hubPublisher, cancellationToken);
                }
                catch (Exception ex)
                {
                    await Worker.CreateAgentLogAsync(
                        L("AgentLog.ErrorStartingPluginEventListener"),
                        p => p.AddProperty("PluginName", plugin.Definition.Name)
                            .AddProperty("Exception", ex.Message)
                    );
                    continue;
                }

                _eventSourcePlugins.Add(plugin);

                await Worker.CreateAgentLogAsync(
                    L("AgentLog.PluginEventListenerStarted"),
                    p => p.AddProperty("PluginName", plugin.Definition.Name)
                );
            }
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.ErrorStartingPluginEventListeners"),
                p => p.AddProperty("Exception", ex.Message)
            );
        }
    }

    public async Task InitializeRealTimeListenersAsync(CancellationToken cancellationToken)
    {
        try
        {
            var accessToken = await _authenticationService.GetAccessTokenAsync(_identityClientOptions.IdentityClients.GetOrDefault("Default")!);

            _hubConnection = new HubConnectionBuilder()
                .WithUrl(
                    _configuration["RemoteServices:Default:BaseUrl"]?.RemovePostFix("/") + _configuration["App:AgentHubPath"]?.EnsureStartsWith('/') + $"?agentId={Worker.Agent.Id}",
                    options =>
                    {
                        options.AccessTokenProvider = () => Task.FromResult(accessToken)!;
                        options.Headers[AgentClientConsts.HeaderName] = _configuration["Agent:ClientToken"] ?? string.Empty;
                    }
                )
                .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)])
                .Build();

            _hubConnection.Reconnecting += _ =>
            {
                // The in-flight step results can no longer reach the server, so stop the work they belong to.
                CancelRunningSteps();

                return Task.CompletedTask;
            };

            _hubConnection.Closed += async error =>
            {
                if (_stopping)
                {
                    return;
                }

                CancelRunningSteps();

                await Worker.CreateAgentLogAsync(
                    L("AgentLog.ConnectionClosed"),
                    p => p.AddProperty("Exception", error?.Message ?? "No error")
                );

                Environment.ExitCode = 1;
                LazyServiceProvider.LazyGetService<IHostApplicationLifetime>()?.StopApplication();
            };

            _hubConnection.On<Guid?>("CancelAgentRuns", runId => Worker.CancelRuns(runId));

            _hubConnection.On<AgentStepDispatchDto, AgentStepDispatchResultDto>(
                "ExecuteStep",
                dispatch => LazyServiceProvider.LazyGetRequiredService<DispatchedStepExecutor>()
                    .ExecuteAsync(dispatch, Worker.Kernel, Worker.Agent, StoppingToken)
            );

            _hubConnection.On<McpStdioTestDto, McpServerTestResultDto>(
                "TestMcpServer",
                input => LazyServiceProvider.LazyGetRequiredService<McpConnectionTester>().TestStdioAsync(input)
            );

            await _hubConnection.StartAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.FailedToInitializeRealTimeListeners"),
                p => p.AddProperty("Exception", ex.Message)
            );
        }
    }

    public async Task ReportActivityAsync(AgentActivityDto activity)
    {
        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return;
        }

        try
        {
            activity.LastSeenUtc = DateTime.UtcNow;

            if (activity.SinceUtc == default)
            {
                activity.SinceUtc = activity.LastSeenUtc;
            }

            await _hubConnection.SendAsync("ReportAgentActivity", JsonSerializer.Serialize(activity));
        }
        catch
        {
            // ignore
        }
    }

    private void CancelRunningSteps() => Worker.CancelRuns(null);

    private string L(string name)
    {
        return new FixedLocalizableString(name).Value;
    }
}