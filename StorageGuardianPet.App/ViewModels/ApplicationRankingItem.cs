// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.ViewModels;

/// <summary>
/// 悬停面板中的单条应用读写排名。
/// </summary>
public sealed record ApplicationRankingItem(
    int Rank,
    string ApplicationName,
    string ProcessFileName,
    string AmountText,
    string? ExecutablePath);
