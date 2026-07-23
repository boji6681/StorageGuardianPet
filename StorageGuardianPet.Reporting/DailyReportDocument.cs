// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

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
