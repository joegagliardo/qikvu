using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QikVu.Core.Models;
using QikVu.Core.Services;

namespace QikVu.App.Controls;

public sealed class CsvPreviewControl : UserControl, IPreviewControl
{
    private readonly TextPreviewService _textService = new();
    private readonly DataGrid _grid;
    private readonly TextBlock _banner;

    public event Action<string>? MetadataUpdated;
    public event Action<Size>? PreferredSizeAvailable;

    public CsvPreviewControl()
    {
        var layout = new DockPanel();

        _banner = new TextBlock
        {
            Padding = new Thickness(14, 7, 14, 7),
            FontSize = 12,
            Visibility = Visibility.Collapsed
        };
        _banner.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundSecondaryBrush");
        _banner.SetResourceReference(TextBlock.BackgroundProperty, "SurfaceBrush");
        DockPanel.SetDock(_banner, Dock.Bottom);

        _grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            GridLinesVisibility = DataGridGridLinesVisibility.All,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            RowHeaderWidth = 0,
            FontSize = 12.5,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent
        };
        _grid.SetResourceReference(DataGrid.ForegroundProperty, "ForegroundPrimaryBrush");
        _grid.SetResourceReference(DataGrid.RowBackgroundProperty, "SurfaceBrush");
        _grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "AlternatingRowBrush");
        _grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "BorderBrushSubtle");
        _grid.SetResourceReference(DataGrid.VerticalGridLinesBrushProperty, "BorderBrushSubtle");

        layout.Children.Add(_banner);
        layout.Children.Add(_grid);
        Content = layout;
    }

    public async Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken ct)
    {
        try
        {
            var result = await Task.Run(() => _textService.ParseDelimitedFile(fileInfo.FullPath), ct);
            if (ct.IsCancellationRequested) return;

            var table = new DataTable();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < result.Headers.Count; i++)
            {
                string colName = result.Headers[i];
                string unique = colName;
                int suffix = 2;
                while (!usedNames.Add(unique)) unique = $"{colName} ({suffix++})";
                table.Columns.Add(unique, typeof(string));
            }

            foreach (var row in result.Rows)
            {
                var dr = table.NewRow();
                for (int c = 0; c < table.Columns.Count && c < row.Count; c++)
                    dr[c] = row[c];
                table.Rows.Add(dr);
            }

            _grid.ItemsSource = table.DefaultView;
            MetadataUpdated?.Invoke($"{result.Rows.Count:N0} rows × {result.Headers.Count} columns • {fileInfo.FormattedSize}");
            PreferredSizeAvailable?.Invoke(new Size(900, 620));

            if (result.IsTruncated)
            {
                _banner.Text = "Showing first 3,000 rows for instant preview.";
                _banner.Visibility = Visibility.Visible;
            }
            else
            {
                _banner.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _banner.Text = $"Unable to read table: {ex.Message}";
            _banner.Visibility = Visibility.Visible;
        }
    }

    public void Dispose() { }
}
