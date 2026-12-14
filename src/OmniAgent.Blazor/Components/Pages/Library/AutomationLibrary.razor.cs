using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Library;

public partial class AutomationLibrary
{
    [Inject]
    private ILibraryAutomationPublicAppService LibraryAutomationService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCreatedAppService CreatedLibraryAutomationAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationCategoryAppService LibraryAutomationCategoryAppService { get; set; } = null!;

    [Inject]
    private ILibraryAutomationAppService AdminLibraryAutomationService { get; set; } = null!;

    private PagedListDto<LibraryAutomationPublicListDto> LibraryAutomationData { get; set; } = new();

    private PagedListDto<LibraryAutomationCreatedDto> MyLibraryAutomationData { get; set; } = new();

    private GridPagedResultDto<LibraryAutomationListDto> ManageData { get; set; } = new() { Data = [] };

    private List<LibraryAutomationCategoryDto> Categories { get; set; } = [];

    private LibraryAutomationStatus? SelectedStatus { get; set; }

    private LibraryAutomationStatus? SelectedManageStatus { get; set; }

    private string? _mySearch;

    private string? _manageSearch;

    private bool CanManage { get; set; }

    private bool _isMineMode;

    private bool _isManageMode;

    private LibraryAutomationListRequestDto Filter { get; set; } = new()
    {
        SortBy = LibraryAutomationSortBy.Popular
    };

    private bool IsLoading { get; set; }
    private bool _isListView;
    private int PageSize { get; set; } = 6;
    private int _currentPage;

    private int TotalItems => (int) (_isManageMode ? ManageData.Total : _isMineMode ? MyLibraryAutomationData.TotalCount : LibraryAutomationData.TotalCount);

    private bool HasFilters => _isManageMode
        ? SelectedManageStatus.HasValue || !string.IsNullOrWhiteSpace(_manageSearch)
        : _isMineMode
            ? SelectedStatus.HasValue || !string.IsNullOrWhiteSpace(_mySearch)
            : Filter.CategoryId.HasValue || !string.IsNullOrWhiteSpace(Filter.Search);

    protected override async Task OnInitializedAsync()
    {
        _isMineMode = NavigationManager.Uri.Contains("/my-created-templates", StringComparison.OrdinalIgnoreCase)
                      || NavigationManager.Uri.Contains("/library/mine", StringComparison.OrdinalIgnoreCase);

        Categories = await LibraryAutomationCategoryAppService.GetListAsync(false);

        CanManage = await IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Default);

        if (_isMineMode)
        {
            await LoadMyData(0);
        }
        else
        {
            await LoadData(0);
        }
    }

    private async Task LoadData(int pageIndex)
    {
        IsLoading = true;

        try
        {
            _currentPage = pageIndex;
            Filter.PageIndex = pageIndex;
            Filter.PageSize = PageSize;

            LibraryAutomationData = await LibraryAutomationService.GetPublicListAsync(Filter);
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

    private Task OnSearchTextChanged(string value)
    {
        Filter.Search = value;
        return LoadData(0);
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        PageSize = pageSize;
        return OnPageChanged(1);
    }

    private Task ClearFiltersAsync()
    {
        if (_isManageMode)
        {
            SelectedManageStatus = null;
            _manageSearch = null;
            return LoadManageData(0);
        }

        if (_isMineMode)
        {
            SelectedStatus = null;
            _mySearch = null;
            return LoadMyData(0);
        }

        Filter.CategoryId = null;
        Filter.Search = string.Empty;
        return LoadData(0);
    }

    private static string GetCategoryTileClass(string? color) => color switch
    {
        "sky" => "bg-sky-50 dark:bg-sky-400/10",
        "amber" => "bg-amber-50 dark:bg-amber-400/10",
        "violet" => "bg-violet-50 dark:bg-violet-400/10",
        "rose" => "bg-rose-50 dark:bg-rose-400/10",
        "cyan" => "bg-cyan-50 dark:bg-cyan-400/10",
        "teal" => "bg-teal-50 dark:bg-teal-400/10",
        _ => "bg-emerald-50 dark:bg-emerald-400/10"
    };

    private static string GetCategoryIconClass(string? color) => color switch
    {
        "sky" => "text-sky-500",
        "amber" => "text-amber-600 dark:text-amber-400",
        "violet" => "text-violet-500",
        "rose" => "text-rose-500",
        "cyan" => "text-cyan-600 dark:text-cyan-400",
        "teal" => "text-teal-600 dark:text-teal-400",
        _ => "text-emerald-600 dark:text-emerald-400"
    };

    private static string GetCategoryIcon(string? icon) =>
        string.IsNullOrWhiteSpace(icon) ? "smart_toy" : icon;

    private Task OnCategoryChanged(Guid? value)
    {
        Filter.CategoryId = value;
        return LoadData(0);
    }

    private Task OnSortByChanged(LibraryAutomationSortBy value)
    {
        Filter.SortBy = value;
        return LoadData(0);
    }

    private async Task OnPageChanged(int page)
    {
        if (_isManageMode)
        {
            await LoadManageData(page - 1);
        }
        else if (_isMineMode)
        {
            await LoadMyData(page - 1);
        }
        else
        {
            await LoadData(page - 1);
        }
    }

    private async Task LoadMyData(int pageIndex)
    {
        IsLoading = true;

        try
        {
            _currentPage = pageIndex;

            MyLibraryAutomationData = await CreatedLibraryAutomationAppService.GetCreatedLibraryAutomationsAsync(
                new LibraryAutomationCreatedListRequestDto
                {
                    PageIndex = pageIndex,
                    PageSize = PageSize,
                    Status = SelectedStatus,
                    Search = _mySearch
                }
            );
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

    private Task OnStatusChanged(LibraryAutomationStatus? value)
    {
        SelectedStatus = value;
        return LoadMyData(0);
    }

    private void SetViewMode(bool listView) => _isListView = listView;

    private async Task SwitchTabAsync(bool mine)
    {
        if (!_isManageMode && _isMineMode == mine)
        {
            return;
        }

        _isManageMode = false;
        _isMineMode = mine;

        if (mine)
        {
            await LoadMyData(0);
        }
        else
        {
            await LoadData(0);
        }
    }

    private async Task LoadManageData(int pageIndex)
    {
        IsLoading = true;

        try
        {
            _currentPage = pageIndex;

            var filters = new List<GridPagedResultRequestDto.GridFilterDescriptor>();

            if (SelectedManageStatus.HasValue)
            {
                filters.Add(new GridPagedResultRequestDto.GridFilterDescriptor { Property = "Status", FilterValue = ((int) SelectedManageStatus.Value).ToString(), FilterOperator = GridPagedResultRequestDto.GridFilterOperator.Equals });
            }

            if (!string.IsNullOrWhiteSpace(_manageSearch))
            {
                filters.Add(new GridPagedResultRequestDto.GridFilterDescriptor { Property = "Name", FilterValue = _manageSearch, FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase });
            }

            ManageData = await AdminLibraryAutomationService.GetGridPagedListAsync(
                new GridPagedResultRequestDto
                {
                    Skip = pageIndex * PageSize,
                    Top = PageSize,
                    Filters = filters,
                    Sorts =
                    [
                        new GridPagedResultRequestDto.GridSortDescriptor { Property = "CreationTime", SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending },
                        new GridPagedResultRequestDto.GridSortDescriptor { Property = "Id", SortOrder = GridPagedResultRequestDto.GridSortOrder.Ascending }
                    ]
                }
            );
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

    private Task OnManageStatusChanged(LibraryAutomationStatus? value)
    {
        SelectedManageStatus = value;
        return LoadManageData(0);
    }

    private Task OnMySearchChanged(string value)
    {
        _mySearch = value;
        return LoadMyData(0);
    }

    private Task OnManageSearchChanged(string value)
    {
        _manageSearch = value;
        return LoadManageData(0);
    }

    private async Task SwitchToManageAsync()
    {
        if (!CanManage)
        {
            return;
        }

        _isMineMode = false;
        _isManageMode = true;
        await LoadManageData(0);
    }

    private LibraryAutomationCategoryDto? GetCategory(Guid? categoryId) =>
        Categories.FirstOrDefault(x => x.Id == categoryId);

    private string? GetCategoryColor(Guid? categoryId) => GetCategory(categoryId)?.Color;

    private string? GetCategoryIconName(Guid? categoryId) => GetCategory(categoryId)?.Icon;

    private static string GetStatusBadgeClass(LibraryAutomationStatus status) => status switch
    {
        LibraryAutomationStatus.Draft => "oa-badge-light",
        LibraryAutomationStatus.Published => "oa-badge-success",
        _ => "oa-badge-light"
    };

    private async Task ImportRecipeAsync(IBrowserFile file)
    {
        try
        {
            const long maxRecipeSize = 10_000_000;

            if (file.Size > maxRecipeSize)
            {
                await Message.Error(L["Recipe:InvalidRecipe"]);
                return;
            }

            await using var stream = file.OpenReadStream(maxRecipeSize);
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            };
            using var document = await JsonDocument.ParseAsync(stream);

            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("Agent", out var agentElement) &&
                agentElement.ValueKind == JsonValueKind.Object &&
                agentElement.TryGetProperty("Goals", out _))
            {
                await Message.Error(L["Recipe:OutdatedFormat"]);
                return;
            }

            var recipe = document.RootElement.Deserialize<AutomationRecipeDto>(options);

            if (recipe == null)
            {
                await Message.Error(L["Recipe:InvalidRecipe"]);
                return;
            }

            var agentId = await LibraryAutomationService.ImportAsync(recipe);

            await CreatedLibraryAutomationAppService.SaveForAgentAsync(
                agentId,
                new LibraryAutomationPublishDto
                {
                    Name = recipe.Agent.Name,
                    Description = recipe.Agent.Description,
                    CategoryId = Categories.FirstOrDefault(x => x.Slug == "automation")?.Id,
                    Status = LibraryAutomationStatus.Draft
                }
            );

            await Message.Success(L["SuccessMessage"]);
            await SwitchTabAsync(true);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}