using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 凋零的百合（莉莉初始遗物）：
/// - 拾取时获得 调香瓶、白色头纱、安魂 与 大西洋雪松；
/// - 进入休息处时回复最大生命值的 15%；
/// - 可通过 奥罗巴斯之触（Touch of Orobas）升级为 盛放的百合。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class WitheredLily : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    private bool _kitGranted;

    [SavedProperty]
    public bool KitGranted
    {
        get => _kitGranted;
        set
        {
            AssertMutable();
            _kitGranted = value;
        }
    }

    public override RelicModel GetUpgradeReplacement() => ModelDb.Relic<LilyInFullBloom>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = new();
            tips.AddRange(HoverTipFactory.FromRelic<PerfumeBlendingBottle>());
            tips.AddRange(HoverTipFactory.FromRelic<WhiteVeil>());
            tips.AddRange(HoverTipFactory.FromRelic<Requiem>());
            tips.AddRange(HoverTipFactory.FromRelic<AtlasCedar>());
            return tips;
        }
    }

    public void MarkKitGranted()
    {
        KitGranted = true;
    }

    public List<RelicModel> BuildMissingStarterKitRelics(Player player)
    {
        List<RelicModel> kit = new();
        if (!player.Relics.OfType<PerfumeBlendingBottle>().Any())
        {
            kit.Add(ModelDb.Relic<PerfumeBlendingBottle>().ToMutable());
        }
        if (!player.Relics.OfType<WhiteVeil>().Any() && !player.Relics.OfType<BlackVeil>().Any())
        {
            kit.Add(ModelDb.Relic<WhiteVeil>().ToMutable());
        }
        if (!player.Relics.OfType<Requiem>().Any())
        {
            kit.Add(ModelDb.Relic<Requiem>().ToMutable());
        }
        if (!player.Relics.OfType<AtlasCedar>().Any())
        {
            kit.Add(ModelDb.Relic<AtlasCedar>().ToMutable());
        }
        return kit;
    }

    public override async Task AfterObtained()
    {
        await EnsureStarterKitGrantedAsync();
    }

    public async Task EnsureStarterKitGrantedAsync()
    {
        if (KitGranted || Owner == null)
        {
            return;
        }

        List<RelicModel> kit = BuildMissingStarterKitRelics(Owner);
        KitGranted = true;
        Flash();

        foreach (RelicModel relic in kit)
        {
            await RelicCmd.Obtain(relic, Owner);
        }
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner == null || Owner.Creature.IsDead)
        {
            return;
        }

        if (room.RoomType == RoomType.RestSite)
        {
            decimal heal = Math.Floor(Owner.Creature.MaxHp * 0.15m);
            if (heal > 0m)
            {
                Flash();
                await CreatureCmd.Heal(Owner.Creature, heal);
            }
        }
    }
}
