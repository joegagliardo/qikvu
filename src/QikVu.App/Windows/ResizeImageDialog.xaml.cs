using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using QikVu.App.Native;
using QikVu.Core.Models;

namespace QikVu.App.Windows;

public partial class ResizeImageDialog : Window
{
    private readonly int _origW;
    private readonly int _origH;
    private bool _suppress;
    private int _targetW;
    private int _targetH;

    public ImageResizeOptions? ResultOptions { get; private set; }

    public ResizeImageDialog(int currentWidth, int currentHeight)
    {
        InitializeComponent();
        _origW = Math.Max(1, currentWidth);
        _origH = Math.Max(1, currentHeight);
        _targetW = _origW;
        _targetH = _origH;

        OriginalInfoText.Text = $"Current size: {_origW} × {_origH} px";
        SourceInitialized += (_, _) =>
            Win32Interop.ApplyModernWindowChrome(new WindowInteropHelper(this).Handle, ThemeManager.IsDarkThemeActive);

        SyncBoxesFromTarget();
    }

    private bool IsPercentMode => UnitCombo.SelectedIndex == 1;

    private void SyncBoxesFromTarget()
    {
        _suppress = true;
        WidthLabel.Text = IsPercentMode ? "Width (%)" : "Width (px)";
        HeightLabel.Text = IsPercentMode ? "Height (%)" : "Height (px)";
        WidthBox.Text = IsPercentMode
            ? Math.Round((double)_targetW / _origW * 100.0, 1).ToString(CultureInfo.InvariantCulture)
            : _targetW.ToString(CultureInfo.InvariantCulture);
        HeightBox.Text = IsPercentMode
            ? Math.Round((double)_targetH / _origH * 100.0, 1).ToString(CultureInfo.InvariantCulture)
            : _targetH.ToString(CultureInfo.InvariantCulture);
        _suppress = false;
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        double pw = (double)_targetW / _origW * 100.0;
        double ph = (double)_targetH / _origH * 100.0;
        SummaryText.Text = $"New dimensions: {_targetW} × {_targetH} px ({pw:0.#}% × {ph:0.#}%)";
    }

    private void UnitCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) SyncBoxesFromTarget();
    }

    private void WidthBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppress || !double.TryParse(WidthBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) || val <= 0)
            return;

        _targetW = Math.Clamp(IsPercentMode ? (int)Math.Round(_origW * val / 100.0) : (int)Math.Round(val), 1, 32768);
        if (LockAspectCheck.IsChecked == true)
        {
            var (_, h) = ImageResizeOptions.ComputeAspectConstrained(_origW, _origH, _targetW, null);
            _targetH = Math.Clamp(h, 1, 32768);
            _suppress = true;
            HeightBox.Text = IsPercentMode
                ? Math.Round((double)_targetH / _origH * 100.0, 1).ToString(CultureInfo.InvariantCulture)
                : _targetH.ToString(CultureInfo.InvariantCulture);
            _suppress = false;
        }
        UpdateSummary();
    }

    private void HeightBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppress || !double.TryParse(HeightBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) || val <= 0)
            return;

        _targetH = Math.Clamp(IsPercentMode ? (int)Math.Round(_origH * val / 100.0) : (int)Math.Round(val), 1, 32768);
        if (LockAspectCheck.IsChecked == true)
        {
            var (w, _) = ImageResizeOptions.ComputeAspectConstrained(_origW, _origH, null, _targetH);
            _targetW = Math.Clamp(w, 1, 32768);
            _suppress = true;
            WidthBox.Text = IsPercentMode
                ? Math.Round((double)_targetW / _origW * 100.0, 1).ToString(CultureInfo.InvariantCulture)
                : _targetW.ToString(CultureInfo.InvariantCulture);
            _suppress = false;
        }
        UpdateSummary();
    }

    private void ApplyFitPreset(int maxW, int maxH)
    {
        double scale = Math.Min((double)maxW / _origW, (double)maxH / _origH);
        _targetW = Math.Max(1, (int)Math.Round(_origW * scale));
        _targetH = Math.Max(1, (int)Math.Round(_origH * scale));
        SyncBoxesFromTarget();
    }

    private void Preset50_Click(object sender, RoutedEventArgs e) { _targetW = Math.Max(1, _origW / 2); _targetH = Math.Max(1, _origH / 2); SyncBoxesFromTarget(); }
    private void Preset25_Click(object sender, RoutedEventArgs e) { _targetW = Math.Max(1, _origW / 4); _targetH = Math.Max(1, _origH / 4); SyncBoxesFromTarget(); }
    private void Preset1080_Click(object sender, RoutedEventArgs e) => ApplyFitPreset(1920, 1080);
    private void Preset720_Click(object sender, RoutedEventArgs e) => ApplyFitPreset(1280, 720);
    private void Preset800_Click(object sender, RoutedEventArgs e) => ApplyFitPreset(800, 600);
    private void PresetOriginal_Click(object sender, RoutedEventArgs e) { _targetW = _origW; _targetH = _origH; SyncBoxesFromTarget(); }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        ResultOptions = new ImageResizeOptions
        {
            Width = _targetW,
            Height = _targetH,
            LockAspectRatio = LockAspectCheck.IsChecked == true,
            Algorithm = (ResampleAlgorithm)Math.Clamp(AlgorithmCombo.SelectedIndex, 0, 4)
        };
        DialogResult = true;
    }
}
