using System.Windows.Threading;
using QikVu.App.Native;

namespace QikVu.App.Services;

/// <summary>
/// Watches the active Windows Explorer window while Quick Look is open so that
/// pressing Up/Down/Left/Right or clicking another file updates the preview live (macOS Quick Look behavior).
/// </summary>
public sealed class SelectionWatcher : IDisposable
{
    private readonly ExplorerBridge _explorerBridge;
    private readonly DispatcherTimer _timer;
    private string? _lastPath;
    private IntPtr _trackedExplorerHwnd;

    public event Action<string>? SelectionChanged;

    public SelectionWatcher(ExplorerBridge explorerBridge)
    {
        _explorerBridge = explorerBridge;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(160)
        };
        _timer.Tick += OnTick;
    }

    public void StartTracking(IntPtr explorerHwnd, string? initialPath)
    {
        _trackedExplorerHwnd = explorerHwnd;
        _lastPath = initialPath;
        _timer.Start();
    }

    public void UpdateCurrentPath(string? path) => _lastPath = path;

    public void StopTracking()
    {
        _timer.Stop();
        _trackedExplorerHwnd = IntPtr.Zero;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        IntPtr fg = Win32Interop.GetForegroundWindow();
        var kind = _explorerBridge.ClassifyWindow(fg);

        IntPtr targetHwnd = kind != ExplorerWindowKind.None ? fg : _trackedExplorerHwnd;
        if (targetHwnd == IntPtr.Zero) return;

        if (kind != ExplorerWindowKind.None)
            _trackedExplorerHwnd = fg;

        string? selected = _explorerBridge.GetSelectedFilePath(targetHwnd);
        if (!string.IsNullOrWhiteSpace(selected) &&
            !string.Equals(selected, _lastPath, StringComparison.OrdinalIgnoreCase))
        {
            _lastPath = selected;
            SelectionChanged?.Invoke(selected);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
