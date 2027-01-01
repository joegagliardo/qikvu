using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using QikVu.App.Native;
using QikVu.App.Services;
using QikVu.App.Windows;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "Global\\QikVu_SingleInstance_Mutex_v1";

    private Mutex? _instanceMutex;
    private SettingsService? _settingsService;
    private FileTypeRegistry? _fileTypeRegistry;
    private FolderNavigationService? _folderNav;
    private ExplorerBridge? _explorerBridge;
    private KeyboardHookService? _keyboardHook;
    private SelectionWatcher? _selectionWatcher;
    private TrayIconService? _trayIcon;
    private QuickLookWindow? _quickLookWindow;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _settingsService = new SettingsService();
        ThemeManager.ApplyTheme(_settingsService.Current.Theme);

        // Standalone Image Viewer mode: QikVu.exe --viewer "C:\path\to\image.png"
        if (e.Args.Length >= 2 && e.Args[0].Equals("--viewer", StringComparison.OrdinalIgnoreCase) && File.Exists(e.Args[1]))
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose;
            new ImageViewerWindow(e.Args[1], _settingsService.Current.ImageStartupMode).Show();
            return;
        }

        _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("QikVu is already running in your system tray.", "QikVu", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _fileTypeRegistry = new FileTypeRegistry();
        _folderNav = new FolderNavigationService(_fileTypeRegistry);
        _explorerBridge = new ExplorerBridge();
        _selectionWatcher = new SelectionWatcher(_explorerBridge);
        _selectionWatcher.SelectionChanged += OnExplorerSelectionChanged;

        _quickLookWindow = new QuickLookWindow(_settingsService, _fileTypeRegistry, _folderNav);
        _quickLookWindow.OpenInImageViewerRequested += OpenImageViewer;
        _quickLookWindow.OpenSettingsRequested += ShowSettingsWindow;
        _quickLookWindow.Dismissed += () => _selectionWatcher.StopTracking();

        _keyboardHook = new KeyboardHookService
        {
            ShouldInterceptTriggerKey = EvaluateShouldInterceptTrigger,
            ShouldInterceptEscape = () => _quickLookWindow.IsVisible && _settingsService.Current.CloseOnEscape
        };
        _keyboardHook.UpdateBinding(_settingsService.Current.TriggerKey);
        _keyboardHook.TriggerKeyPressed += () => Dispatcher.BeginInvoke(HandleTriggerKeyPressed);
        _keyboardHook.EscapeKeyPressed += () => Dispatcher.BeginInvoke(() => _quickLookWindow.Dismiss());
        _keyboardHook.Start();

        _trayIcon = new TrayIconService();
        _trayIcon.UpdateTriggerKeyLabel(_settingsService.Current.TriggerKey.DisplayText);
        _trayIcon.OpenSettingsRequested += () => Dispatcher.BeginInvoke(ShowSettingsWindow);
        _trayIcon.OpenImageFileRequested += () => Dispatcher.BeginInvoke(PromptOpenImageViewer);
        _trayIcon.QuitRequested += () => Dispatcher.BeginInvoke(ShutdownApp);
        _trayIcon.ShowStartupBalloon(_settingsService.Current.TriggerKey.DisplayText);

        _settingsService.SettingsChanged += (_, updated) =>
        {
            ThemeManager.ApplyTheme(updated.Theme);
            _keyboardHook.UpdateBinding(updated.TriggerKey);
            _trayIcon.UpdateTriggerKeyLabel(updated.TriggerKey.DisplayText);
        };
    }

    private bool EvaluateShouldInterceptTrigger()
    {
        if (_quickLookWindow is null || _explorerBridge is null || _settingsService is null) return false;

        IntPtr fg = Win32Interop.GetForegroundWindow();
        if (_quickLookWindow.IsVisible && fg == _quickLookWindow.WindowHandle)
            return _settingsService.Current.CloseOnTriggerKeyAgain;

        if (_explorerBridge.ClassifyWindow(fg) == ExplorerWindowKind.None) return false;
        return !_explorerBridge.IsUserTypingInWindow(fg);
    }

    private void HandleTriggerKeyPressed()
    {
        if (_quickLookWindow is null || _explorerBridge is null || _fileTypeRegistry is null || _settingsService is null || _selectionWatcher is null)
            return;

        IntPtr fg = Win32Interop.GetForegroundWindow();

        if (_quickLookWindow.IsVisible && _settingsService.Current.CloseOnTriggerKeyAgain)
        {
            string? selectedNow = _explorerBridge.ClassifyWindow(fg) != ExplorerWindowKind.None
                ? _explorerBridge.GetSelectedFilePath(fg)
                : _quickLookWindow.CurrentFilePath;

            if (string.IsNullOrEmpty(selectedNow) ||
                string.Equals(selectedNow, _quickLookWindow.CurrentFilePath, StringComparison.OrdinalIgnoreCase))
            {
                _quickLookWindow.Dismiss();
                return;
            }
        }

        string? selectedPath = _explorerBridge.GetSelectedFilePath(fg);
        if (string.IsNullOrWhiteSpace(selectedPath)) return;

        var info = _fileTypeRegistry.Inspect(selectedPath, _settingsService.Current);
        if (info.Kind == PreviewKind.Unsupported) return;

        _quickLookWindow.ShowPreview(info, fg);
        if (_settingsService.Current.FollowExplorerSelection)
            _selectionWatcher.StartTracking(fg, selectedPath);
    }

    private void OnExplorerSelectionChanged(string newPath)
    {
        if (_quickLookWindow is null || !_quickLookWindow.IsVisible || _fileTypeRegistry is null || _settingsService is null)
            return;

        var info = _fileTypeRegistry.Inspect(newPath, _settingsService.Current);
        if (info.Kind != PreviewKind.Unsupported) _quickLookWindow.SwitchPreview(info);
    }

    private void OpenImageViewer(string imagePath)
    {
        var mode = _settingsService?.Current.ImageStartupMode ?? ImageStartupDisplayMode.FitToWindow;
        var viewer = new ImageViewerWindow(imagePath, mode);
        viewer.Show();
        viewer.Activate();
    }

    private void PromptOpenImageViewer()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open Image in QikVu Image Viewer",
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.tif;*.tiff;*.ico;*.tga;*.qoi|All Files|*.*"
        };
        if (dlg.ShowDialog() == true) OpenImageViewer(dlg.FileName);
    }

    private void ShowSettingsWindow()
    {
        if (_settingsService is null || _keyboardHook is null) return;
        if (_settingsWindow is not null && _settingsWindow.IsVisible) { _settingsWindow.Activate(); return; }
        _settingsWindow = new SettingsWindow(_settingsService, _keyboardHook);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ShutdownApp()
    {
        _selectionWatcher?.Dispose();
        _keyboardHook?.Dispose();
        _trayIcon?.Dispose();
        _quickLookWindow?.ForceClose();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        Shutdown();
    }
}
