namespace StorageGuardianPet.ViewModels;

public sealed record HourlyApplicationRow(
    string DateText,
    string HourText,
    string VolumeId,
    string ApplicationName,
    string ProcessFileName,
    string ReadText,
    string WriteText,
    string TotalText);
