# QikVu — macOS Quick Look & Preview-Style Image Viewer for Windows

**QikVu** brings the macOS Finder Quick Look experience and a clean macOS Preview-style image viewer to Windows 10 and Windows 11.

Select any supported file in Windows Explorer (or on the Desktop) and hit **Space** (or any trigger key you choose in Settings) to open an instant floating preview. Hit the key again or press **Esc** to dismiss it — or arrow-key through your folder to preview files live.

When previewing an image, click **Open in Image Viewer** to open it in a full regular desktop window inspired by macOS **Preview**, complete with zooming, panning, rotation, an inspector sidebar, **Resize**, and **Export** to all popular image formats.

---

## Features

### 1. macOS Quick Look Behavior in Windows Explorer
- **Customizable Trigger Key**: Defaults to `Space`, configurable in Settings to any key or key+modifier combination (e.g., `Space`, `F3`, `Ctrl + Space`, `Shift + Space`, `Alt + Space`).
- **Explorer, Desktop & Windows 11 Tabs**: Uses native Windows Shell COM (`IShellWindows`, `IShellBrowser`, `IFolderView`) with Windows 11 active-tab detection (`ShellTabWindowClass`).
- **Smart Typing Detection**: Automatically ignores keypresses while you are renaming a file or typing in the search bar / address bar.
- **Live Arrow-Key Selection Tracking**: While the preview is open, moving selection in Explorer updates the preview in place.
- **macOS HUD Window**: Borderless rounded floating preview window, monitor-aware auto-sizing, dark/light/system themes, fullscreen toggle (`F`), sibling navigation (`←`/`→`), pin-on-top, and `Enter` to open in the default Windows app.
- **Background System Tray App**: Single-instance tray app with optional **Start with Windows** support.

### 2. Built-in Previewers (Known File Types)
- **Images**: PNG, JPEG, WebP, GIF (animated), BMP, TIFF, ICO, TGA, PBM/PGM/PPM, QOI, and SVG
- **Text & Source Code**: TXT, LOG, C#, Python, JS/TS/JSX/TSX, JSON, XML/XAML, YAML, TOML, SQL, C/C++, Java, Go, Rust, Shell, PowerShell, Batch, CSS/SCSS, README, Makefile, Dockerfile, etc.
- **Markdown & HTML**: Rendered preview via Edge WebView2 with an instant **Rendered / Source** toggle
- **CSV / TSV Tables**: Sortable spreadsheet grid preview
- **PDF Documents**: Inline PDF rendering via Edge WebView2 (with graceful fallback)
- **Video & Audio**: MP4, MKV, MOV, AVI, WMV, WebM, MP3, WAV, FLAC, M4A, AAC, OGG with playback controls and scrubbing
- **Archives**: ZIP, NUPKG, JAR, WHL, CBZ content browser with search and compression stats
- **Fonts**: TTF and OTF specimen preview at multiple sizes
- *(Optional in Settings)*: File & folder Quick Look info card for unknown file types

### 3. QikVu Image Viewer (macOS Preview-Style App)
Click **Open in Image Viewer** from any image preview (or run `QikVu.exe --viewer "C:\path\to\image.png"`):
- Full regular Windows desktop window with menu bar, toolbar, zoom/pan, fit/100%, checkerboard transparency toggle, rotate/flip, previous/next image browsing, and collapsible image metadata inspector.
- **Resize Image (`Ctrl+Shift+R`)**: Resize in **Pixels** or **Percent (%)** with aspect ratio lock, quick presets (`50%`, `25%`, `1920×1080`, `1280×720`, `800×600`), and resampling algorithm choice (**Lanczos3**, Bicubic, Mitchell-Netravali, Bilinear, Nearest Neighbor).
- **Export Image (`Ctrl+E`)**: Export to **PNG, JPEG, WebP (lossy/lossless), BMP, TIFF, GIF, ICO (single or multi-size 16–256px), TGA, and QOI** with quality/compression controls, transparency fill color for non-alpha formats, optional resize-on-export, and a **live estimated output file size**.

---

## Building & Running on Windows

### Prerequisites
- [.NET 7.0 SDK](https://dotnet.microsoft.com/download/dotnet/7.0) (or newer) on Windows 10 / 11
- Microsoft Edge WebView2 Runtime (pre-installed on Windows 11 and most Windows 10 systems; used for PDF/Markdown/HTML/SVG rendering)

### Build & Run
```powershell
dotnet build QikVu.sln
dotnet run --project src/QikVu.App/QikVu.App.csproj
```

### Publish a Standalone Portable `QikVu.exe` for Windows (x64)
```powershell
dotnet publish src/QikVu.App/QikVu.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64
```

### Run Automated Tests
```powershell
dotnet test QikVu.sln
```

---

## Solution Structure
- `src/QikVu.Core` — Cross-platform core library (settings persistence, file type registry, image resizing & multi-format export via SixLabors.ImageSharp + native ICO codec, Markdown/CSV/text reading, ZIP archive inspection, natural folder sorting).
- `src/QikVu.App` — Windows WPF desktop application (`net7.0-windows`) with Win32 keyboard hook, Shell COM Explorer bridge, preview controls, Quick Look HUD window, Image Viewer window, Resize/Export dialogs, Settings window, and tray icon.
- `tests/QikVu.Core.Tests` — xUnit unit tests covering file type detection, settings & trigger keys, image resizing & exporting across all 9 formats, text/Markdown/CSV parsing, archive inspection, and natural sorting.


---------------------