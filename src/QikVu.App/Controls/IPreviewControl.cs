using System.Windows;
using QikVu.Core.Models;

namespace QikVu.App.Controls;

public interface IPreviewControl : IDisposable
{
    event Action<string>? MetadataUpdated;
    event Action<Size>? PreferredSizeAvailable;

    Task LoadAsync(FilePreviewInfo fileInfo, CancellationToken cancellationToken);
}
