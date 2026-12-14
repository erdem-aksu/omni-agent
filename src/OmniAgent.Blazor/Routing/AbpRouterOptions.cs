using System.Reflection;

namespace OmniAgent.Blazor.Routing;

public class AbpRouterOptions
{
    public Assembly AppAssembly { get; set; } = null!;

    public RouterAssemblyList AdditionalAssemblies { get; }

    public AbpRouterOptions()
    {
        AdditionalAssemblies = [];
    }
}
