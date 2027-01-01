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
    private string? _lastSelectionKey;
    private IntPtr _trackedExplorerHwnd;

    public event Action<IReadOnlyList<string>>? SelectionChanged;

    public SelectionWatcher(ExplorerBridge explorerBridge)
    {
        _explorerBridge = explorerBridge;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(160)
        };
        _timer.Tick += OnTick;
    }

    public void StartTracking(IntPtr explorerHwnd, IReadOnlyList<string> initialPaths)
    {
        _trackedExplorerHwnd = explorerHwnd;
        _lastSelectionKey = BuildSelectionKey(initialPaths);
        _timer.Start();
    }

    public void UpdateCurrentPaths(IReadOnlyList<string> paths) => _lastSelectionKey = BuildSelectionKey(paths);

    public void StopTracking()
    {
        _timer.Stop();
        _trackedExplorerHwnd = IntPtr.Zero;
    }

    public static string BuildSelectionKey(IReadOnlyList<string> paths)
        => paths.Count == 0 ? string.Empty : string.Join("|", paths);

    private void OnTick(object? sender, EventArgs e)
    {
        IntPtr fg = Win32Interop.GetForegroundWindow();
        var kind = _explorerBridge.ClassifyWindow(fg);

        IntPtr targetHwnd = kind != ExplorerWindowKind.None ? fg : _trackedExplorerHwnd;
        if (targetHwnd == IntPtr.Zero) return;

        if (kind != ExplorerWindowKind.None)
            _trackedExplorerHwnd = fg;

        var selected = _explorerBridge.GetSelectedFilePaths(targetHwnd);
        if (selected.Count == 0) return;

        string key = BuildSelectionKey(selected);
        if (!string.Equals(key, _lastSelectionKey, StringComparison.OrdinalIgnoreCase))
        {
            _lastSelectionKey = key;
            SelectionChanged?.Invoke(selected);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
