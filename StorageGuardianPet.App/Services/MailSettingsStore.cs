using System.IO;
using System.Text.Json;

namespace StorageGuardianPet.Services;

public sealed class MailSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public MailSettingsStore(string filePath) => _filePath = filePath;

    public MailSettings Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize<MailSettings>(File.ReadAllText(_filePath), JsonOptions)
                  ?? MailSettings.Default
                : MailSettings.Default;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return MailSettings.Default;
        }
    }

    public void Save(MailSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temporaryPath = _filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }
}
