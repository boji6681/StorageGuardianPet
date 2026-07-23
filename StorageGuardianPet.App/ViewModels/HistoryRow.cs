// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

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
