using System.Windows;
using Microsoft.Win32;
using QikVu.Core.Models;

namespace QikVu.App.Native;

public static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsDarkThemeActive { get; private set; } = true;

    public static bool ResolveIsDark(AppTheme theme)
    {
        return theme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => ReadSystemPrefersDark()
        };
    }

    public static bool ReadSystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, writable: false);
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 0;
        }
        catch
        {
            // Default to dark theme on macOS-style HUD if unavailable.
        }

        return true;
    }

    public static void ApplyTheme(AppTheme theme)
    {
        bool dark = ResolveIsDark(theme);
        IsDarkThemeActive = dark;

        var app = Application.Current;
        if (app is null) return;

        var targetUri = new Uri(dark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative);
        var dicts = app.Resources.MergedDictionaries;

        for (int i = dicts.Count - 1; i >= 0; i--)
        {
            var src = dicts[i].Source?.OriginalString ?? string.Empty;
            if (src.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                src.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase))
            {
                dicts.RemoveAt(i);
            }
        }

        dicts.Insert(0, new ResourceDictionary { Source = targetUri });
    }
}
