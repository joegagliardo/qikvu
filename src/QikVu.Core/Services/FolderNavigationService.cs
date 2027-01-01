using QikVu.Core.Models;

namespace QikVu.Core.Services;

public sealed class FolderNavigationService
{
    private readonly FileTypeRegistry _registry;

    public FolderNavigationService(FileTypeRegistry? registry = null)
    {
        _registry = registry ?? new FileTypeRegistry();
    }

    public IReadOnlyList<string> GetImagesInDirectory(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
            return Array.Empty<string>();

        var results = new List<string>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(directoryPath))
            {
                if (FileTypeRegistry.IsRasterImageExtension(Path.GetExtension(file)))
                    results.Add(file);
            }
        }
        catch
        {
            return Array.Empty<string>();
        }

        results.Sort(NaturalFileNameComparer.Instance);
        return results;
    }

    public IReadOnlyList<string> GetSiblingPreviewableFiles(string currentFilePath, AppSettings? settings = null, bool imagesOnly = false)
    {
        if (string.IsNullOrWhiteSpace(currentFilePath))
            return Array.Empty<string>();

        var dir = Path.GetDirectoryName(currentFilePath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            return Array.Empty<string>();

        var results = new List<string>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                if (imagesOnly)
                {
                    if (FileTypeRegistry.IsRasterImageExtension(Path.GetExtension(file)))
                        results.Add(file);
                }
                else
                {
                    if (_registry.CanPreview(file, settings))
                        results.Add(file);
                }
            }
        }
        catch
        {
            return Array.Empty<string>();
        }

        results.Sort(NaturalFileNameComparer.Instance);
        return results;
    }

    public string? GetAdjacentFile(string currentFilePath, int delta, AppSettings? settings = null, bool imagesOnly = false)
    {
        var siblings = GetSiblingPreviewableFiles(currentFilePath, settings, imagesOnly);
        if (siblings.Count <= 1) return null;

        string normalized = Path.GetFullPath(currentFilePath);
        int idx = -1;
        for (int i = 0; i < siblings.Count; i++)
        {
            if (string.Equals(Path.GetFullPath(siblings[i]), normalized, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }

        if (idx < 0) return null;
        int nextIdx = (idx + delta) % siblings.Count;
        if (nextIdx < 0) nextIdx += siblings.Count;
        return siblings[nextIdx];
    }
}

public sealed class NaturalFileNameComparer : IComparer<string>
{
    public static NaturalFileNameComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        string a = Path.GetFileName(x ?? string.Empty);
        string b = Path.GetFileName(y ?? string.Empty);
        return CompareNatural(a, b);
    }

    public static int CompareNatural(string a, string b)
    {
        int ia = 0, ib = 0;
        while (ia < a.Length && ib < b.Length)
        {
            if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
            {
                int startA = ia;
                while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                int startB = ib;
                while (ib < b.Length && char.IsDigit(b[ib])) ib++;

                var spanA = a.AsSpan(startA, ia - startA).TrimStart('0');
                var spanB = b.AsSpan(startB, ib - startB).TrimStart('0');

                if (spanA.Length != spanB.Length)
                    return spanA.Length.CompareTo(spanB.Length);

                int cmp = spanA.CompareTo(spanB, StringComparison.Ordinal);
                if (cmp != 0) return cmp;
            }
            else
            {
                int cmp = char.ToUpperInvariant(a[ia]).CompareTo(char.ToUpperInvariant(b[ib]));
                if (cmp != 0) return cmp;
                ia++;
                ib++;
            }
        }

        return a.Length.CompareTo(b.Length);
    }
}
