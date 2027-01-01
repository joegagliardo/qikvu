using System.Text.Json;
using System.Text.Json.Serialization;
using QikVu.Core.Models;

namespace QikVu.Core.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsPath;
    private AppSettings _current;

    public SettingsService(string? customSettingsPath = null)
    {
        _settingsPath = customSettingsPath ?? GetDefaultSettingsPath();
        _current = LoadInternal();
    }

    public string SettingsPath => _settingsPath;

    public AppSettings Current => _current;

    public event EventHandler<AppSettings>? SettingsChanged;

    public static string GetDefaultSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
            appData = AppContext.BaseDirectory;
        return Path.Combine(appData, "QikVu", "settings.json");
    }

    public AppSettings Reload()
    {
        _current = LoadInternal();
        SettingsChanged?.Invoke(this, _current);
        return _current;
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        // Ensure sane bounds
        settings.MaxPreviewScreenFraction = Math.Clamp(settings.MaxPreviewScreenFraction, 0.45, 0.96);
        if (settings.TriggerKey is null || settings.TriggerKey.VirtualKeyCode <= 0)
            settings.TriggerKey = TriggerKeyBinding.DefaultSpace();
        if (settings.EnabledCategories is null)
            settings.EnabledCategories = new PreviewCategorySettings();

        var dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var tempPath = _settingsPath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _settingsPath, overwrite: true);

        _current = settings.Clone();
        SettingsChanged?.Invoke(this, _current);
    }

    private AppSettings LoadInternal()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.TriggerKey ??= TriggerKeyBinding.DefaultSpace();
                    loaded.EnabledCategories ??= new PreviewCategorySettings();
                    loaded.MaxPreviewScreenFraction = Math.Clamp(loaded.MaxPreviewScreenFraction, 0.45, 0.96);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults if the file is corrupted or inaccessible.
        }

        return new AppSettings();
    }
}
