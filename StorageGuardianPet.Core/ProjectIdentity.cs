// Storage Guardian Pet（硬盘守护精灵）original project identity.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core;

/// <summary>
/// 提供编译进程序集的原始项目身份。此信息用于“关于”页面、版本验证和发行说明。
/// </summary>
public static class ProjectIdentity
{
    public const string ProductName = "Storage Guardian Pet（硬盘守护精灵）";
    public const string DisplayName = "硬盘桌面助手";
    public const string Version = "0.9.8.1";
    public const string OriginalAuthor = "boji6681";
    public const string ProjectId = "SGP-2026-BOJI6681";
    public const string RepositoryUrl = "https://github.com/boji6681/StorageGuardianPet";
    public const string ProjectCreatedDate = "2026-07-22";
    public const string CopyrightNotice = "Copyright © 2026 boji6681. All rights reserved.";

    public static string AttributionText =>
        $"{ProductName}\n" +
        $"原始创意与产品设计：{OriginalAuthor}\n" +
        $"项目唯一编号：{ProjectId}\n" +
        $"原始项目地址：{RepositoryUrl}\n" +
        CopyrightNotice;
}
