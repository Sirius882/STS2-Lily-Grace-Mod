using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Powers;

/// <summary>
/// 永久优势增益（花满梦土、小黑、万家灯火等）：在本场战斗中永久增加 +{Amount} 优势层数。
/// </summary>
public sealed class LilyPersistentAdvantagePower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/persistent_advantage_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public override int AdvantageLayers => Amount;
}

/// <summary>
/// 小白的免费施放（Ivory Gatekeeper）：你打出的下一张非 X 费牌不消耗能量（持续至打出下一张牌或战斗结束；仍需正常支付调香瓶）。
/// </summary>
public sealed class LilyFreeNextCardPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/free_next_card_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    private bool AppliesToCard(CardModel card) =>
        IsMutable &&
        Amount > 0 &&
        card.Owner.Creature == Owner &&
        !card.EnergyCost.CostsX &&
        card.Pile?.Type is PileType.Hand or PileType.Play;

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (!AppliesToCard(card))
        {
            modifiedCost = originalCost;
            return false;
        }
        modifiedCost = 0m;
        return true;
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.PlayIndex == 0 && AppliesToCard(cardPlay.Card))
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

/// <summary>
/// 梦铃的祷声（Dreambell Chime）：本轮内所有调香瓶消耗 -{Amount}。
/// </summary>
public sealed class LilyMendAndCleansePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/mend_and_cleanse_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Lily.Relics.PerfumeBlendingBottle.NotifyHandVisualsChanged(Owner?.Player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        Lily.Relics.PerfumeBlendingBottle.NotifyHandVisualsChanged(oldOwner?.Player);
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// 幻梦调和 DC 增益（Dream Blend）：本场战斗中技能豁免 DC 永久 +{Amount}。
/// </summary>
public sealed class LilyDreamBlendPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/dream_blend_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetDcModifierBonus(Creature owner) => IsMutable && owner == Owner ? Amount : 0;
}

/// <summary>
/// 终焉的百合花（Ender Lilies）：将 AC 最低下限提升至 {Amount}（取所有加成总和与 {Amount} 的较大值）。
/// </summary>
public sealed class LilyDreambellChimePower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/dreambell_chime_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetArmorClassFloor(Creature owner) => IsMutable && owner == Owner ? Amount : 0;
}

/// <summary>
/// 银河铁道之夜（Night Train to the Stars）：每轮开始时若你的优势层数严格大于所有存活敌人，则每层获得 1d4 点能量。
/// </summary>
public sealed class LilyWovenFairytalePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/night_train_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public override async Task AfterEnergyReset(Player player)
    {
        if (!IsMutable || Owner.CombatState == null || Owner.IsDead || player != Owner.Player)
        {
            return;
        }
        if (CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
        {
            return;
        }

        List<Creature> enemies = Owner.CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        int lilyAdv = LilyStatService.GetAdvantage(Owner);
        int maxEnemyAdv = enemies.Max(e => LilyStatService.GetAdvantage(e));
        if (lilyAdv <= maxEnemyAdv)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(Owner.CombatState.RunState);
        int energy = 0;
        int stacks = Math.Max(1, Amount);
        for (int i = 0; i < stacks; i++)
        {
            energy += rng.NextInt(1, 5);
        }

        if (energy > 0)
        {
            Flash();
            await PlayerCmd.GainEnergy(energy, player);
        }
    }
}

/// <summary>
/// 脱下蓝色军装的黎明（Dawn Sheds Its Blue）：基础「防御」牌获得的 AC 额外 +{Amount}（2 / 3）。
/// </summary>
public sealed class LilyPhantasmEndPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/phantasm_end_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}
