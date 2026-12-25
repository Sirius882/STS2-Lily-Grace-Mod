using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 29. Miasma Cloud（毒药云）：稀有技能，2 费，消耗 1 瓶调香瓶；
/// 专注，本场战斗持续至专注被打断：自身优势层数 +1，每回合结束时对全体敌人造成 2d6（升级后 3d6）伤害（豁免 DC 14/16）。
/// </summary>
public sealed class LilyMiasmaCloud : LilyCardModel
{
    public sealed class MiasmaCloudFocusEffect : ILilyFocusEffect
    {
        private readonly int _diceCount;
        private readonly int _baseDc;
        private readonly CardModel _sourceCard;

        public MiasmaCloudFocusEffect(int diceCount, int baseDc, CardModel sourceCard)
        {
            _diceCount = diceCount;
            _baseDc = baseDc;
            _sourceCard = sourceCard;
        }

        public string EffectId => "MIASMA_CLOUD";
        public string DisplayName => ModelDb.Card<LilyMiasmaCloud>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            LilyMiasmaCloudPower power = (LilyMiasmaCloudPower)ModelDb.Power<LilyMiasmaCloudPower>().ToMutable();
            power.Configure(_diceCount, _baseDc, _sourceCard, this);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, owner, 1m, owner, _sourceCard);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            LilyMiasmaCloudPower? power = owner.GetPowerInstances<LilyMiasmaCloudPower>()
                .FirstOrDefault(p => p.BoundFocusEffect == this);
            if (power != null)
            {
                await PowerCmd.Remove(power);
            }
        }
    }

    public LilyMiasmaCloud()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMiasmaCloud.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 2),
            new IntVar("BaseDc", 14)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-PERFUME_BOTTLE", "LILY-FOCUS");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceCount"].UpgradeValueBy(1m);
        DynamicVars["BaseDc"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        int diceCount = IsUpgraded ? 3 : 2;
        int baseDc = IsUpgraded ? 16 : 14;
        MiasmaCloudFocusEffect effect = new(diceCount, baseDc, this);
        await LilyFocusSystem.StartFocusAsync(Owner.Creature, effect, replaceSameEffectId: true);
    }
}
