using System.IO.Compression;
using QikVu.Core.Models;

namespace QikVu.Core.Services;

public sealed class ArchivePreviewService
{
    public ArchiveSummary InspectZip(string archivePath, int maxEntries = 2000)
    {
        if (string.IsNullOrWhiteSpace(archivePath)) throw new ArgumentException("Archive path cannot be empty.", nameof(archivePath));

        using var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false);

        int totalFiles = 0;
        int totalFolders = 0;
        long totalUncompressed = 0;
        long totalCompressed = 0;

        var items = new List<ArchiveEntryInfo>();
        bool truncated = false;

        foreach (var entry in zip.Entries)
        {
            bool isDir = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
            if (isDir)
            {
                totalFolders++;
            }
            else
            {
                totalFiles++;
                totalUncompressed += entry.Length;
                totalCompressed += entry.CompressedLength;
            }

            if (items.Count < maxEntries)
            {
                items.Add(new ArchiveEntryInfo
                {
                    FullName = entry.FullName,
                    Name = isDir ? entry.FullName.TrimEnd('/', '\\') : entry.Name,
                    IsDirectory = isDir,
                    UncompressedSize = entry.Length,
                    CompressedSize = entry.CompressedLength,
                    LastModified = entry.LastWriteTime
                });
            }
            else
            {
                truncated = true;
            }
        }

        items.Sort((a, b) =>
        {
            if (a.IsDirectory != b.IsDirectory)
                return a.IsDirectory ? -1 : 1;
            return StringComparer.OrdinalIgnoreCase.Compare(a.FullName, b.FullName);
        });

        return new ArchiveSummary
        {
            TotalFiles = totalFiles,
            TotalFolders = totalFolders,
            TotalUncompressedBytes = totalUncompressed,
            TotalCompressedBytes = totalCompressed,
            Entries = items,
            IsTruncated = truncated
        };
    }
}
