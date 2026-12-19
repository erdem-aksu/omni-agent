using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public abstract class BaseAgentPlugin : IAgentKernelPlugin, ITransientDependency
{
    public AgentPluginConfigurationDictionary Configuration { get; private set; } = new();

    public AgentPluginDefinition Definition { get; private set; } = null!;

    protected Kernel Kernel { get; private set; } = null!;

    public virtual Task InitializeAsync(AgentKernelPluginContext context)
    {
        Configuration = context.Configuration;
        Definition = context.Definition;
        Kernel = context.Kernel;

        LocalAccessGuard.ProtectApprovalDirectory(context.Configuration);

        return Task.CompletedTask;
    }

    public virtual KernelPlugin CreateKernelPlugin()
    {
        var functions = GetType()
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.IsDefined(typeof(KernelFunctionAttribute)) && IsToolAvailable(x))
            .OrderBy(x => x.MetadataToken)
            .Select(x => KernelFunctionFactory.CreateFromMethod(x, this, CreateToolOptions(x)))
            .ToList();

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    protected virtual bool IsToolAvailable(MethodInfo tool) => true;

    // ReSharper disable once MemberCanBeProtected.Global
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IStringLocalizerFactory StringLocalizerFactory => LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

    protected ProcessEnvironmentOptions ProcessEnvironment =>
        LazyServiceProvider.LazyGetRequiredService<IOptions<ProcessEnvironmentOptions>>().Value;

    protected static KernelFunction CreateTool(Delegate method, IEnumerable<KernelParameterMetadata>? parameters = null) =>
        KernelFunctionFactory.CreateFromMethod(method, CreateToolOptions(method.Method, parameters));

    private static KernelFunctionFromMethodOptions CreateToolOptions(
        MethodInfo method,
        IEnumerable<KernelParameterMetadata>? parameters = null) =>
        new()
        {
            Parameters = parameters,
            AdditionalMetadata = new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?>
                {
                    [AgentPluginToolApproval.DefaultMetadataKey] =
                        method.GetCustomAttribute<RequiresApprovalByDefaultAttribute>() != null,
                    [HasSideEffectsAttribute.MetadataKey] = method.GetCustomAttribute<HasSideEffectsAttribute>() != null,
                    [AgentPluginToolApproval.CommandLineArgumentsMetadataKey] = method.GetParameters()
                        .Where(x => x.GetCustomAttribute<CommandLineArgumentAttribute>() != null)
                        .Select(x => x.Name!)
                        .ToArray()
                }
            )
        };

    protected Type? LocalizationResource { get; set; } = typeof(OmniAgentResource);

    protected LocalizableString LS(string name) => new(LocalizationResource, name);

    protected IStringLocalizer L
    {
        get
        {
            field ??= CreateLocalizer();

            return field;
        }
    }

    private IStringLocalizer CreateLocalizer()
    {
        if (LocalizationResource != null)
        {
            return StringLocalizerFactory.Create(LocalizationResource);
        }

        var localizer = StringLocalizerFactory.CreateDefaultOrNull();
        if (localizer == null)
        {
            throw new AbpException($"Set {nameof(LocalizationResource)} or define the default localization resource type (by configuring the {nameof(AbpLocalizationOptions)}.{nameof(AbpLocalizationOptions.DefaultResourceType)}) to be able to use the {nameof(L)} object!");
        }

        return localizer;
    }
}