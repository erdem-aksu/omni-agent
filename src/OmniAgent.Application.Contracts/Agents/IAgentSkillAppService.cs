using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentSkillAppService : IApplicationService
{
    Task<List<AgentSkillDto>> GetListAsync();

    Task<PagedListDto<AgentSkillDto>> GetPagedListAsync(PagedListRequestDto input);

    Task<AgentSkillDto> GetAsync(Guid id);

    Task<List<AgentSkillDto>> GetManyAsync(List<Guid> ids);

    Task<AgentSkillDto> UpsertAsync(AgentSkillUpsertDto input);

    Task DeleteAsync(Guid id);

    Task<List<AgentSkillAttachmentDto>> GetAgentSkillsAsync(Guid agentId);

    Task<List<AgentSkillPackageDto>> PreviewZipAsync(byte[] content);

    Task<List<AgentSkillPackageDto>> PreviewGitHubAsync(string url);

    Task<List<AgentSkillDto>> ImportAsync(List<AgentSkillPackageDto> packages);

    Task<AgentSkillExportDto> ExportAsync(Guid id);

    Task<List<AgentSkillProposalDto>> GetProposalsAsync();

    Task ApproveProposalAsync(Guid id, string? skillConcurrencyStamp);

    Task RejectProposalAsync(Guid id);
}