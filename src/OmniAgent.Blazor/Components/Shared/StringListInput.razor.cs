using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace OmniAgent.Blazor.Components.Shared;

public partial class StringListInput
{
    [Parameter]
    public IReadOnlyList<string> Values { get; set; } = [];

    [Parameter]
    public EventCallback<List<string>> ValuesChanged { get; set; }

    [Parameter]
    public string? Placeholder { get; set; }

    [Parameter]
    public bool Disabled { get; set; }

    private readonly string _containerId = $"sli-{Guid.NewGuid():N}";

    private bool HasCustomText =>
        !string.IsNullOrWhiteSpace(_input)
        && !Values.Contains(_input.Trim(), StringComparer.OrdinalIgnoreCase);

    private string _input = string.Empty;

    private ElementReference _inputRef;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            await JSRuntime.InvokeVoidAsync(
                "eval",
                $"(() => {{ const c = document.getElementById('{_containerId}'); const i = c ? c.querySelector('input') : null; if (i && !i.dataset.sliEnter) {{ i.dataset.sliEnter = '1'; i.addEventListener('keydown', e => {{ if (e.key === 'Enter') e.preventDefault(); }}); }} }})()"
            );
        }
        catch
        {
            // ignore
        }
    }

    private async Task OnInputChanged(ChangeEventArgs args)
    {
        _input = args.Value?.ToString() ?? string.Empty;

        if (_input.Contains(';') || _input.Contains('\n'))
        {
            await CommitInputAsync();
        }
    }

    private async Task FocusInputAsync()
    {
        if (Disabled)
        {
            return;
        }

        try
        {
            await _inputRef.FocusAsync();
        }
        catch
        {
            // ignore
        }
    }

    private async Task OnInputKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            _input = string.Empty;
            return;
        }

        if (args.Key == "Enter")
        {
            await CommitInputAsync();
        }
    }

    private Task OnFocusOutAsync() => CommitInputAsync();

    private async Task CommitInputAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_input))
        {
            _input = string.Empty;
            return;
        }

        var parts = _input.Split([';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _input = string.Empty;

        await AddValuesAsync(parts);
    }

    private async Task AddValuesAsync(IEnumerable<string> parts)
    {
        if (Disabled)
        {
            return;
        }

        var values = Values.ToList();
        var added = false;
        foreach (var part in parts)
        {
            if (values.Contains(part, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            values.Add(part);
            added = true;
        }

        if (added)
        {
            await ValuesChanged.InvokeAsync(values);
        }
    }

    private async Task RemoveValueAsync(string value)
    {
        if (Disabled)
        {
            return;
        }

        var values = Values.ToList();
        values.Remove(value);
        await ValuesChanged.InvokeAsync(values);
    }
}