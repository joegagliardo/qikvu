using System.Text;
using Markdig;

namespace QikVu.Core.Services;

public sealed record TextPreviewResult(
    string Content,
    int LineCount,
    long TotalBytes,
    bool IsTruncated,
    bool AppearsBinary);

public sealed record CsvTableResult(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    bool IsTruncated);

public sealed class TextPreviewService
{
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public TextPreviewResult ReadTextFile(string filePath, int maxBytes = 512 * 1024)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        long totalBytes = new FileInfo(filePath).Length;
        int bytesToRead = (int)Math.Min(totalBytes, maxBytes);
        byte[] buffer = new byte[bytesToRead];

        using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            int read = 0;
            while (read < bytesToRead)
            {
                int n = fs.Read(buffer, read, bytesToRead - read);
                if (n <= 0) break;
                read += n;
            }
            if (read != bytesToRead) Array.Resize(ref buffer, read);
        }

        bool hasUtf16Bom = buffer.Length >= 2 &&
                           ((buffer[0] == 0xFF && buffer[1] == 0xFE) || (buffer[0] == 0xFE && buffer[1] == 0xFF));
        bool appearsBinary = false;
        if (!hasUtf16Bom)
        {
            int checkLen = Math.Min(buffer.Length, 4096);
            int nullCount = 0;
            for (int i = 0; i < checkLen; i++)
                if (buffer[i] == 0) nullCount++;
            appearsBinary = nullCount > 2;
        }

        string text;
        using (var ms = new MemoryStream(buffer))
        using (var sr = new StreamReader(ms, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            text = sr.ReadToEnd();

        int lines = string.IsNullOrEmpty(text) ? 0 : text.Count(c => c == '\n') + 1;
        return new TextPreviewResult(text, lines, totalBytes, totalBytes > maxBytes, appearsBinary);
    }

    public string RenderMarkdownToHtmlDocument(string markdown, bool darkTheme)
    {
        string body = Markdown.ToHtml(markdown ?? string.Empty, MarkdownPipeline);
        string bg = darkTheme ? "#1C1C1E" : "#FFFFFF";
        string fg = darkTheme ? "#E5E5EA" : "#1D1D1F";
        string muted = darkTheme ? "#98989D" : "#6E6E73";
        string border = darkTheme ? "#38383A" : "#D2D2D7";
        string codeBg = darkTheme ? "#2C2C2E" : "#F5F5F7";
        string link = darkTheme ? "#5AC8FA" : "#0066CC";

        return $$"""
        <!DOCTYPE html>
        <html lang="en"><head><meta charset="utf-8" /><style>
          :root { color-scheme: {{(darkTheme ? "dark" : "light")}}; }
          body { font-family: -apple-system, 'Segoe UI', system-ui, sans-serif; background: {{bg}}; color: {{fg}};
                 line-height: 1.65; max-width: 880px; margin: 0 auto; padding: 28px 34px 48px; font-size: 14.5px; }
          h1, h2, h3, h4 { margin-top: 1.4em; margin-bottom: 0.5em; font-weight: 600; }
          h1 { font-size: 1.9em; border-bottom: 1px solid {{border}}; padding-bottom: 0.3em; }
          h2 { font-size: 1.45em; border-bottom: 1px solid {{border}}; padding-bottom: 0.25em; }
          a { color: {{link}}; text-decoration: none; } a:hover { text-decoration: underline; }
          code { font-family: 'Cascadia Code', Consolas, monospace; background: {{codeBg}}; padding: 2px 6px; border-radius: 5px; font-size: 0.9em; }
          pre { background: {{codeBg}}; padding: 14px 16px; border-radius: 8px; overflow-x: auto; border: 1px solid {{border}}; }
          pre code { background: transparent; padding: 0; }
          blockquote { margin: 1em 0; padding: 4px 16px; border-left: 3px solid {{link}}; color: {{muted}}; }
          table { border-collapse: collapse; width: 100%; margin: 1em 0; }
          th, td { border: 1px solid {{border}}; padding: 8px 12px; text-align: left; }
          th { background: {{codeBg}}; font-weight: 600; }
          img { max-width: 100%; border-radius: 6px; }
          hr { border: none; border-top: 1px solid {{border}}; margin: 1.5em 0; }
        </style></head><body>{{body}}</body></html>
        """;
    }

    public CsvTableResult ParseDelimitedFile(string filePath, char? explicitDelimiter = null, int maxRows = 3000)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        char delimiter = explicitDelimiter ??
                         (Path.GetExtension(filePath).Equals(".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' : ',');

        var parsedRows = new List<List<string>>();
        bool truncated = false;

        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        while (!sr.EndOfStream)
        {
            var row = ReadNextCsvRow(sr, delimiter);
            if (row is null) break;
            if (row.Count == 1 && string.IsNullOrEmpty(row[0]) && sr.EndOfStream) break;
            parsedRows.Add(row);
            if (parsedRows.Count > maxRows + 1) { truncated = true; break; }
        }

        if (parsedRows.Count == 0)
            return new CsvTableResult(Array.Empty<string>(), Array.Empty<IReadOnlyList<string>>(), false);

        int maxCols = parsedRows.Max(r => r.Count);
        var headers = Enumerable.Range(0, maxCols)
            .Select(i => i < parsedRows[0].Count && !string.IsNullOrWhiteSpace(parsedRows[0][i])
                ? parsedRows[0][i] : $"Column {i + 1}")
            .ToList();

        var dataRows = new List<IReadOnlyList<string>>(Math.Max(0, parsedRows.Count - 1));
        for (int r = 1; r < parsedRows.Count; r++)
        {
            var row = parsedRows[r];
            while (row.Count < maxCols) row.Add(string.Empty);
            dataRows.Add(row);
        }

        return new CsvTableResult(headers, dataRows, truncated);
    }

    private static List<string>? ReadNextCsvRow(TextReader reader, char delimiter)
    {
        if (reader.Peek() == -1) return null;
        var fields = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        while (true)
        {
            int next = reader.Read();
            if (next == -1) { fields.Add(sb.ToString()); return fields; }
            char c = (char)next;

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"') { reader.Read(); sb.Append('"'); }
                    else inQuotes = false;
                }
                else sb.Append(c);
            }
            else if (c == '"' && sb.Length == 0) inQuotes = true;
            else if (c == delimiter) { fields.Add(sb.ToString()); sb.Clear(); }
            else if (c == '\r') { if (reader.Peek() == '\n') reader.Read(); fields.Add(sb.ToString()); return fields; }
            else if (c == '\n') { fields.Add(sb.ToString()); return fields; }
            else sb.Append(c);
        }
    }
}
