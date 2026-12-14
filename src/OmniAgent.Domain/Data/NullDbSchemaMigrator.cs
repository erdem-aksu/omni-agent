using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Data;

/* This is used if database provider does't define
 * IOmniAgentDbSchemaMigrator implementation.
 */
public class NullDbSchemaMigrator : IDbSchemaMigrator, ITransientDependency
{
    public Task MigrateAsync()
    {
        return Task.CompletedTask;
    }
}
