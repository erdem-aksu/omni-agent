using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.BlobStoring;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Files;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class LibraryAutomationCreatedAppService : OmniAgentAppService, ILibraryAutomationCreatedAppService
{
    private readonly IRepository<LibraryAutomation, Guid> _templateRepository;
    private readonly IRepository<LibraryAutomationCategory, Guid> _categoryRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IBlobContainer _blobContainer;
    private readonly IFileUrlProvider _fileUrlProvider;
    private readonly LibraryAutomationFromAgentBuilder _templateBuilder;
    private readonly ILibraryAutomationAppService _libraryAutomationAppService;

    public LibraryAutomationCreatedAppService(
        IRepository<LibraryAutomation, Guid> templateRepository,
        IRepository<LibraryAutomationCategory, Guid> categoryRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> automationRepository,
        IBlobContainer blobContainer,
        IFileUrlProvider fileUrlProvider,
        LibraryAutomationFromAgentBuilder templateBuilder,
        ILibraryAutomationAppService libraryAutomationAppService)
    {
        _templateRepository = templateRepository;
        _categoryRepository = categoryRepository;
        _agentRepository = agentRepository;
        _automationRepository = automationRepository;
        _blobContainer = blobContainer;
        _fileUrlProvider = fileUrlProvider;
        _templateBuilder = templateBuilder;
        _libraryAutomationAppService = libraryAutomationAppService;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<LibraryAutomationCreatedDto>> GetCreatedLibraryAutomationsAsync(LibraryAutomationCreatedListRequestDto input)
    {
        var userId = CurrentUser.GetId();
        var search = input.Search?.Trim().ToLowerInvariant();

        var result = await _templateRepository.ToPagedListAsync<LibraryAutomation, LibraryAutomationCreatedDto>(
            input,
            AppObjectMapper,
            query: q => q.Where(x => x.UserId == userId)
                .If(input.Status.HasValue, iq => iq.Where(x => x.Status == input.Status!.Value))
                .If(!string.IsNullOrEmpty(search), iq => iq.Where(x => x.Name.ToLower().Contains(search!) || (x.Description != null && x.Description.ToLower().Contains(search!))))
        );

        foreach (var dto in result.Items)
        {
            dto.ThumbnailPath = _fileUrlProvider.GetFileUrl(dto.ThumbnailPath);
        }

        return result;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationCreatedDto> GetCreatedLibraryAutomationAsync(Guid id)
    {
        var userId = CurrentUser.GetId();

        var dto = await AsyncExecuter.FirstOrDefaultAsync(
            AppObjectMapper.ProjectTo<LibraryAutomation, LibraryAutomationCreatedDto>(
                (await _templateRepository.GetQueryableAsync())
                .Where(x => x.Id == id && x.UserId == userId)
            )
        ) ?? throw new EntityNotFoundException(typeof(LibraryAutomation), id);

        dto.ThumbnailPath = _fileUrlProvider.GetFileUrl(dto.ThumbnailPath);

        return dto;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationCreatedDto> UpdateCreatedLibraryAutomationAsync(Guid id, LibraryAutomationPublishDto input)
    {
        var userId = CurrentUser.GetId();

        var template = await _templateRepository.GetAsync(
            x => x.Id == id && x.UserId == userId,
            q => q.Include(x => x.Agent)
        );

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
            await CurrentUnitOfWork!.SaveChangesAsync();
            return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
        }

        if (template.PendingChange == null
            && template.Status is LibraryAutomationStatus.Draft
            && input.Status is LibraryAutomationStatus.Archived)
        {
            if (!string.IsNullOrEmpty(template.ThumbnailPath))
            {
                try
                {
                    var oldFileName = _fileUrlProvider.RemoveFileUrl(template.ThumbnailPath);
                    await _blobContainer.DeleteAsync(oldFileName);
                }
                catch
                {
                    // ignored
                }
            }

            await _templateRepository.HardDeleteAsync(template);

            await CurrentUnitOfWork!.SaveChangesAsync();

            return new LibraryAutomationCreatedDto { Id = Guid.Empty };
        }

        if ((template.Status == LibraryAutomationStatus.Published || template.PendingChange != null)
            && input.Status is LibraryAutomationStatus.Archived)
        {
            if (template.PendingChange != null)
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
            }

            template.Status = LibraryAutomationStatus.Archived;
            template.RejectionReason = null;
            await _templateRepository.UpdateAsync(template);
            await CurrentUnitOfWork!.SaveChangesAsync();
            return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
        }

        var currentStatus = template.Status;

        template.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        var thumbnailPath = await ProcessThumbnailAsync(input, template.ThumbnailPath);

        ObjectMapper.Map(input, template);
        template.PendingChange = null;
        template.ThumbnailPath = thumbnailPath ?? template.ThumbnailPath;

        var isValidTransition = currentStatus switch
        {
            LibraryAutomationStatus.Draft => input.Status is LibraryAutomationStatus.Draft or LibraryAutomationStatus.Published,
            LibraryAutomationStatus.Archived => input.Status is LibraryAutomationStatus.Published,
            _ => false
        };

        if (isValidTransition)
        {
            template.Status = input.Status;
        }

        await _templateRepository.UpdateAsync(template);

        await CurrentUnitOfWork!.SaveChangesAsync();

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationCreatedDto> SaveForAgentAsync(Guid agentId, LibraryAutomationPublishDto input)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Default);

        var agent = await AsyncExecuter.FirstOrDefaultAsync(
            (await _agentRepository.GetQueryableAsync())
            .AsNoTracking()
            .Where(x => x.Id == agentId && (hasPermission || x.UserId == userId))
            .Include(x => x.ModelConfig)
            .Include(x => x.McpServers)
            .Include(x => x.Plugins)
        ) ?? throw new EntityNotFoundException(typeof(Agent), agentId);

        var template = await _templateRepository.FindAsync(x => x.AgentId == agentId)
                       ?? new LibraryAutomation
                       {
                           UserId = agent.UserId,
                           AgentId = agent.Id,
                           Status = LibraryAutomationStatus.Draft
                       };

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
            await CurrentUnitOfWork!.SaveChangesAsync();
            return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
        }

        if (template.Id != Guid.Empty
            && template.PendingChange == null
            && template.Status is LibraryAutomationStatus.Draft
            && input.Status is LibraryAutomationStatus.Archived)
        {
            if (!string.IsNullOrEmpty(template.ThumbnailPath))
            {
                try
                {
                    var oldFileName = _fileUrlProvider.RemoveFileUrl(template.ThumbnailPath);
                    await _blobContainer.DeleteAsync(oldFileName);
                }
                catch
                {
                    // ignored
                }
            }

            await _templateRepository.HardDeleteAsync(template);

            await CurrentUnitOfWork!.SaveChangesAsync();

            return new LibraryAutomationCreatedDto { Id = Guid.Empty };
        }

        if ((template.Status == LibraryAutomationStatus.Published || template.PendingChange != null)
            && input.Status is LibraryAutomationStatus.Archived)
        {
            if (template.PendingChange != null)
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
            }

            template.Status = LibraryAutomationStatus.Archived;
            template.RejectionReason = null;
            await _templateRepository.UpdateAsync(template);
            await CurrentUnitOfWork!.SaveChangesAsync();
            return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
        }

        var currentStatus = template.Status;
        var isNew = template.Id == Guid.Empty;

        template.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);
        input.CategoryId = await ResolveCustomCategoryIdAsync(input.CustomCategoryName, input.CategoryId);
        input.CustomCategoryName = null;

        var thumbnailPath = await ProcessThumbnailAsync(input, template.ThumbnailPath);

        ObjectMapper.Map(input, template);
        template.PendingChange = null;
        template.ThumbnailPath = thumbnailPath ?? template.ThumbnailPath;

        var isValidTransition = isNew
            ? input.Status is LibraryAutomationStatus.Draft or LibraryAutomationStatus.Published
            : currentStatus switch
            {
                LibraryAutomationStatus.Draft => input.Status is LibraryAutomationStatus.Draft or LibraryAutomationStatus.Published,
                LibraryAutomationStatus.Archived => input.Status is LibraryAutomationStatus.Published,
                _ => false
            };

        if (isValidTransition)
        {
            template.Status = input.Status;
        }

        var automations = (await _automationRepository.GetListAsync())
            .Where(x => x.GetTargetAgentIds().Contains(agent.Id))
            .ToList();

        _templateBuilder.BuildLibraryAutomationFromAgent(template, agent, automations);

        if (isNew)
        {
            await _templateRepository.InsertAsync(template);
        }
        else
        {
            await _templateRepository.UpdateAsync(template);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationCreatedDto>(template);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationCreatedDto?> GetForAgentAsync(Guid agentId)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Default);

        var dto = await AsyncExecuter.FirstOrDefaultAsync(
            AppObjectMapper.ProjectTo<LibraryAutomation, LibraryAutomationCreatedDto>(
                (await _templateRepository.GetQueryableAsync())
                .Where(x => x.AgentId == agentId && (hasPermission || x.UserId == userId))
            )
        );

        dto?.ThumbnailPath = _fileUrlProvider.GetFileUrl(dto.ThumbnailPath);

        return dto;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationDto> GetForEditAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var hasUpsertPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Upsert);

        var template = await _templateRepository.GetAsync(
            x => x.Id == id && (hasUpsertPermission || x.UserId == userId),
            q => q.Include(x => x.Category)
        );

        return ObjectMapper.Map<LibraryAutomation, LibraryAutomationDto>(template);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationDto> SaveForEditAsync(Guid id, LibraryAutomationDto input)
    {
        input.CategoryId = await ResolveCustomCategoryIdAsync(input.CustomCategoryName, input.CategoryId);
        input.CustomCategoryName = null;

        if (await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Upsert))
        {
            input.Id = id;

            return await _libraryAutomationAppService.SaveAsync(input);
        }

        var publishDto = new LibraryAutomationPublishDto
        {
            ConcurrencyStamp = input.ConcurrencyStamp,
            Name = input.Name,
            Description = input.Description,
            LongDescription = input.LongDescription,
            ThumbnailPath = input.ThumbnailPath,
            ThumbnailFile = input.ThumbnailFile,
            CategoryId = input.CategoryId,
            Status = input.Status,
            DiscardPendingChanges = input.DiscardPendingChanges
        };

        var result = await UpdateCreatedLibraryAutomationAsync(id, publishDto);

        return result.Id == Guid.Empty ? new LibraryAutomationDto { Id = Guid.Empty } : await GetForEditAsync(id);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task DeleteCreatedLibraryAutomationAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var hasDeletePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Delete);

        var template = await _templateRepository.GetAsync(x => x.Id == id && (hasDeletePermission || x.UserId == userId));

        await _templateRepository.DeleteAsync(template);
    }

    private async Task<Guid?> ResolveCustomCategoryIdAsync(string? customName, Guid? categoryId)
    {
        var name = customName?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return categoryId;
        }

        var slug = ToCategorySlug(name);
        var categories = await _categoryRepository.GetListAsync();
        LibraryAutomationCategory? existing = null;
        var usedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var maxDisplayOrder = 0;

        foreach (var category in categories)
        {
            usedSlugs.Add(category.Slug);

            if (category.DisplayOrder > maxDisplayOrder)
            {
                maxDisplayOrder = category.DisplayOrder;
            }

            if (existing == null
                && (string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(category.Slug, slug, StringComparison.OrdinalIgnoreCase)))
            {
                existing = category;
            }
        }

        if (existing != null)
        {
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                await _categoryRepository.UpdateAsync(existing);
            }

            return existing.Id;
        }

        var uniqueSlug = slug;
        var suffix = 2;

        while (usedSlugs.Contains(uniqueSlug))
        {
            uniqueSlug = $"{slug}-{suffix++}";
        }

        var created = new LibraryAutomationCategory(Guid.NewGuid())
        {
            Name = name,
            Slug = uniqueSlug,
            Icon = "label",
            Color = "emerald",
            DisplayOrder = maxDisplayOrder + 1,
            IsActive = true
        };

        return (await _categoryRepository.InsertAsync(created)).Id;
    }

    private static string ToCategorySlug(string name)
    {
        var builder = new StringBuilder();

        foreach (var character in name.Trim().ToLowerInvariant())
        {
            var slugCharacter = character switch
            {
                'ç' => 'c',
                'ğ' => 'g',
                'ı' => 'i',
                'ö' => 'o',
                'ş' => 's',
                'ü' => 'u',
                _ => character
            };

            if (char.IsLetterOrDigit(slugCharacter))
            {
                builder.Append(slugCharacter);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().TrimEnd('-') is { Length: > 0 } slug ? slug : "category";
    }

    private async Task<string?> ProcessThumbnailAsync(LibraryAutomationPublishDto input, string? existingPath)
    {
        if (input.ThumbnailFile == null)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(existingPath))
        {
            try
            {
                var oldFileName = _fileUrlProvider.RemoveFileUrl(existingPath);
                await _blobContainer.DeleteAsync(oldFileName);
            }
            catch
            {
                // ignore
            }
        }

        var fileName = "files/library/" + Guid.NewGuid().ToString("N") + ".jpg";

        try
        {
            input.ThumbnailFile.Content = ImageResizer.ResizeToWebp(input.ThumbnailFile.Content, 320, 180);
        }
        catch
        {
            throw new UserFriendlyException(L["InvalidImageFile"]);
        }

        await _blobContainer.SaveAsync(fileName, input.ThumbnailFile.Content);

        return fileName;
    }
}