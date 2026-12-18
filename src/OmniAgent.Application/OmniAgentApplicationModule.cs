using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Approvals;
using Volo.Abp.AspNetCore;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.UI.Navigation;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainModule),
    typeof(OmniAgentApplicationContractsModule),
    typeof(OmniAgentApplicationCommonModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpPermissionManagementApplicationModule),
    typeof(AbpUiNavigationModule),
    typeof(AbpAspNetCoreAbstractionsModule)
)]
public class OmniAgentApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // The request URL carries the bot token, so this client has no request logging or tracing.
        context.Services.AddHttpClient(TelegramApprovalChannel.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(
                () => new SocketsHttpHandler { ActivityHeadersPropagator = null, AllowAutoRedirect = false }
            )
            .RemoveAllLoggers();
    }
}