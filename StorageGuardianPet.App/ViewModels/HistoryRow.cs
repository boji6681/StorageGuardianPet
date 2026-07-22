namespace StorageGuardianPet.ViewModels;

public sealed record HistoryRow(
    string DateText,
    string VolumeId,
    string DiskName,
    string TemperatureText,
    string HealthText,
    string ReadText,
    string WriteText,
    string TotalText,
    string UpdatedText);
