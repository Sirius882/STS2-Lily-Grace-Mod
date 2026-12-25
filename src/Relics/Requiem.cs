using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Powers;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Rooms;

namespace Lily.Relics;

/// <summary>
/// 安魂：使莉莉通过魅力检定的敌人转化为可携带的专属召唤遗物；
/// 战斗中右键消耗 1 能量（本场战斗首次召唤时抽 1 牌）召唤上场，己方回合右键已召唤遗物可收回；
/// 进入休息处时，所有友方遗物回复 2/5 最大生命值。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class Requiem : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    public override Task BeforeCombatStart()
    {
        if (Owner.Creature.CombatState is { } state)
        {
            foreach (var creature in state.Creatures.ToList()) LilyAdvantagePower.Refresh(creature);
            LilyMonsterStatPowerBase.RefreshAll(state);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCreatureAddedToCombat(Creature creature)
    {
        LilyAdvantagePower.Refresh(creature);
        LilyMonsterStatPowerBase.Refresh(creature);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power is ILilyAdvantageLayers && power.Owner != null) LilyAdvantagePower.Refresh(power.Owner);
        if (power is not LilyMonsterStatPowerBase && power.Owner != null) LilyMonsterStatPowerBase.Refresh(power.Owner);
        return Task.CompletedTask;
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            LocString title = new("static_hover_tips", "LILY-CHARISMA_CHECK.title");
            LocString desc = new("static_hover_tips", "LILY-CHARISMA_CHECK.description");
            if (title.Exists() && desc.Exists())
            {
                return new IHoverTip[] { new HoverTip(title, desc) };
            }
            return Array.Empty<IHoverTip>();
        }
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner == null || Owner.Creature.IsDead || room.RoomType != RoomType.RestSite)
        {
            return Task.CompletedTask;
        }

        List<LilyCapturedEnemyRelic> allies = Owner.Relics.OfType<LilyCapturedEnemyRelic>().ToList();
        bool anyHealed = false;
        foreach (LilyCapturedEnemyRelic captured in allies)
        {
            int healAmount = (int)Math.Floor(captured.CapturedMaxHp * 2m / 5m);
            if (healAmount > 0 && captured.StoredHp > 0 && captured.StoredHp < captured.CapturedMaxHp)
            {
                captured.UpdateStoredHp(captured.StoredHp + healAmount);
                anyHealed = true;
            }
        }
        if (anyHealed)
        {
            Flash();
        }
        return Task.CompletedTask;
    }
}
