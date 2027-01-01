using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace QikVu.App.Services;

public static class WpfBitmapHelper
{
    public static BitmapSource ToBitmapSource(Image<Rgba32> image)
    {
        int width = image.Width;
        int height = image.Height;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];

        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                int rowOffset = y * stride;
                for (int x = 0; x < width; x++)
                {
                    var p = row[x];
                    int idx = rowOffset + x * 4;
                    pixels[idx] = p.B;
                    pixels[idx + 1] = p.G;
                    pixels[idx + 2] = p.R;
                    pixels[idx + 3] = p.A;
                }
            }
        });

        var bmp = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bmp.Freeze();
        return bmp;
    }

    public static BitmapSource FrameToBitmapSource(ImageFrame<Rgba32> frame)
    {
        int width = frame.Width;
        int height = frame.Height;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];

        frame.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                int rowOffset = y * stride;
                for (int x = 0; x < width; x++)
                {
                    var p = row[x];
                    int idx = rowOffset + x * 4;
                    pixels[idx] = p.B;
                    pixels[idx + 1] = p.G;
                    pixels[idx + 2] = p.R;
                    pixels[idx + 3] = p.A;
                }
            }
        });

        var bmp = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bmp.Freeze();
        return bmp;
    }

    public static DrawingBrush CreateCheckerboardBrush(bool darkMode)
    {
        var c1 = darkMode
            ? System.Windows.Media.Color.FromRgb(42, 42, 46)
            : System.Windows.Media.Color.FromRgb(236, 236, 240);
        var c2 = darkMode
            ? System.Windows.Media.Color.FromRgb(56, 56, 62)
            : System.Windows.Media.Color.FromRgb(212, 212, 218);

        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(c1), null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        var checkGeo = new GeometryGroup();
        checkGeo.Children.Add(new RectangleGeometry(new Rect(0, 0, 8, 8)));
        checkGeo.Children.Add(new RectangleGeometry(new Rect(8, 8, 8, 8)));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(c2), null, checkGeo));

        return new DrawingBrush(group)
        {
            Viewport = new Rect(0, 0, 16, 16),
            ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile
        };
    }
}
