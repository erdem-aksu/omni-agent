using System;

namespace OmniAgent.Blazor.Services;

public class AppThemeService
{
    public bool IsDarkMode { get; private set; } = false;

    public event Action? ThemeChanged;

    public void SetDarkMode(bool isDarkMode)
    {
        if (IsDarkMode == isDarkMode)
        {
            return;
        }

        IsDarkMode = isDarkMode;
        ThemeChanged?.Invoke();
    }
}