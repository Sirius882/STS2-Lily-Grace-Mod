using System.Linq;
using BaseLib.Abstracts;
using HarmonyLib;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Powers;

/// <summary>
/// 敌方怪物 D&amp;D 数值投影能力基类：仅在敌人血条下方以 Power 形式展示非零的 AC / 攻击加值 / 豁免加值 / DC。
/// 数值为 0 时移除不显示；非零时 Amount 与 DisplayAmount 完全一致，确保角标与悬停说明始终相符。
/// </summary>
public abstract class LilyMonsterStatPowerBase : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => true;

    protected abstract int ComputeValue(Creature creature);

    internal static void RefreshAll(ICombatState? combatState)
    {
        if (combatState == null)
        {
            return;
        }
        foreach (Creature creature in combatState.Creatures.ToList())
        {
            Refresh(creature);
        }
    }

    internal static void Refresh(Creature? creature)
    {
        if (creature == null || creature.IsDead || creature.CombatState == null)
        {
            return;
        }
        SyncSingle<LilyMonsterAcPower>(creature);
        SyncSingle<LilyMonsterAttackBonusPower>(creature);
        SyncSingle<LilyMonsterSaveBonusPower>(creature);
        SyncSingle<LilyMonsterDcPower>(creature);

        // 奥斯提等宠物继承莉莉的 AC，宿主刷新时同步刷新其显示
        if (creature.Player?.PlayerCombatState?.Pets != null)
        {
            foreach (Creature pet in creature.Player.PlayerCombatState.Pets.ToList())
            {
                if (pet != null && pet.IsAlive && pet.CombatState != null)
                {
                    SyncSingle<LilyMonsterAcPower>(pet);
                    SyncSingle<LilyMonsterAttackBonusPower>(pet);
                    SyncSingle<LilyMonsterSaveBonusPower>(pet);
                    SyncSingle<LilyMonsterDcPower>(pet);
                }
            }
        }
    }

    private static void SyncSingle<TPower>(Creature creature) where TPower : LilyMonsterStatPowerBase
    {
        TPower? existing = creature.GetPower<TPower>();
        if (existing == null)
        {
            TPower probe = (TPower)ModelDb.Power<TPower>().ToMutable();
            int val = probe.ComputeValue(creature);
            if (val == 0)
            {
                return;
            }
            probe.ApplyInternal(creature, val, silent: true);
        }
        else
        {
            int val = existing.ComputeValue(creature);
            if (val == 0)
            {
                existing.RemoveInternal();
            }
            else if (existing.Amount != val)
            {
                existing.SetAmount(val, silent: true);
            }
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.ApplyPowerInternal))]
    private static class RefreshOnApplyPowerPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance, PowerModel power)
        {
            if (power is LilyMonsterStatPowerBase or LilyAdvantagePower)
            {
                return;
            }
            Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.RemovePowerInternal))]
    private static class RefreshOnRemovePowerPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance, PowerModel power)
        {
            if (power is LilyMonsterStatPowerBase or LilyAdvantagePower)
            {
                return;
            }
            Refresh(__instance);
        }
    }
}

public sealed class LilyMonsterAcPower : LilyMonsterStatPowerBase
{
    public override string CustomPackedIconPath => "res://lily/images/powers/ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override int ComputeValue(Creature creature) => LilyStatService.GetArmorClass(creature);
}

public sealed class LilyMonsterAttackBonusPower : LilyMonsterStatPowerBase
{
    public override string CustomPackedIconPath => "res://lily/images/powers/atk_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override int ComputeValue(Creature creature) => LilyStatService.GetAttackBonus(creature);
}

public sealed class LilyMonsterSaveBonusPower : LilyMonsterStatPowerBase
{
    public override string CustomPackedIconPath => "res://lily/images/powers/save_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override int ComputeValue(Creature creature) => LilyStatService.GetSaveBonus(creature);
}

public sealed class LilyMonsterDcPower : LilyMonsterStatPowerBase
{
    public override string CustomPackedIconPath => "res://lily/images/powers/dc_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override int ComputeValue(Creature creature) => LilyStatService.GetDcModifier(creature);
}
