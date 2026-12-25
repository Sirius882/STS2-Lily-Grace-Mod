using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 48. Meta, Owner of Somnoire（“心之集域”主人梅塔）：稀有技能，0 费，消耗；
/// 放逐所有可召唤安魂遗物与场上召唤友军；每放逐 1 个，本场战斗获得 +4（升级后 +5）AC、+1 优势、
/// 魅力检定 +1d4（升级后 +1d6），并将队列中 1 颗骰子（从最右侧起）设为 0（黄金零骰）。
/// 若放逐数为 0，改为本回合获得 6（升级后 8）AC 并抽 1（升级后 2）张牌。
/// </summary>
public sealed class LilyMetaOwnerOfSomnoire : LilyCardModel
{
    public LilyMetaOwnerOfSomnoire()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMetaOwnerOfSomnoire.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Ac", 4),
            new IntVar("DiceSides", 4),
            new IntVar("FallbackAc", 6),
            new IntVar("FallbackDraw", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-ADVANTAGE", "LILY-CHARISMA_CHECK", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["Ac"].UpgradeValueBy(1m);
        DynamicVars["DiceSides"].UpgradeValueBy(2m);
        DynamicVars["FallbackAc"].UpgradeValueBy(2m);
        DynamicVars["FallbackDraw"].UpgradeValueBy(1m);
    }

    public static int CountBanishableEntities(Player owner)
    {
        HashSet<LilyCapturedEnemyRelic> relics = owner.Relics.OfType<LilyCapturedEnemyRelic>().ToHashSet();
        int count = relics.Count;
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState != null)
        {
            foreach (Creature ally in combatState.Allies.Where(a => a.IsAlive))
            {
                if (LilySummonSystem.IsSummonedAlly(ally))
                {
                    LilyCapturedEnemyRelic? src = ally.GetPower<LilySummonedAllyPower>()?.SourceRelic;
                    if (src == null || !relics.Contains(src))
                    {
                        if (ally.PetOwner == owner)
                        {
                            count++;
                        }
                    }
                }
                else if ((LilySummonSystem.IsAllySpawnedMinion(ally) || LilySummonSystem.IsPhantomAlly(ally)) &&
                         ally.PetOwner == owner)
                {
                    count++;
                }
            }
        }
        return count;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        HashSet<LilyCapturedEnemyRelic> capturedRelics = Owner.Relics.OfType<LilyCapturedEnemyRelic>().ToHashSet();
        int banishedCount = capturedRelics.Count;

        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState != null)
        {
            // 1. 移除场上所有已召唤友方（安魂召唤物、其衍生物与旧友幻影）
            foreach (Creature ally in combatState.Allies.Where(a => a.IsAlive).ToList())
            {
                if (LilySummonSystem.IsSummonedAlly(ally))
                {
                    LilyCapturedEnemyRelic? src = ally.GetPower<LilySummonedAllyPower>()?.SourceRelic;
                    if ((src == null || !capturedRelics.Contains(src)) && ally.PetOwner == Owner)
                    {
                        banishedCount++;
                    }
                    await LilySummonSystem.CollapseSummonedAllyAsync(ally);
                }
                else if (LilySummonSystem.IsAllySpawnedMinion(ally) && ally.PetOwner == Owner)
                {
                    banishedCount++;
                    await LilySummonSystem.DespawnPhantomAllyAsync(ally, removeIfDead: true);
                }
                else if (LilySummonSystem.IsPhantomAlly(ally) && ally.PetOwner == Owner)
                {
                    banishedCount++;
                    await LilyFocusSystem.EndFocusAsync(Owner.Creature, interrupted: false);
                    if (combatState.ContainsCreature(ally))
                    {
                        await LilySummonSystem.DespawnPhantomAllyAsync(ally, removeIfDead: true);
                    }
                }
            }
        }

        // 2. 放逐所有可召唤安魂遗物
        foreach (LilyCapturedEnemyRelic relic in capturedRelics.ToList())
        {
            await RelicCmd.Remove(relic);
        }

        // 3. 若放逐数为 0，改为本回合获得 6/8 AC 并抽 1/2 张牌
        if (banishedCount <= 0)
        {
            int fallbackAc = IsUpgraded ? 8 : 6;
            int fallbackDraw = IsUpgraded ? 2 : 1;
            await PowerCmd.Apply<LilyMetaSomnoireTurnAcPower>(choiceContext, Owner.Creature, fallbackAc, Owner.Creature, this);
            await CardPileCmd.Draw(choiceContext, fallbackDraw, Owner);
            return;
        }

        int acPerBanish = IsUpgraded ? 5 : 4;
        int diceSides = IsUpgraded ? 6 : 4;

        await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, Owner.Creature, banishedCount * acPerBanish, Owner.Creature, this);
        await PowerCmd.Apply<LilyPersistentAdvantagePower>(choiceContext, Owner.Creature, banishedCount, Owner.Creature, this);

        LilyMetaSomnoireCharismaPower? existing = Owner.Creature.GetPower<LilyMetaSomnoireCharismaPower>();
        if (existing != null)
        {
            existing.AddDice(banishedCount, diceSides);
            await PowerCmd.Apply(choiceContext, existing, Owner.Creature, banishedCount, Owner.Creature, this);
        }
        else
        {
            LilyMetaSomnoireCharismaPower power = (LilyMetaSomnoireCharismaPower)ModelDb
                .Power<LilyMetaSomnoireCharismaPower>()
                .ToMutable();
            power.AddDice(banishedCount, diceSides);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, banishedCount, Owner.Creature, this);
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            await queue.SetRightmostToZeroAsync(choiceContext, banishedCount, Owner.Creature);
        }
    }
}
