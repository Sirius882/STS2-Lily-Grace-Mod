using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 35. Bottled Portent（瓶中预言）：稀有能力，1 费（升级后固有）；
/// 每轮开始时清空上一轮托盘并掷出 2（升级后 3）颗 d20 放入托盘；
/// 本轮任意时刻（含敌方回合攻击间隙）可与 10 颗预掷骰队列中任意槽位交换，被换出的队列骰存回原托盘槽位；每回合最多交换 2（升级后 3）次。
/// </summary>
public sealed class LilyBottledPortent : LilyCardModel
{
    public LilyBottledPortent()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBottledPortent.webp";

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyBottledPortentPower? existing = Owner.Creature.GetPower<LilyBottledPortentPower>();
        if (existing != null)
        {
            existing.AddPlayStack(IsUpgraded);
            existing.TriggerFlash();
        }
        else
        {
            LilyBottledPortentPower power = (LilyBottledPortentPower)ModelDb.Power<LilyBottledPortentPower>().ToMutable();
            power.AddPlayStack(IsUpgraded);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}
