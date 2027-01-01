using QikVu.Core.Services;
using Xunit;

namespace QikVu.Core.Tests;

public sealed class TextPreviewServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly TextPreviewService _service = new();

    public TextPreviewServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QikVu_TextTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ReadTextFile_RespectsMaxBytesAndDetectsTruncation()
    {
        var path = Path.Combine(_tempDir, "large.txt");
        File.WriteAllText(path, new string('A', 2000));

        var res = _service.ReadTextFile(path, maxBytes: 500);
        Assert.True(res.IsTruncated);
        Assert.False(res.AppearsBinary);
        Assert.Equal(500, res.Content.Length);
        Assert.Equal(2000, res.TotalBytes);
    }

    [Fact]
    public void ReadTextFile_DetectsBinaryData()
    {
        var path = Path.Combine(_tempDir, "bin.dat");
        File.WriteAllBytes(path, new byte[] { 0x4D, 0x5A, 0x00, 0x00, 0x00, 0x00, 0xFF });

        var res = _service.ReadTextFile(path);
        Assert.True(res.AppearsBinary);
    }

    [Fact]
    public void RenderMarkdownToHtmlDocument_RendersHeadingsAndTables()
    {
        string md = "# Hello QikVu\n\n| Col1 | Col2 |\n|---|---|\n| A | B |\n";
        string html = _service.RenderMarkdownToHtmlDocument(md, darkTheme: true);

        Assert.Contains("<h1", html);
        Assert.Contains("Hello QikVu", html);
        Assert.Contains("<table>", html);
        Assert.Contains("#1C1C1E", html);
    }

    [Fact]
    public void ParseDelimitedFile_HandlesQuotedCommasAndEscapedQuotes()
    {
        var path = Path.Combine(_tempDir, "sample.csv");
        File.WriteAllText(path, "Name,Notes,Price\n\"Smith, Alice\",\"Said \"\"Hi\"\"\",12.50\nBob,Plain,9.00\n");

        var table = _service.ParseDelimitedFile(path);
        Assert.Equal(new[] { "Name", "Notes", "Price" }, table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("Smith, Alice", table.Rows[0][0]);
        Assert.Equal("Said \"Hi\"", table.Rows[0][1]);
        Assert.Equal("12.50", table.Rows[0][2]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
