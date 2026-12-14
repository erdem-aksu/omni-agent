using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.ObjectExtending;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Validation;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainSharedModule),
    typeof(AbpIdentityApplicationContractsModule),
    typeof(AbpPermissionManagementApplicationContractsModule),
    typeof(AbpObjectExtendingModule)
)]
public class OmniAgentApplicationContractsModule : AbpModule
{
    public override void PostConfigureServices(ServiceConfigurationContext context)
    {
        PostConfigure<AbpPermissionOptions>(
            options => { options.DefinitionProviders.Remove<IdentityPermissionDefinitionProvider>(); }
        );

        PostConfigure<AbpValidationOptions>(
            options => { options.ObjectValidationContributors.Remove<DataAnnotationObjectValidationContributor>(); }
        );
    }
}