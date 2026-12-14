using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.VirtualFileSystem;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentApplicationContractsModule),
    typeof(AbpIdentityHttpApiClientModule),
    typeof(AbpPermissionManagementHttpApiClientModule)
)]
public class OmniAgentHttpApiClientModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddHttpClientProxies(typeof(OmniAgentApplicationContractsModule).Assembly);

        Configure<AbpVirtualFileSystemOptions>(options => { options.FileSets.AddEmbedded<OmniAgentHttpApiClientModule>(); });
    }
}