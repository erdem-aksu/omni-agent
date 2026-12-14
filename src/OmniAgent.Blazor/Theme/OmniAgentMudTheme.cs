using MudBlazor;

namespace OmniAgent.Blazor.Theme;

public static class OmniAgentMudTheme
{
    public static MudTheme Theme { get; } = CreateTheme();

    private static MudTheme CreateTheme() => new()
    {
        PaletteDark = CreateDarkPalette(),
        PaletteLight = CreateLightPalette(),
        Typography = CreateTypography(),
        LayoutProperties = CreateLayoutProperties()
    };

    private static PaletteDark CreateDarkPalette() => new()
    {
        Primary = "#34D399",
        PrimaryDarken = "#10B981",
        PrimaryLighten = "#6EE7B7",
        Secondary = "#94A3B8",
        AppbarBackground = "#0F172A",
        Background = "#0F172A",
        BackgroundGray = "#1E293B",
        Surface = "#1E293B",
        DrawerBackground = "#0F172A",
        TextPrimary = "#F8FAFC",
        TextSecondary = "#CBD5E1",
        TextDisabled = "#64748B",
        ActionDefault = "#E2E8F0",
        ActionDisabled = "#64748B",
        ActionDisabledBackground = "rgba(148, 163, 184, 0.12)",
        Divider = "rgba(148, 163, 184, 0.18)",
        Success = "#4ADE80",
        Info = "#38BDF8",
        Warning = "#FBBF24",
        Error = "#F87171"
    };

    private static PaletteLight CreateLightPalette() => new()
    {
        Primary = "#059669",
        PrimaryDarken = "#047857",
        PrimaryLighten = "#10B981",
        Secondary = "#64748B",
        AppbarBackground = "#FFFFFF",
        Background = "#F8FAFC",
        BackgroundGray = "#F1F5F9",
        Surface = "#FFFFFF",
        DrawerBackground = "#FFFFFF",
        TextPrimary = "#0F172A",
        TextSecondary = "#475569",
        TextDisabled = "#94A3B8",
        ActionDefault = "#334155",
        ActionDisabled = "#94A3B8",
        ActionDisabledBackground = "rgba(15, 23, 42, 0.06)",
        Divider = "#E2E8F0",
        Success = "#16A34A",
        Info = "#0284C7",
        Warning = "#D97706",
        Error = "#DC2626"
    };

    private static Typography CreateTypography() => new()
    {
        Default = new DefaultTypography
        {
            FontFamily = ["Inter", "system-ui", "sans-serif"],
            FontSize = ".875rem"
        }
    };

    private static LayoutProperties CreateLayoutProperties() => new()
    {
        DefaultBorderRadius = "12px"
    };
}