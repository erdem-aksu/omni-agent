using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Identity;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Library;

public partial class LibraryAutomationUpsert
{
    [Inject]
    private ILibraryAutomationAppService LibraryAutomationAppService { get; set; } = null!;

    [Inject]
    private IValidator<LibraryAutomationDto> Validator { get; set; } = null!;

    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCreatedAppService CreatedLibraryAutomationAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCategoryAppService LibraryAutomationCategoryAppService { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    [Parameter]
    public Guid? AgentId { get; set; }

    private GridPagedResultDto<NameValueDto<Guid>> Users { get; set; } = new();
    private Dictionary<Guid, NameValueDto<Guid>> LoadedUsers { get; set; } = new();

    private GridPagedResultDto<NameValueDto<Guid>> Agents { get; set; } = new();
    private Dictionary<Guid, NameValueDto<Guid>> LoadedAgents { get; set; } = new();

    private List<LibraryAutomationCategoryDto> Categories { get; set; } = [];

    private EditContext _editContext = null!;

    private void RecreateEditContext()
    {
        _editContext = new EditContext(EditingEntity!);
    }

    private Task<IEnumerable<string>> SearchCategories(string value, CancellationToken cancellationToken) =>
        Task.FromResult<IEnumerable<string>>(
            Categories.Select(x => x.Name)
                .Where(x => string.IsNullOrWhiteSpace(value) || x.Contains(value, StringComparison.OrdinalIgnoreCase))
        );

    private void SyncCategoryName() =>
        CategoryName = EditingEntity?.CategoryName ?? Categories.FirstOrDefault(x => x.Id == EditingEntity?.CategoryId)?.Name;

    private void ResolveCategory()
    {
        if (EditingEntity == null)
        {
            return;
        }

        var typedCategory = CategoryName?.Trim();
        var matchedCategory = Categories.FirstOrDefault(x => string.Equals(x.Name, typedCategory, StringComparison.OrdinalIgnoreCase));

        if (matchedCategory != null)
        {
            EditingEntity.CategoryId = matchedCategory.Id;
            EditingEntity.CustomCategoryName = null;
        }
        else if (!string.IsNullOrWhiteSpace(typedCategory))
        {
            EditingEntity.CategoryId = null;
            EditingEntity.CustomCategoryName = typedCategory;
        }
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private Task FormatClick(MouseEventArgs _args) => FormatJson();

    private LibraryAutomationDto? EditingEntity { get; set; }

    private NestedConfig Config { get; set; } = new();

    private string? JsonContent { get; set; }
    private string? PendingJsonContent { get; set; }
    private bool IsLoading { get; set; } = true;
    private bool IsSaving { get; set; }
    private bool ShowPendingChanges { get; set; } = true;

    private bool HasUpsertPermission { get; set; }

    private bool CanDelete { get; set; }

    private string? CategoryName { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private class NestedConfig
    {
        public List<LibraryAutomationMcpServerDto> McpServers { get; set; } = [];
        public List<LibraryAutomationEntryDto> Automations { get; set; } = [];
        public List<LibraryAutomationPluginDto> Plugins { get; set; } = [];
        public LibraryAutomationModelConfigDto ModelConfig { get; set; } = new();
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            IsLoading = true;

            HasUpsertPermission = await IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Upsert);

            Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);

            if (Id.HasValue)
            {
                EditingEntity = await CreatedLibraryAutomationAppService.GetForEditAsync(Id.Value);
            }
            else if (!HasUpsertPermission)
            {
                NavigationManager.NavigateTo("/library");
                return;
            }
            else if (AgentId.HasValue)
            {
                EditingEntity = await LibraryAutomationAppService.GetLibraryAutomationFromAgentAsync(AgentId.Value);
            }
            else
            {
                EditingEntity = new LibraryAutomationDto
                {
                    Name = "New Template",
                    Status = LibraryAutomationStatus.Draft,
                    CategoryId = Categories.FirstOrDefault(x => x.Slug == "automation")?.Id
                };
            }

            if (EditingEntity != null)
            {
                CanDelete = EditingEntity.Id != Guid.Empty
                            && (EditingEntity.UserId == CurrentUser.Id || await IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Delete));

                RecreateEditContext();
                SyncCategoryName();

                Config = new NestedConfig
                {
                    McpServers = EditingEntity.McpServers,
                    Automations = EditingEntity.Automations,
                    Plugins = EditingEntity.Plugins,
                    ModelConfig = EditingEntity.ModelConfig
                };

                if (EditingEntity.PendingChange != null)
                {
                    var pendingConfig = new NestedConfig
                    {
                        McpServers = EditingEntity.PendingChange.McpServers,
                        Automations = EditingEntity.PendingChange.Automations,
                        Plugins = EditingEntity.PendingChange.Plugins,
                        ModelConfig = EditingEntity.PendingChange.ModelConfig
                    };
                    PendingJsonContent = JsonSerializer.Serialize(pendingConfig, JsonOptions);
                }

                if (HasUpsertPermission)
                {
                    await LoadSelectedAgentAsync();
                    await LoadSelectedUserAsync();
                }
            }

            JsonContent = JsonSerializer.Serialize(Config, JsonOptions);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadSelectedUserAsync()
    {
        if (EditingEntity?.UserId == null || LoadedUsers.ContainsKey(EditingEntity.UserId.Value))
        {
            return;
        }

        try
        {
            var selected = await UserAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.UserId.Value] });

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

    private async Task LoadSelectedAgentAsync()
    {
        if (EditingEntity?.AgentId == null || LoadedAgents.ContainsKey(EditingEntity.AgentId.Value))
        {
            return;
        }

        try
        {
            var selected = await AgentAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.AgentId.Value] });

            foreach (var item in selected.Data)
            {
                LoadedAgents[item.Value] = item;
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadUsersAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        if (request.StartIndex == 0 && string.IsNullOrWhiteSpace(request.SearchText) && LoadedUsers.Count == 0 && EditingEntity != null && EditingEntity.UserId.HasValue)
        {
            var selected = await UserAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.UserId.Value] });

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

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(Users.Data, Users.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadAgentsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        if (request.StartIndex == 0 && string.IsNullOrWhiteSpace(request.SearchText) && LoadedAgents.Count == 0 && EditingEntity != null && EditingEntity.AgentId.HasValue)
        {
            var selected = await AgentAppService.GetSelectListAsync(new GridPagedResultRequestDto { Top = 1, SelectedItems = [EditingEntity.AgentId.Value] });

            foreach (var item in selected.Data)
            {
                LoadedAgents[item.Value] = item;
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
            Agents = await AgentAppService.GetSelectListAsync(input);

            foreach (var item in Agents.Data)
            {
                LoadedAgents[item.Value] = item;
            }

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(Agents.Data, Agents.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private void OnAgentChanged(NameValueDto<Guid>? item)
    {
        EditingEntity!.AgentId = item?.Value;
        _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity, nameof(LibraryAutomationDto.AgentId)));
    }

    private void OnUserChanged(NameValueDto<Guid>? item)
    {
        EditingEntity!.UserId = item?.Value;
        _editContext.NotifyFieldChanged(new FieldIdentifier(EditingEntity, nameof(LibraryAutomationDto.UserId)));
    }

    private async Task FormatJson()
    {
        if (string.IsNullOrWhiteSpace(JsonContent))
        {
            return;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<NestedConfig>(JsonContent, JsonOptions);
            JsonContent = JsonSerializer.Serialize(parsed, JsonOptions);
        }
        catch (JsonException ex)
        {
            await Notify.Error($"{L["InvalidJson"]}: {ex.Message}");
        }
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        if (EditingEntity == null)
        {
            return;
        }

        ResolveCategory();

        try
        {
            IsSaving = true;

            if (!HasUpsertPermission)
            {
                EditingEntity = await CreatedLibraryAutomationAppService.SaveForEditAsync(EditingEntity.Id, EditingEntity);

                if (EditingEntity.Id == Guid.Empty)
                {
                    await Message.Success(L["LibraryAutomationDeleted"]);
                    NavigationManager.NavigateTo("/library");
                    return;
                }

                Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);
                SyncCategoryName();
                RecreateEditContext();
                await Notify.Success(L["LibraryAutomationSaved"]);

                return;
            }

            if (string.IsNullOrWhiteSpace(JsonContent))
            {
                return;
            }

            var config = JsonSerializer.Deserialize<NestedConfig>(JsonContent, JsonOptions);

            if (config == null)
            {
                await Notify.Error(L["InvalidJson"]);
                return;
            }

            EditingEntity.McpServers = config.McpServers;
            EditingEntity.Automations = config.Automations;
            EditingEntity.Plugins = config.Plugins;
            EditingEntity.ModelConfig = config.ModelConfig;

            EditingEntity = await CreatedLibraryAutomationAppService.SaveForEditAsync(EditingEntity.Id, EditingEntity);
            Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);
            SyncCategoryName();
            RecreateEditContext();
            JsonContent = JsonSerializer.Serialize(
                new NestedConfig
                {
                    McpServers = EditingEntity.McpServers,
                    Automations = EditingEntity.Automations,
                    Plugins = EditingEntity.Plugins,
                    ModelConfig = EditingEntity.ModelConfig
                },
                JsonOptions
            );

            await Notify.Success(L["LibraryAutomationSaved"]);

            if (!Id.HasValue)
            {
                NavigationManager.NavigateTo($"/library/{EditingEntity.Id}/edit");
            }
        }
        catch (JsonException ex)
        {
            await Notify.Error($"{L["InvalidJson"]}: {ex.Message}");
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private Task UnpublishClick(MouseEventArgs _args) => UnpublishLibraryAutomationAsync();

    private Task DeleteClick(MouseEventArgs _args) => DeleteLibraryAutomationAsync();

    private Task SaveDraftClick(MouseEventArgs _args) => SaveWithStatusAsync(LibraryAutomationStatus.Draft);

    private Task PublishToLibraryClick(MouseEventArgs _args) => SaveWithStatusAsync(LibraryAutomationStatus.Published);

    private Task SaveListingClick(MouseEventArgs _args) => SaveWithStatusAsync(LibraryAutomationStatus.Published);

    private Task DiscardClick(MouseEventArgs _args) => DiscardPendingChangesAsync();

    private async Task SaveWithStatusAsync(LibraryAutomationStatus status)
    {
        if (EditingEntity == null)
        {
            return;
        }

        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        IsSaving = true;

        try
        {
            ResolveCategory();
            EditingEntity.Status = status;
            EditingEntity = await CreatedLibraryAutomationAppService.SaveForEditAsync(EditingEntity.Id, EditingEntity);

            if (EditingEntity.Id == Guid.Empty)
            {
                await Message.Success(L["LibraryAutomationDeleted"]);
                NavigationManager.NavigateTo("/library");
                return;
            }

            Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);
            SyncCategoryName();
            RecreateEditContext();
            await Notify.Success(L["LibraryAutomationSaved"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task UnpublishLibraryAutomationAsync()
    {
        if (EditingEntity == null)
        {
            return;
        }

        if (!await Message.Confirm(L["UnpublishLibraryAutomationConfirmation"]))
        {
            return;
        }

        await SaveWithStatusAsync(LibraryAutomationStatus.Archived);
    }

    private async Task DeleteLibraryAutomationAsync()
    {
        if (EditingEntity == null || !await Message.Confirm(L["DeleteConfirmationMessage", EditingEntity.Name]))
        {
            return;
        }

        IsSaving = true;

        try
        {
            await CreatedLibraryAutomationAppService.DeleteCreatedLibraryAutomationAsync(EditingEntity.Id);
            await Message.Success(L["SuccessMessage"]);
            NavigationManager.NavigateTo("/library");
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task DiscardPendingChangesAsync()
    {
        if (EditingEntity?.PendingChange == null)
        {
            return;
        }

        if (!await Message.Confirm(L["DiscardPendingChangesConfirmation"]))
        {
            return;
        }

        IsSaving = true;

        try
        {
            EditingEntity.DiscardPendingChanges = true;
            EditingEntity = await CreatedLibraryAutomationAppService.SaveForEditAsync(EditingEntity.Id, EditingEntity);
            EditingEntity.DiscardPendingChanges = false;
            SyncCategoryName();
            RecreateEditContext();
            await Notify.Success(L["PendingChangesDiscarded"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsSaving = false;
        }
    }

}