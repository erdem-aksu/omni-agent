using Volo.Abp.Modularity;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentApplicationModule),
    typeof(OmniAgentDomainTestModule)
)]
public class OmniAgentApplicationTestModule : AbpModule;