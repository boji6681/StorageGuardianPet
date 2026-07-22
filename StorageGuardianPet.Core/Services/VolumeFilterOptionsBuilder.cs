namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 合并当前已识别卷与历史记录中的卷，确保筛选器不会因某个小时没有活动而漏掉盘符。
/// </summary>
public static class VolumeFilterOptionsBuilder
{
    public static IReadOnlyList<string> Build(
        IEnumerable<string> knownVolumeIds,
        IEnumerable<string> historicalVolumeIds) =>
        knownVolumeIds
            .Concat(historicalVolumeIds)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim().TrimEnd('\\').ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
