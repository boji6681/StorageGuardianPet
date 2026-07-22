using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 判断盘符选择器的可见项目是否发生变化。
/// 容量/剩余空间变化只更新详情，不应重建按钮并打断鼠标选择。
/// </summary>
public static class VolumeSelectorComparer
{
    public static bool HaveSameSelectors(
        IReadOnlyList<VolumePreview> current,
        IReadOnlyList<VolumePreview> refreshed)
    {
        if (current.Count != refreshed.Count)
        {
            return false;
        }

        for (var index = 0; index < current.Count; index++)
        {
            if (!string.Equals(
                    current[index].Id,
                    refreshed[index].Id,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    current[index].SelectorLabel,
                    refreshed[index].SelectorLabel,
                    StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
