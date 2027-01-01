using System.Text.Json;

namespace QikVu.Core.Services;

public static class MediaPreviewHelper
{
    public static string BuildVirtualHostMediaUrl(string hostName, string filePath)
    {
        if (string.IsNullOrWhiteSpace(hostName))
            throw new ArgumentException("Host name cannot be empty.", nameof(hostName));
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string fileName = Path.GetFileName(filePath);
        return $"https://{hostName}/{Uri.EscapeDataString(fileName)}";
    }

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
            duration = TimeSpan.Zero;

        return duration.TotalHours >= 1
            ? duration.ToString(@"h\:mm\:ss")
            : duration.ToString(@"mm\:ss");
    }

    public static string FormatVideoMetadata(
        string contentTypeLabel,
        int width,
        int height,
        TimeSpan? duration,
        string formattedSize)
    {
        var parts = new List<string>(4);

        if (!string.IsNullOrWhiteSpace(contentTypeLabel))
            parts.Add(contentTypeLabel);

        if (width > 0 && height > 0)
            parts.Add($"{width}×{height}");

        if (duration.HasValue && duration.Value > TimeSpan.Zero)
            parts.Add(FormatDuration(duration.Value));

        if (!string.IsNullOrWhiteSpace(formattedSize))
            parts.Add(formattedSize);

        return string.Join(" • ", parts);
    }

    public static string BuildVideoPlayerHtml(string mediaUrl)
    {
        string serializedUrl = JsonSerializer.Serialize(mediaUrl);

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <style>
                html, body {
                  margin: 0;
                  padding: 0;
                  width: 100%;
                  height: 100%;
                  background: #000;
                  overflow: hidden;
                }
                .stage {
                  width: 100vw;
                  height: 100vh;
                  display: flex;
                  align-items: center;
                  justify-content: center;
                  background: #000;
                }
                video {
                  max-width: 100%;
                  max-height: 100%;
                  width: 100%;
                  height: 100%;
                  object-fit: contain;
                  background: #000;
                  outline: none;
                }
              </style>
            </head>
            <body>
              <div class="stage">
                <video id="player" controls autoplay playsinline preload="auto"></video>
              </div>
              <script>
                (() => {
                  const player = document.getElementById('player');
                  const post = (payload) => {
                    try {
                      if (window.chrome && window.chrome.webview) {
                        window.chrome.webview.postMessage(payload);
                      }
                    } catch (_) {}
                  };

                  let playbackStarted = false;
                  let userPaused = false;
                  let canPlayAttempted = false;

                  player.addEventListener('playing', () => {
                    playbackStarted = true;
                    userPaused = false;
                  });

                  player.addEventListener('pause', () => {
                    if (playbackStarted && !player.ended) {
                      userPaused = true;
                    }
                  });

                  player.addEventListener('loadedmetadata', () => {
                    if (!player.videoWidth || player.videoWidth === 0) {
                      post({ type: 'error', reason: 'no-video-track' });
                      return;
                    }

                    post({
                      type: 'metadata',
                      width: player.videoWidth,
                      height: player.videoHeight,
                      duration: Number.isFinite(player.duration) ? player.duration : 0
                    });

                    if (!userPaused) {
                      player.play().catch(() => {});
                    }
                  });

                  player.addEventListener('canplay', () => {
                    if (!playbackStarted && !userPaused && !canPlayAttempted) {
                      canPlayAttempted = true;
                      player.play().catch(() => {});
                    }
                  });

                  player.addEventListener('error', () => {
                    post({
                      type: 'error',
                      code: player.error ? player.error.code : 0,
                      message: player.error && player.error.message ? player.error.message : 'playback error'
                    });
                  });

                  player.src = {{serializedUrl}};
                })();
              </script>
            </body>
            </html>
            """;
    }
}
