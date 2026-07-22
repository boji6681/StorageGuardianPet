using System.Text.Json;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 在便携版设置目录中保存当前主题。文件损坏时安全回退到默认主题。
/// </summary>
public sealed class ThemePreferenceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath;

    public ThemePreferenceStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
    }

    public string Load(string defaultThemeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultThemeId);
        try
        {
            if (!File.Exists(_filePath))
            {
                return defaultThemeId;
            }

            var preference = JsonSerializer.Deserialize<ThemePreference>(
                File.ReadAllText(_filePath),
                JsonOptions);
            return string.IsNullOrWhiteSpace(preference?.ThemeId)
                ? defaultThemeId
                : preference.ThemeId.Trim();
        }
        catch (JsonException)
        {
            return defaultThemeId;
        }
        catch (IOException)
        {
            return defaultThemeId;
        }
        catch (UnauthorizedAccessException)
        {
            return defaultThemeId;
        }
    }

    public void Save(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = _filePath + ".tmp";
        File.WriteAllText(
            temporaryPath,
            JsonSerializer.Serialize(new ThemePreference(themeId.Trim()), JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }

    private sealed record ThemePreference(string ThemeId);
}
