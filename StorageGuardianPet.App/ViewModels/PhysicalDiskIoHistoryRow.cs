// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.ViewModels;

public sealed record DailyPhysicalDiskIoRow(
    string DateText,
    string DiskNumberText,
    string DiskName,
    string ReadText,
    string WriteText,
    string TotalText,
    string UpdatedText);

public sealed record HourlyPhysicalDiskIoRow(
    string DateText,
    string HourText,
    string DiskNumberText,
    string DiskName,
    string ReadText,
    string WriteText,
    string TotalText);
