using QikVu.Core.Models;
using QikVu.Core.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace QikVu.Core.Tests;

public sealed class ImageProcessingServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ImageProcessingService _service = new();

    public ImageProcessingServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QikVu_ImgTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    private static Image<Rgba32> CreateTestImage(int width, int height)
    {
        var img = new Image<Rgba32>(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte r = (byte)(x * 255 / Math.Max(1, width - 1));
                byte g = (byte)(y * 255 / Math.Max(1, height - 1));
                byte b = 180;
                byte a = (x < width / 4 && y < height / 4) ? (byte)0 : (byte)255;
                img[x, y] = new Rgba32(r, g, b, a);
            }
        }
        return img;
    }

    [Fact]
    public void ComputeAspectConstrained_PreservesAspectRatio()
    {
        var (w1, h1) = ImageResizeOptions.ComputeAspectConstrained(1920, 1080, 960, null);
        Assert.Equal((960, 540), (w1, h1));

        var (w2, h2) = ImageResizeOptions.ComputeAspectConstrained(1920, 1080, null, 270);
        Assert.Equal((480, 270), (w2, h2));
    }

    [Theory]
    [InlineData(ResampleAlgorithm.Lanczos3)]
    [InlineData(ResampleAlgorithm.Bicubic)]
    [InlineData(ResampleAlgorithm.MitchellNetravali)]
    [InlineData(ResampleAlgorithm.Bilinear)]
    [InlineData(ResampleAlgorithm.NearestNeighbor)]
    public void Resize_ProducesExactRequestedDimensions(ResampleAlgorithm algorithm)
    {
        using var src = CreateTestImage(400, 200);
        using var resized = _service.Resize(src, new ImageResizeOptions
        {
            Width = 150,
            Height = 75,
            Algorithm = algorithm
        });

        Assert.Equal(150, resized.Width);
        Assert.Equal(75, resized.Height);
    }

    [Fact]
    public void RotateAndFlip_TransformsImageCorrectly()
    {
        using var src = CreateTestImage(120, 60);
        using var rotated = _service.Rotate90(src, clockwise: true);
        Assert.Equal(60, rotated.Width);
        Assert.Equal(120, rotated.Height);

        using var flipped = _service.Flip(src, horizontal: true);
        Assert.Equal(120, flipped.Width);
        Assert.Equal(60, flipped.Height);
    }

    [Theory]
    [InlineData(ImageExportFormat.Png, ".png")]
    [InlineData(ImageExportFormat.Jpeg, ".jpg")]
    [InlineData(ImageExportFormat.WebP, ".webp")]
    [InlineData(ImageExportFormat.Bmp, ".bmp")]
    [InlineData(ImageExportFormat.Tiff, ".tiff")]
    [InlineData(ImageExportFormat.Gif, ".gif")]
    [InlineData(ImageExportFormat.Ico, ".ico")]
    [InlineData(ImageExportFormat.Tga, ".tga")]
    [InlineData(ImageExportFormat.Qoi, ".qoi")]
    public void ExportToFile_AllSupportedFormats_ProduceValidLoadableImages(ImageExportFormat format, string ext)
    {
        using var src = CreateTestImage(320, 180);
        string outPath = Path.Combine(_tempDir, $"exported_{format}{ext}");
        var options = new ImageExportOptions
        {
            Format = format,
            Quality = 85,
            BackgroundHex = "#FFFFFF",
            IcoMultiSize = true
        };

        long estimated = _service.EstimateExportSizeBytes(src, options);
        _service.ExportToFile(src, outPath, options);

        Assert.True(File.Exists(outPath));
        long actualSize = new FileInfo(outPath).Length;
        Assert.True(actualSize > 0);
        Assert.Equal(estimated, actualSize);

        using var reloaded = _service.LoadImage(outPath);
        if (format == ImageExportFormat.Ico)
        {
            Assert.True(reloaded.Width <= 256 && reloaded.Height <= 256);
        }
        else
        {
            Assert.Equal(320, reloaded.Width);
            Assert.Equal(180, reloaded.Height);
        }

        // Verify alpha was flattened onto white background for JPEG
        if (format == ImageExportFormat.Jpeg)
        {
            var topLeft = reloaded[2, 2];
            Assert.True(topLeft.R > 240 && topLeft.G > 240 && topLeft.B > 240);
        }
    }

    [Fact]
    public void ExportToFile_WithResizeOnExport_WritesTargetDimensions()
    {
        using var src = CreateTestImage(640, 480);
        string outPath = Path.Combine(_tempDir, "resized_export.webp");
        _service.ExportToFile(src, outPath, new ImageExportOptions
        {
            Format = ImageExportFormat.WebP,
            Lossless = true,
            TargetWidth = 160,
            TargetHeight = 120
        });

        var meta = _service.ReadMetadata(outPath);
        Assert.Equal(160, meta.Width);
        Assert.Equal(120, meta.Height);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
