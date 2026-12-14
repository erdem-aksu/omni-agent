using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Volo.Abp.Localization;

namespace OmniAgent.Blazor.Components.Layout;

public partial class LanguageSwitch
{
    private IReadOnlyList<LanguageInfo> Languages { get; set; } = new List<LanguageInfo>();

    private LanguageInfo CurrentLanguage { get; set; } = null!;

    [Parameter]
    public string Class { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        var languages = await LanguageProvider.GetLanguagesAsync();
        var currentLanguage = languages.FindByCulture(
            CultureInfo.CurrentCulture.Name,
            CultureInfo.CurrentUICulture.Name
        );

        if (currentLanguage == null)
        {
            var localizationOptions = await RequestLocalizationOptionsProvider.GetLocalizationOptionsAsync();
            currentLanguage = new LanguageInfo(
                localizationOptions.DefaultRequestCulture.Culture.Name,
                localizationOptions.DefaultRequestCulture.UICulture.Name,
                localizationOptions.DefaultRequestCulture.UICulture.DisplayName
            );
        }

        CurrentLanguage = currentLanguage;
        Languages = languages;
    }

    private void ChangeLanguage(string? cultureName)
    {
        var language = Languages.FirstOrDefault(l => l.CultureName == cultureName);

        if (language == null || language.CultureName == CurrentLanguage.CultureName)
        {
            return;
        }

        var relativeUrl = NavigationManager.Uri.RemovePreFix(NavigationManager.BaseUri).EnsureStartsWith('/');

        NavigationManager.NavigateTo(
            $"/Language/Switch?culture={language.CultureName}&uiCulture={language.UiCultureName}&returnUrl={relativeUrl}",
            forceLoad: true
        );
    }
}