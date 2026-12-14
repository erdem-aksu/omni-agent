using System.Threading.Tasks;

namespace OmniAgent.Data;

public interface IDbSchemaMigrator
{
    Task MigrateAsync();
}
