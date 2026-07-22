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
