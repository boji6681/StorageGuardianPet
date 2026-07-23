// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Themes;

/// <summary>
/// 内置的十套主题。默认使用樱花粉云朵猫主题。
/// </summary>
public static class ThemeCatalog
{
    public const string DefaultThemeId = "cherry-cloud";

    public static IReadOnlyList<ThemeDefinition> All { get; } =
    [
        new(
            "glacier-blue", "冰川蓝白守护猫", "明亮、清爽的 Windows 11 蓝白风格",
            "pet-glacier-blue.png",
            "#F5F9FF", "#FFFFFFFF", "#E7F0FF", "#397CF6", "#2D68D9", "#10BCA8",
            "#17324F", "#60748E", "#B7D0F3", "#0BAA98", "#F08B35", "#609C38",
            "#E75A48", "#A53A2F", "#55708F"),
        new(
            "mint-mecha", "薄荷青机械猫", "轻盈的薄荷绿科技风格",
            "pet-mint-mecha.png",
            "#F2FCF8", "#FFFFFFFF", "#DDF5EC", "#18A88A", "#118A73", "#29C7BC",
            "#16463E", "#5B7C75", "#A7DCCB", "#0C9E88", "#EA9141", "#68A13E",
            "#E45C4A", "#A63B31", "#4B776C"),
        new(
            "warm-orange", "暖橙奶油猫", "温暖亲切的奶油橙桌面宠物风格",
            "pet-warm-orange.png",
            "#FFF8EF", "#FFFFFDF9", "#FCE8D2", "#E9822E", "#C86A20", "#F2AC48",
            "#50321E", "#836B59", "#E9C7A5", "#2FA99B", "#E8752B", "#73A144",
            "#D94F42", "#96382F", "#80624A"),
        new(
            "nebula-purple", "星云紫智能猫", "柔和紫罗兰与蓝紫高光的未来感",
            "pet-nebula-purple.png",
            "#FAF6FF", "#FFFFFFFF", "#EEE4FF", "#8255E7", "#6940C8", "#32B8D4",
            "#352652", "#76688B", "#CDB9ED", "#2BA6C2", "#EE8A45", "#6EA448",
            "#E05262", "#9D3342", "#6F5A8D"),
        new(
            "jade-spirit", "玉青守护灵猫", "白玉与翡翠色的安静守护风格",
            "pet-jade-spirit.png",
            "#F4FBF7", "#FFFFFFFF", "#DFF3E8", "#168E6B", "#0F7458", "#39BFA0",
            "#183F34", "#647B74", "#ADD8C5", "#128E77", "#E4923D", "#5E9B3B",
            "#DB5849", "#963B32", "#4F7365"),
        new(
            "cherry-cloud", "樱花粉云朵猫", "柔和樱花粉与云朵白的治愈风格",
            "pet-cherry-cloud.png",
            "#FFF7FA", "#FFFFFFFF", "#FCE5EE", "#E76598", "#C94D80", "#6E9FE9",
            "#4C2A39", "#836A75", "#EDBED0", "#2EAAA0", "#E78045", "#6E9F49",
            "#D94E5C", "#943541", "#8A6072"),
        new(
            "ocean-coral", "海洋蓝珊瑚猫", "明快海蓝与珊瑚橙的活力风格",
            "pet-ocean-coral.png",
            "#F1FBFD", "#FFFFFFFF", "#DCF3F7", "#187FCD", "#1268AA", "#F1785E",
            "#173C56", "#5F7889", "#ABD7E2", "#079D9A", "#EF7A4F", "#5C9D43",
            "#DE5548", "#98382F", "#4C7486"),
        new(
            "moonlight-silver", "月光银蓝猫", "银白与月光蓝的精致冷色风格",
            "pet-moonlight-silver.png",
            "#F5F8FC", "#FFFFFFFF", "#E5EDF7", "#547FC1", "#416AA9", "#66B9E8",
            "#23364E", "#68788D", "#BDCEE2", "#2B9DB0", "#E68A42", "#679B43",
            "#DC584B", "#963B32", "#5C6F88"),
        new(
            "forest-lime", "森林青柠猫", "奶油底色配森林绿与青柠高光",
            "pet-forest-lime.png",
            "#F8FBEF", "#FFFFFEFA", "#E9F2D2", "#5A9627", "#467C1C", "#9CCB32",
            "#30431E", "#6E7C60", "#C9D9A9", "#2B9B83", "#E18A36", "#649438",
            "#D85748", "#963B31", "#66784D"),
        new(
            "cyber-neon", "赛博霓虹猫", "高饱和蓝紫霓虹，可选的深色主题",
            "pet-cyber-neon.png",
            "#122452", "#182E63", "#203C78", "#1F8FFF", "#1474D6", "#21E5E0",
            "#F2F7FF", "#B8C9E9", "#4266A0", "#21E5E0", "#FF9B4E", "#A8DC58",
            "#FF6578", "#FFD2D8", "#091735")
    ];
}
