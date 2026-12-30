using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using Lily.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 安魂：使莉莉通过魅力检定的敌人转化为可携带的专属召唤遗物；
/// 战斗中右键消耗 1 能量（本场战斗首次召唤时抽 1 牌）召唤上场，己方回合右键已召唤遗物可收回；
/// 进入休息处时，所有友方遗物回复 2/5 最大生命值；
/// 同时永久记录并显示经白色头纱 / 黑色头纱收服敌人累计获得的魅力检定加值。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class Requiem : CustomRelicModel, ILilyRollBonusProvider
{
    private int _charismaBonus;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool ShowCounter => true;

    public override int DisplayAmount => CharismaBonus;

    [SavedProperty]
    public int CharismaBonus
    {
        get => _charismaBonus;
        set
        {
            AssertMutable();
            _charismaBonus = Math.Max(0, value);
            SyncDynamicVars();
            InvokeDisplayAmountChanged();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("CharismaBonus", 0)
        };

    protected override void AfterCloned()
    {
        base.AfterCloned();
        SyncDynamicVars();
    }

    public static Requiem? GetFor(Player? player)
    {
        return player?.Relics.OfType<Requiem>().FirstOrDefault();
    }

    public static int GetCharismaBonus(Player? player)
    {
        return GetFor(player)?.CharismaBonus ?? 0;
    }

    public static void AddCharismaBonus(Player? player, int delta)
    {
        if (player == null || delta <= 0)
        {
            return;
        }
        Requiem? requiem = GetFor(player);
        if (requiem == null || !requiem.IsMutable)
        {
            return;
        }
        requiem.CharismaBonus += delta;
        requiem.Flash();
        LilyVeilBase.RefreshAllForPlayer(player);
        Log.Info($"[Lily Requiem] Player {player.NetId} CharismaBonus +{delta} => {requiem.CharismaBonus}");
    }

    /// <summary>
    /// 供「祈愿」选项 B 调用：将持有者所有安魂可召唤遗物的储存生命值完全恢复至最大生命值。
    /// 注：安魂遗物仅在战斗外储存生命值，不储存负面状态；场上已召唤友方的负面状态由「祈愿」直接净化。
    /// </summary>
    public static Task<int> RestoreAllSummonableRelicsAsync(Player? player)
    {
        if (player == null)
        {
            return Task.FromResult(0);
        }

        List<LilyCapturedEnemyRelic> allies = player.Relics.OfType<LilyCapturedEnemyRelic>().ToList();
        int restoredCount = 0;
        foreach (LilyCapturedEnemyRelic captured in allies)
        {
            if (captured.CapturedMaxHp > 0 && captured.StoredHp < captured.CapturedMaxHp)
            {
                captured.UpdateStoredHp(captured.CapturedMaxHp);
                restoredCount++;
            }
        }

        if (restoredCount > 0)
        {
            GetFor(player)?.Flash();
            Log.Info($"[Lily Requiem] Restored {restoredCount} summonable relic(s) to full HP for player {player.NetId}.");
        }
        return Task.FromResult(restoredCount);
    }

    public void SyncDynamicVars()
    {
        if (DynamicVars.ContainsKey("CharismaBonus"))
        {
            DynamicVars["CharismaBonus"].BaseValue = _charismaBonus;
        }
    }

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return 0;
        }
        return CharismaBonus;
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        if (!IsMutable || Owner == null || player != Owner)
        {
            return (0, 0);
        }
        int bonus = CharismaBonus;
        return (bonus, bonus);
    }

    public override Task BeforeCombatStart()
    {
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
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
