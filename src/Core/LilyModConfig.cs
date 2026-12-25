using BaseLib.Config;

namespace Lily.Core;

/// <summary>
/// 莉莉模组配置项（预留测试选项与机制提示开关）。
/// </summary>
public sealed class LilyModConfig : SimpleModConfig
{
    /// <summary>
    /// 在战斗中以轻量提示显示攻击检定、豁免检定、魅力检定与专注检定骰面结果。
    /// Show concise dice roll banners/callouts during combat checks.
    /// </summary>
    public bool ShowDiceRollCallouts { get; set; } = true;

    /// <summary>
    /// 当大西洋雪松专属池（策划/莉莉/大西洋雪松遗物.md）仍为空时，是否允许回退到通用遗物池选取（默认关闭，严格等待专属池填表）。
    /// When 大西洋雪松遗物.md is empty, optionally allow fallback to standard relic rewards (off by default).
    /// </summary>
    public bool AllowAtlasCedarFallbackPool { get; set; } = false;
}
