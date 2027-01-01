using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Controls;

public sealed class ArchivePreviewControl : UserControl, IPreviewControl
{
    private readonly ArchivePreviewService _archiveService = new();
    private readonly TextBlock _summaryText;
    private readonly TextBox _filterBox;
    private readonly DataGrid _grid;
    private IReadOnlyList<ArchiveEntryInfo> _allEntries = Array.Empty<ArchiveEntryInfo>();

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public ArchivePreviewControl()
    {
        var layout = new DockPanel();

        var topBar = new DockPanel { Margin = new Thickness(14, 10, 14, 10) };
        _summaryText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 };
        _summaryText.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");

        _filterBox = new TextBox
        {
            Width = 220,
            ToolTip = "Filter files in archive..."
        };
        _filterBox.SetResourceReference(FrameworkElement.StyleProperty, "ModernTextBoxStyle");
        _filterBox.TextChanged += (_, _) => ApplyFilter();

        DockPanel.SetDock(_filterBox, Dock.Right);
        topBar.Children.Add(_filterBox);
        topBar.Children.Add(_summaryText);
        DockPanel.SetDock(topBar, Dock.Top);

        _grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            FontSize = 12.5
        };
        _grid.SetResourceReference(DataGrid.ForegroundProperty, "ForegroundPrimaryBrush");
        _grid.SetResourceReference(DataGrid.RowBackgroundProperty, "SurfaceBrush");
        _grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "AlternatingRowBrush");
        _grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "BorderBrushSubtle");

        _grid.Columns.Add(new DataGridTextColumn { Header = "Path", Binding = new Binding(nameof(ArchiveEntryInfo.FullName)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Size", Binding = new Binding(nameof(ArchiveEntryInfo.FormattedSize)), Width = 100 });
        _grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Modified",
            Binding = new Binding(nameof(ArchiveEntryInfo.LastModified)) { StringFormat = "yyyy-MM-dd HH:mm" },
            Width = 140
        });

        layout.Children.Add(topBar);
        layout.Children.Add(_grid);
        Content = layout;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        try
        {
            var summary = await Task.Run(() => _archiveService.InspectZip(fileInfo.FullPath), ct);
            if (ct.IsCancellationRequested) return;

            _allEntries = summary.Entries;
            _summaryText.Text = $"{summary.TotalFiles:N0} files, {summary.TotalFolders:N0} folders • " +
                                $"{FilePreviewInfo.FormatBytes(summary.TotalUncompressedBytes)} uncompressed " +
                                $"({summary.CompressionRatioPercent:0.#}% saved)";
            ApplyFilter();

            MetadataUpdated?.Invoke($"{summary.TotalFiles:N0} files • {fileInfo.FormattedSize}");
            PreferredSizeAvailable?.Invoke(new Size(820, 560));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _summaryText.Text = $"Unable to inspect archive: {ex.Message}";
        }
    }

    private void ApplyFilter()
    {
        string q = _filterBox.Text.Trim();
        _grid.ItemsSource = string.IsNullOrEmpty(q)
            ? _allEntries
            : _allEntries.Where(e => e.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public void Dispose() { }
}
