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
        _trayIcon.OpenImageFolderRequested += () => Dispatcher.BeginInvoke(PromptOpenImageFolder);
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
            IReadOnlyList<string> selectedNow = _explorerBridge.ClassifyWindow(fg) != ExplorerWindowKind.None
                ? _explorerBridge.GetSelectedFilePaths(fg)
                : Array.Empty<string>();

            string currentKey = selectedNow.Count > 0
                ? SelectionWatcher.BuildSelectionKey(selectedNow)
                : (_quickLookWindow.CurrentSelectionKey ?? string.Empty);

            if (string.IsNullOrEmpty(currentKey) ||
                string.Equals(currentKey, _quickLookWindow.CurrentSelectionKey, StringComparison.OrdinalIgnoreCase))
            {
                _quickLookWindow.Dismiss();
                return;
            }
        }

        var selectedPaths = _explorerBridge.GetSelectedFilePaths(fg);
        if (selectedPaths.Count == 0) return;

        var info = ResolvePreviewForSelection(selectedPaths);
        if (info is null || info.Kind == PreviewKind.Unsupported) return;

        string selectionKey = SelectionWatcher.BuildSelectionKey(selectedPaths);
        _quickLookWindow.ShowPreview(info, fg, selectionKey);
        if (_settingsService.Current.FollowExplorerSelection)
            _selectionWatcher.StartTracking(fg, selectedPaths);
    }

    private void OnExplorerSelectionChanged(IReadOnlyList<string> newPaths)
    {
        if (_quickLookWindow is null || !_quickLookWindow.IsVisible || _fileTypeRegistry is null || _settingsService is null)
            return;

        var info = ResolvePreviewForSelection(newPaths);
        if (info is not null && info.Kind != PreviewKind.Unsupported)
            _quickLookWindow.SwitchPreview(info, SelectionWatcher.BuildSelectionKey(newPaths));
    }

    private FilePreviewInfo? ResolvePreviewForSelection(IReadOnlyList<string> selectedPaths)
    {
        if (selectedPaths.Count == 0 || _fileTypeRegistry is null || _settingsService is null)
            return null;

        if (selectedPaths.Count == 1)
            return _fileTypeRegistry.Inspect(selectedPaths[0], _settingsService.Current);

        if (_settingsService.Current.EnabledCategories.Images)
        {
            var imagePaths = selectedPaths
                .Where(p => File.Exists(p) && FileTypeRegistry.IsRasterImageExtension(Path.GetExtension(p)))
                .OrderBy(p => p, NaturalFileNameComparer.Instance)
                .ToList();

            if (imagePaths.Count >= 2)
                return FileTypeRegistry.CreateImageGalleryInfo(imagePaths);

            if (imagePaths.Count == 1)
                return _fileTypeRegistry.Inspect(imagePaths[0], _settingsService.Current);
        }

        return _fileTypeRegistry.Inspect(selectedPaths[0], _settingsService.Current);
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

    private void PromptOpenImageFolder()
    {
        if (_quickLookWindow is null || _fileTypeRegistry is null || _settingsService is null) return;
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select a folder containing images to view as tiles",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath))
            return;

        var info = _fileTypeRegistry.Inspect(dlg.SelectedPath, _settingsService.Current);
        if (info.Kind == PreviewKind.ImageGallery)
        {
            _quickLookWindow.ShowPreview(info, IntPtr.Zero, dlg.SelectedPath);
        }
        else
        {
            MessageBox.Show("No supported images were found in the selected folder.", "QikVu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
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
