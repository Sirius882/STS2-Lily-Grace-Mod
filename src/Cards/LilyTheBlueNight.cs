using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Monsters;
using Lily.Powers;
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
/// 73. The Blue Night（蓝色的夜晚）：罕见能力，1 费，专注；
/// 每当针对你的攻击检定失手时，下回合额外获得 1 点能量；升级后打出时本场战斗额外获得 +2 AC。
/// </summary>
public sealed class LilyTheBlueNight : LilyCardModel
{
    public sealed class BlueNightFocusEffect : ILilyFocusEffect
    {
        private readonly CardModel _sourceCard;

        public BlueNightFocusEffect(CardModel sourceCard)
        {
            _sourceCard = sourceCard;
        }

        public string EffectId => "LILY-BLUE_NIGHT";
        public string DisplayName => ModelDb.Card<LilyTheBlueNight>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            LilyTbd3Power power = (LilyTbd3Power)ModelDb.Power<LilyTbd3Power>().ToMutable();
            power.BindFocus(this);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, owner, 1m, owner, _sourceCard);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            LilyTbd3Power? power = owner.GetPowerInstances<LilyTbd3Power>()
                .FirstOrDefault(p => p.BoundFocusEffect == this);
            if (power != null)
            {
                await PowerCmd.Remove(power);
            }
        }
    }

    public LilyTheBlueNight()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyTheBlueNight.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = IsUpgraded
                ? LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS", "LILY-ARMOR_CLASS").ToList()
                : LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS").ToList();
            tips.Add(HoverTipFactory.ForEnergy(this));
            return tips;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
        }
        await LilyFocusSystem.StartFocusAsync(Owner.Creature, new BlueNightFocusEffect(this));
    }
}
