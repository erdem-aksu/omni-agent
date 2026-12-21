using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Providers;
using OmniAgent.BlobStoring;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using Volo.Abp.BlobStoring;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class LibraryAutomationAppService : OmniAgentAppService, ILibraryAutomationAppService
{
    private readonly IRepository<LibraryAutomation, Guid> _templateRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IBlobContainer _blobContainer;
    private readonly IFileUrlProvider _fileUrlProvider;
    private readonly LibraryAutomationFromAgentBuilder _templateBuilder;
    private readonly AgentModelProviderValidator _agentModelProviderValidator;

    public LibraryAutomationAppService(
        IRepository<LibraryAutomation, Guid> templateRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> automationRepository,
        IBlobContainer blobContainer,
        IFileUrlProvider fileUrlProvider,
        LibraryAutomationFromAgentBuilder templateBuilder,
        AgentModelProviderValidator agentModelProviderValidator)
    {
        _templateRepository = templateRepository;
        _agentRepository = agentRepository;
        _automationRepository = automationRepository;
        _blobContainer = blobContainer;
        _fileUrlProvider = fileUrlProvider;
        _templateBuilder = templateBuilder;
        _agentModelProviderValidator = agentModelProviderValidator;
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Default)]
    public async Task<GridPagedResultDto<LibraryAutomationListDto>> GetGridPagedListAsync(GridPagedResultRequestDto input)
    {
        var result = await _templateRepository.ToPagedResultAsync<LibraryAutomation, LibraryAutomationListDto>(input, AppObjectMapper);

        foreach (var dto in result.Data)
        {
            dto.ThumbnailPath = _fileUrlProvider.GetFileUrl(dto.ThumbnailPath);
        }

        return result;
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        var entity = await _templateRepository.GetAsync(x => x.Id == id);

        await _templateRepository.DeleteAsync(entity);
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Upsert)]
    public async Task<LibraryAutomationDto> GetLibraryAutomationFromAgentAsync(Guid agentId)
    {
        var agent = await _agentRepository.GetAsync(
            x => x.Id == agentId,
            q => q.Include(x => x.ModelConfig)
                .Include(x => x.McpServers)
                .Include(x => x.Plugins)
        );

        var automations = (await _automationRepository.GetListAsync())
            .Where(x => x.GetTargetAgentIds().Contains(agentId))
            .ToList();

        var template = new LibraryAutomation
        {
            Name = agent.Name,
            AgentBio = agent.Description,
            Status = LibraryAutomationStatus.Draft
        };

        _templateBuilder.BuildLibraryAutomationFromAgent(template, agent, automations);

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationDto>(template);
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Upsert)]
    public async Task UpdateStatusAsync(Guid templateId, LibraryAutomationStatus status, string? rejectionReason = null)
    {
        var template = await _templateRepository.GetAsync(x => x.Id == templateId);

        template.Status = status;
        template.RejectionReason = null;

        if (template.PendingChange != null && status == LibraryAutomationStatus.Published)
        {
            string? thumbnailToDelete = null;

            if (template.PendingChange.ThumbnailPath != template.ThumbnailPath)
            {
                thumbnailToDelete = template.ThumbnailPath;
            }

            ObjectMapper.Map(template.PendingChange, template);

            template.PendingChange = null;

            if (!string.IsNullOrEmpty(thumbnailToDelete))
            {
                try
                {
                    var oldFileName = _fileUrlProvider.RemoveFileUrl(thumbnailToDelete);
                    await _blobContainer.DeleteAsync(oldFileName);
                }
                catch
                {
                    // ignore
                }
            }
        }

        await _templateRepository.UpdateAsync(template);
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Default)]
    public async Task<LibraryAutomationDto> GetAsync(Guid id)
    {
        var template = await _templateRepository.GetAsync(
            x => x.Id == id,
            q => q.Include(x => x.Category)
        );

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationDto>(template);
    }

    [Authorize(OmniAgentPermissions.LibraryAutomations.Upsert)]
    public async Task<LibraryAutomationDto> SaveAsync(LibraryAutomationDto input)
    {
        var template = input.Id != Guid.Empty
            ? await _templateRepository.GetAsync(input.Id)
            : new LibraryAutomation();

        if (input.DiscardPendingChanges && template.PendingChange != null)
        {
            if (!string.IsNullOrEmpty(template.PendingChange.ThumbnailPath) && template.PendingChange.ThumbnailPath != template.ThumbnailPath)
            {
                try
                {
                    var oldFileName = _fileUrlProvider.RemoveFileUrl(template.PendingChange.ThumbnailPath);
                    await _blobContainer.DeleteAsync(oldFileName);
                }
                catch
                {
                    // ignored
                }
            }

            template.PendingChange = null;
            template.Status = LibraryAutomationStatus.Published;
            template.RejectionReason = null;
            await _templateRepository.UpdateAsync(template);
            return ObjectMapper.Map<LibraryAutomation, LibraryAutomationDto>(template);
        }

        if (template.PendingChange != null && template.Status != input.Status && input.Status == LibraryAutomationStatus.Published)
        {
            var thumbnailToDelete = template.ThumbnailPath;

            ObjectMapper.Map(template.PendingChange, template);

            template.PendingChange = null;

            if (!string.IsNullOrEmpty(thumbnailToDelete) && thumbnailToDelete != template.ThumbnailPath)
            {
                try
                {
                    var oldFileName = _fileUrlProvider.RemoveFileUrl(thumbnailToDelete);
                    await _blobContainer.DeleteAsync(oldFileName);
                }
                catch
                {
                    // ignore
                }
            }
        }

        await _agentModelProviderValidator.ValidateAsync(
            input.ModelConfig.Type,
            input.ModelConfig.ImageType,
            input.ModelConfig.VideoType,
            input.ModelConfig.AudioType,
            input.ModelConfig.EmbeddingType
        );
        await _agentModelProviderValidator.ValidateExtraFieldsAsync(input.ModelConfig);

        ObjectMapper.Map(input, template);

        if (input.Id == Guid.Empty)
        {
            await _templateRepository.InsertAsync(template);
        }
        else
        {
            await _templateRepository.UpdateAsync(template);
        }

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationDto>(template);
    }
}