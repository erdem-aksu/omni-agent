using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using Volo.Abp.Modularity;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainCommonModule),
    typeof(OmniAgentApplicationContractsModule)
)]
public class OmniAgentApplicationCommonModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        RegisterModelConfigurers(context);
    }

    private static void RegisterModelConfigurers(ServiceConfigurationContext context)
    {
        var configurerInterfaces = new[]
        {
            typeof(IAgentLanguageModelConfigurer),
            typeof(IAgentImageModelConfigurer),
            typeof(IAgentVideoModelConfigurer),
            typeof(IAgentAudioModelConfigurer),
            typeof(IAgentEmbeddingModelConfigurer)
        };

        foreach (var type in typeof(AgentKernelBuilder).Assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface)
            {
                continue;
            }

            foreach (var configurerInterface in configurerInterfaces.Where(type.IsAssignableTo))
            {
                context.Services.AddTransient(configurerInterface, type);
            }
        }
    }
}