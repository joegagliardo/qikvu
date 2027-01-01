using QikVu.Core.Models;
using QikVu.Core.Services;
using Xunit;

namespace QikVu.Core.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsFile;

    public SettingsServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QikVu_SettingsTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _settingsFile = Path.Combine(_tempDir, "settings.json");
    }

    [Fact]
    public void DefaultSettings_UsesSpaceTriggerKey()
    {
        var svc = new SettingsService(_settingsFile);
        Assert.Equal(0x20, svc.Current.TriggerKey.VirtualKeyCode);
        Assert.Equal("Space", svc.Current.TriggerKey.DisplayText);
        Assert.True(svc.Current.TriggerKey.Matches(0x20, false, false, false, false));
        Assert.False(svc.Current.TriggerKey.Matches(0x20, true, false, false, false));
    }

    [Fact]
    public void SaveAndReload_PersistsCustomTriggerKeyAndFlags()
    {
        var svc = new SettingsService(_settingsFile);
        bool eventFired = false;
        svc.SettingsChanged += (_, _) => eventFired = true;

        var updated = svc.Current.Clone();
        updated.TriggerKey = new TriggerKeyBinding
        {
            VirtualKeyCode = 0x72,
            KeyName = "F3",
            Ctrl = true,
            Shift = true
        };
        updated.Theme = AppTheme.Light;
        updated.ImageStartupMode = ImageStartupDisplayMode.FitToScreen;
        updated.MaxPreviewScreenFraction = 0.85;
        updated.ShowInfoCardForUnsupportedFiles = true;
        updated.EnabledCategories.Video = false;

        svc.Save(updated);

        Assert.True(eventFired);
        Assert.True(File.Exists(_settingsFile));

        var reloaded = new SettingsService(_settingsFile);
        Assert.Equal(0x72, reloaded.Current.TriggerKey.VirtualKeyCode);
        Assert.Equal("Ctrl + Shift + F3", reloaded.Current.TriggerKey.DisplayText);
        Assert.True(reloaded.Current.TriggerKey.Matches(0x72, true, false, true, false));
        Assert.Equal(AppTheme.Light, reloaded.Current.Theme);
        Assert.Equal(ImageStartupDisplayMode.FitToScreen, reloaded.Current.ImageStartupMode);
        Assert.Equal(0.85, reloaded.Current.MaxPreviewScreenFraction);
        Assert.True(reloaded.Current.ShowInfoCardForUnsupportedFiles);
        Assert.False(reloaded.Current.EnabledCategories.Video);
    }

    [Theory]
    [InlineData(0x10, true)]
    [InlineData(0x11, true)]
    [InlineData(0x12, true)]
    [InlineData(0x5B, true)]
    [InlineData(0x20, false)]
    [InlineData(0x72, false)]
    public void IsModifierVirtualKey_WorksCorrectly(int vk, bool expected)
    {
        Assert.Equal(expected, TriggerKeyBinding.IsModifierVirtualKey(vk));
    }

    [Fact]
    public void ImageDisplayLayout_FitModesScaleDownOversizedImagesToViewport()
    {
        var (w, h, scale) = ImageDisplayLayout.CalculateDisplaySize(
            imageWidth: 4000, imageHeight: 3000,
            viewportWidth: 1920, viewportHeight: 1080,
            mode: ImageStartupDisplayMode.FitToScreen);

        Assert.Equal(0.36, scale, precision: 3);
        Assert.Equal(1440, w, precision: 1);
        Assert.Equal(1080, h, precision: 1);
    }

    [Fact]
    public void ImageDisplayLayout_FitModesDoNotUpscaleSmallImages()
    {
        var (w, h, scale) = ImageDisplayLayout.CalculateDisplaySize(
            imageWidth: 400, imageHeight: 300,
            viewportWidth: 1920, viewportHeight: 1080,
            mode: ImageStartupDisplayMode.FitToScreen);

        Assert.Equal(1.0, scale, precision: 3);
        Assert.Equal(400, w, precision: 1);
        Assert.Equal(300, h, precision: 1);
    }

    [Fact]
    public void ImageDisplayLayout_ActualResolutionKeepsNativeDimensions()
    {
        var (w, h, scale) = ImageDisplayLayout.CalculateDisplaySize(
            imageWidth: 4000, imageHeight: 3000,
            viewportWidth: 1920, viewportHeight: 1080,
            mode: ImageStartupDisplayMode.ActualResolution);

        Assert.Equal(1.0, scale, precision: 3);
        Assert.Equal(4000, w, precision: 1);
        Assert.Equal(3000, h, precision: 1);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
