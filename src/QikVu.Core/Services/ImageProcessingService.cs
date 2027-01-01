using QikVu.Core.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Qoi;
using SixLabors.ImageSharp.Formats.Tga;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Tiff.Constants;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;

namespace QikVu.Core.Services;

public sealed class ImageProcessingService
{
    private static readonly IReadOnlyList<ImageFormatDescriptor> ExportFormats = new[]
    {
        new ImageFormatDescriptor(ImageExportFormat.Png,  "PNG",  ".png",  new[] { ".png" },          false, false, true,  "Lossless with full transparency"),
        new ImageFormatDescriptor(ImageExportFormat.Jpeg, "JPEG", ".jpg",  new[] { ".jpg", ".jpeg" }, true,  false, false, "Best for photos, adjustable quality"),
        new ImageFormatDescriptor(ImageExportFormat.WebP, "WebP", ".webp", new[] { ".webp" },         true,  true,  true,  "Modern web format, smaller files"),
        new ImageFormatDescriptor(ImageExportFormat.Bmp,  "BMP",  ".bmp",  new[] { ".bmp" },          false, false, false, "Uncompressed Windows bitmap"),
        new ImageFormatDescriptor(ImageExportFormat.Tiff, "TIFF", ".tiff", new[] { ".tiff", ".tif" }, false, false, true,  "Lossless archival & print format"),
        new ImageFormatDescriptor(ImageExportFormat.Gif,  "GIF",  ".gif",  new[] { ".gif" },          false, false, true,  "256-color palette image"),
        new ImageFormatDescriptor(ImageExportFormat.Ico,  "ICO",  ".ico",  new[] { ".ico" },          false, false, true,  "Windows icon (up to 256×256)"),
        new ImageFormatDescriptor(ImageExportFormat.Tga,  "TGA",  ".tga",  new[] { ".tga" },          false, false, true,  "Targa graphics format"),
        new ImageFormatDescriptor(ImageExportFormat.Qoi,  "QOI",  ".qoi",  new[] { ".qoi" },          false, false, true,  "Quite OK Image (fast lossless)")
    };

    public static IReadOnlyList<ImageFormatDescriptor> GetSupportedExportFormats() => ExportFormats;

    public static ImageFormatDescriptor GetFormatDescriptor(ImageExportFormat format) =>
        ExportFormats.First(f => f.Format == format);

    public static ImageExportFormat GuessFormatFromExtension(string extension) =>
        extension.Trim().ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" or ".jpe" => ImageExportFormat.Jpeg,
            ".webp" => ImageExportFormat.WebP,
            ".bmp" or ".dib" => ImageExportFormat.Bmp,
            ".tif" or ".tiff" => ImageExportFormat.Tiff,
            ".gif" => ImageExportFormat.Gif,
            ".ico" => ImageExportFormat.Ico,
            ".tga" => ImageExportFormat.Tga,
            ".qoi" => ImageExportFormat.Qoi,
            _ => ImageExportFormat.Png
        };

    public Image<Rgba32> LoadImage(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        if (Path.GetExtension(filePath).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            var ico = IcoCodec.TryLoadIcoFile(filePath);
            if (ico is not null) return ico;
        }

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var image = Image.Load<Rgba32>(stream);
        image.Mutate(ctx => ctx.AutoOrient());
        return image;
    }

    public ImageMetadataInfo ReadMetadata(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        long fileSize = File.Exists(filePath) ? new FileInfo(filePath).Length : 0;

        if (Path.GetExtension(filePath).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            using var ico = IcoCodec.TryLoadIcoFile(filePath);
            if (ico is not null)
            {
                return new ImageMetadataInfo
                {
                    Width = ico.Width, Height = ico.Height, FormatName = "ICO",
                    BitsPerPixel = 32, FrameCount = 1, FileSizeBytes = fileSize
                };
            }
        }

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var info = Image.Identify(stream) ?? throw new InvalidDataException($"Unable to identify image: {filePath}");

        var formatName = info.Metadata.DecodedImageFormat?.Name?.ToUpperInvariant()
                         ?? Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
        return new ImageMetadataInfo
        {
            Width = info.Width,
            Height = info.Height,
            FormatName = formatName,
            BitsPerPixel = info.PixelType.BitsPerPixel,
            FrameCount = info.FrameMetadataCollection.Count,
            HorizontalDpi = Math.Round(info.Metadata.HorizontalResolution > 0 ? info.Metadata.HorizontalResolution : 96, 1),
            VerticalDpi = Math.Round(info.Metadata.VerticalResolution > 0 ? info.Metadata.VerticalResolution : 96, 1),
            FileSizeBytes = fileSize
        };
    }

    public Image<Rgba32> Resize(Image<Rgba32> source, ImageResizeOptions options)
    {
        int w = Math.Clamp(options.Width, 1, 32768);
        int h = Math.Clamp(options.Height, 1, 32768);
        var clone = source.Clone();
        if (clone.Width == w && clone.Height == h) return clone;

        clone.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(w, h),
            Mode = ResizeMode.Stretch,
            Sampler = GetResampler(options.Algorithm)
        }));
        return clone;
    }

    public Image<Rgba32> Rotate90(Image<Rgba32> source, bool clockwise)
    {
        var clone = source.Clone();
        clone.Mutate(ctx => ctx.Rotate(clockwise ? RotateMode.Rotate90 : RotateMode.Rotate270));
        return clone;
    }

    public Image<Rgba32> Flip(Image<Rgba32> source, bool horizontal)
    {
        var clone = source.Clone();
        clone.Mutate(ctx => ctx.Flip(horizontal ? FlipMode.Horizontal : FlipMode.Vertical));
        return clone;
    }

    public void ExportToFile(Image<Rgba32> source, string destinationPath, ImageExportOptions options)
    {
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        using var ms = new MemoryStream();
        ExportToStream(source, ms, options);
        File.WriteAllBytes(destinationPath, ms.ToArray());
    }

    public long EstimateExportSizeBytes(Image<Rgba32> source, ImageExportOptions options)
    {
        using var ms = new MemoryStream();
        ExportToStream(source, ms, options);
        return ms.Length;
    }

    public byte[] EncodeToPngBytes(Image<Rgba32> source)
    {
        using var ms = new MemoryStream();
        source.SaveAsPng(ms, new PngEncoder { CompressionLevel = PngCompressionLevel.BestSpeed });
        return ms.ToArray();
    }

    public void ExportToStream(Image<Rgba32> source, Stream output, ImageExportOptions options)
    {
        Image<Rgba32> working = source;
        bool ownsWorking = false;

        try
        {
            if (options.TargetWidth is int tw && options.TargetHeight is int th
                && (tw != source.Width || th != source.Height))
            {
                working = Resize(source, new ImageResizeOptions
                {
                    Width = tw, Height = th, LockAspectRatio = false, Algorithm = options.ResampleAlgorithm
                });
                ownsWorking = true;
            }

            if (options.Format == ImageExportFormat.Ico)
            {
                IcoCodec.WriteIco(working, output, options.IcoMultiSize, GetResampler(options.ResampleAlgorithm));
                return;
            }

            if (!GetFormatDescriptor(options.Format).SupportsTransparency)
            {
                var flattened = FlattenAlpha(working, ParseHexColor(options.BackgroundHex));
                if (ownsWorking) working.Dispose();
                working = flattened;
                ownsWorking = true;
            }

            working.Save(output, CreateEncoder(options));
        }
        finally
        {
            if (ownsWorking) working.Dispose();
        }
    }

    private static IResampler GetResampler(ResampleAlgorithm algorithm) => algorithm switch
    {
        ResampleAlgorithm.Bicubic => KnownResamplers.Bicubic,
        ResampleAlgorithm.MitchellNetravali => KnownResamplers.MitchellNetravali,
        ResampleAlgorithm.Bilinear => KnownResamplers.Triangle,
        ResampleAlgorithm.NearestNeighbor => KnownResamplers.NearestNeighbor,
        _ => KnownResamplers.Lanczos3
    };

    private static IImageEncoder CreateEncoder(ImageExportOptions options)
    {
        int q = Math.Clamp(options.Quality, 1, 100);
        return options.Format switch
        {
            ImageExportFormat.Png => new PngEncoder
            {
                CompressionLevel = (PngCompressionLevel)Math.Clamp(options.PngCompressionLevel, 0, 9),
                ColorType = PngColorType.RgbWithAlpha
            },
            ImageExportFormat.Jpeg => new JpegEncoder { Quality = q },
            ImageExportFormat.WebP => new WebpEncoder
            {
                FileFormat = options.Lossless ? WebpFileFormatType.Lossless : WebpFileFormatType.Lossy,
                Quality = q
            },
            ImageExportFormat.Bmp => new BmpEncoder { BitsPerPixel = BmpBitsPerPixel.Pixel24 },
            ImageExportFormat.Tiff => new TiffEncoder { Compression = TiffCompression.Deflate },
            ImageExportFormat.Gif => new GifEncoder(),
            ImageExportFormat.Tga => new TgaEncoder { BitsPerPixel = TgaBitsPerPixel.Pixel32 },
            ImageExportFormat.Qoi => new QoiEncoder(),
            _ => new PngEncoder()
        };
    }

    private static Image<Rgba32> FlattenAlpha(Image<Rgba32> source, Rgba32 bg)
    {
        var canvas = new Image<Rgba32>(source.Width, source.Height, bg);
        canvas.Mutate(ctx => ctx.DrawImage(source, 1.0f));
        return canvas;
    }

    private static Rgba32 ParseHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return Color.White.ToPixel<Rgba32>();
        try { return Color.ParseHex(hex.Trim()).ToPixel<Rgba32>(); }
        catch { return Color.White.ToPixel<Rgba32>(); }
    }
}
