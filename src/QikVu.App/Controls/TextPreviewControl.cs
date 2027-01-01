using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Controls;

public sealed class TextPreviewControl : UserControl, IPreviewControl
{
    private readonly TextPreviewService _textService = new();
    private readonly TextBox _editor;
    private readonly TextBlock _footerText;
    private readonly CheckBox _wrapToggle;
    private readonly Button _copyBtn;

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public TextPreviewControl()
    {
        var layout = new DockPanel();

        var footer = new DockPanel { Margin = new Thickness(12, 6, 12, 6) };
        _footerText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        _footerText.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        _wrapToggle = new CheckBox
        {
            Content = "Word Wrap",
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            FontSize = 12
        };
        _wrapToggle.SetResourceReference(Control.ForegroundProperty, "ForegroundPrimaryBrush");
        _wrapToggle.Checked += (_, _) => { if (_editor is not null) _editor.TextWrapping = TextWrapping.Wrap; };
        _wrapToggle.Unchecked += (_, _) => { if (_editor is not null) _editor.TextWrapping = TextWrapping.NoWrap; };

        _copyBtn = new Button { Content = "Copy Text" };
        _copyBtn.SetResourceReference(FrameworkElement.StyleProperty, "ToolbarButtonStyle");
        _copyBtn.Click += (_, _) =>
        {
            if (_editor is not null && !string.IsNullOrEmpty(_editor.Text))
                Clipboard.SetText(_editor.Text);
        };

        controls.Children.Add(_wrapToggle);
        controls.Children.Add(_copyBtn);
        DockPanel.SetDock(controls, Dock.Right);
        footer.Children.Add(controls);
        footer.Children.Add(_footerText);

        var footerBorder = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer
        };
        footerBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");
        footerBorder.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        DockPanel.SetDock(footerBorder, Dock.Bottom);

        _editor = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            FontFamily = new FontFamily("Cascadia Code, Consolas, Courier New"),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(16, 12, 16, 12),
            Background = Brushes.Transparent
        };
        _editor.SetResourceReference(TextBox.ForegroundProperty, "ForegroundPrimaryBrush");

        layout.Children.Add(footerBorder);
        layout.Children.Add(_editor);
        Content = layout;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _editor.Text = "Loading...";
        try
        {
            var result = await Task.Run(() => _textService.ReadTextFile(fileInfo.FullPath), ct);
            if (ct.IsCancellationRequested) return;

            if (result.AppearsBinary)
            {
                _editor.Text = "[This file appears to contain binary data and cannot be displayed cleanly as text.]";
                _footerText.Text = fileInfo.FormattedSize;
                return;
            }

            _editor.Text = result.Content;
            _editor.ScrollToHome();

            string lang = fileInfo.SyntaxLanguage ?? "Plain Text";
            string trunc = result.IsTruncated ? " (showing first 512 KB)" : "";
            _footerText.Text = $"{lang} • {result.LineCount:N0} lines{trunc}";
            MetadataUpdated?.Invoke($"{lang} • {result.LineCount:N0} lines • {fileInfo.FormattedSize}");
            PreferredSizeAvailable?.Invoke(new Size(840, 620));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _editor.Text = $"Unable to read file: {ex.Message}";
        }
    }

    public void Dispose() { }
}
