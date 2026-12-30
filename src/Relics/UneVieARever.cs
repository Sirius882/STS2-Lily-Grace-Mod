using System.Linq;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Relics;

/// <summary>
/// 用一生去梦（Une vie à rêver，稀有遗物）：
/// 在魅力检定与攻击命中检定（Attack Check）中获得 +1d10 加值；
/// 敌人进行的豁免检定 DC +1d10（每次检定前掷一次 d10 加在 DC 上）。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class UneVieARever : CustomRelicModel, ILilyRollBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    public bool AlreadyAppliesToAttackRoll => true;

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        return IsMutable && Owner != null && player == Owner ? rng.NextInt(1, 11) : 0;
    }

    public int RollAttackBonus(Player? player, Creature attacker, Rng rng)
    {
        return IsMutable && Owner != null && player != null && player == Owner ? rng.NextInt(1, 11) : 0;
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        return IsMutable && Owner != null && player == Owner ? (1, 10) : (0, 0);
    }

    public (int Min, int Max) GetAttackBonusRange(Player? player, Creature attacker)
    {
        return IsMutable && Owner != null && player != null && player == Owner ? (1, 10) : (0, 0);
    }

    public static (int Min, int Max) GetEnemySaveDcBonusRange(Player? asker)
    {
        if (asker == null)
        {
            return (0, 0);
        }
        int count = 0;
        foreach (UneVieARever _ in asker.Relics.OfType<UneVieARever>())
        {
            count++;
        }
        return (count, count * 10);
    }

    public static int RollEnemySaveDcBonus(Player? asker, Rng rng)
    {
        if (asker == null)
        {
            return 0;
        }
        int bonus = 0;
        foreach (UneVieARever relic in asker.Relics.OfType<UneVieARever>().ToList())
        {
            if (!relic.IsMutable)
            {
                continue;
            }
            relic.Flash();
            bonus += rng.NextInt(1, 11);
        }
        return bonus;
    }
}
