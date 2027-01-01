using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QikVu.Core.Models;

namespace QikVu.App.Controls;

public sealed class FontPreviewControl : UserControl, IPreviewControl
{
    private readonly StackPanel _panel = new() { Margin = new Thickness(28) };

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public FontPreviewControl()
    {
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _panel
        };
    }

    public Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _panel.Children.Clear();
        try
        {
            var dirUri = new Uri(Path.GetDirectoryName(fileInfo.FullPath) + Path.DirectorySeparatorChar);
            var families = Fonts.GetFontFamilies(dirUri, "./" + fileInfo.FileName);
            var family = families.FirstOrDefault() ?? new FontFamily("Segoe UI");

            string familyName = family.FamilyNames.Values.FirstOrDefault() ?? Path.GetFileNameWithoutExtension(fileInfo.FileName);

            var header = new TextBlock { Text = familyName, FontFamily = family, FontSize = 36, Margin = new Thickness(0, 0, 0, 12) };
            header.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");
            _panel.Children.Add(header);

            var charset = new TextBlock
            {
                Text = "ABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz\n0123456789 !@#$%^&*()[]{}",
                FontFamily = family,
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 20)
            };
            charset.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
            _panel.Children.Add(charset);

            int[] sizes = { 13, 18, 24, 32, 42 };
            foreach (int pt in sizes)
            {
                var sample = new TextBlock
                {
                    Text = $"{pt}pt — The quick brown fox jumps over the lazy dog.",
                    FontFamily = family,
                    FontSize = pt,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8)
                };
                sample.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");
                _panel.Children.Add(sample);
            }

            MetadataUpdated?.Invoke($"{familyName} • {fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}");
            PreferredSizeAvailable?.Invoke(new Size(760, 560));
        }
        catch (Exception ex)
        {
            var err = new TextBlock { Text = $"Unable to preview font: {ex.Message}", FontSize = 13 };
            err.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
            _panel.Children.Add(err);
        }

        return Task.CompletedTask;
    }

    public void Dispose() { }
}
