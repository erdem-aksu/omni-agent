using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Controllers;

[Route("api/agent-skills")]
[RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
public class AgentSkillExportController : OmniAgentControllerBase
{
    private readonly IAgentSkillAppService _agentSkillAppService;

    public AgentSkillExportController(IAgentSkillAppService agentSkillAppService)
    {
        _agentSkillAppService = agentSkillAppService;
    }

    [Route("export/{id:guid}")]
    [HttpGet]
    public async Task<FileContentResult> ExportAsync(Guid id)
    {
        var export = await _agentSkillAppService.ExportAsync(id);

        return File(export.Content, "application/zip", export.FileName);
    }
}