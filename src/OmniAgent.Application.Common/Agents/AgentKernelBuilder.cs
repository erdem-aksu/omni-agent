using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using ModelContextProtocol.Client;
using OmniAgent.Agents.Budget;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Localization;
using OmniAgent.SemanticKernel;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents;

public class AgentKernelBuilder : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private IStringLocalizer L => LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>();

    private readonly Lazy<Dictionary<string, IAgentLanguageModelConfigurer>> _languageConfigurers;
    private readonly Lazy<Dictionary<string, IAgentImageModelConfigurer>> _imageConfigurers;
    private readonly Lazy<Dictionary<string, IAgentVideoModelConfigurer>> _videoConfigurers;
    private readonly Lazy<Dictionary<string, IAgentAudioModelConfigurer>> _audioConfigurers;
    private readonly Lazy<Dictionary<string, IAgentEmbeddingModelConfigurer>> _embeddingConfigurers;
    private readonly Lazy<Dictionary<string, IAgentLanguageModelConfigurer>> _languageProtocolConfigurers;
    private readonly Lazy<Dictionary<string, IAgentImageModelConfigurer>> _imageProtocolConfigurers;
    private readonly Lazy<Dictionary<string, IAgentAudioModelConfigurer>> _audioProtocolConfigurers;
    private readonly Lazy<Dictionary<string, IAgentEmbeddingModelConfigurer>> _embeddingProtocolConfigurers;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IServiceProvider _serviceProvider;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IHttpMessageHandlerFactory _httpMessageHandlerFactory;

    public AgentKernelBuilder(
        IHttpClientFactory httpClientFactory,
        IHttpMessageHandlerFactory httpMessageHandlerFactory,
        IServiceProvider serviceProvider,
        AgentPluginManager agentPluginManager)
    {
        _httpClientFactory = httpClientFactory;
        _httpMessageHandlerFactory = httpMessageHandlerFactory;
        _serviceProvider = serviceProvider;
        _agentPluginManager = agentPluginManager;
        _languageConfigurers = new Lazy<Dictionary<string, IAgentLanguageModelConfigurer>>(() => BuildConfigurerDictionary<IAgentLanguageModelConfigurer>(c => c.ProviderId));
        _imageConfigurers = new Lazy<Dictionary<string, IAgentImageModelConfigurer>>(() => BuildConfigurerDictionary<IAgentImageModelConfigurer>(c => c.ProviderId));
        _videoConfigurers = new Lazy<Dictionary<string, IAgentVideoModelConfigurer>>(() => BuildConfigurerDictionary<IAgentVideoModelConfigurer>(c => c.ProviderId));
        _audioConfigurers = new Lazy<Dictionary<string, IAgentAudioModelConfigurer>>(() => BuildConfigurerDictionary<IAgentAudioModelConfigurer>(c => c.ProviderId));
        _embeddingConfigurers = new Lazy<Dictionary<string, IAgentEmbeddingModelConfigurer>>(() => BuildConfigurerDictionary<IAgentEmbeddingModelConfigurer>(c => c.ProviderId));
        _languageProtocolConfigurers = new Lazy<Dictionary<string, IAgentLanguageModelConfigurer>>(() => BuildProtocolDictionary<IAgentLanguageModelConfigurer>());
        _imageProtocolConfigurers = new Lazy<Dictionary<string, IAgentImageModelConfigurer>>(() => BuildProtocolDictionary<IAgentImageModelConfigurer>());
        _audioProtocolConfigurers = new Lazy<Dictionary<string, IAgentAudioModelConfigurer>>(() => BuildProtocolDictionary<IAgentAudioModelConfigurer>());
        _embeddingProtocolConfigurers = new Lazy<Dictionary<string, IAgentEmbeddingModelConfigurer>>(() => BuildProtocolDictionary<IAgentEmbeddingModelConfigurer>());
    }

    public async Task<Kernel> BuildKernelAsync(AgentDto agent, bool initializePlugins = true, bool initModels = true, CancellationToken cancellationToken = default)
    {
        try
        {
            var builder = Kernel.CreateBuilder();

            PromptExecutionSettings? promptExecutionSettings = null;
            PromptExecutionSettings? imagePromptExecutionSettings = null;
            PromptExecutionSettings? videoPromptExecutionSettings = null;
            PromptExecutionSettings? audioPromptExecutionSettings = null;

            if (initModels)
            {
                promptExecutionSettings = ConfigureLanguageModel(builder, agent);
                imagePromptExecutionSettings = ConfigureImageGeneration(builder, agent);
                videoPromptExecutionSettings = ConfigureVideoGeneration(builder, agent);
                audioPromptExecutionSettings = ConfigureAudioGeneration(builder, agent);
                ConfigureEmbeddingGeneration(builder, agent);

                var tokenBudget = LazyServiceProvider.LazyGetRequiredService<ITokenBudget>();
                BudgetedChatCompletionService.Decorate(
                    builder.Services,
                    inner => new BudgetedChatCompletionService(inner, tokenBudget, agent.Id, L["MonthlyTokenLimitExceeded"])
                );

                var languageConfigurer = GetLanguageConfigurer(agent.ModelConfig);
                var supportsFunctionCalling = languageConfigurer.SupportsFunctionCalling
                                              && (agent.ModelConfig.ProviderSupportsFunctionCalling ?? true);

                promptExecutionSettings.FunctionChoiceBehavior = supportsFunctionCalling
                    ? FunctionChoiceBehavior.Auto(
                        autoInvoke: false,
                        options: new FunctionChoiceBehaviorOptions
                        {
                            RetainArgumentTypes = true,
                            AllowConcurrentInvocation = true
                        }
                    )
                    : FunctionChoiceBehavior.None();
            }

            var kernel = builder.Build();

            kernel.Data["AgentId"] = agent.Id;
            kernel.AutoFunctionInvocationFilters.Add(new ChatToolActivityFilter());
            kernel.FunctionInvocationFilters.Add(new AgentRunRecorderFilter());
            kernel.FunctionInvocationFilters.Add(new ToolIdempotencyFilter());
            kernel.FunctionInvocationFilters.Add(
                new ToolApprovalFilter(
                    LazyServiceProvider.LazyGetRequiredService<IAgentApprovalGate>(),
                    LazyServiceProvider.LazyGetService<IToolPolicyAuditor>()
                )
            );
            kernel.FunctionInvocationFilters.Add(new SideEffectTrackingFilter());
            kernel.AutoFunctionInvocationFilters.Add(new ToolResultLimitFilter());

            if (agent.ToolPolicies.Count > 0)
            {
                kernel.Data[ToolApprovalFilter.PolicyRulesKey] = agent.ToolPolicies;
            }

            if (promptExecutionSettings != null)
            {
                kernel.Data["PromptExecutionSettings"] = promptExecutionSettings;
            }

            if (imagePromptExecutionSettings != null)
            {
                kernel.Data["ImagePromptExecutionSettings"] = imagePromptExecutionSettings;
            }

            if (videoPromptExecutionSettings != null)
            {
                kernel.Data["VideoPromptExecutionSettings"] = videoPromptExecutionSettings;
            }

            if (audioPromptExecutionSettings != null)
            {
                kernel.Data["AudioPromptExecutionSettings"] = audioPromptExecutionSettings;
            }

            if (initializePlugins)
            {
                await LoadAgentPluginsAsync(kernel, agent);

                if (agent.Skills.Count > 0 || agent.AllowSkillProposals)
                {
                    kernel.Plugins.Add(CreateSkillPlugin(agent));
                }

                await LoadMcpServersAsync(kernel, agent);
            }

            return kernel;
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToBuildKernel"], details: ex.Message, innerException: ex);
        }
    }

    private KernelPlugin CreateSkillPlugin(AgentDto agent)
    {
        IAgentSkillClientAppService Client() => LazyServiceProvider.LazyGetRequiredService<IAgentSkillClientAppService>();

        return AgentSkillKernelPlugin.Create(
            agent.Skills,
            (skillId, path) => Client().ReadFileAsync(new AgentSkillFileReadDto { SkillId = skillId, Path = path }),
            agent.AllowSkillProposals ? input => Client().ProposeAsync(input) : null
        );
    }

    private PromptExecutionSettings ConfigureLanguageModel(IKernelBuilder builder, AgentDto agent)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient("ModelProvider");

            if (string.IsNullOrWhiteSpace(agent.ModelConfig.Model))
            {
                throw new UserFriendlyException(L["Validation:Required", L["TextModel"]]);
            }

            return GetLanguageConfigurer(agent.ModelConfig).Configure(builder, agent.ModelConfig, httpClient);
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToConfigureLanguageModel"], details: ex.Message, innerException: ex);
        }
    }

    private PromptExecutionSettings? ConfigureImageGeneration(IKernelBuilder builder, AgentDto agent)
    {
        if (string.IsNullOrWhiteSpace(agent.ModelConfig.ImageType) || agent.ModelConfig.ImageModel.IsNullOrEmpty())
        {
            return null;
        }

        try
        {
            var imageHttpClient = _httpClientFactory.CreateClient("ModelProviderImage");

            return GetImageConfigurer(agent.ModelConfig).Configure(builder, agent.ModelConfig, imageHttpClient);
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToConfigureImageGeneration"], details: ex.Message, innerException: ex);
        }
    }

    private PromptExecutionSettings? ConfigureVideoGeneration(IKernelBuilder builder, AgentDto agent)
    {
        if (string.IsNullOrWhiteSpace(agent.ModelConfig.VideoType) || agent.ModelConfig.VideoModel.IsNullOrEmpty())
        {
            return null;
        }

        try
        {
            var videoHttpClient = _httpClientFactory.CreateClient("ModelProviderVideo");

            return GetVideoConfigurer(agent.ModelConfig).Configure(builder, agent.ModelConfig, videoHttpClient);
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToConfigureVideoGeneration"], details: ex.Message, innerException: ex);
        }
    }

    private PromptExecutionSettings? ConfigureAudioGeneration(IKernelBuilder builder, AgentDto agent)
    {
        if (string.IsNullOrWhiteSpace(agent.ModelConfig.AudioType) || agent.ModelConfig.AudioModel.IsNullOrEmpty())
        {
            return null;
        }

        try
        {
            var audioHttpClient = _httpClientFactory.CreateClient("ModelProviderAudio");

            return GetAudioConfigurer(agent.ModelConfig).Configure(builder, agent.ModelConfig, audioHttpClient);
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToConfigureAudioGeneration"], details: ex.Message, innerException: ex);
        }
    }

    private void ConfigureEmbeddingGeneration(IKernelBuilder builder, AgentDto agent)
    {
        if (string.IsNullOrWhiteSpace(agent.ModelConfig.EmbeddingType) || agent.ModelConfig.EmbeddingModel.IsNullOrEmpty())
        {
            return;
        }

        try
        {
            var embeddingHttpClient = _httpClientFactory.CreateClient("ModelProviderEmbedding");

            GetEmbeddingConfigurer(agent.ModelConfig).Configure(builder, agent.ModelConfig, embeddingHttpClient);
        }
        catch (Exception ex)
        {
            if (ex is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToConfigureEmbeddingGeneration"], details: ex.Message, innerException: ex);
        }
    }

    private Dictionary<string, T> BuildConfigurerDictionary<T>(Func<T, string> selector) where T : class =>
        LazyServiceProvider.LazyGetRequiredService<IEnumerable<T>>()
            .GroupBy(x => NormalizeProviderId(selector(x)))
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, T> BuildProtocolDictionary<T>() where T : class =>
        LazyServiceProvider.LazyGetRequiredService<IEnumerable<T>>()
            .OfType<IAgentModelProtocolConfigurer>()
            .GroupBy(x => NormalizeProviderId(x.ProtocolKind))
            .ToDictionary(g => g.Key, g => (T) g.First(), StringComparer.OrdinalIgnoreCase);

    private static string NormalizeProviderId(string? providerId) =>
        providerId?.Trim().ToLowerInvariant() ?? string.Empty;

    private IAgentLanguageModelConfigurer GetLanguageConfigurer(AgentModelConfigDto config)
    {
        if (_languageConfigurers.Value.TryGetValue(NormalizeProviderId(config.Type), out var configurer))
        {
            return configurer;
        }

        var protocolKind = ResolveProtocolKind(config);

        if (protocolKind != null && _languageProtocolConfigurers.Value.TryGetValue(protocolKind, out var protocolConfigurer))
        {
            return protocolConfigurer;
        }

        throw new ArgumentOutOfRangeException($"Unsupported model provider type: {config.Type}");
    }

    private IAgentImageModelConfigurer GetImageConfigurer(AgentModelConfigDto config)
    {
        if (_imageConfigurers.Value.TryGetValue(NormalizeProviderId(config.ImageType), out var configurer))
        {
            return configurer;
        }

        var entity = ResolveDbDefinition(config.ImageType);

        if (entity != null)
        {
            if (string.IsNullOrWhiteSpace(config.ImageEndpoint))
            {
                config.ImageEndpoint = entity.DefaultEndpoint;
            }

            if (_imageProtocolConfigurers.Value.TryGetValue(NormalizeProviderId(entity.ProtocolKind), out var protocolConfigurer))
            {
                return protocolConfigurer;
            }
        }

        throw new ArgumentOutOfRangeException($"Unsupported model provider type: {config.ImageType}");
    }

    private IAgentVideoModelConfigurer GetVideoConfigurer(AgentModelConfigDto config)
    {
        if (!_videoConfigurers.Value.TryGetValue(NormalizeProviderId(config.VideoType), out var configurer))
        {
            throw new ArgumentOutOfRangeException($"Unsupported model provider type: {config.VideoType}");
        }

        return configurer;
    }

    private IAgentAudioModelConfigurer GetAudioConfigurer(AgentModelConfigDto config)
    {
        if (_audioConfigurers.Value.TryGetValue(NormalizeProviderId(config.AudioType), out var configurer))
        {
            return configurer;
        }

        var entity = ResolveDbDefinition(config.AudioType);

        if (entity != null)
        {
            if (string.IsNullOrWhiteSpace(config.AudioEndpoint))
            {
                config.AudioEndpoint = entity.DefaultEndpoint;
            }

            if (_audioProtocolConfigurers.Value.TryGetValue(NormalizeProviderId(entity.ProtocolKind), out var protocolConfigurer))
            {
                return protocolConfigurer;
            }
        }

        throw new ArgumentOutOfRangeException($"Unsupported model provider type: {config.AudioType}");
    }

    private IAgentEmbeddingModelConfigurer GetEmbeddingConfigurer(AgentModelConfigDto config)
    {
        if (_embeddingConfigurers.Value.TryGetValue(NormalizeProviderId(config.EmbeddingType), out var configurer))
        {
            return configurer;
        }

        var entity = ResolveDbDefinition(config.EmbeddingType);

        if (entity != null)
        {
            if (string.IsNullOrWhiteSpace(config.EmbeddingEndpoint))
            {
                config.EmbeddingEndpoint = entity.DefaultEndpoint;
            }

            if (_embeddingProtocolConfigurers.Value.TryGetValue(NormalizeProviderId(entity.ProtocolKind), out var protocolConfigurer))
            {
                return protocolConfigurer;
            }
        }

        throw new ArgumentOutOfRangeException($"Unsupported model provider type: {config.EmbeddingType}");
    }

    private string? ResolveProtocolKind(AgentModelConfigDto config)
    {
        if (!string.IsNullOrWhiteSpace(config.ProviderProtocolKind))
        {
            return NormalizeProviderId(config.ProviderProtocolKind);
        }

        var entity = ResolveDbDefinition(config.Type);

        if (entity == null)
        {
            return null;
        }

        config.ProviderProtocolKind = entity.ProtocolKind;
        config.ProviderDefaultEndpoint = entity.DefaultEndpoint;
        config.ProviderSupportsFunctionCalling = entity.SupportsFunctionCalling;
        config.ProviderSupportsStreaming = entity.SupportsStreaming;
        config.ProviderContextLength = entity.ContextLength > 0 ? entity.ContextLength : null;

        return NormalizeProviderId(entity.ProtocolKind);
    }

    private AgentModelProviderDefinition? ResolveDbDefinition(string? providerId)
    {
        try
        {
            var resolver = LazyServiceProvider.LazyGetService<IAgentModelProviderDefinitionResolver>();

            if (resolver == null)
            {
                return null;
            }

            return Task.Run(() => resolver.ResolveDefinitionAsync(providerId)).GetAwaiter().GetResult();
        }
        catch
        {
            // ignore
            return null;
        }
    }

    public async Task LoadAgentPluginsAsync(Kernel kernel, AgentDto agent)
    {
        try
        {
            var enabledPlugins = agent.Plugins.Where(p => p.IsEnabled).ToList();
            if (enabledPlugins.Count == 0)
            {
                return;
            }

            var pluginData = new List<(IAgentKernelPlugin pluginInstance, KernelPlugin kernelPlugin, AgentPluginConfigurationDictionary configuration)>();

            foreach (var plugin in enabledPlugins)
            {
                var pluginDefinition = _agentPluginManager.GetPluginDefinition(plugin.PluginName);
                if (pluginDefinition != null && !pluginDefinition.SupportsNodeKind(agent.NodeKind))
                {
                    LazyServiceProvider.LazyGetRequiredService<ILogger<AgentKernelBuilder>>()
                        .LogWarning(
                            "Skipping plugin {PluginName}: it does not support node kind {NodeKind}",
                            plugin.PluginName,
                            agent.NodeKind
                        );
                    continue;
                }

                IAgentKernelPlugin? pluginInstance;
                try
                {
                    pluginInstance = await _agentPluginManager.CreatePluginInstanceAsync(
                        plugin.PluginName,
                        kernel,
                        _serviceProvider,
                        plugin.Configuration
                    );
                }
                catch (Exception ex)
                {
                    if (ex is UserFriendlyException)
                    {
                        throw;
                    }

                    throw new UserFriendlyException(L["FailedToLoadPlugin", plugin.PluginName], details: ex.Message, innerException: ex);
                }

                if (pluginInstance == null)
                {
                    continue;
                }

                var kernelPlugin = pluginInstance.CreateKernelPlugin();
                pluginData.Add((pluginInstance, kernelPlugin, plugin.Configuration));
            }

            var allPlugins = new List<IAgentKernelPlugin>();
            var approvalRequiredFunctions = ToolApprovalFilter.GetRequiredFunctions(kernel);

            foreach (var pd in pluginData.OrderBy(p => p.pluginInstance.Definition.DisplayOrder).ThenBy(p => p.kernelPlugin.Name, StringComparer.Ordinal))
            {
                kernel.Plugins.Add(pd.kernelPlugin);
                allPlugins.Add(pd.pluginInstance);

                foreach (var function in pd.kernelPlugin)
                {
                    if (AgentPluginToolApproval.IsRequired(pd.configuration, function.Name, function.RequiresApprovalByDefault()))
                    {
                        approvalRequiredFunctions.Add(ToolApprovalFilter.GetKey(function));
                    }
                }
            }

            if (allPlugins.Count > 0)
            {
                kernel.Data["Plugins"] = allPlugins;
            }
        }
        catch (Exception e)
        {
            if (e is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToLoadPlugins"], details: e.Message, innerException: e);
        }
    }

    public static async Task DisposeMcpClientsAsync(Kernel kernel)
    {
        if (!kernel.Data.TryGetValue("McpClients", out var value) || value is not List<McpClient> clients)
        {
            return;
        }

        kernel.Data.Remove("McpClients");

        foreach (var client in clients)
        {
            try
            {
                await client.DisposeAsync();
            }
            catch
            {
                // ignore
            }
        }
    }

    public async Task LoadMcpServersAsync(Kernel kernel, AgentDto agent)
    {
        var mcpClients = new List<McpClient>();

        try
        {
            if (agent.McpServers.Count == 0)
            {
                return;
            }

            var agentMcpAppService = LazyServiceProvider.LazyGetRequiredService<IAgentMcpAppService>();
            var allMcpFunctions = new List<KernelFunction>();
            var approvalRequiredFunctions = ToolApprovalFilter.GetRequiredFunctions(kernel);

            foreach (var mcpServer in agent.McpServers.Where(s => s.IsActive))
            {
                IList<McpClientTool> mcpTools;
                McpClient? mcpClient = null;
                try
                {
                    if (mcpServer.TransportType == AgentMcpTransportType.Stdio)
                    {
                        var processEnvironment = LazyServiceProvider.LazyGetRequiredService<IOptions<ProcessEnvironmentOptions>>().Value;
                        mcpClient = await McpClient.CreateAsync(
                            McpStdioTransportFactory.Create(mcpServer.Name, mcpServer.Endpoint, processEnvironment)
                        );
                    }
                    else
                    {
                        var handler = _httpMessageHandlerFactory.CreateHandler("McpClient");
                        var disposeHandler = false;

                        var accessToken = mcpServer.GetProperty<string>("OAuthAccessToken");
                        if (!string.IsNullOrEmpty(accessToken))
                        {
                            var refreshedServer = await agentMcpAppService.RefreshMcpServerTokenAsync(mcpServer.Id);
                            accessToken = refreshedServer?.GetProperty<string>("OAuthAccessToken") ?? accessToken;

                            handler = new McpAuthDelegatingHandler(
                                mcpServer.Id,
                                accessToken,
                                agentMcpAppService,
                                handler,
                                disposeInnerHandler: false
                            );
                            disposeHandler = true;
                        }

                        var client = new HttpClient(handler, disposeHandler) { Timeout = TimeSpan.FromMinutes(1) };

                        mcpClient = await McpClient.CreateAsync(
                            clientTransport: new HttpClientTransport(
                                new HttpClientTransportOptions
                                {
                                    Endpoint = new Uri(mcpServer.Endpoint),
                                    ConnectionTimeout = TimeSpan.FromSeconds(30),
                                    AdditionalHeaders = mcpServer.Headers?.ToDictionary(h => h.Name, h => h.Value)
                                },
                                client,
                                ownsHttpClient: true
                            )
                        );
                    }

                    mcpTools = await mcpClient.ListToolsAsync();
                }
                catch (Exception ex)
                {
                    if (mcpClient != null)
                    {
                        try
                        {
                            await mcpClient.DisposeAsync();
                        }
                        catch
                        {
                            // ignore
                        }
                    }

                    if (ex is UserFriendlyException)
                    {
                        throw;
                    }

                    throw new UserFriendlyException(L["FailedToLoadMcpServer", mcpServer.Name], details: ex.Message, innerException: ex);
                }

                if (mcpTools.Count == 0)
                {
                    await mcpClient!.DisposeAsync();
                    continue;
                }

                mcpClients.Add(mcpClient!);

                var mcpFunctions = new List<KernelFunction>();

                foreach (var mcpTool in mcpTools)
                {
                    using var cultureChange = CultureHelper.Use(CultureInfo.InvariantCulture);
                    var mcpToolClone = mcpTool.WithName(mcpTool.Name.Underscore().Pascalize());
                    var kernelFunction = mcpToolClone.AsKernelFunction().Clone(mcpServer.Name);
                    mcpFunctions.Add(kernelFunction);
                    allMcpFunctions.Add(kernelFunction);

                    var annotations = mcpTool.ProtocolTool.Annotations;

                    if (ToolApprovalFilter.RequiresApproval(mcpServer.ApprovalMode, annotations?.ReadOnlyHint, annotations?.DestructiveHint))
                    {
                        approvalRequiredFunctions.Add(ToolApprovalFilter.GetKey(kernelFunction));
                    }
                }

                var kernelPlugin = kernel.CreatePluginFromFunctions(mcpServer.Name, mcpFunctions);
                kernel.Plugins.Add(kernelPlugin);
            }

            if (allMcpFunctions.Count > 0)
            {
                kernel.Data["McpFunctions"] = allMcpFunctions;
            }

            if (mcpClients.Count > 0)
            {
                kernel.Data["McpClients"] = mcpClients;
            }
        }
        catch (Exception e)
        {
            foreach (var client in mcpClients)
            {
                try
                {
                    await client.DisposeAsync();
                }
                catch
                {
                    // ignore
                }
            }

            kernel.Data.Remove("McpClients");

            if (e is UserFriendlyException)
            {
                throw;
            }

            throw new UserFriendlyException(L["FailedToLoadMcpServers"], details: e.Message, innerException: e);
        }
    }
}