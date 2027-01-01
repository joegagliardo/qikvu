using System.IO.Compression;
using QikVu.Core.Services;
using Xunit;

namespace QikVu.Core.Tests;

public sealed class ArchiveAndNavigationTests : IDisposable
{
    private readonly string _tempDir;

    public ArchiveAndNavigationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QikVu_NavTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ArchivePreviewService_InspectsZipEntriesAndSizes()
    {
        string zipPath = Path.Combine(_tempDir, "sample.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            zip.CreateEntry("docs/");
            var e1 = zip.CreateEntry("docs/readme.txt");
            using (var sw = new StreamWriter(e1.Open())) sw.Write(new string('X', 1000));
            var e2 = zip.CreateEntry("app.json");
            using (var sw = new StreamWriter(e2.Open())) sw.Write("{\"ok\":true}");
        }

        var svc = new ArchivePreviewService();
        var summary = svc.InspectZip(zipPath);

        Assert.Equal(2, summary.TotalFiles);
        Assert.Equal(1, summary.TotalFolders);
        Assert.True(summary.TotalUncompressedBytes > 1000);
        Assert.True(summary.Entries[0].IsDirectory); // Folders sorted first
        Assert.True(summary.CompressionRatioPercent > 0);
    }

    [Fact]
    public void FolderNavigationService_SortsNaturallyLikeWindowsExplorer()
    {
        var files = new[] { "img10.png", "img2.png", "img1.png", "notes.txt", "ignored.exe" };
        foreach (var f in files) File.WriteAllText(Path.Combine(_tempDir, f), "x");

        var nav = new FolderNavigationService();
        var all = nav.GetSiblingPreviewableFiles(Path.Combine(_tempDir, "img2.png"));
        Assert.Equal(new[] { "img1.png", "img2.png", "img10.png", "notes.txt" }, all.Select(Path.GetFileName).ToArray());

        var imgs = nav.GetSiblingPreviewableFiles(Path.Combine(_tempDir, "img2.png"), imagesOnly: true);
        Assert.Equal(new[] { "img1.png", "img2.png", "img10.png" }, imgs.Select(Path.GetFileName).ToArray());

        var next = nav.GetAdjacentFile(Path.Combine(_tempDir, "img10.png"), +1, imagesOnly: true);
        Assert.Equal("img1.png", Path.GetFileName(next)); // Wraps around cleanly

        var prev = nav.GetAdjacentFile(Path.Combine(_tempDir, "img1.png"), -1, imagesOnly: true);
        Assert.Equal("img10.png", Path.GetFileName(prev));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
