using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentTokenUsageAppService : IApplicationService
{
    Task<bool> IsAvailableForClientAsync();

    Task ReportForClientAsync(long tokens);
}