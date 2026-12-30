using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 教科书（罕见遗物）：
/// 当你在战斗中魅力检定失败时，下一次战斗中魅力检定加值 +2（可跨战斗累计）。
/// 当你在战斗中魅力检定成功时清零。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class Textbook : CustomRelicModel, ILilyRollBonusProvider
{
    public const int FailureBonusStep = 2;

    private int _accumulatedBonus;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override bool ShowCounter => true;

    public override int DisplayAmount => AccumulatedBonus;

    [SavedProperty]
    public int AccumulatedBonus
    {
        get => _accumulatedBonus;
        set
        {
            AssertMutable();
            _accumulatedBonus = Math.Max(0, value);
            if (DynamicVars.ContainsKey("Bonus"))
            {
                DynamicVars["Bonus"].BaseValue = _accumulatedBonus;
            }
            InvokeDisplayAmountChanged();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Bonus", 0) };

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        return IsMutable && Owner != null && player == Owner ? AccumulatedBonus : 0;
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return (0, 0);
        }
        int bonus = AccumulatedBonus;
        return (bonus, bonus);
    }

    public static void OnCharismaInBattleResolved(Player lily, bool success)
    {
        foreach (Textbook textbook in lily.Relics.OfType<Textbook>())
        {
            if (success)
            {
                if (textbook.AccumulatedBonus > 0)
                {
                    textbook.AccumulatedBonus = 0;
                    textbook.Flash();
                }
            }
            else
            {
                textbook.AccumulatedBonus += FailureBonusStep;
                textbook.Flash();
            }
        }
    }
}
