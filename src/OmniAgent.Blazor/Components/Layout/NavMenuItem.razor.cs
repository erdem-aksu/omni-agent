using System;
using System.Linq;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Volo.Abp.UI.Navigation;

namespace OmniAgent.Blazor.Components.Layout;

public partial class NavMenuItem : IDisposable
{
    private bool expanded;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Parameter]
    public ApplicationMenuItem MenuItem { get; set; } = null!;

    [Parameter]
    public int Level { get; set; } = 1;

    protected override void OnInitialized()
    {
        expanded = Level < 2 || ContainsActiveItem(MenuItem);
        NavigationManager.LocationChanged += OnLocationChanged;
    }

    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (!expanded && ContainsActiveItem(MenuItem))
        {
            expanded = true;
            StateHasChanged();
        }
    }

    private void ToggleExpanded()
    {
        expanded = !expanded;
    }

    private bool ContainsActiveItem(ApplicationMenuItem item)
    {
        var currentPath = new Uri(NavigationManager.Uri).AbsolutePath;
        return EnumerateLeafUrls(item).Any(url =>
            string.Equals(currentPath, url, StringComparison.OrdinalIgnoreCase) ||
            currentPath.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase));
    }

    private static System.Collections.Generic.IEnumerable<string> EnumerateLeafUrls(ApplicationMenuItem item)
    {
        foreach (var child in item.Items)
        {
            if (child.IsLeaf)
            {
                if (!string.IsNullOrWhiteSpace(child.Url))
                {
                    yield return "/" + child.Url.TrimStart('/', '~');
                }
            }
            else
            {
                foreach (var nestedUrl in EnumerateLeafUrls(child))
                {
                    yield return nestedUrl;
                }
            }
        }
    }
}
