using QikVu.Core.Models;
using QikVu.Core.Services;
using Xunit;

namespace QikVu.Core.Tests;

public sealed class FileTypeRegistryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileTypeRegistry _registry = new();

    public FileTypeRegistryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QikVu_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    private string CreateFile(string name, string content = "sample")
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Theory]
    [InlineData("photo.png", PreviewKind.Image)]
    [InlineData("photo.JPEG", PreviewKind.Image)]
    [InlineData("anim.webp", PreviewKind.Image)]
    [InlineData("icon.ico", PreviewKind.Image)]
    [InlineData("vector.svg", PreviewKind.SvgImage)]
    [InlineData("notes.md", PreviewKind.Markdown)]
    [InlineData("page.html", PreviewKind.Html)]
    [InlineData("data.csv", PreviewKind.Csv)]
    [InlineData("data.tsv", PreviewKind.Csv)]
    [InlineData("doc.pdf", PreviewKind.Pdf)]
    [InlineData("clip.mp4", PreviewKind.Video)]
    [InlineData("track.mp3", PreviewKind.Audio)]
    [InlineData("bundle.zip", PreviewKind.Archive)]
    [InlineData("Roboto.ttf", PreviewKind.Font)]
    [InlineData("Program.cs", PreviewKind.Code)]
    [InlineData("script.py", PreviewKind.Code)]
    [InlineData("readme.txt", PreviewKind.Text)]
    [InlineData("README", PreviewKind.Text)]
    [InlineData("Makefile", PreviewKind.Text)]
    public void Inspect_RecognizesKnownPreviewableTypes(string fileName, PreviewKind expected)
    {
        var path = CreateFile(fileName);
        var info = _registry.Inspect(path);

        Assert.Equal(expected, info.Kind);
        Assert.True(info.IsKnownPreviewable);
        Assert.True(_registry.CanPreview(path));
    }

    [Theory]
    [InlineData("app.exe")]
    [InlineData("library.dll")]
    [InlineData("raw.bin")]
    public void Inspect_UnknownBinary_ReturnsUnsupportedByDefault_AndFileInfoWhenEnabled(string fileName)
    {
        var path = CreateFile(fileName);
        var defaultSettings = new AppSettings();
        Assert.Equal(PreviewKind.Unsupported, _registry.Inspect(path, defaultSettings).Kind);
        Assert.False(_registry.CanPreview(path, defaultSettings));

        var withInfoCard = new AppSettings { ShowInfoCardForUnsupportedFiles = true };
        var info = _registry.Inspect(path, withInfoCard);
        Assert.Equal(PreviewKind.FileInfo, info.Kind);
        Assert.True(_registry.CanPreview(path, withInfoCard));
    }

    [Fact]
    public void Inspect_RespectsCategoryToggles()
    {
        var path = CreateFile("pic.png");
        var settings = new AppSettings();
        settings.EnabledCategories.Images = false;

        Assert.Equal(PreviewKind.Unsupported, _registry.Inspect(path, settings).Kind);
        Assert.False(_registry.CanPreview(path, settings));
    }

    [Fact]
    public void Inspect_Folder_RespectsShowInfoCardSetting()
    {
        var sub = Path.Combine(_tempDir, "SubFolder");
        Directory.CreateDirectory(sub);

        Assert.Equal(PreviewKind.Unsupported, _registry.Inspect(sub, new AppSettings()).Kind);
        Assert.Equal(PreviewKind.FolderInfo, _registry.Inspect(sub, new AppSettings { ShowInfoCardForUnsupportedFiles = true }).Kind);
    }

    [Fact]
    public void Inspect_FolderWithImages_ReturnsImageGallery()
    {
        var imgFolder = Path.Combine(_tempDir, "Photos");
        Directory.CreateDirectory(imgFolder);
        File.WriteAllText(Path.Combine(imgFolder, "img10.png"), "fake");
        File.WriteAllText(Path.Combine(imgFolder, "img2.jpg"), "fake");
        File.WriteAllText(Path.Combine(imgFolder, "notes.txt"), "fake");

        var info = _registry.Inspect(imgFolder, new AppSettings());
        Assert.Equal(PreviewKind.ImageGallery, info.Kind);
        Assert.True(info.IsDirectory);

        var nav = new FolderNavigationService(_registry);
        var images = nav.GetImagesInDirectory(imgFolder);
        Assert.Equal(2, images.Count);
        Assert.Equal("img2.jpg", Path.GetFileName(images[0]));
        Assert.Equal("img10.png", Path.GetFileName(images[1]));
    }

    [Fact]
    public void CreateImageGalleryInfo_PreservesSelectedImagePaths()
    {
        var p1 = CreateFile("a.png");
        var p2 = CreateFile("b.webp");

        var info = FileTypeRegistry.CreateImageGalleryInfo(new[] { p1, p2 });
        Assert.Equal(PreviewKind.ImageGallery, info.Kind);
        Assert.Equal("2 Selected Images", info.FileName);
        Assert.NotNull(info.GalleryImagePaths);
        Assert.Equal(2, info.GalleryImagePaths!.Count);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
