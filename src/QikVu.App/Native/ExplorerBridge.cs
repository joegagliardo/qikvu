using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace QikVu.App.Native;

public enum ExplorerWindowKind
{
    None,
    Explorer,
    Desktop,
    FileDialog
}

public sealed class ExplorerBridge
{
    private const uint SVGIO_SELECTION = 0x00000001;
    private const uint SIGDN_FILESYSPATH = 0x80058000;
    private const int SWC_DESKTOP = 0x00000008;
    private const int SWFO_NEEDDISPATCH = 0x00000001;
    private const int CSIDL_DESKTOP = 0x0000;

    public ExplorerWindowKind ClassifyWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return ExplorerWindowKind.None;
        string cls = Win32Interop.GetWindowClassName(hwnd);
        return cls switch
        {
            "CabinetWClass" or "ExploreWClass" => ExplorerWindowKind.Explorer,
            "Progman" or "WorkerW" => ExplorerWindowKind.Desktop,
            "#32770" => HasShellViewChild(hwnd) ? ExplorerWindowKind.FileDialog : ExplorerWindowKind.None,
            _ => ExplorerWindowKind.None
        };
    }

    public bool IsUserTypingInWindow(IntPtr foregroundHwnd)
    {
        if (foregroundHwnd == IntPtr.Zero) return false;

        uint tid = Win32Interop.GetWindowThreadProcessId(foregroundHwnd, out _);
        var gui = new Win32Interop.GUITHREADINFO { cbSize = Marshal.SizeOf<Win32Interop.GUITHREADINFO>() };
        if (Win32Interop.GetGUIThreadInfo(tid, ref gui))
        {
            if (gui.hwndCaret != IntPtr.Zero) return true;
            if (gui.hwndFocus != IntPtr.Zero && IsTextInputClass(Win32Interop.GetWindowClassName(gui.hwndFocus)))
                return true;
        }

        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused is not null)
            {
                var ct = focused.Current.ControlType;
                if (ct == ControlType.Edit || ct == ControlType.Document || ct == ControlType.ComboBox)
                    return true;
            }
        }
        catch { }

        return false;
    }

    public string? GetSelectedFilePath(IntPtr foregroundHwnd)
    {
        var paths = GetSelectedFilePaths(foregroundHwnd);
        return paths.Count > 0 ? paths[0] : null;
    }

    public IReadOnlyList<string> GetSelectedFilePaths(IntPtr foregroundHwnd) => ClassifyWindow(foregroundHwnd) switch
    {
        ExplorerWindowKind.Explorer => GetSelectedPathsFromExplorer(foregroundHwnd),
        ExplorerWindowKind.Desktop => GetSelectedPathsFromDesktop(),
        ExplorerWindowKind.FileDialog => GetSelectedPathFromFileDialog() is { } p ? new[] { p } : Array.Empty<string>(),
        _ => Array.Empty<string>()
    };

    private static bool IsTextInputClass(string cls) =>
        !string.IsNullOrEmpty(cls) &&
        (cls.Equals("Edit", StringComparison.OrdinalIgnoreCase)
         || cls.Contains("RichEdit", StringComparison.OrdinalIgnoreCase)
         || cls.Contains("SearchEditBox", StringComparison.OrdinalIgnoreCase)
         || cls.Contains("AutoSuggest", StringComparison.OrdinalIgnoreCase)
         || cls.Contains("TextBox", StringComparison.OrdinalIgnoreCase)
         || cls.Equals("ComboBox", StringComparison.OrdinalIgnoreCase));

    private static bool HasShellViewChild(IntPtr dialogHwnd)
    {
        bool found = false;
        Win32Interop.EnumChildWindows(dialogHwnd, (child, _) =>
        {
            string cls = Win32Interop.GetWindowClassName(child);
            if (cls is "SHELLDLL_DefView" or "DirectUIHWND") { found = true; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static IntPtr FindActiveExplorerTabHwnd(IntPtr explorerHwnd)
    {
        IntPtr activeTab = IntPtr.Zero;
        Win32Interop.EnumChildWindows(explorerHwnd, (child, _) =>
        {
            if (Win32Interop.GetWindowClassName(child) == "ShellTabWindowClass" && Win32Interop.IsWindowVisible(child))
            {
                activeTab = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return activeTab;
    }

    private IReadOnlyList<string> GetSelectedPathsFromExplorer(IntPtr explorerHwnd)
    {
        object? shellWindowsObj = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ShellComGuids.CLSID_ShellWindows);
            if (type is null) return Array.Empty<string>();
            shellWindowsObj = Activator.CreateInstance(type);
            if (shellWindowsObj is not IShellWindows shellWindows) return Array.Empty<string>();

            IntPtr activeTabHwnd = FindActiveExplorerTabHwnd(explorerHwnd);
            int count = shellWindows.Count;

            for (int i = 0; i < count; i++)
            {
                object? item = null;
                try
                {
                    item = shellWindows.Item(i);
                    if (item is null || TryGetWebBrowserHwnd(item) != explorerHwnd) continue;

                    var browser = TryGetShellBrowser(item);
                    if (browser is null) continue;

                    if (activeTabHwnd != IntPtr.Zero && browser.GetWindow(out IntPtr tabHwnd) == 0 && tabHwnd != activeTabHwnd)
                        continue;

                    var selected = ExtractSelectedPathsFromBrowser(browser);
                    if (selected.Count > 0) return selected;
                }
                catch { }
                finally
                {
                    if (item is not null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
                }
            }
        }
        catch { }
        finally
        {
            if (shellWindowsObj is not null && Marshal.IsComObject(shellWindowsObj)) Marshal.ReleaseComObject(shellWindowsObj);
        }

        return Array.Empty<string>();
    }

    private IReadOnlyList<string> GetSelectedPathsFromDesktop()
    {
        object? shellWindowsObj = null;
        object? desktopDispatch = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ShellComGuids.CLSID_ShellWindows);
            if (type is null) return Array.Empty<string>();
            shellWindowsObj = Activator.CreateInstance(type);
            if (shellWindowsObj is not IShellWindows shellWindows) return Array.Empty<string>();

            object loc = CSIDL_DESKTOP;
            object empty = Type.Missing;
            desktopDispatch = shellWindows.FindWindowSW(ref loc, ref empty, SWC_DESKTOP, out _, SWFO_NEEDDISPATCH);
            if (desktopDispatch is null) return Array.Empty<string>();

            var browser = TryGetShellBrowser(desktopDispatch);
            return browser is null ? Array.Empty<string>() : ExtractSelectedPathsFromBrowser(browser);
        }
        catch { return Array.Empty<string>(); }
        finally
        {
            if (desktopDispatch is not null && Marshal.IsComObject(desktopDispatch)) Marshal.ReleaseComObject(desktopDispatch);
            if (shellWindowsObj is not null && Marshal.IsComObject(shellWindowsObj)) Marshal.ReleaseComObject(shellWindowsObj);
        }
    }

    private static string? GetSelectedPathFromFileDialog()
    {
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused is not null &&
                focused.TryGetCurrentPattern(ValuePattern.Pattern, out object? valObj) &&
                valObj is ValuePattern vp)
            {
                var candidate = vp.Current.Value;
                if (!string.IsNullOrWhiteSpace(candidate) && (File.Exists(candidate) || Directory.Exists(candidate)))
                    return candidate;
            }
        }
        catch { }

        return null;
    }

    private static IntPtr TryGetWebBrowserHwnd(object comWindow)
    {
        try
        {
            dynamic dyn = comWindow;
            return new IntPtr((long)dyn.HWND);
        }
        catch { return IntPtr.Zero; }
    }

    private static IShellBrowser? TryGetShellBrowser(object comWindow)
    {
        if (comWindow is not IServiceProviderCom sp) return null;
        Guid sid = ShellComGuids.SID_STopLevelBrowser;
        Guid iid = ShellComGuids.IID_IShellBrowser;
        if (sp.QueryService(ref sid, ref iid, out IntPtr ptr) != 0 || ptr == IntPtr.Zero) return null;
        try { return (IShellBrowser)Marshal.GetObjectForIUnknown(ptr); }
        finally { Marshal.Release(ptr); }
    }

    private static IReadOnlyList<string> ExtractSelectedPathsFromBrowser(IShellBrowser browser)
    {
        IShellView? shellView = null;
        IShellItemArray? itemArray = null;
        try
        {
            if (browser.QueryActiveShellView(out shellView) != 0 || shellView is null) return Array.Empty<string>();
            if (shellView is not IFolderView folderView) return Array.Empty<string>();

            Guid iidArray = ShellComGuids.IID_IShellItemArray;
            if (folderView.Items(SVGIO_SELECTION, ref iidArray, out IntPtr arrayPtr) != 0 || arrayPtr == IntPtr.Zero)
                return Array.Empty<string>();

            itemArray = (IShellItemArray)Marshal.GetObjectForIUnknown(arrayPtr);
            Marshal.Release(arrayPtr);

            if (itemArray.GetCount(out uint count) != 0 || count == 0) return Array.Empty<string>();

            var paths = new List<string>((int)Math.Min(count, 2048));
            for (uint i = 0; i < count; i++)
            {
                IShellItem? shellItem = null;
                try
                {
                    if (itemArray.GetItemAt(i, out shellItem) == 0 && shellItem is not null &&
                        shellItem.GetDisplayName(SIGDN_FILESYSPATH, out string path) == 0 &&
                        !string.IsNullOrWhiteSpace(path))
                    {
                        paths.Add(path);
                    }
                }
                catch { }
                finally
                {
                    if (shellItem is not null && Marshal.IsComObject(shellItem)) Marshal.ReleaseComObject(shellItem);
                }
            }

            return paths;
        }
        catch { return Array.Empty<string>(); }
        finally
        {
            if (itemArray is not null && Marshal.IsComObject(itemArray)) Marshal.ReleaseComObject(itemArray);
            if (shellView is not null && Marshal.IsComObject(shellView)) Marshal.ReleaseComObject(shellView);
        }
    }
}
