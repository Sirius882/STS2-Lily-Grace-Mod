using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using Lily.Core;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using Lily.Visuals;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 莉莉专属卡牌基类：为 `策划/莉莉/专有卡牌.md` 的卡牌提供统一的 D&amp;D 机制、调香瓶消耗与目标判定接入点。
/// Base class for Lily exclusive cards (`专有卡牌.md`), wiring dice damage, saving throws,
/// perfume bottle costs, and exclusive Focus maintenance cleanly into Lily's pipelines.
/// </summary>
[Pool(typeof(LilyCardPool))]
public abstract class LilyCardModel : CustomCardModel,
    ILilyDiceDamageCard,
    ILilySaveSkillCard,
    ILilyPerfumeCostCard,
    ILilyFocusCard
{
    protected LilyCardModel(
        int baseCost,
        CardType type,
        CardRarity rarity,
        TargetType target,
        bool showInCardLibrary = true)
        : base(baseCost, type, rarity, target, showInCardLibrary)
    {
    }

    protected override bool IsPlayable
    {
        get
        {
            if (!base.IsPlayable)
            {
                return false;
            }
            int effectivePbCost = GetEffectivePerfumeBottleCost();
            if (effectivePbCost > 0)
            {
                PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(Owner);
                if (bottle == null || !bottle.CanSpend(effectivePbCost))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// 指示该卡牌是否通过 D&amp;D 攻击检定生效（默认所有 Attack 牌，技能卡如 终幕演出 可覆写为 true 以响应高爆弹 AoE）。
    /// </summary>
    public virtual bool UsesAttackCheck => Type == CardType.Attack;

    protected bool IsPiercingAoEActive =>
        CombatState != null &&
        base.TargetType == TargetType.AnyEnemy &&
        UsesAttackCheck &&
        (Owner?.Creature.HasPower<LilyPiercingBulletPower>() ?? false);

    public override TargetType TargetType =>
        IsPiercingAoEActive ? TargetType.AllEnemies : base.TargetType;

    protected AttackCommand BuildPiercingAwareAttack(CardPlay cardPlay, decimal damage = 0m)
    {
        AttackCommand cmd = DamageCmd.Attack(damage).FromCard(this, cardPlay);
        if (cardPlay.Target != null && !IsPiercingAoEActive)
        {
            return cmd.Targeting(cardPlay.Target);
        }
        ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
        return combatState != null ? cmd.TargetingAllOpponents(combatState) : cmd;
    }

    protected IReadOnlyList<Creature> ResolveEnemyTargets(CardPlay cardPlay)
    {
        if (cardPlay.Target != null && !IsPiercingAoEActive)
        {
            return new[] { cardPlay.Target };
        }
        ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
        return combatState?.HittableEnemies.Where(CanTargetCreature).ToList() ?? new List<Creature>();
    }

    /// <summary>
    /// 若卡牌对单个目标有额外前置条件（如 Surprise Strike 必须拥有优势或必定重击），覆写此方法。
    /// </summary>
    public virtual bool CanTargetCreature(Creature target) => true;

    /// <summary>
    /// 指示该卡牌是否属于调香瓶（PB）消耗卡牌（用于 NCard 在常规能耗图标旁显示瓶子图标，包含升级/减费至 0 后的情况）。
    /// </summary>
    public virtual bool HasPerfumeBottleCost =>
        PerfumeBottleCost > 0 ||
        (IsMutable && CanonicalInstance is LilyCardModel canonical && canonical.PerfumeBottleCost > 0);

    public int CanonicalPerfumeBottleCost =>
        (IsMutable && CanonicalInstance is LilyCardModel canonical ? canonical : this).PerfumeBottleCost;

    public bool WasPerfumeBottleCostReducedByUpgrade =>
        HasPerfumeBottleCost && GetBasePerfumeBottleCost() < CanonicalPerfumeBottleCost;

    internal bool IsPlayableIgnoringPerfumeCost() => base.IsPlayable;

    internal bool IsPerfumeBottleCostMissing()
    {
        int effectivePbCost = GetEffectivePerfumeBottleCost();
        if (effectivePbCost <= 0 || CombatState == null)
        {
            return false;
        }
        PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(Owner);
        return bottle == null || !bottle.CanSpend(effectivePbCost);
    }

    internal bool IsPerfumeBottleCostOnlyBlocker()
    {
        if (!base.IsPlayable || !IsPerfumeBottleCostMissing())
        {
            return false;
        }
        if (CanPlay(out UnplayableReason reason, out _))
        {
            return false;
        }
        return (reason & ~UnplayableReason.BlockedByCardLogic) == UnplayableReason.None;
    }

    /// <summary>
    /// 计算扣除回合内调香瓶减费（如 梦铃的祷声 Dreambell Chime）前的原始调香瓶费用；X 费联动卡可覆写此方法。
    /// </summary>
    public virtual int GetBasePerfumeBottleCost(int? xEnergyOverride = null) => PerfumeBottleCost;

    /// <summary>
    /// 计算当前实际需消耗的调香瓶数量（应用 梦铃的祷声 减费，最低为 0）。
    /// </summary>
    public int GetEffectivePerfumeBottleCost(int? xEnergyOverride = null)
    {
        int baseCost = GetBasePerfumeBottleCost(xEnergyOverride);
        if (baseCost <= 0)
        {
            return 0;
        }
        int reduction = Owner?.Creature.GetPowerAmount<LilyMendAndCleansePower>() ?? 0;
        return Math.Max(0, baseCost - reduction);
    }

    /// <summary>
    /// 在卡牌结算时扣除对应数量的调香瓶；若为重放（PlayIndex &gt; 0）则不重复消耗。
    /// </summary>
    protected bool TrySpendPerfumeBottles(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay = null, int? xEnergyOverride = null)
    {
        int effectiveCost = GetEffectivePerfumeBottleCost(xEnergyOverride);
        if (effectiveCost <= 0 || (cardPlay != null && cardPlay.PlayIndex > 0))
        {
            return true;
        }
        return PerfumeBlendingBottle.GetFor(Owner)?.TrySpend(effectiveCost) ?? false;
    }

    /// <summary>
    /// 若本卡牌作为攻击牌使用伤害骰公式，返回骰式（返回 null 时回退至牌面伤害值）。
    /// </summary>
    public virtual LilyDiceExpression? GetAttackDamageDice(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay) => null;

    /// <summary>
    /// 附加在本卡牌上的临时/专属攻击加值偏移（将与莉莉自身 attack_bonus 相加）。
    /// </summary>
    public virtual int GetCardAttackBonusOffset(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay) => 0;

    /// <summary>
    /// 若本卡牌触发豁免类技能流程（Save Skill），返回豁免类型、基础 DC 与成功/失败结果规约。
    /// </summary>
    public virtual LilySaveSkillSpec? GetSaveSkillSpec(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay) => null;

    /// <summary>
    /// 本卡牌额外消耗/需求消耗的调香瓶（法术位）数量；0 表示不消耗。
    /// </summary>
    public virtual int PerfumeBottleCost => 0;

    /// <summary>
    /// 本卡牌是否属于必须“专注（Focus）”维持的效果（同一时间仅能维持一个专注效果）。
    /// </summary>
    public virtual ILilyFocusEffect? CreateFocusEffect() => null;
}

/// <summary>
/// 支持 D&amp;D 伤害骰的攻击卡接口（Step 2 掷伤害骰并在重击时翻倍）。
/// Implement on Attack cards that define D&amp;D dice damage expressions (e.g., 2d6+3).
/// </summary>
public interface ILilyDiceDamageCard
{
    LilyDiceExpression? GetAttackDamageDice(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay);

    int GetCardAttackBonusOffset(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay);
}

/// <summary>
/// 支持 D&amp;D 豁免检定流程的技能/法术卡接口。
/// Implement on cards that resolve via target Saving Throws against `base_dc + Lily.dc_modifier`.
/// </summary>
public interface ILilySaveSkillCard
{
    LilySaveSkillSpec? GetSaveSkillSpec(MegaCrit.Sts2.Core.Entities.Cards.CardPlay? cardPlay);
}

/// <summary>
/// 消耗调香瓶（法术位）卡牌接口。
/// </summary>
public interface ILilyPerfumeCostCard
{
    int PerfumeBottleCost { get; }
}

/// <summary>
/// 需要“专注”维持的卡牌接口（与玩家当前 Focus 互斥，受击时触发 Focus 检定）。
/// </summary>
public interface ILilyFocusCard
{
    ILilyFocusEffect? CreateFocusEffect();
}

/// <summary>
/// 标记多段攻击卡牌在所有伤害段数之间共享同一次攻击检定结果（如 终幕演出）。
/// </summary>
public interface ILilySharedAttackRollCard
{
    bool ShareAttackRollAcrossHits => true;
}

/// <summary>
/// 豁免技能成功后的处理模式。
/// </summary>
public enum LilySaveSuccessEffect
{
    NoDamage = 0,
    HalfDamage = 1,
    FullDamage = 2
}

/// <summary>
/// 莉莉豁免检定技能牌的参数描述。
/// </summary>
public readonly record struct LilySaveSkillSpec(
    int BaseDc,
    LilySaveSuccessEffect OnSaveSuccess = LilySaveSuccessEffect.HalfDamage,
    LilyDiceExpression? AoEDamageDice = null,
    int FlatFallbackDamage = 0,
    bool NegateSecondaryEffectOnSave = true);

[HarmonyPatch(typeof(CardModel), nameof(CardModel.IsValidTarget))]
internal static class LilyCardIsValidTargetPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, Creature? target, ref bool __result)
    {
        if (__result && __instance is LilyCardModel lilyCard && target != null)
        {
            __result = lilyCard.CanTargetCreature(target);
        }
    }
}

// 原“即兴发挥”改名后沿用旧存档中的升级、附魔和入牌楼层。
[HarmonyPatch(typeof(CardModel), nameof(CardModel.FromSerializable))]
internal static class LilyBraverThisTimeMigration
{
    [HarmonyPrefix]
    private static void Prefix(MegaCrit.Sts2.Core.Saves.Runs.SerializableCard save)
    {
        if (save.Id?.Entry == "LILY-LILY_IMPROVISE")
            save.Id = ModelDb.Card<LilyFirstMeet>().Id;
    }
}

internal static class LilyCardBuffHelpers
{
    public static IReadOnlyList<IHoverTip> BuildStaticTips(params string[] staticKeys)
    {
        List<IHoverTip> tips = new();
        foreach (string key in staticKeys)
        {
            LocString title = new("static_hover_tips", $"{key}.title");
            LocString desc = new("static_hover_tips", $"{key}.description");
            if (title.Exists() && desc.Exists())
            {
                tips.Add(new HoverTip(title, desc));
            }
        }
        return tips;
    }

    public static async Task ApplyBladeWardAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int turns,
        bool withAcBonus,
        CardModel? sourceCard)
    {
        if (target.IsDead || turns <= 0)
        {
            return;
        }
        LilyBladeWardPower? existing = target.GetPower<LilyBladeWardPower>();
        if (existing != null)
        {
            if (withAcBonus)
            {
                existing.EnableAcBonus();
            }
            int delta = Math.Max(0, turns - existing.Amount);
            if (delta > 0)
            {
                await PowerCmd.Apply(choiceContext, existing, target, delta, applier, sourceCard);
            }
        }
        else
        {
            LilyBladeWardPower power = (LilyBladeWardPower)ModelDb.Power<LilyBladeWardPower>().ToMutable();
            if (withAcBonus)
            {
                power.EnableAcBonus();
            }
            await PowerCmd.Apply(choiceContext, power, target, turns, applier, sourceCard);
        }
    }

    public static async Task ApplyBlessAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int turns,
        CardModel? sourceCard)
    {
        if (target.IsDead || turns <= 0)
        {
            return;
        }
        await PowerCmd.Apply<LilyBlessPower>(choiceContext, target, turns, applier, sourceCard);
    }
}

public abstract class LilyChoiceTokenCard : LilyCardModel
{
    protected LilyChoiceTokenCard()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }

    public override bool CanBeGeneratedInCombat => false;

    public override string PortraitPath => this switch
    {
        LilyPhantasmsEndSpendChoice => "res://lily/images/packed/card_portraits/lily/LilyPhantasmsEnd.webp",
        LilyMetasInterventionMonsterChoice => "res://lily/images/packed/card_portraits/lily/LilyMetasIntervention.webp",
        _ => "res://lily/images/packed/card_portraits/lily/LilyDreamDistillation.webp"
    };

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}
