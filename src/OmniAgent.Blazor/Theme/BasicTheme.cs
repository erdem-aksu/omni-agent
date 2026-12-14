using Volo.Abp.AspNetCore.Mvc.UI.Theming;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Theme;

[ThemeName(Name)]
public class BasicTheme : ITheme, ITransientDependency
{
    public const string Name = "Basic";

    public string GetLayout(string name, bool fallbackToDefault = true)
    {
        switch (name)
        {
            case StandardLayouts.Application:
                return "~/Views/Layouts/Application.cshtml";
            default:
                return fallbackToDefault
                    ? "~/Views/Layouts/Application.cshtml"
                    : null!;
        }
    }
}