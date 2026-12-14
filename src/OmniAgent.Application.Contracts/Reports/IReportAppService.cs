using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Reports;

public interface IReportAppService : IApplicationService
{
    Task<AgentStatisticsDto> GetAgentStatisticsAsync();

    Task<TokenUsageDto> GetMyTokenUsageAsync();
}