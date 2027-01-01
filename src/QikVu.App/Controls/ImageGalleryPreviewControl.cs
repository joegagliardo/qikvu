using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QikVu.App.Services;
using QikVu.Core.Models;
using QikVu.Core.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using WpfImage = System.Windows.Controls.Image;
using WpfSize = System.Windows.Size;

namespace QikVu.App.Controls;

public sealed class ImageGalleryPreviewControl : UserControl, IPreviewControl
{
    private const int ThumbnailDecodeSize = 220;

    private readonly FolderNavigationService _folderNav;
    private readonly WrapPanel _tilePanel;
    private readonly ScrollViewer _scrollViewer;
    private readonly TextBlock _statusOverlay;

    private IReadOnlyList<string> _imagePaths = Array.Empty<string>();
    private CancellationTokenSource? _thumbCts;

    public event Action<string>? MetadataUpdated;
    public event Action<WpfSize>? PreferredSizeAvailable;
    public event Action<string, IReadOnlyList<string>>? TileSelected;

    public IReadOnlyList<string> ImagePaths => _imagePaths;

    public ImageGalleryPreviewControl(FolderNavigationService? folderNav = null)
    {
        _folderNav = folderNav ?? new FolderNavigationService();

        var root = new Grid();

        _tilePanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(12)
        };

        _scrollViewer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _tilePanel,
            Background = Brushes.Transparent
        };

        _statusOverlay = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 13,
            Opacity = 0.75,
            Text = "Loading image tiles..."
        };
        _statusOverlay.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        root.Children.Add(_scrollViewer);
        root.Children.Add(_statusOverlay);
        Content = root;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        CancelThumbnails();
        _tilePanel.Children.Clear();
        _statusOverlay.Text = "Loading image tiles...";
        _statusOverlay.Visibility = Visibility.Visible;

        PreferredSizeAvailable?.Invoke(new WpfSize(980, 680));

        try
        {
            var paths = await Task.Run(() =>
            {
                if (fileInfo.GalleryImagePaths is { Count: > 0 })
                    return fileInfo.GalleryImagePaths.Where(File.Exists).ToList();

                if (fileInfo.IsDirectory && Directory.Exists(fileInfo.FullPath))
                    return _folderNav.GetImagesInDirectory(fileInfo.FullPath).ToList();

                return new List<string>();
            }, ct);

            if (ct.IsCancellationRequested) return;

            _imagePaths = paths;

            if (_imagePaths.Count == 0)
            {
                _statusOverlay.Text = "No supported images found.";
                _statusOverlay.Visibility = Visibility.Visible;
                MetadataUpdated?.Invoke("0 images");
                return;
            }

            _statusOverlay.Visibility = Visibility.Collapsed;
            MetadataUpdated?.Invoke($"{_imagePaths.Count} {(_imagePaths.Count == 1 ? "image" : "images")} • Click a tile to view");

            var imageControls = new List<(string path, WpfImage imgCtrl)>(_imagePaths.Count);
            foreach (var path in _imagePaths)
            {
                var (tile, imgCtrl) = CreateTileElement(path);
                _tilePanel.Children.Add(tile);
                imageControls.Add((path, imgCtrl));
            }

            _thumbCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var thumbToken = _thumbCts.Token;

            _ = LoadThumbnailsAsync(imageControls, thumbToken);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _statusOverlay.Text = $"Unable to load image gallery: {ex.Message}";
            _statusOverlay.Visibility = Visibility.Visible;
        }
    }

    private (Border tile, WpfImage imgCtrl) CreateTileElement(string imagePath)
    {
        string fileName = Path.GetFileName(imagePath);

        var img = new WpfImage
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

        var thumbFrame = new Border
        {
            Height = 142,
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = img
        };
        thumbFrame.SetResourceReference(Border.BackgroundProperty, "CanvasBrush");

        var label = new TextBlock
        {
            Text = fileName,
            FontSize = 11.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(2, 7, 2, 0),
            ToolTip = fileName
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");

        var stack = new StackPanel();
        stack.Children.Add(thumbFrame);
        stack.Children.Add(label);

        var tile = new Border
        {
            Width = 172,
            Height = 192,
            Margin = new Thickness(7),
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1.5),
            Cursor = Cursors.Hand,
            ToolTip = $"{fileName}\nClick to open preview",
            Child = stack
        };
        tile.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        tile.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");

        tile.MouseEnter += (_, _) => tile.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        tile.MouseLeave += (_, _) => tile.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");
        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            TileSelected?.Invoke(imagePath, _imagePaths);
        };

        return (tile, img);
    }

    private async Task LoadThumbnailsAsync(List<(string path, WpfImage imgCtrl)> items, CancellationToken ct)
    {
        using var semaphore = new SemaphoreSlim(4);
        var tasks = new List<Task>(items.Count);

        foreach (var (path, imgCtrl) in items)
        {
            if (ct.IsCancellationRequested) break;

            tasks.Add(Task.Run(async () =>
            {
                bool acquired = false;
                try
                {
                    await semaphore.WaitAsync(ct).ConfigureAwait(false);
                    acquired = true;
                    if (ct.IsCancellationRequested) return;

                    var thumb = LoadThumbnailBitmap(path);
                    if (thumb is not null && !ct.IsCancellationRequested)
                    {
                        await Dispatcher.InvokeAsync(() =>
                        {
                            if (!ct.IsCancellationRequested)
                                imgCtrl.Source = thumb;
                        }, System.Windows.Threading.DispatcherPriority.Background);
                    }
                }
                catch (OperationCanceledException) { }
                catch { }
                finally
                {
                    if (acquired) semaphore.Release();
                }
            }, ct));
        }

        try { await Task.WhenAll(tasks).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
    }

    private static BitmapSource? LoadThumbnailBitmap(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".jpg" or ".jpeg" or ".jpe" or ".jfif" or ".png" or ".bmp" or ".dib" or ".gif" or ".tif" or ".tiff" or ".ico")
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(path, UriKind.Absolute);
                bi.DecodePixelWidth = ThumbnailDecodeSize;
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch
            {
                // Fall back to ImageSharp below.
            }
        }

        try
        {
            using var img = SixLabors.ImageSharp.Image.Load<Rgba32>(path);
            int maxDim = Math.Max(img.Width, img.Height);
            if (maxDim > ThumbnailDecodeSize)
            {
                double scale = ThumbnailDecodeSize / (double)maxDim;
                int targetW = Math.Max(1, (int)Math.Round(img.Width * scale));
                int targetH = Math.Max(1, (int)Math.Round(img.Height * scale));
                img.Mutate(x => x.Resize(targetW, targetH, KnownResamplers.Triangle));
            }
            return WpfBitmapHelper.ToBitmapSource(img);
        }
        catch
        {
            return null;
        }
    }

    private void CancelThumbnails()
    {
        _thumbCts?.Cancel();
        _thumbCts?.Dispose();
        _thumbCts = null;
    }

    public void Dispose()
    {
        CancelThumbnails();
        _tilePanel.Children.Clear();
    }
}
