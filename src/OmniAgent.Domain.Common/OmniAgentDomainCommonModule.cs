using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.DataMasking;
using OmniAgent.Security;
using Volo.Abp.Caching;
using Volo.Abp.Mapperly;
using Volo.Abp.Modularity;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainSharedModule),
    typeof(AbpCachingModule),
    typeof(AbpMapperlyModule)
)]
public class OmniAgentDomainCommonModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddHttpClient();

        Configure<DataMaskingOptions>(context.Services.GetConfiguration().GetSection(DataMaskingOptions.SectionName));
        context.Services.AddTransient<DataMaskingHandler>();

        string[] modelClients = ["ModelProvider", "ModelProviderImage", "ModelProviderVideo", "ModelProviderAudio", "ModelProviderEmbedding"];

        foreach (var name in modelClients)
        {
            context.Services.AddHttpClient(name)
                .ConfigurePrimaryHttpMessageHandler(
                    (_, services) => SecurityValidatingSocketsHandler.Create(services.GetRequiredService<IConfiguration>())
                )
                .AddHttpMessageHandler<DataMaskingHandler>()
                .AddHttpMessageHandler<SecurityValidatingHttpMessageHandler>()
                .SetHandlerLifetime(TimeSpan.FromMinutes(5));
        }

        context.Services.AddHttpClient("AgentHttpPlugin")
            .ConfigurePrimaryHttpMessageHandler(
                (_, services) => SecurityValidatingSocketsHandler.Create(services.GetRequiredService<IConfiguration>())
            )
            .AddHttpMessageHandler<SecurityValidatingHttpMessageHandler>()
            .SetHandlerLifetime(TimeSpan.FromMinutes(5));

        context.Services.AddHttpClient("CommonPlugin")
            .ConfigurePrimaryHttpMessageHandler(
                (_, services) => SecurityValidatingSocketsHandler.Create(services.GetRequiredService<IConfiguration>())
            )
            .AddHttpMessageHandler<SecurityValidatingHttpMessageHandler>()
            .SetHandlerLifetime(TimeSpan.FromMinutes(2));

        context.Services.AddHttpClient("AgentSkillGitHub")
            .ConfigurePrimaryHttpMessageHandler(
                (_, services) => SecurityValidatingSocketsHandler.Create(services.GetRequiredService<IConfiguration>())
            )
            .AddHttpMessageHandler<SecurityValidatingHttpMessageHandler>()
            .SetHandlerLifetime(TimeSpan.FromMinutes(5));

        context.Services.AddHttpClient("McpClient")
            .ConfigurePrimaryHttpMessageHandler(
                (_, services) => SecurityValidatingSocketsHandler.Create(services.GetRequiredService<IConfiguration>())
            )
            .AddHttpMessageHandler<SecurityValidatingHttpMessageHandler>()
            .SetHandlerLifetime(TimeSpan.FromMinutes(5));
    }

}
