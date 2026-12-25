using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace Lily.Core;

/// <summary>
/// 莉莉专属卡牌池（含专属高分辨率攻击/技能/能力白金百合卡框）。
/// Lily's character card pool with custom high-res monochrome lily card frames.
/// </summary>
public sealed class LilyCardPool : CustomCardPoolModel
{
    private static Texture2D? _attackFrame;
    private static Texture2D? _skillFrame;
    private static Texture2D? _powerFrame;

    private static Texture2D AttackFrame => LoadFrame(ref _attackFrame, "res://lily/images/ui/cards/lily_card_frame_attack.png");
    private static Texture2D SkillFrame => LoadFrame(ref _skillFrame, "res://lily/images/ui/cards/lily_card_frame_skill.png");
    private static Texture2D PowerFrame => LoadFrame(ref _powerFrame, "res://lily/images/ui/cards/lily_card_frame_power.png");

    private static Texture2D LoadFrame(ref Texture2D? cache, string path)
    {
        // PreloadManager 在退出单局回到主菜单时会释放未复用缓存中的 CompressedTexture2D，
        // 若直接保留静态引用会导致下一局 NCard.UpdatePortrait 访问已释放对象并抛出 ObjectDisposedException。
        if (!GodotObject.IsInstanceValid(cache))
        {
            cache = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        }
        return cache!;
    }

    public override string Title => "Lily";

    public override string EnergyColorName => "lily";

    public override string? BigEnergyIconPath => "res://lily/images/ui/cards/lily_energy_icon.png";

    public override string? TextEnergyIconPath => "res://lily/images/ui/cards/lily_energy_icon_text.png";

    public override Color EnergyOutlineColor => new("5A5468");

    public override string CardFrameMaterialPath => "card_frame_red";

    // 已绘制好颜色的卡框使用中性 HSV 乘数，避免着色器偏色或去饱和。
    public override float H => 1f;
    public override float S => 1f;
    public override float V => 1f;

    public override Color DeckEntryCardColor => new("C59CE0");

    public override Color ShaderColor => new("B377DC");

    public override bool IsColorless => false;

    public override Texture2D? CustomFrame(CustomCardModel card)
    {
        return card.Type switch
        {
            CardType.Attack => AttackFrame,
            CardType.Power => PowerFrame,
            _ => SkillFrame,
        };
    }
}

/// <summary>
/// 莉莉专属遗物池（包含凋零的百合、调香瓶、大西洋雪松等核心遗物；也为大西洋雪松池留有扩展入口）。
/// Lily's relic pool.
/// </summary>
public sealed class LilyRelicPool : CustomRelicPoolModel
{
    public override string EnergyColorName => "necrobinder";
}

/// <summary>
/// 莉莉专属药水池（预留扩展槽位，未设计新药水时不注入自创内容）。
/// Lily's potion pool (reserved extension slot).
/// </summary>
public sealed class LilyPotionPool : CustomPotionPoolModel
{
    public override string EnergyColorName => "necrobinder";
}
