using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace Lily.Relics;

/// <summary>
/// 盛放的百合（凋零的百合经 奥罗巴斯之触 升级后的专属形态）：
/// - 拾取时使调香瓶上限 +2，并将 白色头纱 替换为 黑色头纱（完整继承进度并触发 +5 积分）；
/// - 进入休息处时回复最大生命值的 20%；
/// - 进行魅力检定（CCbB / CCiB）时获得优势。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class LilyInFullBloom : CustomRelicModel, ILilyAdvantageProvider
{
    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = new();
            tips.AddRange(HoverTipFactory.FromRelic<BlackVeil>());
            tips.AddRange(HoverTipFactory.FromRelic<PerfumeBlendingBottle>());
            return tips;
        }
    }

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind)
    {
        return IsMutable && Owner != null && player == Owner && kind == LilyRollKind.CharismaCheck ? 1 : 0;
    }

    public override async Task AfterObtained()
    {
        if (Owner == null)
        {
            return;
        }

        Flash();

        PerfumeBlendingBottle? bottle = Owner.Relics.OfType<PerfumeBlendingBottle>().FirstOrDefault();
        if (bottle != null)
        {
            bottle.IncreaseMax(2);
        }

        WhiteVeil? whiteVeil = Owner.Relics.OfType<WhiteVeil>().FirstOrDefault();
        if (whiteVeil != null)
        {
            BlackVeil blackVeil = (BlackVeil)ModelDb.Relic<BlackVeil>().ToMutable();
            blackVeil.CopyProgressionFrom(whiteVeil);
            await RelicCmd.Replace(whiteVeil, blackVeil);
        }
        else if (!Owner.Relics.OfType<BlackVeil>().Any())
        {
            await RelicCmd.Obtain(ModelDb.Relic<BlackVeil>().ToMutable(), Owner);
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
            decimal heal = Math.Floor(Owner.Creature.MaxHp * 0.20m);
            if (heal > 0m)
            {
                Flash();
                await CreatureCmd.Heal(Owner.Creature, heal);
            }
        }
    }
}
