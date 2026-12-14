using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentPluginAppService : IApplicationService
{
    Task<ExecutePluginUiActionResultDto> ExecutePluginUiActionAsync(ExecutePluginUiActionDto input);

    Task<string?> GetPluginRedirectUrlAsync(ExecutePluginUiActionDto input);
}