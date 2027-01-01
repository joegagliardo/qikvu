using System.IO;
using System.Windows;
using System.Windows.Controls;
using QikVu.Core.Models;

namespace QikVu.App.Controls;

public sealed class FileInfoPreviewControl : UserControl, IPreviewControl
{
    private readonly StackPanel _panel = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(32),
        MaxWidth = 500
    };

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public FileInfoPreviewControl()
    {
        Content = _panel;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        _panel.Children.Clear();

        string badge = fileInfo.IsDirectory ? "📁" : "📄";
        _panel.Children.Add(new TextBlock
        {
            Text = badge,
            FontSize = 64,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12)
        });

        var title = new TextBlock
        {
            Text = fileInfo.FileName,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundPrimaryBrush");
        _panel.Children.Add(title);

        string details;
        if (fileInfo.IsDirectory)
        {
            int itemCount = await Task.Run(() =>
            {
                try { return Directory.EnumerateFileSystemEntries(fileInfo.FullPath).Take(10000).Count(); }
                catch { return -1; }
            }, ct);
            details = itemCount >= 0 ? $"Folder • {itemCount:N0} items" : "Folder";
        }
        else
        {
            details = $"{fileInfo.ContentTypeLabel} • {fileInfo.FormattedSize}";
        }

        AddMetaLine(details);
        AddMetaLine($"Modified: {fileInfo.ModifiedUtc.ToLocalTime():yyyy-MM-dd HH:mm}");
        AddMetaLine($"Created: {fileInfo.CreatedUtc.ToLocalTime():yyyy-MM-dd HH:mm}");
        AddMetaLine(fileInfo.FullPath);

        MetadataUpdated?.Invoke(details);
        PreferredSizeAvailable?.Invoke(new Size(520, 360));
    }

    private void AddMetaLine(string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 13,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2)
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
        _panel.Children.Add(tb);
    }

    public void Dispose() { }
}
