using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;

namespace OmniAgent.Blazor.Components.Shared;

public sealed record VirtualizedAutocompleteRequest(string? SearchText, int StartIndex, int Count);

public sealed class VirtualizedAutocompleteResult<T>(List<T> Items, int TotalCount)
{
    public List<T> Items { get; } = Items;

    public int TotalCount { get; } = TotalCount;
}

public delegate Task<VirtualizedAutocompleteResult<T>> VirtualizedAutocompleteItemsProvider<T>(
    VirtualizedAutocompleteRequest request,
    CancellationToken cancellationToken
);

public partial class VirtualizedAutocomplete<T> : IDisposable
{
    [Parameter]
    public T? Value { get; set; }

    [Parameter]
    public EventCallback<T?> ValueChanged { get; set; }

    [Parameter]
    public VirtualizedAutocompleteItemsProvider<T>? ItemsProvider { get; set; }

    [Parameter]
    public Func<T, string?>? ToStringFunc { get; set; }

    [Parameter]
    public string? Placeholder { get; set; }

    [Parameter]
    public bool Disabled { get; set; }

    [Parameter]
    public bool Clearable { get; set; } = true;

    [Parameter]
    public bool AllowCustomText { get; set; }

    [Parameter]
    public int MaxHeight { get; set; } = 300;

    [Parameter]
    public int ItemSize { get; set; } = 36;

    [Parameter]
    public IEqualityComparer<T>? ItemComparer { get; set; }

    private Virtualize<T>? _virtualize;

    private string _text = string.Empty;

    private T? _lastValue;

    private bool _hasLastValue;

    private bool _textEdited;

    private bool _isOpen;

    private int _activeIndex = -1;

    private int _totalCount;

    private readonly Dictionary<int, T> _loadedItems = [];

    private readonly string _containerId = $"va-{Guid.NewGuid():N}";

    private readonly string _listId = $"va-list-{Guid.NewGuid():N}";

    private readonly string _searchId = $"va-search-{Guid.NewGuid():N}";

    private string _search = string.Empty;

    private bool _focusSearch;

    private bool _locateSelected;

    private bool _skipToggle;

    private string? _popoverWidth;

    private CancellationTokenSource? _debounceCts;

    private CancellationTokenSource? _closeCts;

    private bool _itemMouseDown;

    private bool _hasFocus;

    private DateTime _lastFocusOpenedAt = DateTime.MinValue;

    private int? _pendingScrollIndex;

    private int _virtualizeKey;

    private string PopoverStyle => _popoverWidth == null ? string.Empty : $"width:{_popoverWidth}";

    private int ListHeight => _totalCount > 0 ? Math.Min(MaxHeight, Math.Max(_totalCount * ItemSize, ItemSize)) : 52;

    private string DisplayOf(T? item) => item == null ? string.Empty : ToStringFunc?.Invoke(item) ?? item.ToString() ?? string.Empty;

    protected override void OnParametersSet()
    {
        if (!_hasLastValue || !EqualityComparer<T>.Default.Equals(Value, _lastValue))
        {
            _lastValue = Value;
            _hasLastValue = true;

            if (!_textEdited)
            {
                _text = DisplayOf(Value);
                _activeIndex = -1;
            }
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                var selectOnly = AllowCustomText ? string.Empty : " i.readOnly = true; i.style.cursor = 'pointer';";

                await JSRuntime.InvokeVoidAsync(
                    "eval",
                    $"(() => {{ const c = document.getElementById('{_containerId}'); const i = c ? c.querySelector('input') : null; if (i && !i.dataset.vaEnter) {{ i.dataset.vaEnter = '1'; i.addEventListener('keydown', e => {{ if (e.key === 'Enter') e.preventDefault(); }});{selectOnly} }} }})()"
                );
            }
            catch
            {
                // ignore
            }
        }

        if (_isOpen && _popoverWidth == null)
        {
            try
            {
                var width = await JSRuntime.InvokeAsync<double>(
                    "eval",
                    $"(() => {{ const el = document.getElementById('{_containerId}'); return el ? el.getBoundingClientRect().width : 0; }})()"
                );

                if (width > 0)
                {
                    _popoverWidth = $"{width}px";
                    StateHasChanged();
                }
            }
            catch
            {
                // ignore
            }
        }

        if (_isOpen && _focusSearch)
        {
            _focusSearch = false;

            try
            {
                await JSRuntime.InvokeVoidAsync(
                    "eval",
                    $"setTimeout(() => {{ const i = document.getElementById('{_searchId}')?.querySelector('input'); if (!i) return; if (!i.dataset.vaEnter) {{ i.dataset.vaEnter = '1'; i.addEventListener('keydown', e => {{ if (e.key === 'Enter') e.preventDefault(); }}); }} i.focus(); }}, 50)"
                );
            }
            catch
            {
                // ignore
            }
        }

        if (_isOpen && _pendingScrollIndex.HasValue)
        {
            var index = _pendingScrollIndex.Value;
            _pendingScrollIndex = null;

            try
            {
                await JSRuntime.InvokeVoidAsync(
                    "eval",
                    $"(() => {{ const el = document.getElementById('{_listId}'); if (el) el.scrollTop = Math.max(0, {index} * {ItemSize} - el.clientHeight / 2 + {ItemSize} / 2); }})()"
                );
            }
            catch
            {
                // ignore
            }
        }
    }

    private async ValueTask<ItemsProviderResult<T>> LoadItemsAsync(ItemsProviderRequest request)
    {
        if (ItemsProvider == null)
        {
            return new ItemsProviderResult<T>([], 0);
        }

        try
        {
            var searchText = AllowCustomText ? (_textEdited ? _text : null) : _search;

            var result = await ItemsProvider(
                new VirtualizedAutocompleteRequest(searchText, request.StartIndex, request.Count),
                request.CancellationToken
            );

            if (_totalCount != result.TotalCount)
            {
                _totalCount = result.TotalCount;
                _ = InvokeAsync(StateHasChanged);
            }

            for (var i = 0; i < result.Items.Count; i++)
            {
                _loadedItems[request.StartIndex + i] = result.Items[i];

                if (_locateSelected && IsSelected(result.Items[i]))
                {
                    _locateSelected = false;
                    _activeIndex = request.StartIndex + i;
                    _pendingScrollIndex = _activeIndex;
                    _ = InvokeAsync(StateHasChanged);
                }
            }

            return new ItemsProviderResult<T>(result.Items, result.TotalCount);
        }
        catch (OperationCanceledException)
        {
            return new ItemsProviderResult<T>([], _totalCount);
        }
    }

    private async Task ResetScrollAsync()
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("eval", $"document.getElementById('{_listId}')?.scrollTo(0, 0)");
        }
        catch
        {
            // ignore
        }
    }

    private async Task OnTextChangedAsync(string? value)
    {
        _text = value ?? string.Empty;
        _textEdited = true;
        _activeIndex = -1;
        _loadedItems.Clear();
        _isOpen = true;

        await RefreshListAsync();
    }

    private async Task OnSearchChangedAsync(string? value)
    {
        _search = value ?? string.Empty;
        _activeIndex = -1;
        _loadedItems.Clear();

        await RefreshListAsync();
    }

    private async Task ToggleSelectAsync()
    {
        if (_skipToggle)
        {
            _skipToggle = false;
            return;
        }

        if (Disabled || _isOpen)
        {
            return;
        }

        _search = string.Empty;
        _activeIndex = -1;
        _loadedItems.Clear();
        _locateSelected = Value != null;
        _focusSearch = true;
        _isOpen = true;

        await ResetScrollAsync();
        _virtualizeKey++;
    }

    private void CloseSelect()
    {
        _isOpen = false;
        _search = string.Empty;
    }

    private async Task ClearSelectAsync()
    {
        _skipToggle = true;
        _text = string.Empty;
        _activeIndex = -1;
        _lastValue = default;
        _hasLastValue = true;

        await ValueChanged.InvokeAsync(default);
    }

    private async Task RefreshListAsync()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _debounceCts = new CancellationTokenSource();

        try
        {
            await Task.Delay(100, _debounceCts.Token);

            await ResetScrollAsync();
            _virtualizeKey++;
        }
        catch (TaskCanceledException)
        {
            // ignore
        }
    }

    private async Task ClearClickAsync()
    {
        _text = string.Empty;
        _textEdited = false;
        _activeIndex = -1;
        _loadedItems.Clear();
        _lastValue = default;
        _hasLastValue = true;

        await ValueChanged.InvokeAsync(default);

        await ResetScrollAsync();
        _virtualizeKey++;

        _isOpen = true;
    }

    private async Task OnInputFocusAsync()
    {
        if (Disabled || !AllowCustomText)
        {
            return;
        }

        _hasFocus = true;
        _closeCts?.Cancel();

        if (!_isOpen)
        {
            _lastFocusOpenedAt = DateTime.UtcNow;
            _isOpen = true;
            await ResetScrollAsync();
            _virtualizeKey++;
        }
    }

    private async Task ToggleOpenAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (_isOpen && DateTime.UtcNow - _lastFocusOpenedAt < TimeSpan.FromMilliseconds(500))
        {
            return;
        }

        var opening = !_isOpen;
        _isOpen = opening;

        if (opening)
        {
            await ResetScrollAsync();
            _virtualizeKey++;
        }
    }

    private async Task OnFocusOutAsync()
    {
        if (_itemMouseDown || !AllowCustomText)
        {
            return;
        }

        _hasFocus = false;

        _closeCts?.Cancel();
        _closeCts?.Dispose();
        _closeCts = new CancellationTokenSource();

        try
        {
            await Task.Delay(200, _closeCts.Token);

            if (_hasFocus)
            {
                return;
            }

            CommitText();
            _isOpen = false;
        }
        catch (TaskCanceledException)
        {
            // ignore
        }
    }

    private async Task OnInputKeyDownAsync(KeyboardEventArgs e)
    {
        switch (e.Key)
        {
            case "ArrowDown":
                await MoveActiveAsync(1);
                break;
            case "ArrowUp":
                await MoveActiveAsync(-1);
                break;
            case "Enter":
                if (_activeIndex >= 0 && _loadedItems.TryGetValue(_activeIndex, out var activeItem))
                {
                    await SelectItemAsync(activeItem);
                }
                else if (AllowCustomText)
                {
                    CommitText();
                    _isOpen = false;
                }
                break;
            case "Escape":
                if (AllowCustomText)
                {
                    _isOpen = false;
                }
                else
                {
                    CloseSelect();
                }
                break;
        }
    }

    private Task MoveActiveAsync(int delta)
    {
        if (_totalCount == 0)
        {
            return Task.CompletedTask;
        }

        _isOpen = true;
        _activeIndex = Math.Clamp(_activeIndex + delta, 0, _totalCount - 1);
        _pendingScrollIndex = _activeIndex;

        return Task.CompletedTask;
    }

    private int IndexOfItem(T item)
    {
        foreach (var (index, loaded) in _loadedItems)
        {
            if (ReferenceEquals(loaded, item) || EqualityComparer<T>.Default.Equals(loaded, item))
            {
                return index;
            }
        }

        return -1;
    }

    private bool IsSelected(T item) => Value != null && (ItemComparer ?? EqualityComparer<T>.Default).Equals(item, Value);

    private void SetActiveForItem(T item) => _activeIndex = IndexOfItem(item);

    private async Task SelectItemAsync(T item)
    {
        _lastValue = item;
        _hasLastValue = true;
        _text = DisplayOf(item);
        _textEdited = false;
        _search = string.Empty;
        _activeIndex = IndexOfItem(item);
        _isOpen = false;

        await ValueChanged.InvokeAsync(item);
    }

    private string ItemStyle(T item)
    {
        var isActive = _activeIndex >= 0 && IndexOfItem(item) == _activeIndex;
        var background = isActive ? "background:var(--mud-palette-action-hover);" : string.Empty;

        return $"height:{ItemSize}px;display:flex;align-items:center;padding:0 12px;cursor:pointer;font-size:14px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{background}";
    }

    private void CommitText()
    {
        if (!_textEdited)
        {
            return;
        }

        _textEdited = false;

        if (AllowCustomText && typeof(T) == typeof(string))
        {
            var typed = (T)(object)_text;

            if (!EqualityComparer<T>.Default.Equals(Value, typed))
            {
                _lastValue = typed;
                _ = ValueChanged.InvokeAsync(typed);
            }
        }
        else
        {
            _text = DisplayOf(Value);
        }
    }

    public void Dispose()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _closeCts?.Cancel();
        _closeCts?.Dispose();
    }
}
