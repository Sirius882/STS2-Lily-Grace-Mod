using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Powers;

/// <summary>
/// 总层数是基础值和当前来源的投影。只同步计数显示，不再触发第二次减益、人工制品或豁免。
/// </summary>
public sealed class LilyAdvantagePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => true;
    public override string CustomPackedIconPath => "res://lily/images/powers/advantage_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    internal static void Refresh(Creature creature)
    {
        if (creature.IsDead || creature.CombatState == null) return;
        int total = LilyStatService.CalculateAdvantageLayers(creature);
        var counter = creature.GetPower<LilyAdvantagePower>();
        if (total == 0)
            counter?.RemoveInternal();
        else if (counter == null)
            ModelDb.Power<LilyAdvantagePower>().ToMutable().ApplyInternal(creature, total, silent: true);
        else
            counter.SetAmount(total, silent: true);
    }
}

public abstract class LilyAdvantageEffect : CustomPowerModel, ILilyAdvantageLayers
{
    public abstract int AdvantageLayers { get; }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        LilyAdvantagePower.Refresh(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        LilyAdvantagePower.Refresh(oldOwner);
        return Task.CompletedTask;
    }
}
