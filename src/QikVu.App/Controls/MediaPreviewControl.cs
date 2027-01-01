using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using QikVu.App.Services;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Controls;

public sealed class MediaPreviewControl : UserControl, IPreviewControl
{
    private readonly string _virtualHostName = $"qikvu-media-{Guid.NewGuid():N}.local";
    private readonly MediaElement _media;
    private readonly Border _barBorder;
    private readonly Button _playPauseBtn;
    private readonly Slider _seekSlider;
    private readonly Slider _volumeSlider;
    private readonly TextBlock _timeText;
    private readonly StackPanel _audioBadge;
    private readonly TextBlock _audioTitle;
    private readonly TextBlock _errorText;
    private readonly Grid _stage;
    private readonly Grid _webHost;
    private readonly DispatcherTimer _progressTimer;

    private WebView2? _webView;
    private FilePreviewInfo? _currentFile;
    private bool _isPlaying;
    private bool _isDraggingSlider;
    private bool _hasNaturalDuration;
    private bool _usingWpfFallback;
    private bool _disposed;

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public MediaPreviewControl()
    {
        var layout = new DockPanel();
        var controlBar = new Grid { Margin = new Thickness(14, 10, 14, 10) };
        controlBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        controlBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        controlBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

        _playPauseBtn = new Button { Content = "❚❚ Pause", Width = 84 };
        _playPauseBtn.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        _playPauseBtn.Click += (_, _) => TogglePlayPause();
        Grid.SetColumn(_playPauseBtn, 0);

        _seekSlider = new Slider { Minimum = 0, Maximum = 100, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        _seekSlider.PreviewMouseDown += (_, _) => _isDraggingSlider = true;
        _seekSlider.PreviewMouseUp += (_, _) =>
        {
            _isDraggingSlider = false;
            if (_hasNaturalDuration && _media is not null) _media.Position = TimeSpan.FromSeconds(_seekSlider.Value);
        };
        Grid.SetColumn(_seekSlider, 1);

        _timeText = new TextBlock
        {
            Text = "00:00 / 00:00", VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Consolas"), FontSize = 12, Margin = new Thickness(0, 0, 12, 0)
        };
        _timeText.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
        Grid.SetColumn(_timeText, 2);

        _volumeSlider = new Slider { Minimum = 0, Maximum = 1, Value = 0.85, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Volume" };
        _volumeSlider.ValueChanged += (_, _) => { if (_media is not null) _media.Volume = _volumeSlider.Value; };
        Grid.SetColumn(_volumeSlider, 3);

        controlBar.Children.Add(_playPauseBtn);
        controlBar.Children.Add(_seekSlider);
        controlBar.Children.Add(_timeText);
        controlBar.Children.Add(_volumeSlider);

        _barBorder = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = controlBar };
        _barBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");
        _barBorder.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        DockPanel.SetDock(_barBorder, Dock.Bottom);

        _stage = new Grid { Background = Brushes.Black };
        _webHost = new Grid { Background = Brushes.Black, Visibility = Visibility.Collapsed };

        _media = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Stop,
            Stretch = Stretch.Uniform,
            Volume = 0.85,
            ScrubbingEnabled = true
        };
        _media.MediaOpened += OnMediaOpened;
        _media.MediaFailed += OnMediaFailed;
        _media.MediaEnded += (_, _) => { _media.Position = TimeSpan.Zero; _media.Pause(); _isPlaying = false; _playPauseBtn.Content = "▶ Play"; };

        _audioTitle = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 };
        _audioTitle.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");

        _audioBadge = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _audioBadge.Children.Add(new TextBlock { Text = "♫", FontSize = 68, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12), Foreground = new SolidColorBrush(Color.FromRgb(10, 132, 255)) });
        _audioBadge.Children.Add(_audioTitle);

        _errorText = new TextBlock
        {
            Text = "Unable to play this media file inline.\nClick \"Open With\" or press Enter to open it in your default app.",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(32),
            FontSize = 13.5,
            Visibility = Visibility.Collapsed
        };
        _errorText.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        _stage.Children.Add(_media);
        _stage.Children.Add(_audioBadge);
        _stage.Children.Add(_webHost);
        _stage.Children.Add(_errorText);
        layout.Children.Add(_barBorder);
        layout.Children.Add(_stage);
        Content = layout;

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += OnProgressTick;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _currentFile = fileInfo;
        _usingWpfFallback = false;
        _hasNaturalDuration = false;
        _seekSlider.Value = 0;
        _timeText.Text = "00:00 / 00:00";
        _errorText.Visibility = Visibility.Collapsed;

        bool isAudio = fileInfo.Kind == PreviewKind.Audio;
        MetadataUpdated?.Invoke($"{fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}");
        PreferredSizeAvailable?.Invoke(isAudio ? new Size(520, 290) : new Size(920, 580));

        if (isAudio)
        {
            _webHost.Visibility = Visibility.Collapsed;
            _barBorder.Visibility = Visibility.Visible;
            _media.Visibility = Visibility.Visible;
            _audioBadge.Visibility = Visibility.Visible;
            _audioTitle.Text = fileInfo.FileName;
            _stage.SetResourceReference(Panel.BackgroundProperty, "CanvasBrush");
            StartWpfMedia(fileInfo);
            return;
        }

        _barBorder.Visibility = Visibility.Collapsed;
        _media.Visibility = Visibility.Collapsed;
        _audioBadge.Visibility = Visibility.Collapsed;
        _stage.Background = Brushes.Black;
        _webHost.Visibility = Visibility.Visible;

        await LoadVideoInWebViewAsync(fileInfo, ct);
    }

    private async Task LoadVideoInWebViewAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        try
        {
            string? directory = Path.GetDirectoryName(fileInfo.FullPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                FallbackToWpfMedia(fileInfo);
                return;
            }

            var env = await WebViewEnvironmentHelper.GetSharedEnvironmentAsync();
            if (_disposed || ct.IsCancellationRequested) return;

            _webView = new WebView2
            {
                DefaultBackgroundColor = System.Drawing.Color.Black
            };
            _webHost.Children.Clear();
            _webHost.Children.Add(_webView);

            await _webView.EnsureCoreWebView2Async(env);
            if (_disposed || ct.IsCancellationRequested) return;

            var core = _webView.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.SetVirtualHostNameToFolderMapping(
                _virtualHostName,
                directory,
                CoreWebView2HostResourceAccessKind.Allow);
            core.WebMessageReceived += OnWebMessageReceived;

            string mediaUrl = MediaPreviewHelper.BuildVirtualHostMediaUrl(_virtualHostName, fileInfo.FullPath);
            _webView.NavigateToString(MediaPreviewHelper.BuildVideoPlayerHtml(mediaUrl));
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (!_disposed && !ct.IsCancellationRequested)
                FallbackToWpfMedia(fileInfo);
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_disposed || _currentFile is null) return;

        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;

            string? type = typeProp.GetString();
            if (string.Equals(type, "metadata", StringComparison.Ordinal))
            {
                int width = root.TryGetProperty("width", out var wProp) ? wProp.GetInt32() : 0;
                int height = root.TryGetProperty("height", out var hProp) ? hProp.GetInt32() : 0;
                double durationSec = root.TryGetProperty("duration", out var dProp) ? dProp.GetDouble() : 0;
                TimeSpan? duration = durationSec > 0 && double.IsFinite(durationSec)
                    ? TimeSpan.FromSeconds(durationSec)
                    : null;

                MetadataUpdated?.Invoke(MediaPreviewHelper.FormatVideoMetadata(
                    _currentFile.ContentTypeLabel,
                    width,
                    height,
                    duration,
                    _currentFile.FormattedSize));

                if (width > 0 && height > 0)
                    PreferredSizeAvailable?.Invoke(new Size(width + 24, height + 72));
            }
            else if (string.Equals(type, "error", StringComparison.Ordinal))
            {
                FallbackToWpfMedia(_currentFile);
            }
        }
        catch { }
    }

    private void FallbackToWpfMedia(FilePreviewInfo fileInfo)
    {
        if (_disposed || _usingWpfFallback) return;
        _usingWpfFallback = true;

        DisposeWebView();
        _webHost.Visibility = Visibility.Collapsed;
        _errorText.Visibility = Visibility.Collapsed;
        _stage.Background = Brushes.Black;
        _audioBadge.Visibility = Visibility.Collapsed;
        _barBorder.Visibility = Visibility.Visible;
        _media.Visibility = Visibility.Visible;

        StartWpfMedia(fileInfo);
    }

    private void StartWpfMedia(FilePreviewInfo fileInfo)
    {
        _hasNaturalDuration = false;
        _seekSlider.Value = 0;
        _timeText.Text = "00:00 / 00:00";
        _media.Source = new Uri(fileInfo.FullPath);
        _media.Play();
        _isPlaying = true;
        _playPauseBtn.Content = "❚❚ Pause";
        _progressTimer.Start();
    }

    private void OnMediaOpened(object sender, RoutedEventArgs e)
    {
        if (_disposed) return;

        TimeSpan? duration = null;
        if (_media.NaturalDuration.HasTimeSpan)
        {
            _hasNaturalDuration = true;
            duration = _media.NaturalDuration.TimeSpan;
            _seekSlider.Maximum = Math.Max(1, duration.Value.TotalSeconds);
        }

        if (_isPlaying)
            _media.Play();

        if (_currentFile is not null)
        {
            MetadataUpdated?.Invoke(MediaPreviewHelper.FormatVideoMetadata(
                _currentFile.ContentTypeLabel,
                _media.NaturalVideoWidth,
                _media.NaturalVideoHeight,
                duration,
                _currentFile.FormattedSize));
        }

        if (_media.NaturalVideoWidth > 0 && _media.NaturalVideoHeight > 0)
            PreferredSizeAvailable?.Invoke(new Size(_media.NaturalVideoWidth + 24, _media.NaturalVideoHeight + 112));
    }

    private void OnMediaFailed(object? sender, ExceptionRoutedEventArgs e)
    {
        if (_disposed) return;
        _progressTimer.Stop();
        _isPlaying = false;
        _playPauseBtn.Content = "▶ Play";
        _errorText.Visibility = Visibility.Visible;
    }

    private void OnProgressTick(object? sender, EventArgs e)
    {
        if (!_hasNaturalDuration || _isDraggingSlider) return;
        var pos = _media.Position;
        var total = _media.NaturalDuration.TimeSpan;
        _seekSlider.Value = Math.Clamp(pos.TotalSeconds, 0, _seekSlider.Maximum);
        _timeText.Text = $"{MediaPreviewHelper.FormatDuration(pos)} / {MediaPreviewHelper.FormatDuration(total)}";
    }

    private void TogglePlayPause()
    {
        if (_isPlaying) { _media.Pause(); _isPlaying = false; _playPauseBtn.Content = "▶ Play"; }
        else { _media.Play(); _isPlaying = true; _playPauseBtn.Content = "❚❚ Pause"; }
    }

    private void DisposeWebView()
    {
        if (_webView is null) return;
        try
        {
            if (_webView.CoreWebView2 is not null)
            {
                _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
                _webView.CoreWebView2.ClearVirtualHostNameToFolderMapping(_virtualHostName);
            }
        }
        catch { }

        try { _webView.Dispose(); } catch { }
        _webView = null;
        _webHost.Children.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        _progressTimer.Stop();
        DisposeWebView();
        try { _media.Stop(); _media.Close(); } catch { }
    }
}
