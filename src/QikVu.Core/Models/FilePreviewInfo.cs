namespace QikVu.Core.Models;

public enum PreviewKind
{
    Unsupported = 0,
    Image = 1,
    SvgImage = 2,
    Text = 3,
    Code = 4,
    Markdown = 5,
    Html = 6,
    Csv = 7,
    Pdf = 8,
    Video = 9,
    Audio = 10,
    Archive = 11,
    Font = 12,
    FolderInfo = 13,
    FileInfo = 14,
    ImageGallery = 15
}

public sealed class FilePreviewInfo
{
    public required string FullPath { get; init; }
    public required string FileName { get; init; }
    public required string Extension { get; init; }
    public required PreviewKind Kind { get; init; }
    public bool IsDirectory { get; init; }
    public long SizeBytes { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime ModifiedUtc { get; init; }
    public string ContentTypeLabel { get; init; } = "File";
    public string? SyntaxLanguage { get; init; }
    public IReadOnlyList<string>? GalleryImagePaths { get; init; }

    public bool IsKnownPreviewable => Kind is not (PreviewKind.Unsupported or PreviewKind.FileInfo or PreviewKind.FolderInfo);

    public bool IsImage => Kind is PreviewKind.Image or PreviewKind.SvgImage;

    public string FormattedSize => FormatBytes(SizeBytes);

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "—";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int idx = 0;
        while (value >= 1024 && idx < units.Length - 1)
        {
            value /= 1024;
            idx++;
        }

        return idx == 0 ? $"{bytes} B" : $"{value:0.##} {units[idx]}";
    }
}
