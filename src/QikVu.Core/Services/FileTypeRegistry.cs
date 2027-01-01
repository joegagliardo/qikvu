using QikVu.Core.Models;

namespace QikVu.Core.Services;

public sealed class FileTypeRegistry
{
    private static readonly HashSet<string> RasterImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".gif", ".bmp", ".dib",
        ".webp", ".tif", ".tiff", ".ico", ".tga", ".pbm", ".pgm", ".ppm", ".qoi"
    };

    private static readonly HashSet<string> SvgExtensions = new(StringComparer.OrdinalIgnoreCase) { ".svg" };
    private static readonly HashSet<string> MarkdownExtensions = new(StringComparer.OrdinalIgnoreCase) { ".md", ".markdown", ".mdown", ".mkd" };
    private static readonly HashSet<string> HtmlExtensions = new(StringComparer.OrdinalIgnoreCase) { ".htm", ".html", ".xhtml" };
    private static readonly HashSet<string> CsvExtensions = new(StringComparer.OrdinalIgnoreCase) { ".csv", ".tsv" };
    private static readonly HashSet<string> PdfExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm", ".mpg", ".mpeg"
    };
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma", ".aiff", ".aif"
    };
    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".nupkg", ".jar", ".whl", ".cbz"
    };
    private static readonly HashSet<string> FontExtensions = new(StringComparer.OrdinalIgnoreCase) { ".ttf", ".otf" };
    private static readonly HashSet<string> PlainTextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".log", ".nfo", ".rtf", ".srt", ".vtt", ".sub", ".license"
    };

    private static readonly Dictionary<string, string> CodeExtensionLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "C#", [".csx"] = "C#", [".fs"] = "F#", [".vb"] = "Visual Basic",
        [".py"] = "Python", [".pyw"] = "Python",
        [".js"] = "JavaScript", [".mjs"] = "JavaScript", [".cjs"] = "JavaScript", [".jsx"] = "JSX",
        [".ts"] = "TypeScript", [".tsx"] = "TSX",
        [".json"] = "JSON", [".jsonc"] = "JSON",
        [".xml"] = "XML", [".xaml"] = "XAML", [".csproj"] = "XML", [".vbproj"] = "XML",
        [".fsproj"] = "XML", [".props"] = "XML", [".targets"] = "XML", [".sln"] = "Solution",
        [".yaml"] = "YAML", [".yml"] = "YAML", [".toml"] = "TOML",
        [".ini"] = "INI", [".cfg"] = "Config", [".conf"] = "Config", [".env"] = "Environment",
        [".editorconfig"] = "Config", [".gitignore"] = "Git Ignore", [".gitattributes"] = "Git Attributes",
        [".sh"] = "Shell", [".bash"] = "Bash", [".zsh"] = "Zsh",
        [".ps1"] = "PowerShell", [".psm1"] = "PowerShell", [".psd1"] = "PowerShell",
        [".bat"] = "Batch", [".cmd"] = "Batch",
        [".c"] = "C", [".h"] = "C/C++ Header", [".cpp"] = "C++", [".cc"] = "C++", [".cxx"] = "C++", [".hpp"] = "C++ Header",
        [".java"] = "Java", [".kt"] = "Kotlin", [".kts"] = "Kotlin",
        [".go"] = "Go", [".rs"] = "Rust", [".rb"] = "Ruby", [".php"] = "PHP", [".sql"] = "SQL",
        [".css"] = "CSS", [".scss"] = "SCSS", [".sass"] = "Sass", [".less"] = "Less",
        [".swift"] = "Swift", [".r"] = "R", [".lua"] = "Lua", [".pl"] = "Perl", [".dart"] = "Dart",
        [".dockerfile"] = "Dockerfile", [".makefile"] = "Makefile", [".gradle"] = "Gradle",
        [".cmake"] = "CMake", [".graphql"] = "GraphQL", [".gql"] = "GraphQL", [".proto"] = "Protobuf"
    };

    private static readonly HashSet<string> WellKnownTextFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "README", "LICENSE", "LICENCE", "NOTICE", "CHANGELOG", "AUTHORS",
        "MAKEFILE", "DOCKERFILE", "VAGRANTFILE", "PROCFILE", "GEMFILE", "RAKEFILE",
        ".gitignore", ".gitattributes", ".editorconfig", ".env", ".npmrc", ".prettierrc"
    };

    public static bool IsRasterImageExtension(string extension) => RasterImageExtensions.Contains(extension);

    public static bool DirectoryHasRasterImages(string directoryPath)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directoryPath))
            {
                if (IsRasterImageExtension(Path.GetExtension(file)))
                    return true;
            }
        }
        catch { }

        return false;
    }

    public static FilePreviewInfo CreateImageGalleryInfo(IReadOnlyList<string> imagePaths, string? title = null)
    {
        if (imagePaths is null || imagePaths.Count == 0)
            throw new ArgumentException("At least one image path is required.", nameof(imagePaths));

        string firstDir = Path.GetDirectoryName(imagePaths[0]) ?? imagePaths[0];
        return new FilePreviewInfo
        {
            FullPath = firstDir,
            FileName = string.IsNullOrWhiteSpace(title) ? $"{imagePaths.Count} Selected Images" : title,
            Extension = string.Empty,
            Kind = PreviewKind.ImageGallery,
            IsDirectory = false,
            SizeBytes = -1,
            ContentTypeLabel = "Image Gallery",
            GalleryImagePaths = imagePaths.ToArray()
        };
    }

    public FilePreviewInfo Inspect(string path, AppSettings? settings = null)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path cannot be empty.", nameof(path));
        settings ??= new AppSettings();
        var categories = settings.EnabledCategories ?? new PreviewCategorySettings();

        if (Directory.Exists(path))
        {
            var dirInfo = new DirectoryInfo(path);
            bool hasImages = categories.Images && DirectoryHasRasterImages(dirInfo.FullName);
            return new FilePreviewInfo
            {
                FullPath = dirInfo.FullName,
                FileName = string.IsNullOrEmpty(dirInfo.Name) ? dirInfo.FullName : dirInfo.Name,
                Extension = string.Empty,
                Kind = hasImages
                    ? PreviewKind.ImageGallery
                    : (settings.ShowInfoCardForUnsupportedFiles ? PreviewKind.FolderInfo : PreviewKind.Unsupported),
                IsDirectory = true,
                SizeBytes = -1,
                CreatedUtc = dirInfo.CreationTimeUtc,
                ModifiedUtc = dirInfo.LastWriteTimeUtc,
                ContentTypeLabel = hasImages ? "Image Folder" : "Folder"
            };
        }

        var fileInfo = new FileInfo(path);
        var exists = fileInfo.Exists;
        var (kind, label, lang) = ResolveKind(fileInfo.Name, fileInfo.Extension, categories, settings.ShowInfoCardForUnsupportedFiles);

        return new FilePreviewInfo
        {
            FullPath = fileInfo.FullName,
            FileName = fileInfo.Name,
            Extension = fileInfo.Extension,
            Kind = kind,
            IsDirectory = false,
            SizeBytes = exists ? fileInfo.Length : 0,
            CreatedUtc = exists ? fileInfo.CreationTimeUtc : DateTime.MinValue,
            ModifiedUtc = exists ? fileInfo.LastWriteTimeUtc : DateTime.MinValue,
            ContentTypeLabel = label,
            SyntaxLanguage = lang
        };
    }

    public bool CanPreview(string path, AppSettings? settings = null)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
            return false;

        return Inspect(path, settings).Kind != PreviewKind.Unsupported;
    }

    private static (PreviewKind kind, string label, string? language) ResolveKind(
        string fileName, string ext, PreviewCategorySettings c, bool fallbackInfo)
    {
        if (RasterImageExtensions.Contains(ext))
            return c.Images ? (PreviewKind.Image, $"{ext.TrimStart('.').ToUpperInvariant()} Image", null) : Fallback(ext, fallbackInfo);
        if (SvgExtensions.Contains(ext))
            return c.Images ? (PreviewKind.SvgImage, "SVG Vector Image", "XML") : Fallback(ext, fallbackInfo);
        if (MarkdownExtensions.Contains(ext))
            return c.MarkdownAndHtml ? (PreviewKind.Markdown, "Markdown Document", "Markdown") : Fallback(ext, fallbackInfo);
        if (HtmlExtensions.Contains(ext))
            return c.MarkdownAndHtml ? (PreviewKind.Html, "HTML Document", "HTML") : Fallback(ext, fallbackInfo);
        if (CsvExtensions.Contains(ext))
            return c.CsvTables ? (PreviewKind.Csv, ext.Equals(".tsv", StringComparison.OrdinalIgnoreCase) ? "TSV Spreadsheet" : "CSV Spreadsheet", null) : Fallback(ext, fallbackInfo);
        if (PdfExtensions.Contains(ext))
            return c.PdfDocuments ? (PreviewKind.Pdf, "PDF Document", null) : Fallback(ext, fallbackInfo);
        if (VideoExtensions.Contains(ext))
            return c.Video ? (PreviewKind.Video, $"{ext.TrimStart('.').ToUpperInvariant()} Video", null) : Fallback(ext, fallbackInfo);
        if (AudioExtensions.Contains(ext))
            return c.Audio ? (PreviewKind.Audio, $"{ext.TrimStart('.').ToUpperInvariant()} Audio", null) : Fallback(ext, fallbackInfo);
        if (ArchiveExtensions.Contains(ext))
            return c.Archives ? (PreviewKind.Archive, $"{ext.TrimStart('.').ToUpperInvariant()} Archive", null) : Fallback(ext, fallbackInfo);
        if (FontExtensions.Contains(ext))
            return c.Fonts ? (PreviewKind.Font, $"{ext.TrimStart('.').ToUpperInvariant()} Font", null) : Fallback(ext, fallbackInfo);
        if (CodeExtensionLanguages.TryGetValue(ext, out var lang))
            return c.TextAndCode ? (PreviewKind.Code, $"{lang} Source", lang) : Fallback(ext, fallbackInfo);
        if (PlainTextExtensions.Contains(ext) || WellKnownTextFileNames.Contains(fileName))
            return c.TextAndCode ? (PreviewKind.Text, "Text Document", null) : Fallback(ext, fallbackInfo);

        return Fallback(ext, fallbackInfo);
    }

    private static (PreviewKind kind, string label, string? language) Fallback(string ext, bool fallbackInfo)
    {
        var label = string.IsNullOrWhiteSpace(ext) ? "File" : $"{ext.TrimStart('.').ToUpperInvariant()} File";
        return (fallbackInfo ? PreviewKind.FileInfo : PreviewKind.Unsupported, label, null);
    }
}
