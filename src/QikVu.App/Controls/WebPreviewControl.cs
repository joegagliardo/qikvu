using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using QikVu.App.Native;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Controls;

public sealed class WebPreviewControl : UserControl, IPreviewControl
{
    private readonly TextPreviewService _textService = new();
    private readonly DockPanel _layout = new();
    private readonly Grid _contentHost = new();
    private readonly StackPanel _modeBar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 6, 12, 6) };
    private readonly Button _renderedBtn;
    private readonly Button _sourceBtn;
    private readonly Border _modeBarBorder;
    private readonly TextBox _rawSourceBox;
    private readonly TextBlock _fallbackMsg;

    private WebView2? _webView;
    private string? _rawText;
    private bool _showingSource;

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public WebPreviewControl()
    {
        _renderedBtn = new Button { Content = "Rendered", Margin = new Thickness(0, 0, 6, 0) };
        _renderedBtn.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        _renderedBtn.Click += (_, _) => SwitchMode(showSource: false);

        _sourceBtn = new Button { Content = "Source" };
        _sourceBtn.SetResourceReference(FrameworkElement.StyleProperty, "SecondaryButtonStyle");
        _sourceBtn.Click += (_, _) => SwitchMode(showSource: true);

        _modeBar.Children.Add(_renderedBtn);
        _modeBar.Children.Add(_sourceBtn);

        _modeBarBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = _modeBar,
            Visibility = Visibility.Collapsed
        };
        _modeBarBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrushSubtle");
        _modeBarBorder.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        DockPanel.SetDock(_modeBarBorder, Dock.Top);

        _rawSourceBox = new TextBox
        {
            IsReadOnly = true,
            FontFamily = new FontFamily("Cascadia Code, Consolas"),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(16, 12, 16, 12),
            Background = Brushes.Transparent,
            Visibility = Visibility.Collapsed
        };
        _rawSourceBox.SetResourceReference(TextBox.ForegroundProperty, "ForegroundPrimaryBrush");

        _fallbackMsg = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(32),
            FontSize = 13.5,
            Visibility = Visibility.Collapsed
        };
        _fallbackMsg.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        _contentHost.Children.Add(_rawSourceBox);
        _contentHost.Children.Add(_fallbackMsg);
        _layout.Children.Add(_modeBarBorder);
        _layout.Children.Add(_contentHost);
        Content = _layout;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _showingSource = false;
        _rawText = null;
        _fallbackMsg.Visibility = Visibility.Collapsed;
        _rawSourceBox.Visibility = Visibility.Collapsed;

        bool canToggleSource = fileInfo.Kind is PreviewKind.Markdown or PreviewKind.Html or PreviewKind.SvgImage;
        _modeBarBorder.Visibility = canToggleSource ? Visibility.Visible : Visibility.Collapsed;
        UpdateToggleStyles();

        MetadataUpdated?.Invoke($"{fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}");
        PreferredSizeAvailable?.Invoke(fileInfo.Kind == PreviewKind.Pdf ? new Size(860, 780) : new Size(880, 660));

        if (canToggleSource)
        {
            var textRes = await Task.Run(() => _textService.ReadTextFile(fileInfo.FullPath), ct);
            if (ct.IsCancellationRequested) return;
            _rawText = textRes.Content;
            _rawSourceBox.Text = _rawText;
        }

        await EnsureWebViewAndRenderAsync(fileInfo, ct);
    }

    private async Task EnsureWebViewAndRenderAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        try
        {
            if (_webView is null)
            {
                string userData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "QikVu", "WebView2Cache");
                Directory.CreateDirectory(userData);

                var env = await CoreWebView2Environment.CreateAsync(null, userData);
                if (ct.IsCancellationRequested) return;

                _webView = new WebView2();
                _contentHost.Children.Insert(0, _webView);
                await _webView.EnsureCoreWebView2Async(env);
                if (ct.IsCancellationRequested) return;

                _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            }

            _webView.Visibility = Visibility.Visible;

            if (fileInfo.Kind == PreviewKind.Markdown)
            {
                string html = _textService.RenderMarkdownToHtmlDocument(_rawText ?? string.Empty, ThemeManager.IsDarkThemeActive);
                _webView.NavigateToString(html);
            }
            else
            {
                _webView.Source = new Uri(fileInfo.FullPath);
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (_rawText is not null) SwitchMode(showSource: true);
            else
            {
                _fallbackMsg.Text = "Microsoft Edge WebView2 Runtime is required to render PDF files inline.\nClick \"Open With\" above to view this file in your default app.";
                _fallbackMsg.Visibility = Visibility.Visible;
            }
        }
    }

    private void SwitchMode(bool showSource)
    {
        _showingSource = showSource;
        UpdateToggleStyles();
        if (_webView is not null) _webView.Visibility = showSource ? Visibility.Collapsed : Visibility.Visible;
        _rawSourceBox.Visibility = showSource ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateToggleStyles()
    {
        _renderedBtn.SetResourceReference(FrameworkElement.StyleProperty, _showingSource ? "SecondaryButtonStyle" : "AccentButtonStyle");
        _sourceBtn.SetResourceReference(FrameworkElement.StyleProperty, _showingSource ? "AccentButtonStyle" : "SecondaryButtonStyle");
    }

    public void Dispose() { _webView?.Dispose(); _webView = null; }
}
