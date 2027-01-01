using QikVu.Core.Services;
using Xunit;

namespace QikVu.Core.Tests;

public class MediaPreviewHelperTests
{
    [Theory]
    [InlineData("clip.mp4", "https://qikvu-media.local/clip.mp4")]
    [InlineData("my video file.mp4", "https://qikvu-media.local/my%20video%20file.mp4")]
    [InlineData("clip#1%2?final.mov", "https://qikvu-media.local/clip%231%252%3Ffinal.mov")]
    public void BuildVirtualHostMediaUrl_EscapesSpecialCharacters(string fileName, string expectedUrl)
    {
        string path = Path.Combine(Path.GetTempPath(), "videos", fileName);
        string url = MediaPreviewHelper.BuildVirtualHostMediaUrl("qikvu-media.local", path);
        Assert.Equal(expectedUrl, url);
    }

    [Theory]
    [InlineData(-5, "00:00")]
    [InlineData(0, "00:00")]
    [InlineData(45, "00:45")]
    [InlineData(125, "02:05")]
    [InlineData(3661, "1:01:01")]
    public void FormatDuration_FormatsExpectedRanges(int seconds, string expected)
    {
        string actual = MediaPreviewHelper.FormatDuration(TimeSpan.FromSeconds(seconds));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FormatVideoMetadata_IncludesAllAvailableParts()
    {
        string actual = MediaPreviewHelper.FormatVideoMetadata(
            "MP4 Video", 1920, 1080, TimeSpan.FromSeconds(95), "12.4 MB");

        Assert.Equal("MP4 Video • 1920×1080 • 01:35 • 12.4 MB", actual);
    }

    [Fact]
    public void FormatVideoMetadata_OmitsMissingDimensionsAndDuration()
    {
        string noDims = MediaPreviewHelper.FormatVideoMetadata(
            "MP3 Audio", 0, 0, TimeSpan.FromSeconds(180), "4.2 MB");
        Assert.Equal("MP3 Audio • 03:00 • 4.2 MB", noDims);

        string noDuration = MediaPreviewHelper.FormatVideoMetadata(
            "MOV Video", 1280, 720, null, "8.0 MB");
        Assert.Equal("MOV Video • 1280×720 • 8.0 MB", noDuration);
    }

    [Fact]
    public void BuildVideoPlayerHtml_ContainsRequiredPlaybackAndEscapingLogic()
    {
        string mediaUrl = "https://qikvu-media.local/clip\"'with&special.mp4";
        string html = MediaPreviewHelper.BuildVideoPlayerHtml(mediaUrl);

        Assert.Contains("<video", html);
        Assert.Contains("controls", html);
        Assert.Contains("autoplay", html);
        Assert.Contains("playsinline", html);
        Assert.Contains("preload=\"auto\"", html);
        Assert.Contains("loadedmetadata", html);
        Assert.Contains("videoWidth", html);
        Assert.Contains("postMessage", html);
        Assert.Contains("player.src =", html);
        Assert.DoesNotContain("clip\"'with&special.mp4", html);
    }
}
