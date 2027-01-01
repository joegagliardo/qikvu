using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QikVu.App.Native;
using QikVu.App.Services;
using QikVu.Core.Models;
using QikVu.Core.Services;
using SixLabors.ImageSharp;
using WpfImage = System.Windows.Controls.Image;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace QikVu.App.Controls;

public sealed class ImagePreviewControl : UserControl, IPreviewControl
{
    private readonly ImageProcessingService _imageService = new();
    private readonly WpfImage _imageElement;
    private readonly ScrollViewer _scrollViewer;
    private readonly Border _checkerBorder;
    private readonly TextBlock _statusOverlay;
    private readonly ScaleTransform _scaleTransform = new(1, 1);

    private readonly List<(BitmapSource frame, int delayMs)> _frames = new();
    private DispatcherTimer? _animTimer;
    private int _frameIndex;
    private double _zoom = 1.0;
    private WpfPoint? _dragOrigin;
    private double _dragHOffset;
    private double _dragVOffset;

    public event Action<string>? MetadataUpdated;
    public event Action<WpfSize>? PreferredSizeAvailable;

    public ImagePreviewControl()
    {
        var root = new Grid();
        _imageElement = new WpfImage
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            LayoutTransform = _scaleTransform
        };
        RenderOptions.SetBitmapScalingMode(_imageElement, BitmapScalingMode.HighQuality);

        _checkerBorder = new Border
        {
            Background = Brushes.Transparent,
            Child = _imageElement,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        _scrollViewer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _checkerBorder,
            Background = Brushes.Transparent,
            Padding = new Thickness(12)
        };
        _scrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;
        _scrollViewer.PreviewMouseLeftButtonDown += OnMouseDown;
        _scrollViewer.PreviewMouseMove += OnMouseMove;
        _scrollViewer.PreviewMouseLeftButtonUp += OnMouseUp;
        _scrollViewer.MouseDoubleClick += (_, _) => ResetZoom();

        _statusOverlay = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 13,
            Opacity = 0.75,
            Text = "Loading image..."
        };
        _statusOverlay.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        root.Children.Add(_scrollViewer);
        root.Children.Add(_statusOverlay);
        Content = root;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        StopAnimation();
        _frames.Clear();
        ResetZoom();
        _statusOverlay.Text = "Loading image...";
        _statusOverlay.Visibility = Visibility.Visible;

        try
        {
            var result = await Task.Run(() =>
            {
                var meta = _imageService.ReadMetadata(fileInfo.FullPath);
                ct.ThrowIfCancellationRequested();

                using var img = _imageService.LoadImage(fileInfo.FullPath);
                var frames = new List<(BitmapSource frame, int delayMs)>();
                int count = Math.Min(img.Frames.Count, 240);
                for (int i = 0; i < count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var f = img.Frames[i];
                    int delayMs = 80;
                    var gifMeta = f.Metadata.GetGifMetadata();
                    if (gifMeta.FrameDelay > 0) delayMs = Math.Max(20, gifMeta.FrameDelay * 10);
                    else if (f.Metadata.GetWebpMetadata().FrameDelay > 0)
                        delayMs = Math.Max(20, (int)f.Metadata.GetWebpMetadata().FrameDelay);
                    frames.Add((WpfBitmapHelper.FrameToBitmapSource(f), delayMs));
                }

                bool hasAlpha = Path.GetExtension(fileInfo.FullPath).ToLowerInvariant() is ".png" or ".webp" or ".gif" or ".ico";
                return (meta, frames, hasAlpha);
            }, ct);

            if (ct.IsCancellationRequested) return;

            _frames.AddRange(result.frames);
            _imageElement.Source = _frames[0].frame;
            _statusOverlay.Visibility = Visibility.Collapsed;
            _checkerBorder.Background = result.hasAlpha
                ? WpfBitmapHelper.CreateCheckerboardBrush(ThemeManager.IsDarkThemeActive)
                : Brushes.Transparent;

            string animSuffix = result.meta.IsAnimated ? $" • {result.meta.FrameCount} frames" : "";
            MetadataUpdated?.Invoke($"{result.meta.DimensionsText} • {result.meta.FormatName} • {fileInfo.FormattedSize}{animSuffix}");
            PreferredSizeAvailable?.Invoke(new WpfSize(result.meta.Width + 40, result.meta.Height + 92));

            if (_frames.Count > 1) StartAnimation();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _statusOverlay.Text = $"Unable to preview image: {ex.Message}";
            _statusOverlay.Visibility = Visibility.Visible;
        }
    }

    private void StartAnimation()
    {
        _frameIndex = 0;
        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_frames[0].delayMs) };
        _animTimer.Tick += (_, _) =>
        {
            if (_frames.Count <= 1) return;
            _frameIndex = (_frameIndex + 1) % _frames.Count;
            _imageElement.Source = _frames[_frameIndex].frame;
            _animTimer.Interval = TimeSpan.FromMilliseconds(_frames[_frameIndex].delayMs);
        };
        _animTimer.Start();
    }

    private void StopAnimation() { _animTimer?.Stop(); _animTimer = null; }

    private void ResetZoom() { _zoom = 1.0; _scaleTransform.ScaleX = 1.0; _scaleTransform.ScaleY = 1.0; }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control || _zoom > 1.0 || e.Delta > 0)
        {
            _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.15 : 1.0 / 1.15), 0.25, 10.0);
            _scaleTransform.ScaleX = _zoom;
            _scaleTransform.ScaleY = _zoom;
            e.Handled = true;
        }
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_zoom <= 1.01) return;
        _dragOrigin = e.GetPosition(_scrollViewer);
        _dragHOffset = _scrollViewer.HorizontalOffset;
        _dragVOffset = _scrollViewer.VerticalOffset;
        _scrollViewer.CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragOrigin is null) return;
        var pos = e.GetPosition(_scrollViewer);
        _scrollViewer.ScrollToHorizontalOffset(_dragHOffset - (pos.X - _dragOrigin.Value.X));
        _scrollViewer.ScrollToVerticalOffset(_dragVOffset - (pos.Y - _dragOrigin.Value.Y));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragOrigin is not null) { _dragOrigin = null; _scrollViewer.ReleaseMouseCapture(); }
    }

    public void Dispose() { StopAnimation(); _frames.Clear(); }
}
