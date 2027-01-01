using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Mechanics;

/// <summary>
/// 专注技能效果契约：接入专注槽位上限、替换与受击打断检查。
/// </summary>
public interface ILilyFocusEffect
{
    string EffectId { get; }
    string DisplayName { get; }
    Task OnFocusStartedAsync(Creature owner);
    Task OnFocusEndedAsync(Creature owner, bool interrupted);
}

/// <summary>
/// 莉莉专注（Focus / Concentration）核心规则实现（对应 角色基础.md §7，支持战地施法者双专注）。
/// </summary>
public static class LilyFocusSystem
{
    public static int GetMaxFocusSlots(Creature? owner) =>
        owner?.HasPower<LilyWarCasterPower>() == true ? 2 : 1;

    /// <summary>
    /// 启动新的专注效果：默认最多 1 个（持有战地施法者时最多 2 个）；达到上限时先终止最早启动的专注效果。
    /// </summary>
    public static async Task StartFocusAsync(Creature owner, ILilyFocusEffect newEffect, bool replaceSameEffectId = false)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(newEffect);

        int maxSlots = GetMaxFocusSlots(owner);
        LilyFocusPower? existing = owner.GetPower<LilyFocusPower>();
        if (existing != null)
        {
            if (replaceSameEffectId)
            {
                List<ILilyFocusEffect> sameEffects = existing.TakeEffectsById(newEffect.EffectId);
                foreach (ILilyFocusEffect same in sameEffects)
                {
                    await same.OnFocusEndedAsync(owner, interrupted: false);
                }
            }

            existing = owner.GetPower<LilyFocusPower>();
            while (existing != null && existing.ActiveEffects.Count >= maxSlots)
            {
                ILilyFocusEffect? evicted = existing.RemoveOldestEffect();
                if (evicted == null)
                {
                    break;
                }
                await evicted.OnFocusEndedAsync(owner, interrupted: false);
                existing = owner.GetPower<LilyFocusPower>();
            }

            existing = owner.GetPower<LilyFocusPower>();
            if (existing != null && existing.Owner == owner)
            {
                existing.AddEffect(newEffect);
                await newEffect.OnFocusStartedAsync(owner);
                LilyMonsterStatPowerBase.Refresh(owner);
                return;
            }
        }

        LilyFocusPower power = (LilyFocusPower)ModelDb.Power<LilyFocusPower>().ToMutable();
        power.AddEffect(newEffect);
        await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, owner, 1m, owner, null);
        await newEffect.OnFocusStartedAsync(owner);
        LilyMonsterStatPowerBase.Refresh(owner);
    }

    /// <summary>
    /// 结束指定的单一专注效果（如目标醒来、幻影阵亡、增益到期），不影响其他专注槽位。
    /// </summary>
    public static async Task EndFocusAsync(Creature owner, ILilyFocusEffect effect, bool interrupted)
    {
        LilyFocusPower? power = owner.GetPower<LilyFocusPower>();
        if (power == null || !power.RemoveEffect(effect))
        {
            return;
        }

        if (power.ActiveEffects.Count == 0)
        {
            await PowerCmd.Remove(power);
        }

        await effect.OnFocusEndedAsync(owner, interrupted);
        LilyMonsterStatPowerBase.Refresh(owner);

        if (interrupted)
        {
            LilyCalloutHelper.ShowKey(owner, "FOCUS_BROKEN");
        }
    }

    /// <summary>
    /// 主动结束或因受击打断全部专注效果。
    /// </summary>
    public static async Task EndFocusAsync(Creature owner, bool interrupted)
    {
        LilyFocusPower? power = owner.GetPower<LilyFocusPower>();
        if (power == null)
        {
            return;
        }

        List<ILilyFocusEffect> effects = power.TakeAllEffects();
        await PowerCmd.Remove(power);

        foreach (ILilyFocusEffect effect in effects)
        {
            await effect.OnFocusEndedAsync(owner, interrupted);
        }
        LilyMonsterStatPowerBase.Refresh(owner);

        if (interrupted)
        {
            LilyCalloutHelper.ShowKey(owner, "FOCUS_BROKEN");
        }
    }

    public static bool IsMaintainingFocus(Creature? owner)
    {
        return owner?.GetPower<LilyFocusPower>()?.ActiveEffects.Count > 0;
    }

    public static bool IsMaintainingFocusEffect(Creature? owner, ILilyFocusEffect? effect)
    {
        return effect != null && (owner?.GetPower<LilyFocusPower>()?.ContainsEffect(effect) ?? false);
    }

    /// <summary>
    /// 计算专注检定 DC（对应 角色基础.md §7）：
    /// base DC = max(floor(damage / 2), 10);
    /// 若受击前当前生命值 > 50% 最大生命值，则 DC -= 2（允许降到 10 以下）。
    /// </summary>
    public static int CalculateFocusDc(decimal damage, int preHitHp, int maxHp)
    {
        int clampedDamage = Math.Max(0, (int)Math.Floor(damage));
        int dc = Math.Max(clampedDamage / 2, 10);
        if (maxHp > 0 && preHitHp * 2 > maxHp)
        {
            dc -= 2;
        }
        return dc;
    }

    /// <summary>
    /// 纯规则判定：给定 1d20 骰面、调整值与 DC，返回是否打断专注。
    /// `roll == 1` 或 `total &lt; DC` 失败（打断）；否则（含 Nat 20）维持。
    /// </summary>
    public static bool EvaluateFocusMaintained(LilyD20RollResult roll)
    {
        if (roll.IsNat1)
        {
            return false;
        }
        if (roll.IsNat20)
        {
            return true;
        }
        return roll.Total >= roll.Dc;
    }

    /// <summary>
    /// 在莉莉受击（含被 AC 或原版格挡挡下）时执行专注检定。
    /// </summary>
    public static async Task<bool> ResolveHitFocusCheckAsync(
        Creature lilyCreature,
        decimal hitDamage,
        int preHitHp,
        int maxHp,
        Rng? rngOverride = null,
        Creature? attacker = null)
    {
        if (!IsMaintainingFocus(lilyCreature) || lilyCreature.IsDead)
        {
            return false;
        }

        LilyFocusAutoSuccessPower? autoSuccess = lilyCreature.GetPower<LilyFocusAutoSuccessPower>();
        if (autoSuccess != null && autoSuccess.Amount > 0)
        {
            autoSuccess.TriggerFlash();
            await PowerCmd.Decrement(autoSuccess);
            LilyCalloutHelper.ShowKey(lilyCreature, "FOCUS_MAINTAINED");
            Log.Info($"[Lily Focus] {lilyCreature.Name} auto-succeeded Focus Check via Perfume Shield.");
            return true;
        }

        int dc = CalculateFocusDc(hitDamage, preHitHp, maxHp);
        Rng rng = LilyDice.GetDeterministicRng(lilyCreature.CombatState?.RunState, rngOverride);
        int modifier = LilyStatService.GetFocusCheckBonus(lilyCreature)
            + LilyStatService.RollFocusCheckBonus(lilyCreature, rng);
        int advLevel = LilyStatService.GetAdvantageLevel(lilyCreature.Player, lilyCreature, LilyRollKind.FocusCheck, attacker);

        LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(lilyCreature.Player, lilyCreature, rng, advLevel, modifier, dc);
        bool maintained = EvaluateFocusMaintained(roll);

        Log.Info($"[Lily Focus] {lilyCreature.Name} rolled {roll.NaturalRoll} (mod {modifier:+0;-0;+0}, total {roll.Total}){roll.FormatDiceSuffix()} vs DC {dc} (dmg={hitDamage}, preHp={preHitHp}/{maxHp}) => {(maintained ? "MAINTAINED" : "BROKEN")}");

        if (!maintained)
        {
            await EndFocusAsync(lilyCreature, interrupted: true);
        }
        else
        {
            LilyCalloutHelper.ShowKey(lilyCreature, "FOCUS_MAINTAINED");
        }

        return maintained;
    }
}
