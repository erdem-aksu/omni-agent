using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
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

    public abstract KernelPlugin CreateKernelPlugin();

    // ReSharper disable once MemberCanBeProtected.Global
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IStringLocalizerFactory StringLocalizerFactory => LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

    protected IAgentApprovalGate ApprovalGate
    {
        get
        {
            if (LazyServiceProvider == null)
            {
                return FileAgentApprovalGate.Instance;
            }

            return LazyServiceProvider.LazyGetService<IAgentApprovalGate>() ?? FileAgentApprovalGate.Instance;
        }
    }

    protected Task EnsurePluginApprovedAsync(string action) =>
        ApprovalGate.EnsureApprovedAsync(Configuration, action, Definition?.Name);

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