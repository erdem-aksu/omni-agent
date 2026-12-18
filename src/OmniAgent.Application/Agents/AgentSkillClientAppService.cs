using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Chats;
using OmniAgent.Permissions;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

/// <summary>
/// Everything here acts as the agent identified by its client token, never as one named in the input.
/// </summary>
[Authorize(OmniAgentPermissions.AgentApp.Default)]
[RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
public class AgentSkillClientAppService : OmniAgentAppService, IAgentSkillClientAppService
{
    private readonly IRepository<AgentSkill, Guid> _agentSkillRepository;
    private readonly IRepository<AgentSkillFile, Guid> _agentSkillFileRepository;
    private readonly IRepository<AgentSkillAttachment, Guid> _agentSkillAttachmentRepository;
    private readonly IRepository<AgentSkillProposal, Guid> _agentSkillProposalRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IValidator<AgentSkillUpsertDto> _validator;
    private readonly ChatCallerResolver _chatCallerResolver;

    public AgentSkillClientAppService(
        IRepository<AgentSkill, Guid> agentSkillRepository,
        IRepository<AgentSkillFile, Guid> agentSkillFileRepository,
        IRepository<AgentSkillAttachment, Guid> agentSkillAttachmentRepository,
        IRepository<AgentSkillProposal, Guid> agentSkillProposalRepository,
        IRepository<Agent, Guid> agentRepository,
        IValidator<AgentSkillUpsertDto> validator,
        ChatCallerResolver chatCallerResolver)
    {
        _agentSkillRepository = agentSkillRepository;
        _agentSkillFileRepository = agentSkillFileRepository;
        _agentSkillAttachmentRepository = agentSkillAttachmentRepository;
        _agentSkillProposalRepository = agentSkillProposalRepository;
        _agentRepository = agentRepository;
        _validator = validator;
        _chatCallerResolver = chatCallerResolver;
    }

    [DisableAuditing]
    public async Task<string?> ReadFileAsync(AgentSkillFileReadDto input)
    {
        var agent = await _agentRepository.GetAsync(GetCallerAgentId());

        if (!await _agentSkillAttachmentRepository.AnyAsync(
                x => x.AgentId == agent.Id && x.SkillId == input.SkillId && x.Skill.UserId == agent.UserId
            ))
        {
            return null;
        }

        var file = await _agentSkillFileRepository.FirstOrDefaultAsync(x => x.SkillId == input.SkillId && x.Path == input.Path);

        return file?.Content;
    }

    [DisableAuditing]
    public async Task<string> ProposeAsync(AgentSkillProposalCreateDto input)
    {
        var agent = await _agentRepository.GetAsync(GetCallerAgentId());

        if (!agent.AllowSkillProposals)
        {
            return "Proposing skills is not enabled for this agent.";
        }

        // Only a conversation of the owner qualifies. Share members, automations without a
        // conversation and unknown channels are refused.
        if (!Guid.TryParse(input.SessionId, out var sessionId)
            || sessionId == Guid.Empty
            || await _chatCallerResolver.ResolveUserIdAsync(agent.Id, input.SessionId) != agent.UserId)
        {
            return "Skill changes can only be proposed from a chat with the owner of this agent.";
        }

        var name = input.Name?.Trim() ?? string.Empty;
        var files = input.Files ?? [];
        var deletedFiles = input.DeletedFiles ?? [];

        if (name.Length == 0
            || files.Count > AgentSkillLimits.MaxFiles
            || deletedFiles.Count > AgentSkillLimits.MaxFiles
            || input.Reason?.Length > AgentSkillLimits.MaxReasonLength
            || files.Any(x => x?.Path == null || x.Content == null)
            || deletedFiles.Any(x => x == null))
        {
            return $"A name is required, a reason may have at most {AgentSkillLimits.MaxReasonLength} characters and each file needs a path and content.";
        }

        if (await _agentSkillProposalRepository.CountAsync(x => x.AgentId == agent.Id) >= AgentSkillLimits.MaxPendingProposalsPerAgent
            || await _agentSkillProposalRepository.CountAsync(x => x.UserId == agent.UserId) >= AgentSkillLimits.MaxPendingProposalsPerUser)
        {
            return "There are too many proposals waiting for review. The owner has to approve or reject some first.";
        }

        var changes = files.Select(x => new AgentSkillProposals.FileChange(x.Path, x.Content))
            .Concat(deletedFiles.Select(x => new AgentSkillProposals.FileChange(x, null)))
            .ToList();
        var normalizedName = name.ToLowerInvariant();
        var skill = await AsyncExecuter.FirstOrDefaultAsync(
            (await _agentSkillRepository.WithDetailsAsync(x => x.Files))
            .Where(x => x.UserId == agent.UserId && x.Name.ToLower() == normalizedName)
        );

        if (skill != null && !await _agentSkillAttachmentRepository.AnyAsync(x => x.AgentId == agent.Id && x.SkillId == skill.Id))
        {
            return "That name is not available. Use another name.";
        }

        if (skill == null && (string.IsNullOrWhiteSpace(input.Description) || string.IsNullOrWhiteSpace(input.Instructions)))
        {
            return "A new skill needs a description and instructions.";
        }

        if (skill != null && input.Description == null && input.Instructions == null && changes.Count == 0)
        {
            return "Nothing to change was given.";
        }

        var result = new AgentSkillUpsertDto
        {
            Name = skill?.Name ?? name,
            Description = input.Description ?? skill?.Description,
            Instructions = input.Instructions ?? skill?.Instructions!,
            Files = AgentSkillProposals.ApplyFiles(
                skill?.Files.Select(x => new AgentSkillFileDto { Path = x.Path, Content = x.Content }) ?? [],
                changes
            )
        };
        var validation = await _validator.ValidateAsync(result);

        if (!validation.IsValid)
        {
            return $"The proposal was not accepted: {string.Join(" ", validation.Errors.Select(x => x.ErrorMessage))}";
        }

        if (new[] { name, input.Description, input.Instructions, input.Reason }
            .Concat(files.SelectMany(x => new[] { x.Path, x.Content }))
            .Any(x => x != null && AgentSkillContent.HasHiddenCharacters(x)))
        {
            return "The proposal was not accepted: it contains invisible formatting characters.";
        }

        await _agentSkillProposalRepository.InsertAsync(
            new AgentSkillProposal(GuidGenerator.Create())
            {
                UserId = agent.UserId,
                AgentId = agent.Id,
                SkillId = skill?.Id,
                Name = result.Name,
                Description = input.Description?.Trim(),
                Instructions = input.Instructions,
                Files = changes.Count == 0 ? null : JsonSerializer.Serialize(changes),
                Reason = input.Reason
            },
            autoSave: true
        );

        return "The proposal was saved. It has no effect until the owner reviews and approves it.";
    }
}