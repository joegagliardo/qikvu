using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QikVu.App.Native;
using QikVu.App.Services;
using QikVu.Core.Models;
using QikVu.Core.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace QikVu.App.Windows;

public partial class ImageViewerWindow : Window
{
    private readonly ImageProcessingService _imageService = new();
    private readonly FolderNavigationService _folderNav = new();
    private readonly ImageStartupDisplayMode _startupMode;

    private string _currentFilePath = string.Empty;
    private Image<Rgba32>? _originalImage;
    private Image<Rgba32>? _workingImage;
    private ImageMetadataInfo? _originalMeta;
    private BitmapSource? _currentBitmap;

    private bool _fitToWindow = true;
    private double _zoom = 1.0;
    private bool _showCheckerboard;
    private bool _isModified;

    private System.Windows.Point? _dragStart;
    private double _dragHOffset;
    private double _dragVOffset;

    public ImageViewerWindow(string initialImagePath, ImageStartupDisplayMode startupMode = ImageStartupDisplayMode.FitToWindow)
    {
        InitializeComponent();
        _startupMode = startupMode;
        _fitToWindow = startupMode != ImageStartupDisplayMode.ActualResolution;
        if (startupMode == ImageStartupDisplayMode.FitToScreen)
            WindowState = WindowState.Maximized;

        SourceInitialized += (_, _) =>
            Win32Interop.ApplyModernWindowChrome(new WindowInteropHelper(this).Handle, ThemeManager.IsDarkThemeActive);
        Loaded += (_, _) => LoadImageFromFile(initialImagePath);
    }

    public void LoadImageFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;

        try
        {
            var meta = _imageService.ReadMetadata(filePath);
            var loaded = _imageService.LoadImage(filePath);

            _originalImage?.Dispose();
            _workingImage?.Dispose();

            _currentFilePath = filePath;
            _originalMeta = meta;
            _originalImage = loaded;
            _workingImage = loaded.Clone();
            _isModified = false;
            _fitToWindow = _startupMode != ImageStartupDisplayMode.ActualResolution;
            if (!_fitToWindow) _zoom = 1.0;

            _showCheckerboard = Path.GetExtension(filePath).ToLowerInvariant() is ".png" or ".webp" or ".gif" or ".ico";
            RefreshRenderedImage();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open image:\n{ex.Message}", "QikVu Image Viewer", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RefreshRenderedImage()
    {
        if (_workingImage is null) return;

        _currentBitmap = WpfBitmapHelper.ToBitmapSource(_workingImage);
        MainImage.Source = _currentBitmap;
        CanvasFrame.Background = _showCheckerboard
            ? WpfBitmapHelper.CreateCheckerboardBrush(ThemeManager.IsDarkThemeActive)
            : Brushes.Transparent;

        ApplyZoomLayout();
        UpdateChromeAndInspector();
    }

    private void ApplyZoomLayout()
    {
        if (_workingImage is null) return;

        if (_fitToWindow)
        {
            double availW = Math.Max(100, ImageScrollViewer.ViewportWidth - 44);
            double availH = Math.Max(100, ImageScrollViewer.ViewportHeight - 44);
            double scale = Math.Min(1.0, Math.Min(availW / _workingImage.Width, availH / _workingImage.Height));
            _zoom = Math.Max(0.05, scale);
            ZoomPercentText.Text = $"Fit ({Math.Round(_zoom * 100)}%)";
        }
        else
        {
            ZoomPercentText.Text = $"{Math.Round(_zoom * 100)}%";
        }

        MainImage.Width = Math.Max(1, _workingImage.Width * _zoom);
        MainImage.Height = Math.Max(1, _workingImage.Height * _zoom);
    }

    private void UpdateChromeAndInspector()
    {
        if (_workingImage is null || _originalMeta is null) return;

        string name = Path.GetFileName(_currentFilePath);
        Title = _isModified ? $"{name} (Modified) — QikVu Image Viewer" : $"{name} — QikVu Image Viewer";
        RevertButton.Visibility = _isModified ? Visibility.Visible : Visibility.Collapsed;
        StatusModifiedText.Visibility = _isModified ? Visibility.Visible : Visibility.Collapsed;

        StatusLeftText.Text = $"{name}   •   {_workingImage.Width} × {_workingImage.Height} px   •   {_originalMeta.FormatName}   •   {FilePreviewInfo.FormatBytes(_originalMeta.FileSizeBytes)}";

        InspectorStack.Children.Clear();
        AddInspectorHeading("Image Info");
        AddInspectorRow("File Name", name);
        AddInspectorRow("Format", _originalMeta.FormatName);
        AddInspectorRow("Current Size", $"{_workingImage.Width} × {_workingImage.Height} px");
        if (_workingImage.Width != _originalMeta.Width || _workingImage.Height != _originalMeta.Height)
            AddInspectorRow("Original Size", _originalMeta.DimensionsText);
        AddInspectorRow("Megapixels", $"{Math.Round(_workingImage.Width * (double)_workingImage.Height / 1_000_000.0, 2)} MP");
        AddInspectorRow("Aspect Ratio", _originalMeta.AspectRatioText);
        AddInspectorRow("Resolution", $"{_originalMeta.HorizontalDpi} × {_originalMeta.VerticalDpi} DPI");
        AddInspectorRow("Bit Depth", $"{_originalMeta.BitsPerPixel}-bit");
        AddInspectorRow("File Size", FilePreviewInfo.FormatBytes(_originalMeta.FileSizeBytes));
        AddInspectorRow("Location", Path.GetDirectoryName(_currentFilePath) ?? "");
    }

    private void AddInspectorHeading(string text)
    {
        var tb = new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");
        InspectorStack.Children.Add(tb);
    }

    private void AddInspectorRow(string label, string value)
    {
        var l = new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 6, 0, 1) };
        l.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
        var v = new TextBlock { Text = value, FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
        v.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");
        InspectorStack.Children.Add(l);
        InspectorStack.Children.Add(v);
    }

    private void SetZoom(double newZoom)
    {
        _fitToWindow = false;
        _zoom = Math.Clamp(newZoom, 0.05, 16.0);
        ApplyZoomLayout();
    }

    private void NavigateImage(int delta)
    {
        if (string.IsNullOrEmpty(_currentFilePath)) return;
        string? next = _folderNav.GetAdjacentFile(_currentFilePath, delta, imagesOnly: true);
        if (next is not null) LoadImageFromFile(next);
    }

    private void OpenImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open Image",
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.tif;*.tiff;*.ico;*.tga;*.qoi|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true) LoadImageFromFile(dlg.FileName);
    }

    private void RevealInExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (File.Exists(_currentFilePath))
            Process.Start("explorer.exe", $"/select,\"{_currentFilePath}\"");
    }

    private void CopyImage_Click(object sender, RoutedEventArgs e)
    {
        if (_currentBitmap is not null) Clipboard.SetImage(_currentBitmap);
    }

    private void ResizeImage_Click(object sender, RoutedEventArgs e)
    {
        if (_workingImage is null) return;
        var dlg = new ResizeImageDialog(_workingImage.Width, _workingImage.Height) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.ResultOptions is not null)
        {
            var resized = _imageService.Resize(_workingImage, dlg.ResultOptions);
            _workingImage.Dispose();
            _workingImage = resized;
            _isModified = true;
            RefreshRenderedImage();
        }
    }

    private void ExportImage_Click(object sender, RoutedEventArgs e)
    {
        if (_workingImage is null) return;
        var dlg = new ExportImageDialog(_workingImage, _currentFilePath) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.ExportedFilePath))
            StatusLeftText.Text = $"Exported successfully to {Path.GetFileName(dlg.ExportedFilePath)}";
    }

    private void RotateLeft_Click(object sender, RoutedEventArgs e) => ApplyTransform(img => _imageService.Rotate90(img, clockwise: false));
    private void RotateRight_Click(object sender, RoutedEventArgs e) => ApplyTransform(img => _imageService.Rotate90(img, clockwise: true));
    private void FlipHorizontal_Click(object sender, RoutedEventArgs e) => ApplyTransform(img => _imageService.Flip(img, horizontal: true));
    private void FlipVertical_Click(object sender, RoutedEventArgs e) => ApplyTransform(img => _imageService.Flip(img, horizontal: false));

    private void ApplyTransform(Func<Image<Rgba32>, Image<Rgba32>> op)
    {
        if (_workingImage is null) return;
        var next = op(_workingImage);
        _workingImage.Dispose();
        _workingImage = next;
        _isModified = true;
        RefreshRenderedImage();
    }

    private void RevertOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (_originalImage is null) return;
        _workingImage?.Dispose();
        _workingImage = _originalImage.Clone();
        _isModified = false;
        RefreshRenderedImage();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.25);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.25);
    private void ZoomActual_Click(object sender, RoutedEventArgs e) => SetZoom(1.0);
    private void ZoomFit_Click(object sender, RoutedEventArgs e) { _fitToWindow = true; ApplyZoomLayout(); }
    private void PrevImage_Click(object sender, RoutedEventArgs e) => NavigateImage(-1);
    private void NextImage_Click(object sender, RoutedEventArgs e) => NavigateImage(1);
    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleCheckerboard_Click(object sender, RoutedEventArgs e) { _showCheckerboard = !_showCheckerboard; RefreshRenderedImage(); }

    private void ToggleInspector_Click(object sender, RoutedEventArgs e)
    {
        InspectorPanel.Visibility = InspectorPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (_fitToWindow) ApplyZoomLayout();
    }

    private void ImageScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) { if (_fitToWindow) ApplyZoomLayout(); }

    private void ImageScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        SetZoom(_zoom * (e.Delta > 0 ? 1.15 : 1.0 / 1.15));
        e.Handled = true;
    }

    private void ImageScrollViewer_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(ImageScrollViewer);
        _dragHOffset = ImageScrollViewer.HorizontalOffset;
        _dragVOffset = ImageScrollViewer.VerticalOffset;
        ImageScrollViewer.CaptureMouse();
    }

    private void ImageScrollViewer_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null) return;
        var pos = e.GetPosition(ImageScrollViewer);
        ImageScrollViewer.ScrollToHorizontalOffset(_dragHOffset - (pos.X - _dragStart.Value.X));
        ImageScrollViewer.ScrollToVerticalOffset(_dragVOffset - (pos.Y - _dragStart.Value.Y));
    }

    private void ImageScrollViewer_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragStart is not null) { _dragStart = null; ImageScrollViewer.ReleaseMouseCapture(); }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.Control)
        {
            if (e.Key is Key.OemPlus or Key.Add) { ZoomIn_Click(sender, e); e.Handled = true; }
            else if (e.Key is Key.OemMinus or Key.Subtract) { ZoomOut_Click(sender, e); e.Handled = true; }
            else if (e.Key is Key.D0 or Key.NumPad0) { ZoomActual_Click(sender, e); e.Handled = true; }
            else if (e.Key is Key.D9 or Key.NumPad9) { ZoomFit_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.E) { ExportImage_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.O) { OpenImage_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.L) { RotateLeft_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.R) { RotateRight_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.I) { ToggleInspector_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.C) { CopyImage_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.W) { Close(); e.Handled = true; }
        }
        else if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.R)
        {
            ResizeImage_Click(sender, e);
            e.Handled = true;
        }
        else if (mods == ModifierKeys.None)
        {
            if (e.Key == Key.Left) { NavigateImage(-1); e.Handled = true; }
            else if (e.Key == Key.Right) { NavigateImage(1); e.Handled = true; }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _workingImage?.Dispose();
        _originalImage?.Dispose();
        base.OnClosed(e);
    }
}
