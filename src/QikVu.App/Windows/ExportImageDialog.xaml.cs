using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using QikVu.App.Native;
using QikVu.Core.Models;
using QikVu.Core.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace QikVu.App.Windows;

public partial class ExportImageDialog : Window
{
    private readonly ImageProcessingService _imageService = new();
    private readonly Image<Rgba32> _sourceImage;
    private readonly string _originalFilePath;

    private bool _suppressUpdates;
    private CancellationTokenSource? _estimateCts;

    public string? ExportedFilePath { get; private set; }

    public ExportImageDialog(Image<Rgba32> currentImage, string originalFilePath)
    {
        InitializeComponent();
        _sourceImage = currentImage;
        _originalFilePath = originalFilePath;

        SourceSummaryText.Text = $"{Path.GetFileName(originalFilePath)} — {_sourceImage.Width} × {_sourceImage.Height} px";
        SourceInitialized += (_, _) =>
            Win32Interop.ApplyModernWindowChrome(new WindowInteropHelper(this).Handle, ThemeManager.IsDarkThemeActive);

        var formats = ImageProcessingService.GetSupportedExportFormats();
        FormatCombo.ItemsSource = formats;

        var defaultFmt = ImageProcessingService.GuessFormatFromExtension(Path.GetExtension(originalFilePath));
        FormatCombo.SelectedItem = formats.FirstOrDefault(f => f.Format == defaultFmt) ?? formats[0];

        _suppressUpdates = true;
        ExportWidthBox.Text = _sourceImage.Width.ToString(CultureInfo.InvariantCulture);
        ExportHeightBox.Text = _sourceImage.Height.ToString(CultureInfo.InvariantCulture);
        _suppressUpdates = false;

        UpdateFormatUi();
        Loaded += (_, _) => ScheduleSizeEstimate();
    }

    private ImageFormatDescriptor SelectedDescriptor =>
        (FormatCombo.SelectedItem as ImageFormatDescriptor) ?? ImageProcessingService.GetSupportedExportFormats()[0];

    private ImageExportOptions BuildOptions()
    {
        var desc = SelectedDescriptor;
        string bgHex = (BgColorCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "#FFFFFF";

        int? targetW = null, targetH = null;
        if (ResizeOnExportCheck.IsChecked == true &&
            int.TryParse(ExportWidthBox.Text, out int w) && w > 0 &&
            int.TryParse(ExportHeightBox.Text, out int h) && h > 0)
        {
            targetW = Math.Clamp(w, 1, 32768);
            targetH = Math.Clamp(h, 1, 32768);
        }

        return new ImageExportOptions
        {
            Format = desc.Format,
            Quality = (int)Math.Round(QualitySlider.Value),
            Lossless = WebpLosslessCheck.IsChecked == true,
            PngCompressionLevel = (int)Math.Round(PngCompSlider.Value),
            BackgroundHex = bgHex,
            IcoMultiSize = IcoMultiSizeCheck.IsChecked == true,
            TargetWidth = targetW,
            TargetHeight = targetH,
            ResampleAlgorithm = ResampleAlgorithm.Lanczos3
        };
    }

    private void UpdateFormatUi()
    {
        var desc = SelectedDescriptor;
        FormatDescriptionText.Text = desc.Description;
        bool losslessWebp = desc.Format == ImageExportFormat.WebP && WebpLosslessCheck.IsChecked == true;
        QualityPanel.Visibility = desc.SupportsQuality && !losslessWebp ? Visibility.Visible : Visibility.Collapsed;
        WebpLosslessCheck.Visibility = desc.SupportsLosslessToggle ? Visibility.Visible : Visibility.Collapsed;
        PngCompressionPanel.Visibility = desc.Format == ImageExportFormat.Png ? Visibility.Visible : Visibility.Collapsed;
        AlphaBgPanel.Visibility = !desc.SupportsTransparency ? Visibility.Visible : Visibility.Collapsed;
        IcoMultiSizeCheck.Visibility = desc.Format == ImageExportFormat.Ico ? Visibility.Visible : Visibility.Collapsed;
        QualityValueText.Text = $"{(int)Math.Round(QualitySlider.Value)}%";
        PngCompValueText.Text = ((int)Math.Round(PngCompSlider.Value)).ToString(CultureInfo.InvariantCulture);
    }

    private async void ScheduleSizeEstimate()
    {
        if (!IsLoaded) return;
        _estimateCts?.Cancel();
        _estimateCts?.Dispose();
        _estimateCts = new CancellationTokenSource();
        var ct = _estimateCts.Token;

        EstimatedSizeText.Text = "Calculating...";
        var options = BuildOptions();

        try
        {
            await Task.Delay(220, ct);
            long bytes = await Task.Run(() => _imageService.EstimateExportSizeBytes(_sourceImage, options), ct);
            if (!ct.IsCancellationRequested)
                EstimatedSizeText.Text = FilePreviewInfo.FormatBytes(bytes);
        }
        catch (OperationCanceledException) { }
        catch { EstimatedSizeText.Text = "—"; }
    }

    private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateFormatUi();
        ScheduleSizeEstimate();
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateFormatUi();
        ScheduleSizeEstimate();
    }

    private void ResizeOnExportCheck_Changed(object sender, RoutedEventArgs e)
    {
        ResizeFieldsGrid.IsEnabled = ResizeOnExportCheck.IsChecked == true;
        ScheduleSizeEstimate();
    }

    private void ExportWidthBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || !int.TryParse(ExportWidthBox.Text, out int w) || w <= 0) return;
        if (ExportLockAspect.IsChecked == true)
        {
            var (_, h) = ImageResizeOptions.ComputeAspectConstrained(_sourceImage.Width, _sourceImage.Height, w, null);
            _suppressUpdates = true;
            ExportHeightBox.Text = h.ToString(CultureInfo.InvariantCulture);
            _suppressUpdates = false;
        }
        ScheduleSizeEstimate();
    }

    private void ExportHeightBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || !int.TryParse(ExportHeightBox.Text, out int h) || h <= 0) return;
        if (ExportLockAspect.IsChecked == true)
        {
            var (w, _) = ImageResizeOptions.ComputeAspectConstrained(_sourceImage.Width, _sourceImage.Height, null, h);
            _suppressUpdates = true;
            ExportWidthBox.Text = w.ToString(CultureInfo.InvariantCulture);
            _suppressUpdates = false;
        }
        ScheduleSizeEstimate();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var desc = SelectedDescriptor;
        string baseName = Path.GetFileNameWithoutExtension(_originalFilePath);
        string dir = Path.GetDirectoryName(_originalFilePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        string extPattern = string.Join(";", desc.Extensions.Select(x => "*" + x));

        var dlg = new SaveFileDialog
        {
            Title = $"Export as {desc.DisplayName}",
            InitialDirectory = dir,
            FileName = $"{baseName}{desc.PrimaryExtension}",
            DefaultExt = desc.PrimaryExtension,
            Filter = $"{desc.DisplayName} Image ({extPattern})|{extPattern}|All Files (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) != true) return;

        try
        {
            _imageService.ExportToFile(_sourceImage, dlg.FileName, BuildOptions());
            ExportedFilePath = dlg.FileName;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Export failed: {ex.Message}", "QikVu Export", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _estimateCts?.Cancel();
        _estimateCts?.Dispose();
        base.OnClosed(e);
    }
}
