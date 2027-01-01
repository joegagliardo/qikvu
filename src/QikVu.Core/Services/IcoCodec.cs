using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;

namespace QikVu.Core.Services;

internal static class IcoCodec
{
    public static void WriteIco(Image<Rgba32> source, Stream output, bool multiSize, IResampler resampler)
    {
        var sizes = new List<(int w, int h)>();
        if (multiSize)
        {
            int maxDim = Math.Min(256, Math.Max(source.Width, source.Height));
            int[] standard = { 256, 128, 64, 48, 32, 16 };
            foreach (int s in standard)
            {
                if (s <= maxDim || s == 16)
                {
                    var scaled = FitWithin(source.Width, source.Height, s, s);
                    if (!sizes.Contains(scaled))
                        sizes.Add(scaled);
                }
            }
        }
        else
        {
            sizes.Add(FitWithin(source.Width, source.Height, 256, 256));
        }

        var pngFrames = new List<(int w, int h, byte[] data)>(sizes.Count);
        foreach (var (w, h) in sizes)
        {
            using var frame = source.Clone(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new Size(w, h),
                Mode = ResizeMode.Stretch,
                Sampler = resampler
            }));
            using var ms = new MemoryStream();
            frame.SaveAsPng(ms);
            pngFrames.Add((w, h, ms.ToArray()));
        }

        using var bw = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
        bw.Write((ushort)0);
        bw.Write((ushort)1);
        bw.Write((ushort)pngFrames.Count);

        int offset = 6 + (16 * pngFrames.Count);
        foreach (var (w, h, data) in pngFrames)
        {
            bw.Write((byte)(w >= 256 ? 0 : w));
            bw.Write((byte)(h >= 256 ? 0 : h));
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((ushort)1);
            bw.Write((ushort)32);
            bw.Write((uint)data.Length);
            bw.Write((uint)offset);
            offset += data.Length;
        }

        foreach (var (_, _, data) in pngFrames)
            bw.Write(data);
    }

    public static Image<Rgba32>? TryLoadIcoFile(string filePath)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length < 22) return null;
            ushort reserved = BitConverter.ToUInt16(bytes, 0);
            ushort type = BitConverter.ToUInt16(bytes, 2);
            ushort count = BitConverter.ToUInt16(bytes, 4);
            if (reserved != 0 || type != 1 || count == 0) return null;

            byte[]? bestPng = null;
            int bestArea = -1;

            for (int i = 0; i < count; i++)
            {
                int entryOffset = 6 + i * 16;
                if (entryOffset + 16 > bytes.Length) break;

                int w = bytes[entryOffset] == 0 ? 256 : bytes[entryOffset];
                int h = bytes[entryOffset + 1] == 0 ? 256 : bytes[entryOffset + 1];
                uint size = BitConverter.ToUInt32(bytes, entryOffset + 8);
                uint dataOffset = BitConverter.ToUInt32(bytes, entryOffset + 12);

                if (dataOffset + size > bytes.Length || size < 8) continue;

                bool isPng = bytes[dataOffset] == 0x89 && bytes[dataOffset + 1] == 0x50
                             && bytes[dataOffset + 2] == 0x4E && bytes[dataOffset + 3] == 0x47;
                if (isPng && (w * h) > bestArea)
                {
                    bestArea = w * h;
                    bestPng = new byte[size];
                    Buffer.BlockCopy(bytes, (int)dataOffset, bestPng, 0, (int)size);
                }
            }

            if (bestPng is not null)
                return Image.Load<Rgba32>(bestPng);
        }
        catch
        {
            // Ignore malformed ICO
        }

        return null;
    }

    private static (int w, int h) FitWithin(int width, int height, int maxW, int maxH)
    {
        if (width <= maxW && height <= maxH)
            return (Math.Max(1, width), Math.Max(1, height));

        double scale = Math.Min((double)maxW / width, (double)maxH / height);
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}
