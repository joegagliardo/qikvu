namespace QikVu.Core.Models;

public sealed class ArchiveEntryInfo
{
    public required string FullName { get; init; }
    public required string Name { get; init; }
    public bool IsDirectory { get; init; }
    public long UncompressedSize { get; init; }
    public long CompressedSize { get; init; }
    public DateTimeOffset LastModified { get; init; }

    public string FormattedSize => IsDirectory ? "Folder" : FilePreviewInfo.FormatBytes(UncompressedSize);
}

public sealed class ArchiveSummary
{
    public int TotalFiles { get; init; }
    public int TotalFolders { get; init; }
    public long TotalUncompressedBytes { get; init; }
    public long TotalCompressedBytes { get; init; }
    public IReadOnlyList<ArchiveEntryInfo> Entries { get; init; } = Array.Empty<ArchiveEntryInfo>();
    public bool IsTruncated { get; init; }

    public double CompressionRatioPercent =>
        TotalUncompressedBytes <= 0
            ? 0
            : Math.Max(0, Math.Round((1.0 - (double)TotalCompressedBytes / TotalUncompressedBytes) * 100.0, 1));
}
