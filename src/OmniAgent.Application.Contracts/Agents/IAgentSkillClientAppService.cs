using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

/// <summary>
/// What an agent worker may do with skills. There is deliberately no way to approve a proposal here.
/// </summary>
public interface IAgentSkillClientAppService : IApplicationService
{
    Task<string?> ReadFileAsync(AgentSkillFileReadDto input);

    Task<string> ProposeAsync(AgentSkillProposalCreateDto input);
}