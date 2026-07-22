namespace StorageGuardianPet.Reporting;

public sealed record DailyReportDocument(
    DateOnly ReportDate,
    string MachineName,
    long RuntimeSeconds,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<DailyReportVolume> Volumes,
    IReadOnlyList<DailyReportApplication> Applications);

public sealed record DailyReportVolume(
    string VolumeId,
    string DiskName,
    string DeviceType,
    long ReadBytes,
    long WriteBytes,
    long CumulativeWriteBytes,
    int? TemperatureCelsius,
    string HealthText,
    long? PowerOnHours);

public sealed record DailyReportApplication(
    string VolumeId,
    string ApplicationName,
    string ProcessFileName,
    long ReadBytes,
    long WriteBytes);
