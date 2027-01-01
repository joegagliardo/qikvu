using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using QikVu.App.Controls;
using QikVu.App.Native;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Windows;

public partial class QuickLookWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly FileTypeRegistry _fileTypeRegistry;
    private readonly FolderNavigationService _folderNav;

    private IPreviewControl? _activeControl;
    private CancellationTokenSource? _loadCts;
    private FilePreviewInfo? _currentFile;
    private FilePreviewInfo? _activeGalleryContext;
    private IReadOnlyList<string>? _activeGalleryPaths;
    private string? _currentSelectionKey;
    private IntPtr _sourceExplorerHwnd;
    private bool _isFullscreen;
    private Rect _restoreBounds;
    private bool _isExplicitlyClosing;

    public event Action<string>? OpenInImageViewerRequested;
    public event Action? OpenSettingsRequested;
    public event Action? Dismissed;

    public string? CurrentFilePath => _currentFile?.FullPath;
    public string? CurrentSelectionKey => _currentSelectionKey;
    public IntPtr WindowHandle => new WindowInteropHelper(this).Handle;

    public QuickLookWindow(
        SettingsService settingsService,
        FileTypeRegistry fileTypeRegistry,
        FolderNavigationService folderNav)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _fileTypeRegistry = fileTypeRegistry;
        _folderNav = folderNav;
        Topmost = true;

        _settingsService.SettingsChanged += (_, updated) => Dispatcher.BeginInvoke(() =>
        {
            if (_activeControl is ImagePreviewControl imgCtrl)
                imgCtrl.SetDisplayMode(updated.ImageStartupMode);
        });
    }

    public async void ShowPreview(FilePreviewInfo fileInfo, IntPtr sourceExplorerHwnd, string? selectionKey = null)
    {
        _sourceExplorerHwnd = sourceExplorerHwnd;
        _currentSelectionKey = selectionKey ?? fileInfo.FullPath;
        bool wasVisible = IsVisible;

        if (!wasVisible)
        {
            Opacity = 0;
            Show();
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
        }

        await LoadFileIntoViewAsync(fileInfo, resizeWindow: !wasVisible || !_isFullscreen, preserveGalleryContext: false);
    }

    public async void SwitchPreview(FilePreviewInfo fileInfo, string? selectionKey = null)
    {
        if (!IsVisible) return;
        _currentSelectionKey = selectionKey ?? fileInfo.FullPath;
        await LoadFileIntoViewAsync(fileInfo, resizeWindow: false, preserveGalleryContext: false);
    }

    public void Dismiss()
    {
        if (!IsVisible) return;
        SavePositionIfNeeded();
        CleanupActivePreview();
        _activeGalleryContext = null;
        _activeGalleryPaths = null;
        _currentSelectionKey = null;
        ExitFullscreen(restoreBounds: false);
        _isExplicitlyClosing = true;
        Hide();
        _isExplicitlyClosing = false;
        Dismissed?.Invoke();
    }

    private async Task LoadFileIntoViewAsync(FilePreviewInfo fileInfo, bool resizeWindow, bool preserveGalleryContext = false)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        if (!preserveGalleryContext)
        {
            _activeGalleryContext = null;
            _activeGalleryPaths = null;
        }

        _currentFile = fileInfo;
        FileNameText.Text = fileInfo.FileName;
        MetaText.Text = fileInfo.Kind == PreviewKind.ImageGallery
            ? fileInfo.ContentTypeLabel
            : $"{fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}";
        OpenInImageViewerButton.Visibility = fileInfo.Kind == PreviewKind.Image
            ? Visibility.Visible
            : Visibility.Collapsed;
        BackToTilesButton.Visibility = _activeGalleryContext is not null && fileInfo.Kind != PreviewKind.ImageGallery
            ? Visibility.Visible
            : Visibility.Collapsed;

        CleanupActivePreview();

        IPreviewControl control = CreateControlForKind(fileInfo.Kind);
        _activeControl = control;
        control.MetadataUpdated += meta => Dispatcher.Invoke(() => MetaText.Text = meta);
        control.PreferredSizeAvailable += prefSize => Dispatcher.Invoke(() =>
        {
            if (!_isFullscreen && resizeWindow)
                ApplyPreferredSizeAndPosition(prefSize);
        });

        PreviewHost.Content = control;
        bool startFullScreenImage = fileInfo.Kind is PreviewKind.Image or PreviewKind.SvgImage
            && _settingsService.Current.ImageStartupMode == ImageStartupDisplayMode.FitToScreen;

        if (resizeWindow)
        {
            if (startFullScreenImage)
            {
                if (!_isFullscreen)
                {
                    ApplyPreferredSizeAndPosition(new Size(840, 600));
                    EnterFullscreen();
                }
            }
            else if (!_isFullscreen)
            {
                ApplyPreferredSizeAndPosition(new Size(840, 600));
            }
        }

        await control.LoadAsync(fileInfo, ct);
    }

    private IPreviewControl CreateControlForKind(PreviewKind kind)
    {
        if (kind == PreviewKind.ImageGallery)
        {
            var gallery = new ImageGalleryPreviewControl(_folderNav);
            gallery.TileSelected += OnGalleryTileSelected;
            return gallery;
        }

        return kind switch
        {
            PreviewKind.Image => new ImagePreviewControl(_settingsService.Current.ImageStartupMode),
            PreviewKind.SvgImage or PreviewKind.Markdown or PreviewKind.Html or PreviewKind.Pdf => new WebPreviewControl(),
            PreviewKind.Text or PreviewKind.Code => new TextPreviewControl(),
            PreviewKind.Csv => new CsvPreviewControl(),
            PreviewKind.Video or PreviewKind.Audio => new MediaPreviewControl(),
            PreviewKind.Archive => new ArchivePreviewControl(),
            PreviewKind.Font => new FontPreviewControl(),
            _ => new FileInfoPreviewControl()
        };
    }

    private void OnGalleryTileSelected(string imagePath, IReadOnlyList<string> galleryPaths)
    {
        if (_currentFile is not null && _currentFile.Kind == PreviewKind.ImageGallery)
        {
            _activeGalleryContext = _currentFile;
            _activeGalleryPaths = galleryPaths;
        }

        var imgInfo = _fileTypeRegistry.Inspect(imagePath, _settingsService.Current);
        if (imgInfo.Kind != PreviewKind.Unsupported)
            _ = LoadFileIntoViewAsync(imgInfo, resizeWindow: true, preserveGalleryContext: true);
    }

    private void ReturnToGallery()
    {
        if (_activeGalleryContext is null) return;
        var galleryInfo = _activeGalleryContext;
        bool wasFullscreen = _isFullscreen;
        if (wasFullscreen && _settingsService.Current.ImageStartupMode == ImageStartupDisplayMode.FitToScreen)
            ExitFullscreen(restoreBounds: true);
        _ = LoadFileIntoViewAsync(galleryInfo, resizeWindow: !_isFullscreen, preserveGalleryContext: false);
    }

    private void ApplyPreferredSizeAndPosition(Size preferred)
    {
        Rect workArea = GetTargetMonitorWorkArea();
        double maxFrac = Math.Clamp(_settingsService.Current.MaxPreviewScreenFraction, 0.45, 0.96);
        double maxW = workArea.Width * maxFrac;
        double maxH = workArea.Height * maxFrac;

        double w = preferred.Width, h = preferred.Height;
        if (w > maxW || h > maxH)
        {
            double scale = Math.Min(maxW / Math.Max(1, w), maxH / Math.Max(1, h));
            w *= scale;
            h *= scale;
        }

        Width = Math.Clamp(w, MinWidth, maxW);
        Height = Math.Clamp(h, MinHeight, maxH);

        var settings = _settingsService.Current;
        if (settings.RememberWindowPosition && settings.LastWindowLeft.HasValue && settings.LastWindowTop.HasValue)
        {
            Left = Math.Clamp(settings.LastWindowLeft.Value, workArea.Left, workArea.Right - Width);
            Top = Math.Clamp(settings.LastWindowTop.Value, workArea.Top, workArea.Bottom - Height);
        }
        else
        {
            Left = workArea.Left + (workArea.Width - Width) / 2.0;
            Top = workArea.Top + (workArea.Height - Height) / 2.0;
        }
    }

    private Rect GetTargetMonitorWorkArea()
    {
        IntPtr refHwnd = _sourceExplorerHwnd != IntPtr.Zero ? _sourceExplorerHwnd : WindowHandle;
        IntPtr monitor = Win32Interop.MonitorFromWindow(refHwnd, Win32Interop.MONITOR_DEFAULTTONEAREST);
        var mi = new Win32Interop.MONITORINFO { cbSize = Marshal.SizeOf<Win32Interop.MONITORINFO>() };
        if (monitor != IntPtr.Zero && Win32Interop.GetMonitorInfo(monitor, ref mi))
        {
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            return new Rect(
                mi.rcWork.Left / dpiX, mi.rcWork.Top / dpiY,
                (mi.rcWork.Right - mi.rcWork.Left) / dpiX,
                (mi.rcWork.Bottom - mi.rcWork.Top) / dpiY);
        }

        return SystemParameters.WorkArea;
    }

    private void NavigateSibling(int delta)
    {
        if (_currentFile is null) return;

        if (_activeGalleryPaths is { Count: > 1 } && _currentFile.Kind != PreviewKind.ImageGallery)
        {
            string normalized = System.IO.Path.GetFullPath(_currentFile.FullPath);
            int idx = -1;
            for (int i = 0; i < _activeGalleryPaths.Count; i++)
            {
                if (string.Equals(System.IO.Path.GetFullPath(_activeGalleryPaths[i]), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }

            if (idx >= 0)
            {
                int nextIdx = (idx + delta) % _activeGalleryPaths.Count;
                if (nextIdx < 0) nextIdx += _activeGalleryPaths.Count;
                var nextGalleryImg = _fileTypeRegistry.Inspect(_activeGalleryPaths[nextIdx], _settingsService.Current);
                if (nextGalleryImg.Kind != PreviewKind.Unsupported)
                    _ = LoadFileIntoViewAsync(nextGalleryImg, resizeWindow: false, preserveGalleryContext: true);
                return;
            }
        }

        string? next = _folderNav.GetAdjacentFile(_currentFile.FullPath, delta, _settingsService.Current);
        if (next is null) return;
        var nextInfo = _fileTypeRegistry.Inspect(next, _settingsService.Current);
        if (nextInfo.Kind != PreviewKind.Unsupported)
            _ = LoadFileIntoViewAsync(nextInfo, resizeWindow: false, preserveGalleryContext: false);
    }

    private void ToggleFullscreen()
    {
        if (!_isFullscreen) EnterFullscreen();
        else ExitFullscreen(restoreBounds: true);
    }

    private void EnterFullscreen()
    {
        if (!_isFullscreen)
            _restoreBounds = new Rect(Left, Top, Width, Height);

        Rect work = GetTargetMonitorWorkArea();
        OuterBorder.Margin = new Thickness(0);
        OuterBorder.CornerRadius = new CornerRadius(0);
        Left = work.Left; Top = work.Top; Width = work.Width; Height = work.Height;
        _isFullscreen = true;
    }

    private void ExitFullscreen(bool restoreBounds)
    {
        if (!_isFullscreen) return;
        OuterBorder.Margin = new Thickness(10);
        OuterBorder.CornerRadius = new CornerRadius(12);
        _isFullscreen = false;

        if (restoreBounds && _restoreBounds.Width >= MinWidth && _restoreBounds.Height >= MinHeight)
        {
            Left = _restoreBounds.Left; Top = _restoreBounds.Top;
            Width = _restoreBounds.Width; Height = _restoreBounds.Height;
        }
    }

    private void OpenWithDefaultApp()
    {
        if (_currentFile is null) return;
        try
        {
            Process.Start(new ProcessStartInfo(_currentFile.FullPath) { UseShellExecute = true });
            Dismiss();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open file: {ex.Message}", "QikVu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SavePositionIfNeeded()
    {
        if (!_settingsService.Current.RememberWindowPosition || _isFullscreen) return;
        var copy = _settingsService.Current.Clone();
        copy.LastWindowLeft = Left;
        copy.LastWindowTop = Top;
        _settingsService.Save(copy);
    }

    private void CleanupActivePreview()
    {
        if (_activeControl is not null) { _activeControl.Dispose(); _activeControl = null; }
        PreviewHost.Content = null;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) ToggleFullscreen();
        else if (e.ButtonState == MouseButtonState.Pressed && !_isFullscreen) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _settingsService.Current.CloseOnEscape) { Dismiss(); e.Handled = true; }
        else if (e.Key == Key.Back && Keyboard.Modifiers == ModifierKeys.None && _activeGalleryContext is not null && _currentFile?.Kind != PreviewKind.ImageGallery) { ReturnToGallery(); e.Handled = true; }
        else if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.None) { NavigateSibling(-1); e.Handled = true; }
        else if (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.None) { NavigateSibling(1); e.Handled = true; }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.None) { ToggleFullscreen(); e.Handled = true; }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { OpenWithDefaultApp(); e.Handled = true; }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (!_isExplicitlyClosing && _settingsService.Current.CloseOnLostFocus) Dismiss();
    }

    private void BackToTilesButton_Click(object sender, RoutedEventArgs e) => ReturnToGallery();
    private void PrevFileButton_Click(object sender, RoutedEventArgs e) => NavigateSibling(-1);
    private void NextFileButton_Click(object sender, RoutedEventArgs e) => NavigateSibling(1);
    private void OpenDefaultButton_Click(object sender, RoutedEventArgs e) => OpenWithDefaultApp();
    private void FullscreenButton_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettingsRequested?.Invoke();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Dismiss();

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        PinButton.Opacity = Topmost ? 1.0 : 0.45;
    }

    private void OpenInImageViewerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentFile is null) return;
        string path = _currentFile.FullPath;
        Dismiss();
        OpenInImageViewerRequested?.Invoke(path);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExplicitlyClosing) { e.Cancel = true; Dismiss(); return; }
        CleanupActivePreview();
        base.OnClosing(e);
    }

    public void ForceClose() { _isExplicitlyClosing = true; CleanupActivePreview(); Close(); }
}
