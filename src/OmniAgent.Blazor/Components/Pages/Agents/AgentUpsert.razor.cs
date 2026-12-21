using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Nodes;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Identity;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using OmniAgent.Settings;
using OmniAgent.Sharing;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentUpsert
{
    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    [Inject]
    private IAgentModelAppService AgentModelAppService { get; set; } = null!;

    [Inject]
    private IValidator<AgentUpsertDto> Validator { get; set; } = null!;

    [Inject]
    private INodeAppService NodeAppService { get; set; } = null!;

    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCreatedAppService LibraryAutomationCreatedAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCategoryAppService LibraryAutomationCategoryAppService { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    private EditContext _editContext = null!;

    private AgentUpsertDto? EditingEntity { get; set; }

    private string? InitialEntityName { get; set; }

    private FluentValidator<AgentUpsertDto> ValidatorRef { get; set; } = null!;

    private bool Saving { get; set; }

    private NodeKind AgentNodeKind { get; set; }

    private bool IsDockerAgent => AgentNodeKind == NodeKind.Docker;

    private string? RequiredTagsText { get; set; }

    private bool CanManageAgents { get; set; }

    // Skills are private to the agent owner; an empty owner on a new agent means the current user.
    private bool CanEditSkills =>
        EditingEntity != null
        && (EditingEntity.UserId == CurrentUser.Id || (!EditingEntity.Id.HasValue && EditingEntity.UserId == Guid.Empty));

    private LibraryAutomationCreatedDto? TemplateModel { get; set; }

    private List<LibraryAutomationCategoryDto> Categories { get; set; } = [];

    private bool IsLibraryAutomationSaving { get; set; }

    private GridPagedResultDto<NameValueDto<Guid>> Nodes { get; set; } = new();
    private Dictionary<Guid, NameValueDto<Guid>> LoadedServers { get; set; } = new();

    private GridPagedResultDto<NameValueDto<Guid>> Users { get; set; } = new();
    private Dictionary<Guid, NameValueDto<Guid>> LoadedUsers { get; set; } = new();

    private AutomationsTab? AutomationsTab { get; set; }
    private AgentKnowledgesTab? KnowledgeTab { get; set; }
    private AgentLogsTab? LogsTab { get; set; }

    private int SelectedTabIndex { get; set; }

    private string? AgentLatestVersion { get; set; }

    private Dictionary<string, Dictionary<AgentModelType, List<NameValueDto>>> AllAvailableModels { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    private List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];
    private Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = new();

    protected override async Task OnParametersSetAsync()
    {
        CanManageAgents = await IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);

        AgentLatestVersion = await SettingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion);

        if (Id.HasValue)
        {
            try
            {
                var entity = await AgentAppService.GetAsync(Id.Value);

                EditingEntity = ObjectMapper.Map<AgentDto, AgentUpsertDto>(entity);
                AgentNodeKind = entity.NodeKind;
                InitialEntityName = EditingEntity.Name;
                _editContext = new EditContext(EditingEntity);
                await LoadAttachedSkillsAsync();
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);
                NavigationManager.NavigateTo("/agents");
                return;
            }
        }
        else
        {
            EditingEntity = new AgentUpsertDto();
            _editContext = new EditContext(EditingEntity);
        }

        RequiredTagsText = string.Join(", ", EditingEntity.RequiredTags);

        await LoadSelectedNodeAsync();
        await LoadSelectedUserAsync();

        try
        {
            ProviderDefinitions = await AgentModelAppService.GetProviderDefinitionsAsync();
        }
        catch
        {
            // ignore
        }

        await LoadAvailableModelsAsync();
        await LoadLibraryAutomationAsync();
    }

    private async Task LoadAttachedSkillsAsync()
    {
        if (!CanEditSkills || !EditingEntity!.Id.HasValue)
        {
            return;
        }

        var skills = await AgentSkillAppService.GetAgentSkillsAsync(EditingEntity.Id.Value);
        EditingEntity.SkillIds = skills.Select(x => x.SkillId).ToList();
    }

    private Task UnpublishClick(MouseEventArgs _args) => UnpublishLibraryAutomationAsync();

    private Task SaveDraftClick(MouseEventArgs _args) => SaveLibraryAutomationAsync(LibraryAutomationStatus.Draft);

    private Task PublishToLibraryClick(MouseEventArgs _args) => SaveLibraryAutomationAsync(LibraryAutomationStatus.Published);

    private Task SaveListingClick(MouseEventArgs _args) => SaveLibraryAutomationAsync(LibraryAutomationStatus.Published);

    private Task DiscardClick(MouseEventArgs _args) => DiscardPendingChangesAsync();

    private void EditListingClick()
    {
        if (TemplateModel != null)
        {
            NavigationManager.NavigateTo($"/library/{TemplateModel.Id}/edit");
        }
    }

    private void PreviewClick()
    {
        if (TemplateModel != null)
        {
            NavigationManager.NavigateTo($"/library/{TemplateModel.Id}");
        }
    }

    private async Task LoadLibraryAutomationAsync()
    {
        if (EditingEntity?.Id.HasValue != true || EditingEntity.Id == Guid.Empty)
        {
            return;
        }

        var agentId = EditingEntity.Id!.Value;

        try
        {
            Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);
            TemplateModel = await LibraryAutomationCreatedAppService.GetForAgentAsync(agentId);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private LibraryAutomationPublishDto BuildPublishDto(LibraryAutomationStatus status)
    {
        var dto = TemplateModel != null
            ? ObjectMapper.Map<LibraryAutomationCreatedDto, LibraryAutomationPublishDto>(TemplateModel)
            : new LibraryAutomationPublishDto
            {
                Name = EditingEntity!.Name,
                Description = EditingEntity.Description,
                CategoryId = Categories.FirstOrDefault(x => x.Slug == "automation")?.Id
            };

        dto.Status = status;
        dto.ThumbnailFile = null;
        dto.DiscardPendingChanges = false;

        return dto;
    }

    private async Task SaveLibraryAutomationAsync(LibraryAutomationStatus status)
    {
        if (EditingEntity?.Id.HasValue != true)
        {
            return;
        }

        var agentId = EditingEntity.Id!.Value;

        IsLibraryAutomationSaving = true;

        try
        {
            TemplateModel = await LibraryAutomationCreatedAppService.SaveForAgentAsync(agentId, BuildPublishDto(status));

            if (TemplateModel.Id == Guid.Empty)
            {
                TemplateModel = null;

                await Message.Success(L["LibraryAutomationDeleted"]);
            }
            else
            {
                await Message.Success(L["LibraryAutomationSaved"]);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsLibraryAutomationSaving = false;
        }
    }

    private async Task UnpublishLibraryAutomationAsync()
    {
        if (TemplateModel == null || EditingEntity?.Id.HasValue != true)
        {
            return;
        }

        if (!await Message.Confirm(L["UnpublishLibraryAutomationConfirmation"]))
        {
            return;
        }

        await SaveLibraryAutomationAsync(LibraryAutomationStatus.Archived);
    }

    private async Task DiscardPendingChangesAsync()
    {
        if (TemplateModel is not { HasPendingChange: true } || EditingEntity?.Id.HasValue != true)
        {
            return;
        }

        if (!await Message.Confirm(L["DiscardPendingChangesConfirmation"]))
        {
            return;
        }

        var agentId = EditingEntity.Id!.Value;

        IsLibraryAutomationSaving = true;

        try
        {
            var dto = BuildPublishDto(TemplateModel.Status);
            dto.DiscardPendingChanges = true;
            TemplateModel = await LibraryAutomationCreatedAppService.SaveForAgentAsync(agentId, dto);

            await Notify.Success(L["PendingChangesDiscarded"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsLibraryAutomationSaving = false;
        }
    }

    private static string GetStatusBadgeClass(LibraryAutomationStatus status) => status switch
    {
        LibraryAutomationStatus.Published => "oa-badge-success",
        _ => "oa-badge-light"
    };

    private async Task SaveClick(MouseEventArgs _args)
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            if (!CanEditSkills)
            {
                EditingEntity!.SkillIds = null;
            }

            var result = await AgentAppService.UpsertAsync(EditingEntity!);

            if (!Id.HasValue)
            {
                NavigationManager.NavigateTo($"/agents/{result.Id}");
                return;
            }

            EditingEntity = ObjectMapper.Map<AgentDto, AgentUpsertDto>(result);
            AgentNodeKind = result.NodeKind;
            InitialEntityName = EditingEntity.Name;
            _editContext = new EditContext(EditingEntity);
            await LoadAttachedSkillsAsync();

            if (result.DisabledPlugins.Count > 0)
            {
                await Notify.Warn(L["AgentPluginsDisabledOnNodeChange", string.Join(", ", result.DisabledPlugins)]);
            }

            await Message.Success(L["EntitySaved"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private async Task RefreshData()
    {
        if (_editContext.IsModified() && !await Message.Confirm(L["UnsavedChangesConfirmationMessage"]))
        {
            return;
        }

        using var loading = AppStateManager.SetLoading();

        await OnParametersSetAsync();

        if (LogsTab != null)
        {
            await LogsTab.RefreshAsync();
        }

        if (KnowledgeTab != null)
        {
            await KnowledgeTab.RefreshAsync();
        }
    }

    private void OnRequiredTagsChanged(string? value)
    {
        RequiredTagsText = value;
        EditingEntity!.RequiredTags = NodeTags.Parse(value);
    }

    private async Task LoadSelectedNodeAsync()
    {
        if (EditingEntity!.NodeId == Guid.Empty || LoadedServers.ContainsKey(EditingEntity.NodeId))
        {
            return;
        }

        try
        {
            var selected = await NodeAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.NodeId] });

            foreach (var item in selected.Data)
            {
                LoadedServers[item.Value] = item;
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task LoadSelectedUserAsync()
    {
        if (EditingEntity!.UserId == Guid.Empty || LoadedUsers.ContainsKey(EditingEntity.UserId))
        {
            return;
        }

        try
        {
            var selected = await UserAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.UserId] });

            foreach (var item in selected.Data)
            {
                LoadedUsers[item.Value] = item;
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadServersAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        if (request.StartIndex == 0 && string.IsNullOrWhiteSpace(request.SearchText) && LoadedServers.Count == 0 && EditingEntity!.NodeId != Guid.Empty)
        {
            var selected = await NodeAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.NodeId] });

            foreach (var item in selected.Data)
            {
                LoadedServers[item.Value] = item;
            }
        }

        var input = new GridPagedResultRequestDto
        {
            Skip = request.StartIndex,
            Top = request.Count,
            Filters = string.IsNullOrWhiteSpace(request.SearchText)
                ? []
                :
                [
                    new GridPagedResultRequestDto.GridFilterDescriptor
                    {
                        Property = "Name",
                        FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                        FilterValue = request.SearchText
                    }
                ]
        };

        try
        {
            Nodes = await NodeAppService.GetSelectListAsync(input);

            foreach (var item in Nodes.Data)
            {
                LoadedServers[item.Value] = item;
            }

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(Nodes.Data.ToList(), Nodes.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadUsersAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        if (request.StartIndex == 0 && string.IsNullOrWhiteSpace(request.SearchText) && LoadedUsers.Count == 0 && EditingEntity!.UserId != Guid.Empty)
        {
            var selected = await UserAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.UserId] });

            foreach (var item in selected.Data)
            {
                LoadedUsers[item.Value] = item;
            }
        }

        var input = new GridPagedResultRequestDto
        {
            Skip = request.StartIndex,
            Top = request.Count,
            Filters = string.IsNullOrWhiteSpace(request.SearchText)
                ? []
                :
                [
                    new GridPagedResultRequestDto.GridFilterDescriptor
                    {
                        Property = "Name",
                        FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                        FilterValue = request.SearchText
                    }
                ]
        };

        try
        {
            Users = await UserAppService.GetSelectListAsync(input);

            foreach (var item in Users.Data)
            {
                LoadedUsers[item.Value] = item;
            }

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(Users.Data.ToList(), Users.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private async Task OnServerChanged(NameValueDto<Guid>? item)
    {
        EditingEntity!.NodeId = item?.Value ?? Guid.Empty;
        _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity, nameof(AgentUpsertDto.NodeId)));

        if (item == null)
        {
            return;
        }

        try
        {
            AgentNodeKind = (await NodeAppService.GetAsync(item.Value)).Kind;
        }
        catch
        {
            // ignore
        }
    }

    private void OnUserChanged(NameValueDto<Guid>? item)
    {
        EditingEntity!.UserId = item?.Value ?? Guid.Empty;
        _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity, nameof(AgentUpsertDto.UserId)));
    }

    private decimal? GetCpuQuotaPercent() =>
        EditingEntity!.ResourceLimits.CpuQuota.HasValue
            ? (decimal) (EditingEntity.ResourceLimits.CpuQuota.Value / 100000.0 * 100)
            : null;

    private decimal CpuQuotaPercent
    {
        get => GetCpuQuotaPercent() ?? 0m;
        set => SetCpuQuotaPercent(value == 0 ? null : value);
    }

    private void SetCpuQuotaPercent(decimal? value)
    {
        EditingEntity!.ResourceLimits.CpuQuota = value == null ? null : (long) (value.Value / 100 * 100000);
        _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity.ResourceLimits, nameof(AgentResourceLimitsDto.CpuQuota)));
    }

    private int? BlkioWeightValue
    {
        get => EditingEntity!.ResourceLimits.BlkioWeight.HasValue ? EditingEntity.ResourceLimits.BlkioWeight.Value : null;
        set
        {
            EditingEntity!.ResourceLimits.BlkioWeight = value.HasValue ? (ushort) value.Value : null;
            _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity.ResourceLimits, nameof(AgentResourceLimitsDto.BlkioWeight)));
        }
    }

    private void OnCpuSliderChanged(decimal value) => SetCpuQuotaPercent(value == 0 ? null : value);

    private EventCallback<decimal> CpuQuotaSliderChanged =>
        EventCallback.Factory.Create<decimal>(this, OnCpuSliderChanged);

    private Task UpgradeAgentVersionClick(MouseEventArgs _args) => UpgradeAgentVersionAsync();

    private Task StopAgentClick(MouseEventArgs _args) => StopAgentAsync();

    private Task StartAgentClick(MouseEventArgs _args) => StartAgentAsync();

    private Task RefreshClick(MouseEventArgs _args) => RefreshData();

    private Task ShareAgentAsync() =>
        AppDialogService.OpenAsync<ResourceShareModal>(
            $"{L["ShareAgent"]} - {EditingEntity!.Name}",
            new Dictionary<string, object?>
            {
                { nameof(ResourceShareModal.ResourceType), ResourceType.Agent },
                { nameof(ResourceShareModal.ResourceId), EditingEntity.Id!.Value }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

    private Task OpenApproversAsync() =>
        AppDialogService.OpenAsync<AgentApproversModal>(
            $"{L["Approvers"]} - {EditingEntity!.Name}",
            new Dictionary<string, object?>
            {
                { nameof(AgentApproversModal.AgentId), EditingEntity.Id!.Value }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

    private async Task RegenerateClientTokenAsync()
    {
        if (!await Message.Confirm(L["RegenerateAgentTokenConfirmation"]))
        {
            return;
        }

        try
        {
            var token = await AgentAppService.RegenerateClientTokenAsync(EditingEntity!.Id!.Value);

            await AppDialogService.OpenAsync<NodeTokenModal>(
                L["AgentClientToken"],
                new Dictionary<string, object?>
                {
                    { nameof(NodeTokenModal.Token), token },
                    { nameof(NodeTokenModal.TokenLabel), L["AgentClientToken"].Value },
                    { nameof(NodeTokenModal.HelpText), L["AgentClientTokenHelp"].Value }
                },
                options: new DialogOptions
                {
                    MaxWidth = MaxWidth.Small,
                    FullWidth = true
                }
            );
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task DeleteAgentAsync()
    {
        if (!await Message.Confirm(L["DeleteConfirmationMessage", EditingEntity!.Name]))
        {
            return;
        }

        try
        {
            await AgentAppService.DeleteAsync(EditingEntity.Id!.Value);

            NavigationManager.NavigateTo("/agents");
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task UpgradeAgentVersionAsync()
    {
        if (!EditingEntity!.Id.HasValue)
        {
            return;
        }

        try
        {
            await AgentAppService.UpgradeAgentVersionAsync(EditingEntity.Id.Value);

            await Message.Success(L["AgentVersionUpgraded"]);

            await RefreshData();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task StartAgentAsync()
    {
        if (!EditingEntity!.Id.HasValue)
        {
            return;
        }

        try
        {
            await AgentAppService.StartAgentAsync(EditingEntity.Id.Value);

            await Message.Success(L["AgentStartRequested"]);
            await RefreshData();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task StopAgentAsync()
    {
        if (!EditingEntity!.Id.HasValue)
        {
            return;
        }

        try
        {
            await AgentAppService.StopAgentAsync(EditingEntity.Id.Value);

            await Message.Success(L["AgentStopRequested"]);
            await RefreshData();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private string GetStatusBadgeClass() => EditingEntity!.Status switch
    {
        AgentStatus.Draft => "oa-badge-light",
        AgentStatus.Creating => "oa-badge-info",
        AgentStatus.Running => "oa-badge-success",
        AgentStatus.Stopped => "oa-badge-dark",
        AgentStatus.Error => "oa-badge-danger",
        AgentStatus.Suspended => "oa-badge-warning",
        AgentStatus.Restarting => "oa-badge-info",
        _ => "oa-badge-light"
    };

    private async Task LoadAvailableModelsAsync(AgentModelType? modelType = null, string? changedProviderType = null)
    {
        if (EditingEntity?.ModelConfig == null)
        {
            return;
        }

        try
        {
            if (!(modelType.HasValue && !string.IsNullOrWhiteSpace(changedProviderType)) || AllAvailableModels.GetValueOrDefault(changedProviderType)?.Count is null or 0)
            {
                var availableModels = await AgentModelAppService.AvailableModelsAsync(
                    new AgentAvailableModelRequestDto
                    {
                        Id = EditingEntity.Id,
                        Type = changedProviderType,
                        ModelConfig = EditingEntity.ModelConfig
                    }
                );

                foreach (var (providerType, modelsByType) in availableModels)
                {
                    AllAvailableModels[providerType] = modelsByType;
                }
            }
        }
        catch
        {
            // ignored
        }

        if (modelType is null or AgentModelType.Text)
        {
            if (!string.IsNullOrWhiteSpace(changedProviderType))
            {
                EditingEntity.ModelConfig.Model = string.Empty;
            }

            AvailableModels[AgentModelType.Text] = AllAvailableModels.GetValueOrDefault(EditingEntity.ModelConfig.Type)?.GetValueOrDefault(AgentModelType.Text)?.ToList() ?? [];
        }

        if (modelType is null or AgentModelType.Image)
        {
            if (!string.IsNullOrWhiteSpace(changedProviderType))
            {
                EditingEntity.ModelConfig.ImageModel = string.Empty;
            }

            AvailableModels[AgentModelType.Image] = AllAvailableModels.GetValueOrDefault(EditingEntity.ModelConfig.ImageType ?? string.Empty)?.GetValueOrDefault(AgentModelType.Image)?.ToList() ?? [];
        }

        if (modelType is null or AgentModelType.Video)
        {
            if (!string.IsNullOrWhiteSpace(changedProviderType))
            {
                EditingEntity.ModelConfig.VideoModel = string.Empty;
            }

            AvailableModels[AgentModelType.Video] = AllAvailableModels.GetValueOrDefault(EditingEntity.ModelConfig.VideoType ?? string.Empty)?.GetValueOrDefault(AgentModelType.Video)?.ToList() ?? [];
        }

        if (modelType is null or AgentModelType.Audio)
        {
            if (!string.IsNullOrWhiteSpace(changedProviderType))
            {
                EditingEntity.ModelConfig.AudioModel = string.Empty;
            }

            AvailableModels[AgentModelType.Audio] = AllAvailableModels.GetValueOrDefault(EditingEntity.ModelConfig.AudioType ?? string.Empty)?.GetValueOrDefault(AgentModelType.Audio)?.ToList() ?? [];
        }

        if (modelType is null or AgentModelType.Embedding)
        {
            if (!string.IsNullOrWhiteSpace(changedProviderType))
            {
                EditingEntity.ModelConfig.EmbeddingModel = string.Empty;
            }

            AvailableModels[AgentModelType.Embedding] = AllAvailableModels.GetValueOrDefault(EditingEntity.ModelConfig.EmbeddingType ?? string.Empty)?.GetValueOrDefault(AgentModelType.Embedding)?.ToList() ?? [];
        }
    }

    private async Task OnReloadModelsRequested((AgentModelType ModelType, string? ChangedProviderType) args)
    {
        await LoadAvailableModelsAsync(args.ModelType, args.ChangedProviderType);
    }
}