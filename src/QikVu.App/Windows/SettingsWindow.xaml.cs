using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using QikVu.App.Native;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Windows;

public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly KeyboardHookService _hookService;
    private TriggerKeyBinding _pendingKey;
    private bool _isRecordingKey;

    public SettingsWindow(SettingsService settingsService, KeyboardHookService hookService)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _hookService = hookService;
        _pendingKey = _settingsService.Current.TriggerKey.Clone();

        SourceInitialized += (_, _) =>
            Win32Interop.ApplyModernWindowChrome(new WindowInteropHelper(this).Handle, ThemeManager.IsDarkThemeActive);

        PopulateFromSettings(_settingsService.Current);
    }

    private void PopulateFromSettings(AppSettings s)
    {
        _pendingKey = s.TriggerKey.Clone();
        TriggerKeyDisplay.Text = _pendingKey.DisplayText;

        StartWithWindowsCheck.IsChecked = s.StartWithWindows || StartupManager.IsEnabled();
        CloseOnTriggerAgainCheck.IsChecked = s.CloseOnTriggerKeyAgain;
        CloseOnEscapeCheck.IsChecked = s.CloseOnEscape;
        FollowSelectionCheck.IsChecked = s.FollowExplorerSelection;
        CloseOnLostFocusCheck.IsChecked = s.CloseOnLostFocus;
        ShowInfoCardCheck.IsChecked = s.ShowInfoCardForUnsupportedFiles;
        RememberPosCheck.IsChecked = s.RememberWindowPosition;

        ThemeCombo.SelectedIndex = (int)s.Theme;
        ImageStartupModeCombo.SelectedIndex = (int)s.ImageStartupMode;
        MaxSizeSlider.Value = Math.Round(s.MaxPreviewScreenFraction * 100.0);
        MaxSizeLabel.Text = $"{(int)MaxSizeSlider.Value}%";

        var c = s.EnabledCategories;
        CatImages.IsChecked = c.Images;
        CatText.IsChecked = c.TextAndCode;
        CatMarkdown.IsChecked = c.MarkdownAndHtml;
        CatCsv.IsChecked = c.CsvTables;
        CatPdf.IsChecked = c.PdfDocuments;
        CatVideo.IsChecked = c.Video;
        CatAudio.IsChecked = c.Audio;
        CatArchives.IsChecked = c.Archives;
        CatFonts.IsChecked = c.Fonts;
    }

    private void RecordKeyButton_Click(object sender, RoutedEventArgs e)
    {
        _isRecordingKey = !_isRecordingKey;
        _hookService.IsSuspended = _isRecordingKey;
        if (_isRecordingKey)
        {
            RecordKeyButton.Content = "Press any key... (Esc cancels)";
            TriggerKeyDisplay.Text = "Listening...";
        }
        else StopRecording();
    }

    private void StopRecording()
    {
        _isRecordingKey = false;
        _hookService.IsSuspended = false;
        RecordKeyButton.Content = "Change Key...";
        TriggerKeyDisplay.Text = _pendingKey.DisplayText;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecordingKey) return;
        e.Handled = true;
        Key actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
        int vk = KeyInterop.VirtualKeyFromKey(actualKey);
        if (actualKey == Key.Escape) { StopRecording(); return; }
        if (vk <= 0 || TriggerKeyBinding.IsModifierVirtualKey(vk)) return;

        var mods = Keyboard.Modifiers;
        _pendingKey = new TriggerKeyBinding
        {
            VirtualKeyCode = vk,
            KeyName = TriggerKeyBinding.GetFriendlyKeyName(vk),
            Ctrl = mods.HasFlag(ModifierKeys.Control),
            Alt = mods.HasFlag(ModifierKeys.Alt),
            Shift = mods.HasFlag(ModifierKeys.Shift),
            Win = mods.HasFlag(ModifierKeys.Windows)
        };
        StopRecording();
    }

    private void ApplyPreset(int vk, bool ctrl = false, bool alt = false, bool shift = false)
    {
        StopRecording();
        _pendingKey = new TriggerKeyBinding
        {
            VirtualKeyCode = vk,
            KeyName = TriggerKeyBinding.GetFriendlyKeyName(vk),
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift
        };
        TriggerKeyDisplay.Text = _pendingKey.DisplayText;
    }

    private void PresetSpace_Click(object sender, RoutedEventArgs e) => ApplyPreset(0x20);
    private void PresetF3_Click(object sender, RoutedEventArgs e) => ApplyPreset(0x72);
    private void PresetCtrlSpace_Click(object sender, RoutedEventArgs e) => ApplyPreset(0x20, ctrl: true);
    private void PresetShiftSpace_Click(object sender, RoutedEventArgs e) => ApplyPreset(0x20, shift: true);
    private void PresetAltSpace_Click(object sender, RoutedEventArgs e) => ApplyPreset(0x20, alt: true);

    private void MaxSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (MaxSizeLabel is not null) MaxSizeLabel.Text = $"{(int)Math.Round(e.NewValue)}%";
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        PopulateFromSettings(new AppSettings());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        var updated = _settingsService.Current.Clone();
        updated.TriggerKey = _pendingKey.Clone();
        updated.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
        updated.CloseOnTriggerKeyAgain = CloseOnTriggerAgainCheck.IsChecked == true;
        updated.CloseOnEscape = CloseOnEscapeCheck.IsChecked == true;
        updated.FollowExplorerSelection = FollowSelectionCheck.IsChecked == true;
        updated.CloseOnLostFocus = CloseOnLostFocusCheck.IsChecked == true;
        updated.ShowInfoCardForUnsupportedFiles = ShowInfoCardCheck.IsChecked == true;
        updated.RememberWindowPosition = RememberPosCheck.IsChecked == true;
        updated.Theme = (AppTheme)Math.Clamp(ThemeCombo.SelectedIndex, 0, 2);
        updated.ImageStartupMode = (ImageStartupDisplayMode)Math.Clamp(ImageStartupModeCombo.SelectedIndex, 0, 2);
        updated.MaxPreviewScreenFraction = Math.Round(MaxSizeSlider.Value) / 100.0;

        updated.EnabledCategories = new PreviewCategorySettings
        {
            Images = CatImages.IsChecked == true,
            TextAndCode = CatText.IsChecked == true,
            MarkdownAndHtml = CatMarkdown.IsChecked == true,
            CsvTables = CatCsv.IsChecked == true,
            PdfDocuments = CatPdf.IsChecked == true,
            Video = CatVideo.IsChecked == true,
            Audio = CatAudio.IsChecked == true,
            Archives = CatArchives.IsChecked == true,
            Fonts = CatFonts.IsChecked == true
        };

        StartupManager.SetEnabled(updated.StartWithWindows);
        _settingsService.Save(updated);
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        _hookService.IsSuspended = false;
        base.OnClosed(e);
    }
}
