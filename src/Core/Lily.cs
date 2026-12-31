using System.Collections.Generic;
using BaseLib.Abstracts;
using Godot;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Core;

/// <summary>
/// 莉莉（Lily）角色模型定义。
/// 继承 BaseLib 的 PlaceholderCharacterModel，在未补齐专属 Spine / 选人立绘动画与 专有卡牌.md 时提供完整可运行的框架与预留槽位。
/// Lily character model definition. Uses BaseLib's PlaceholderCharacterModel while preserving clean slots
/// for future art/animations (`artResources/Lily/选人界面背景.mp4`, custom Spine) and `专有卡牌.md`.
/// </summary>
public sealed class Lily : PlaceholderCharacterModel
{
    public const int BaseStartingHp = 80;
    public const int BaseStartingGold = 99;

    public override string PlaceholderID => "necrobinder";

    // ===== 视觉与音频资源路径 =====
    public override string CustomVisualPath => "res://lily/scenes/creature_visuals/lily.tscn";
    public override string CustomCharacterSelectBg => "res://lily/scenes/char_select/lily_bg.tscn";
    public override string? CustomCharacterSelectIconPath => "res://lily/images/char_select/lily_icon.png";
    public override string? CustomCharacterSelectLockedIconPath => "res://lily/images/char_select/lily_icon.png";
    public override string CustomIconTexturePath => "res://lily/images/ui/top_panel/lily_icon.png";
    public override string CustomIconOutlineTexturePath => "res://lily/images/ui/top_panel/lily_icon_outline.png";
    public override string CustomIconPath => "res://lily/scenes/ui/character_icons/lily_icon.tscn";
    public override string CustomMapMarkerPath => "res://lily/images/map/lily_map_marker.png";
    // public override string? CustomRestSiteAnimPath => "res://lily/scenes/rest_site/lily_rest_site.tscn";
    // public override string? CustomMerchantAnimPath => "res://lily/scenes/merchant/lily_merchant.tscn";

    protected override IEnumerable<string> ExtraAssetPaths => new[]
    {
        "res://lily/shaders/lily_video_nv12.gdshader",
        "res://lily/scenes/char_select/lily_bg.tscn",
        "res://lily/scenes/ui/character_icons/lily_icon.tscn",
        "res://lily/images/char_select/lily_icon.png",
        "res://lily/images/char_select/lily_bg_poster.jpg",
        "res://lily/images/ui/top_panel/lily_icon.png",
        "res://lily/images/ui/top_panel/lily_icon_outline.png",
        "res://lily/images/ui/cards/lily_card_frame_attack.png",
        "res://lily/images/ui/cards/lily_card_frame_skill.png",
        "res://lily/images/ui/cards/lily_card_frame_power.png",
        "res://lily/images/ui/cards/lily_energy_icon.png",
        "res://lily/images/ui/cards/lily_energy_icon_text.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_orb_bg.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_0.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_1.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_2.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_3.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_4.png",
        "res://lily/images/ui/combat/lily_energy/lily_energy_petal_5.png",
        "res://lily/images/map/lily_map_marker.png",
        "res://lily/images/creature_visuals/lily_idle_frame0.png",
        "res://lily/videos/lily_character_select_bg.ogv",
        "res://scenes/creature_visuals/spectral_knight.tscn",
        LilySpineRig.GunshotPath,
    };

    public override List<(string, string)>? Localization =>
        new CharacterLoc(
            Title: "莉莉",
            TitleObject: "莉莉",
            Description: "在魅惑与剧毒芬芳间摇曳的半萎白花。\n以护甲等级与豁免检定周旋于战阵，借安魂驱策被感召之敌，并以调香瓶施展法术。",
            PronounObject: "她",
            PronounSubject: "她",
            PronounPossessive: "她的",
            PossessiveAdjective: "她的",
            AromaPrinciple: "幽兰淡香",
            EndTurnPingAlive: "差不多该谢幕了吗？",
            EndTurnPingDead: "花瓣虽落，余韵犹存……",
            EventDeathPrevention: "残香尚未散尽，她拒绝在此凋零。",
            GoldMonologue: "金币撞击的声音，意外地悦耳呢。",
            CardsModifierTitle: "莉莉",
            CardsModifierDescription: "莉莉卡牌"
        );

    public override Color NameColor => new("DFB6EE");

    public override Color DialogueColor => new("564468");

    public override Color EnergyLabelOutlineColor => new("5A5468");

    public override CharacterGender Gender => CharacterGender.Feminine;

    public override int StartingHp => BaseStartingHp;

    public override int StartingGold => BaseStartingGold;

    public override CardPoolModel CardPool => ModelDb.CardPool<LilyCardPool>();

    public override RelicPoolModel RelicPool => ModelDb.RelicPool<LilyRelicPool>();

    public override PotionPoolModel PotionPool => ModelDb.PotionPool<LilyPotionPool>();

    public override IEnumerable<CardModel> StartingDeck => LilyContentRegistry.GetStartingDeck();

    public override IReadOnlyList<RelicModel> StartingRelics =>
        new RelicModel[] { ModelDb.Relic<WitheredLily>() };

    public override float AttackAnimDelay => LilySpineRig.GunshotTime;

    public override float CastAnimDelay => 0.2f;

    public override string CharacterSelectSfx => "event:/sfx/characters/necrobinder/necrobinder_select";

    public override string CharacterTransitionSfx => "event:/sfx/ui/wipe_ironclad";

    public override List<string> GetArchitectAttackVfx()
    {
        return new List<string>
        {
            "vfx/vfx_attack_slash",
            "vfx/vfx_attack_blunt"
        };
    }
}
