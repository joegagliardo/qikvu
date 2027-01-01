namespace QikVu.Core.Models;

public enum ResizeUnit
{
    Pixels = 0,
    Percent = 1
}

public enum ResampleAlgorithm
{
    Lanczos3 = 0,
    Bicubic = 1,
    MitchellNetravali = 2,
    Bilinear = 3,
    NearestNeighbor = 4
}

public enum ImageExportFormat
{
    Png = 0,
    Jpeg = 1,
    WebP = 2,
    Bmp = 3,
    Tiff = 4,
    Gif = 5,
    Ico = 6,
    Tga = 7,
    Qoi = 8
}

public sealed record ImageFormatDescriptor(
    ImageExportFormat Format,
    string DisplayName,
    string PrimaryExtension,
    string[] Extensions,
    bool SupportsQuality,
    bool SupportsLosslessToggle,
    bool SupportsTransparency,
    string Description);

public sealed class ImageResizeOptions
{
    public int Width { get; set; }
    public int Height { get; set; }
    public bool LockAspectRatio { get; set; } = true;
    public ResampleAlgorithm Algorithm { get; set; } = ResampleAlgorithm.Lanczos3;

    public static (int width, int height) ComputeAspectConstrained(
        int originalWidth,
        int originalHeight,
        int? newWidth,
        int? newHeight)
    {
        if (originalWidth <= 0 || originalHeight <= 0)
            return (Math.Max(1, newWidth ?? 1), Math.Max(1, newHeight ?? 1));

        double aspect = (double)originalWidth / originalHeight;
        if (newWidth.HasValue && newWidth.Value > 0 && !newHeight.HasValue)
        {
            int w = Math.Max(1, newWidth.Value);
            int h = Math.Max(1, (int)Math.Round(w / aspect));
            return (w, h);
        }

        if (newHeight.HasValue && newHeight.Value > 0 && !newWidth.HasValue)
        {
            int h = Math.Max(1, newHeight.Value);
            int w = Math.Max(1, (int)Math.Round(h * aspect));
            return (w, h);
        }

        return (Math.Max(1, newWidth ?? originalWidth), Math.Max(1, newHeight ?? originalHeight));
    }
}

public sealed class ImageExportOptions
{
    public ImageExportFormat Format { get; set; } = ImageExportFormat.Png;
    public int Quality { get; set; } = 90;
    public bool Lossless { get; set; } = false;
    public int PngCompressionLevel { get; set; } = 6;
    public int? TargetWidth { get; set; }
    public int? TargetHeight { get; set; }
    public ResampleAlgorithm ResampleAlgorithm { get; set; } = ResampleAlgorithm.Lanczos3;
    public string BackgroundHex { get; set; } = "#FFFFFF";
    public bool IcoMultiSize { get; set; } = true;
}

public sealed class ImageMetadataInfo
{
    public int Width { get; init; }
    public int Height { get; init; }
    public string FormatName { get; init; } = "Unknown";
    public int BitsPerPixel { get; init; }
    public int FrameCount { get; init; } = 1;
    public bool IsAnimated => FrameCount > 1;
    public double HorizontalDpi { get; init; } = 96;
    public double VerticalDpi { get; init; } = 96;
    public long FileSizeBytes { get; init; }

    public double Megapixels => Math.Round((Width * (double)Height) / 1_000_000.0, 2);

    public string DimensionsText => $"{Width} × {Height} px";

    public string AspectRatioText
    {
        get
        {
            if (Width <= 0 || Height <= 0) return "—";
            int gcd = Gcd(Width, Height);
            int rw = Width / gcd;
            int rh = Height / gcd;
            if (rw > 32 || rh > 32)
                return $"{(double)Width / Height:0.##}:1";
            return $"{rw}:{rh}";
        }
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            int t = a % b;
            a = b;
            b = t;
        }
        return Math.Max(1, a);
    }
}
