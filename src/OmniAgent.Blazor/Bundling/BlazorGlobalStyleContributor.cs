using System.Collections.Generic;
using Volo.Abp.AspNetCore.Mvc.UI.Bundling;

namespace OmniAgent.Blazor.Bundling;

public class BlazorGlobalStyleContributor : BundleContributor
{
    public override void ConfigureBundle(BundleConfigurationContext context)
    {
        context.Files.AddIfNotContains("/_content/MudBlazor/MudBlazor.min.css");
        context.Files.AddIfNotContains("/libs/quill/quill.snow.css");
        context.Files.AddIfNotContains("/libs/material-icons/material-icons.css");
        context.Files.AddIfNotContains("/css/blazor-global-styles.css");
    }
}