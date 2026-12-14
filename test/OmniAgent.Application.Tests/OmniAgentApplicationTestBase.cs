using Volo.Abp.Modularity;

namespace OmniAgent;

public abstract class OmniAgentApplicationTestBase<TStartupModule> : OmniAgentTestBase<TStartupModule>
    where TStartupModule : IAbpModule;
