using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;
using Volo.Abp.Validation;

namespace OmniAgent.Agents;

/// <summary>
/// Skills are private to their owner: there is deliberately no administrator or share override.
/// </summary>
public class AgentSkillAppService : OmniAgentAppService, IAgentSkillAppService
{
    private readonly IRepository<AgentSkill, Guid> _agentSkillRepository;
    private readonly IRepository<AgentSkillAttachment, Guid> _agentSkillAttachmentRepository;
    private readonly IRepository<AgentSkillProposal, Guid> _agentSkillProposalRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IValidator<AgentSkillUpsertDto> _validator;
    private readonly AgentSkillGitHubSource _gitHubSource;

    public AgentSkillAppService(
        IRepository<AgentSkill, Guid> agentSkillRepository,
        IRepository<AgentSkillAttachment, Guid> agentSkillAttachmentRepository,
        IRepository<AgentSkillProposal, Guid> agentSkillProposalRepository,
        IRepository<Agent, Guid> agentRepository,
        IValidator<AgentSkillUpsertDto> validator,
        AgentSkillGitHubSource gitHubSource)
    {
        _agentSkillRepository = agentSkillRepository;
        _agentSkillAttachmentRepository = agentSkillAttachmentRepository;
        _agentSkillProposalRepository = agentSkillProposalRepository;
        _agentRepository = agentRepository;
        _validator = validator;
        _gitHubSource = gitHubSource;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillDto>> GetListAsync()
    {
        var userId = CurrentUser.GetId();
        var query = (await _agentSkillRepository.GetQueryableAsync()).Where(x => x.UserId == userId);

        return await AsyncExecuter.ToListAsync(
            AppObjectMapper.ProjectTo<AgentSkill, AgentSkillDto>(query).OrderBy(x => x.Name)
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<AgentSkillDto>> GetPagedListAsync(PagedListRequestDto input)
    {
        var userId = CurrentUser.GetId();
        var search = input.Search?.Trim().ToLowerInvariant();

        input.OrderBy ??= nameof(AgentSkillDto.Name);

        return await _agentSkillRepository.ToPagedListAsync<AgentSkill, AgentSkillDto>(
            input,
            AppObjectMapper,
            query: q => q
                .Where(x => x.UserId == userId)
                .WhereIf(
                    !string.IsNullOrEmpty(search),
                    x => x.Name.ToLower().Contains(search!)
                         || (x.Description != null && x.Description.ToLower().Contains(search!))
                )
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentSkillDto> GetAsync(Guid id) => ToDetailedDto(await GetOwnSkillAsync(id));

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillDto>> GetManyAsync(List<Guid> ids)
    {
        var userId = CurrentUser.GetId();
        var query = await _agentSkillRepository.WithDetailsAsync(x => x.Files);
        var skills = await AsyncExecuter.ToListAsync(query.Where(x => ids.Contains(x.Id) && x.UserId == userId));
        var byId = skills.ToDictionary(x => x.Id);
        var result = new List<AgentSkillDto>(ids.Count);

        foreach (var id in ids)
        {
            if (!byId.TryGetValue(id, out var skill))
            {
                throw new EntityNotFoundException(typeof(AgentSkill), id);
            }

            result.Add(ToDetailedDto(skill));
        }

        return result;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentSkillDto> UpsertAsync(AgentSkillUpsertDto input)
    {
        var userId = CurrentUser.GetId();
        var entity = input.Id.HasValue
            ? await GetOwnSkillAsync(input.Id.Value)
            : new AgentSkill(GuidGenerator.Create()) { UserId = userId };

        entity.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);
        await SaveAsync(entity, input, !input.Id.HasValue);

        return ToDetailedDto(entity);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task DeleteAsync(Guid id)
    {
        var entity = await GetOwnSkillAsync(id);

        await _agentSkillProposalRepository.DeleteAsync(x => x.SkillId == id);
        await _agentSkillAttachmentRepository.DeleteAsync(x => x.SkillId == id);
        await _agentSkillRepository.DeleteAsync(entity, autoSave: true);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillAttachmentDto>> GetAgentSkillsAsync(Guid agentId)
    {
        var userId = CurrentUser.GetId();

        if (!await _agentRepository.AnyAsync(x => x.Id == agentId && x.UserId == userId))
        {
            throw new EntityNotFoundException(typeof(Agent), agentId);
        }

        return await AsyncExecuter.ToListAsync(
            (await _agentSkillAttachmentRepository.GetQueryableAsync()).ToSkillDtos(agentId, userId)
        );
    }

    [Authorize]
    [DisableAuditing]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public Task<List<AgentSkillPackageDto>> PreviewZipAsync(byte[] content)
    {
        if (content == null || content.Length == 0 || content.Length > AgentSkillLimits.MaxZipLength)
        {
            throw new UserFriendlyException(L["AgentSkillTooLarge"]);
        }

        return Task.FromResult(ReadArchive(content, new AgentSkillArchive.Options(AgentSkillLimits.MaxZipEntries)));
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillPackageDto>> PreviewGitHubAsync(string url)
    {
        var location = AgentSkillGitHubSource.Parse(url)
                       ?? throw new UserFriendlyException(L["AgentSkillInvalidGitHubUrl"]);
        byte[] content;

        try
        {
            content = await _gitHubSource.DownloadAsync(location);
        }
        catch (AgentSkillArchiveException ex)
        {
            throw new UserFriendlyException(L[ex.Message]);
        }

        return ReadArchive(content, new AgentSkillArchive.Options(AgentSkillLimits.MaxGitHubZipEntries, true, location.Folder));
    }

    // The content comes back from the client, so it is validated again. Existing skills are never overwritten.
    [Authorize]
    [DisableAuditing]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillDto>> ImportAsync(List<AgentSkillPackageDto> packages)
    {
        if (packages is not { Count: > 0 and <= AgentSkillLimits.MaxPackagesPerImport } || packages.Any(x => x?.Name == null))
        {
            throw new UserFriendlyException(L["AgentSkillNotFoundInArchive"]);
        }

        var userId = CurrentUser.GetId();
        var names = (await _agentSkillRepository.GetListAsync(x => x.UserId == userId))
            .Select(x => x.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var imported = new List<AgentSkillDto>();

        foreach (var package in packages)
        {
            var baseName = package.Name.Trim();
            var name = baseName;

            for (var i = 2; names.Contains(name); i++)
            {
                var suffix = $" ({i})";
                name = $"{baseName[..Math.Min(baseName.Length, AgentSkillLimits.MaxNameLength - suffix.Length)]}{suffix}";
            }

            names.Add(name);

            var input = new AgentSkillUpsertDto
            {
                Name = name,
                Description = package.Description,
                Instructions = package.Instructions,
                ExtraFrontmatter = package.ExtraFrontmatter,
                Files = package.Files
            };

            await ValidateAsync(input);

            var entity = new AgentSkill(GuidGenerator.Create()) { UserId = userId };
            await SaveAsync(entity, input, true);
            imported.Add(ObjectMapper.Map<AgentSkill, AgentSkillDto>(entity));
        }

        return imported;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentSkillExportDto> ExportAsync(Guid id)
    {
        var skill = ToDetailedDto(await GetOwnSkillAsync(id));

        return new AgentSkillExportDto
        {
            FileName = $"{AgentSkillMarkdown.ToSlug(skill.Name)}.zip",
            Content = AgentSkillArchive.Write(skill)
        };
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentSkillProposalDto>> GetProposalsAsync()
    {
        var userId = CurrentUser.GetId();
        var proposals = await AsyncExecuter.ToListAsync(
            (await _agentSkillProposalRepository.GetQueryableAsync())
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CreationTime)
            .Select(x => new { Proposal = x, AgentName = x.Agent.Name })
        );
        var result = new List<AgentSkillProposalDto>();

        foreach (var item in proposals)
        {
            var proposal = item.Proposal;
            var skill = proposal.SkillId.HasValue ? await GetOwnSkillAsync(proposal.SkillId.Value) : null;
            var current = skill == null ? null : ToPackage(ToDetailedDto(skill));

            result.Add(
                new AgentSkillProposalDto
                {
                    Id = proposal.Id,
                    AgentName = item.AgentName,
                    SkillId = proposal.SkillId,
                    SkillConcurrencyStamp = skill?.ConcurrencyStamp,
                    Reason = proposal.Reason,
                    CreationTime = proposal.CreationTime,
                    Current = current,
                    Proposed = AgentSkillProposals.Apply(proposal, current)
                }
            );
        }

        return result;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ApproveProposalAsync(Guid id, string? skillConcurrencyStamp)
    {
        var userId = CurrentUser.GetId();
        var proposal = await GetOwnProposalAsync(id);
        var isNew = !proposal.SkillId.HasValue;
        var entity = isNew
            ? new AgentSkill(GuidGenerator.Create()) { UserId = userId }
            : await GetOwnSkillAsync(proposal.SkillId!.Value);

        // The owner approves what they saw; a skill edited since then has to be reviewed again.
        if (!isNew && entity.ConcurrencyStamp != skillConcurrencyStamp)
        {
            throw new UserFriendlyException(L["AgentSkillProposalOutdated"]);
        }

        var result = AgentSkillProposals.Apply(proposal, isNew ? null : ToPackage(ToDetailedDto(entity)));
        var input = new AgentSkillUpsertDto
        {
            Name = result.Name,
            Description = result.Description,
            Instructions = result.Instructions,
            ExtraFrontmatter = result.ExtraFrontmatter,
            Files = result.Files
        };

        await ValidateAsync(input);
        await SaveAsync(entity, input, isNew);

        if (isNew
            && await _agentRepository.AnyAsync(x => x.Id == proposal.AgentId && x.UserId == userId)
            && await _agentSkillAttachmentRepository.CountAsync(x => x.AgentId == proposal.AgentId) < AgentSkillLimits.MaxSkillsPerAgent)
        {
            await _agentSkillAttachmentRepository.InsertAsync(
                new AgentSkillAttachment(GuidGenerator.Create()) { AgentId = proposal.AgentId, SkillId = entity.Id }
            );
        }

        await _agentSkillProposalRepository.DeleteAsync(proposal, autoSave: true);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task RejectProposalAsync(Guid id) =>
        await _agentSkillProposalRepository.DeleteAsync(await GetOwnProposalAsync(id), autoSave: true);

    private async Task SaveAsync(AgentSkill entity, AgentSkillUpsertDto input, bool isNew)
    {
        var name = input.Name.Trim();
        var normalizedName = name.ToLowerInvariant();

        if (await _agentSkillRepository.AnyAsync(
                x => x.UserId == entity.UserId && x.Id != entity.Id && x.Name.ToLower() == normalizedName
            ))
        {
            throw new UserFriendlyException(L["AgentSkillNameAlreadyExists"]);
        }

        if (isNew && await _agentSkillRepository.CountAsync(x => x.UserId == entity.UserId) >= AgentSkillLimits.MaxSkillsPerUser)
        {
            throw new UserFriendlyException(L["Validation:ListCountExceedsLimit", AgentSkillLimits.MaxSkillsPerUser]);
        }

        string? extra = null;

        if (!string.IsNullOrWhiteSpace(input.ExtraFrontmatter))
        {
            extra = input.ExtraFrontmatter.ReplaceLineEndings("\n").TrimEnd('\n');

            // Must not be able to replace the name or description, or close the frontmatter early.
            if (!AgentSkillMarkdown.TryParseFrontmatter(extra, out var parsed)
                || parsed.Name != null
                || parsed.Description != null
                || extra.Split('\n').Any(x => x.TrimEnd() == "---"))
            {
                throw new UserFriendlyException(L["AgentSkillInvalidSkillFile"]);
            }
        }

        entity.Name = name;
        entity.Description = input.Description?.Trim();
        entity.Instructions = input.Instructions;
        entity.ExtraFrontmatter = extra;

        if (input.Files != null)
        {
            SetFiles(entity, input.Files);
        }

        if (isNew)
        {
            await _agentSkillRepository.InsertAsync(entity, autoSave: true);
        }
        else
        {
            // Marks the skill as changed even when only a file did, which renews its stamp.
            entity.LastModificationTime = Clock.Now;
            await _agentSkillRepository.UpdateAsync(entity, autoSave: true);
        }
    }

    private static void SetFiles(AgentSkill entity, List<AgentSkillFileDto> files)
    {
        var existing = entity.Files.ToDictionary(x => x.Path, StringComparer.Ordinal);

        foreach (var file in files)
        {
            if (!existing.Remove(file.Path, out var target))
            {
                target = new AgentSkillFile { SkillId = entity.Id, Path = file.Path };
                entity.Files.Add(target);
            }

            target.Content = file.Content;
            target.Length = AgentSkillContent.GetLength(file.Content);
        }

        foreach (var removed in existing.Values)
        {
            entity.Files.Remove(removed);
        }
    }

    private async Task ValidateAsync(AgentSkillUpsertDto input)
    {
        var result = await _validator.ValidateAsync(input);

        if (!result.IsValid)
        {
            throw new AbpValidationException(
                result.Errors.Select(x => new ValidationResult(x.ErrorMessage, [x.PropertyName])).ToList()
            );
        }
    }

    private List<AgentSkillPackageDto> ReadArchive(byte[] content, AgentSkillArchive.Options options)
    {
        List<AgentSkillPackageDto> packages;

        try
        {
            using var stream = new MemoryStream(content, false);
            packages = AgentSkillArchive.Read(stream, options);
        }
        catch (AgentSkillArchiveException ex)
        {
            throw new UserFriendlyException(L[ex.Message]);
        }
        catch (InvalidDataException)
        {
            throw new UserFriendlyException(L["AgentSkillInvalidZip"]);
        }

        foreach (var package in packages.Where(x => x.Error != null))
        {
            package.Error = L[package.Error!];
        }

        return packages;
    }

    private AgentSkillDto ToDetailedDto(AgentSkill entity)
    {
        var dto = ObjectMapper.Map<AgentSkill, AgentSkillDto>(entity);
        dto.Files = entity.Files
            .OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Select(x => new AgentSkillFileDto { Path = x.Path, Content = x.Content })
            .ToList();

        return dto;
    }

    private static AgentSkillPackageDto ToPackage(AgentSkillDto skill) => new()
    {
        Name = skill.Name,
        Description = skill.Description,
        Instructions = skill.Instructions,
        ExtraFrontmatter = skill.ExtraFrontmatter,
        Files = skill.Files
    };

    private async Task<AgentSkill> GetOwnSkillAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var query = await _agentSkillRepository.WithDetailsAsync(x => x.Files);

        return await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.Id == id && x.UserId == userId))
               ?? throw new EntityNotFoundException(typeof(AgentSkill), id);
    }

    private async Task<AgentSkillProposal> GetOwnProposalAsync(Guid id)
    {
        var userId = CurrentUser.GetId();

        return await _agentSkillProposalRepository.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId)
               ?? throw new EntityNotFoundException(typeof(AgentSkillProposal), id);
    }
}