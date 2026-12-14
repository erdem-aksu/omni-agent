using Medallion.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Services;
using Volo.Abp.Modularity;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainModule),
    typeof(OmniAgentTestBaseModule)
)]
public class OmniAgentDomainTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.TryAddSingleton<IDistributedLockProvider, NullDistributedLockProvider>();

        context.Services.AddHttpClient();
    }
}