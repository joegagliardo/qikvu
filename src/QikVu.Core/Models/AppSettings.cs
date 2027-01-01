using System.Text;

namespace QikVu.Core.Models;

public enum AppTheme
{
    System = 0,
    Dark = 1,
    Light = 2
}

public enum ImageStartupDisplayMode
{
    FitToWindow = 0,
    FitToScreen = 1,
    ActualResolution = 2
}

public static class ImageDisplayLayout
{
    public static (double Width, double Height, double Scale) CalculateDisplaySize(
        int imageWidth,
        int imageHeight,
        double viewportWidth,
        double viewportHeight,
        ImageStartupDisplayMode mode,
        double zoom = 1.0)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
            return (0, 0, 1.0);

        double baseScale;
        if (mode == ImageStartupDisplayMode.ActualResolution)
        {
            baseScale = 1.0;
        }
        else
        {
            double availW = Math.Max(1.0, viewportWidth);
            double availH = Math.Max(1.0, viewportHeight);
            baseScale = Math.Min(1.0, Math.Min(availW / imageWidth, availH / imageHeight));
        }

        double effectiveScale = Math.Max(0.05, baseScale * Math.Clamp(zoom, 0.05, 16.0));
        return (
            Math.Max(1.0, imageWidth * effectiveScale),
            Math.Max(1.0, imageHeight * effectiveScale),
            effectiveScale
        );
    }
}

public sealed class TriggerKeyBinding : IEquatable<TriggerKeyBinding>
{
    public const int VkSpace = 0x20;

    public int VirtualKeyCode { get; set; } = VkSpace;
    public string KeyName { get; set; } = "Space";
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public bool Win { get; set; }

    public string DisplayText
    {
        get
        {
            var sb = new StringBuilder();
            if (Ctrl) sb.Append("Ctrl + ");
            if (Alt) sb.Append("Alt + ");
            if (Shift) sb.Append("Shift + ");
            if (Win) sb.Append("Win + ");
            sb.Append(string.IsNullOrWhiteSpace(KeyName) ? GetFriendlyKeyName(VirtualKeyCode) : KeyName);
            return sb.ToString();
        }
    }

    public static TriggerKeyBinding DefaultSpace() => new()
    {
        VirtualKeyCode = VkSpace,
        KeyName = "Space"
    };

    public TriggerKeyBinding Clone() => new()
    {
        VirtualKeyCode = VirtualKeyCode,
        KeyName = KeyName,
        Ctrl = Ctrl,
        Alt = Alt,
        Shift = Shift,
        Win = Win
    };

    public bool Matches(int vkCode, bool ctrl, bool alt, bool shift, bool win)
    {
        return VirtualKeyCode == vkCode
               && Ctrl == ctrl
               && Alt == alt
               && Shift == shift
               && Win == win;
    }

    public bool Equals(TriggerKeyBinding? other)
    {
        if (other is null) return false;
        return Matches(other.VirtualKeyCode, other.Ctrl, other.Alt, other.Shift, other.Win);
    }

    public override bool Equals(object? obj) => Equals(obj as TriggerKeyBinding);

    public override int GetHashCode() => HashCode.Combine(VirtualKeyCode, Ctrl, Alt, Shift, Win);

    public static bool IsModifierVirtualKey(int vkCode) => vkCode is
        0x10 or 0xA0 or 0xA1 or // Shift
        0x11 or 0xA2 or 0xA3 or // Control
        0x12 or 0xA4 or 0xA5 or // Alt / Menu
        0x5B or 0x5C;           // Left / Right Win

    public static string GetFriendlyKeyName(int vkCode)
    {
        return vkCode switch
        {
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => "Enter",
            0x13 => "Pause",
            0x14 => "CapsLock",
            0x1B => "Esc",
            0x20 => "Space",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x23 => "End",
            0x24 => "Home",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0x2C => "PrintScreen",
            0x2D => "Insert",
            0x2E => "Delete",
            >= 0x30 and <= 0x39 => ((char)vkCode).ToString(),
            >= 0x41 and <= 0x5A => ((char)vkCode).ToString(),
            >= 0x60 and <= 0x69 => $"NumPad{vkCode - 0x60}",
            0x6A => "NumPad*",
            0x6B => "NumPad+",
            0x6D => "NumPad-",
            0x6E => "NumPad.",
            0x6F => "NumPad/",
            >= 0x70 and <= 0x87 => $"F{vkCode - 0x6F}",
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            _ => $"Key(0x{vkCode:X2})"
        };
    }
}

public sealed class PreviewCategorySettings
{
    public bool Images { get; set; } = true;
    public bool TextAndCode { get; set; } = true;
    public bool MarkdownAndHtml { get; set; } = true;
    public bool CsvTables { get; set; } = true;
    public bool PdfDocuments { get; set; } = true;
    public bool Video { get; set; } = true;
    public bool Audio { get; set; } = true;
    public bool Archives { get; set; } = true;
    public bool Fonts { get; set; } = true;

    public PreviewCategorySettings Clone() => new()
    {
        Images = Images,
        TextAndCode = TextAndCode,
        MarkdownAndHtml = MarkdownAndHtml,
        CsvTables = CsvTables,
        PdfDocuments = PdfDocuments,
        Video = Video,
        Audio = Audio,
        Archives = Archives,
        Fonts = Fonts
    };
}

public sealed class AppSettings
{
    public TriggerKeyBinding TriggerKey { get; set; } = TriggerKeyBinding.DefaultSpace();
    public bool CloseOnTriggerKeyAgain { get; set; } = true;
    public bool CloseOnEscape { get; set; } = true;
    public bool FollowExplorerSelection { get; set; } = true;
    public bool CloseOnLostFocus { get; set; } = false;
    public bool ShowInfoCardForUnsupportedFiles { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public AppTheme Theme { get; set; } = AppTheme.System;
    public ImageStartupDisplayMode ImageStartupMode { get; set; } = ImageStartupDisplayMode.FitToWindow;
    public double MaxPreviewScreenFraction { get; set; } = 0.78;
    public bool RememberWindowPosition { get; set; } = false;
    public double? LastWindowLeft { get; set; }
    public double? LastWindowTop { get; set; }
    public PreviewCategorySettings EnabledCategories { get; set; } = new();

    public AppSettings Clone() => new()
    {
        TriggerKey = TriggerKey.Clone(),
        CloseOnTriggerKeyAgain = CloseOnTriggerKeyAgain,
        CloseOnEscape = CloseOnEscape,
        FollowExplorerSelection = FollowExplorerSelection,
        CloseOnLostFocus = CloseOnLostFocus,
        ShowInfoCardForUnsupportedFiles = ShowInfoCardForUnsupportedFiles,
        StartWithWindows = StartWithWindows,
        Theme = Theme,
        ImageStartupMode = ImageStartupMode,
        MaxPreviewScreenFraction = MaxPreviewScreenFraction,
        RememberWindowPosition = RememberWindowPosition,
        LastWindowLeft = LastWindowLeft,
        LastWindowTop = LastWindowTop,
        EnabledCategories = EnabledCategories.Clone()
    };
}
