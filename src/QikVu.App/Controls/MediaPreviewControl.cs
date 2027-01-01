using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using QikVu.Core.Models;

namespace QikVu.App.Controls;

public sealed class MediaPreviewControl : UserControl, IPreviewControl
{
    private readonly MediaElement _media;
    private readonly Button _playPauseBtn;
    private readonly Slider _seekSlider;
    private readonly Slider _volumeSlider;
    private readonly TextBlock _timeText;
    private readonly StackPanel _audioBadge;
    private readonly TextBlock _audioTitle;
    private readonly Grid _stage;
    private readonly DispatcherTimer _progressTimer;

    private bool _isPlaying;
    private bool _isDraggingSlider;
    private bool _hasNaturalDuration;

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

        var barBorder = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = controlBar };
        barBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");
        barBorder.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        DockPanel.SetDock(barBorder, Dock.Bottom);

        _stage = new Grid { Background = Brushes.Black };
        _media = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop, Stretch = Stretch.Uniform, Volume = 0.85 };
        _media.MediaOpened += OnMediaOpened;
        _media.MediaEnded += (_, _) => { _media.Position = TimeSpan.Zero; _media.Pause(); _isPlaying = false; _playPauseBtn.Content = "▶ Play"; };

        _audioTitle = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 };
        _audioTitle.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");

        _audioBadge = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _audioBadge.Children.Add(new TextBlock { Text = "♫", FontSize = 68, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12), Foreground = new SolidColorBrush(Color.FromRgb(10, 132, 255)) });
        _audioBadge.Children.Add(_audioTitle);

        _stage.Children.Add(_media);
        _stage.Children.Add(_audioBadge);
        layout.Children.Add(barBorder);
        layout.Children.Add(_stage);
        Content = layout;

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += OnProgressTick;
    }

    public Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _hasNaturalDuration = false;
        _seekSlider.Value = 0;
        _timeText.Text = "00:00 / 00:00";

        bool isAudio = fileInfo.Kind == PreviewKind.Audio;
        _audioBadge.Visibility = isAudio ? Visibility.Visible : Visibility.Collapsed;
        _audioTitle.Text = fileInfo.FileName;
        if (isAudio) _stage.SetResourceReference(Panel.BackgroundProperty, "CanvasBrush");
        else _stage.Background = Brushes.Black;

        _media.Source = new Uri(fileInfo.FullPath);
        _media.Play();
        _isPlaying = true;
        _playPauseBtn.Content = "❚❚ Pause";
        _progressTimer.Start();

        MetadataUpdated?.Invoke($"{fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}");
        PreferredSizeAvailable?.Invoke(isAudio ? new Size(520, 290) : new Size(920, 580));
        return Task.CompletedTask;
    }

    private void OnMediaOpened(object sender, RoutedEventArgs e)
    {
        if (_media.NaturalDuration.HasTimeSpan)
        {
            _hasNaturalDuration = true;
            _seekSlider.Maximum = Math.Max(1, _media.NaturalDuration.TimeSpan.TotalSeconds);
        }

        if (_media.NaturalVideoWidth > 0 && _media.NaturalVideoHeight > 0)
            PreferredSizeAvailable?.Invoke(new Size(_media.NaturalVideoWidth + 24, _media.NaturalVideoHeight + 112));
    }

    private void OnProgressTick(object? sender, EventArgs e)
    {
        if (!_hasNaturalDuration || _isDraggingSlider) return;
        var pos = _media.Position;
        var total = _media.NaturalDuration.TimeSpan;
        _seekSlider.Value = Math.Clamp(pos.TotalSeconds, 0, _seekSlider.Maximum);
        _timeText.Text = $"{FormatTime(pos)} / {FormatTime(total)}";
    }

    private void TogglePlayPause()
    {
        if (_isPlaying) { _media.Pause(); _isPlaying = false; _playPauseBtn.Content = "▶ Play"; }
        else { _media.Play(); _isPlaying = true; _playPauseBtn.Content = "❚❚ Pause"; }
    }

    private static string FormatTime(TimeSpan ts) =>
        ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"mm\:ss");

    public void Dispose()
    {
        _progressTimer.Stop();
        try { _media.Stop(); _media.Close(); } catch { }
    }
}
