using System;
using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Relics;

internal static class VeilRelicHelpers
{
    internal static IEnumerable<IHoverTip> BuildCharismaTips()
    {
        LocString title = new("static_hover_tips", "LILY-CHARISMA_CHECK.title");
        LocString desc = new("static_hover_tips", "LILY-CHARISMA_CHECK.description");
        if (title.Exists() && desc.Exists())
        {
            return new IHoverTip[] { new HoverTip(title, desc) };
        }
        return Array.Empty<IHoverTip>();
    }

    internal static int CountLivingSummonedAllies(Player owner)
    {
        if (!CombatManager.Instance.IsInProgress)
        {
            return 0;
        }
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null)
        {
            return 0;
        }

        int count = 0;
        foreach (Creature ally in combatState.Allies)
        {
            if (ally.IsAlive &&
                ally.PetOwner == owner &&
                (LilySummonSystem.IsSummonedAlly(ally) || LilySummonSystem.IsPhantomAlly(ally)))
            {
                count++;
            }
        }
        return count;
    }
}

/// <summary>
/// 白色头纱：场上每有一名存活的己方召唤友方，使你的魅力检定加值 +1。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class WhiteVeil : CustomRelicModel, ILilyRollBonusProvider
{
    public const int BonusPerSummonedAlly = 1;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => VeilRelicHelpers.BuildCharismaTips();

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return 0;
        }
        return BonusPerSummonedAlly * VeilRelicHelpers.CountLivingSummonedAllies(player);
    }
}

/// <summary>
/// 黑色头纱（盛放的百合替换白色头纱后的强化面纱）：场上每有一名存活的己方召唤友方，使你的魅力检定加值 +2。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class BlackVeil : CustomRelicModel, ILilyRollBonusProvider
{
    public const int BonusPerSummonedAlly = 2;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => VeilRelicHelpers.BuildCharismaTips();

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return 0;
        }
        return BonusPerSummonedAlly * VeilRelicHelpers.CountLivingSummonedAllies(player);
    }
}
