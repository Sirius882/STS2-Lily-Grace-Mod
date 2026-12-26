using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// Delayed Call（延迟的钟声）：罕见技能，1 费，消耗 2 瓶调香瓶；
/// 专注（至多持续 3 回合）。初始蓄积 8d6（升级后 8d8）点伤害；每个己方回合开始时追加 4d6（升级后 5d6）。
/// 此专注因任何原因结束时，对所有存活敌人造成全部蓄积伤害，豁免 DC 15（升级后 16）。
/// </summary>
public sealed class LilyDelayedCall : LilyCardModel
{
    public sealed class DelayedCallFocusEffect : ILilyFocusEffect
    {
        private readonly int _baseDiceCount;
        private readonly int _baseDiceSides;
        private readonly int _growthDiceCount;
        private readonly int _growthDiceSides;
        private readonly int _durationTurns;
        private readonly int _baseDc;
        private readonly CardModel _sourceCard;

        public DelayedCallFocusEffect(
            int baseDiceCount,
            int baseDiceSides,
            int growthDiceCount,
            int growthDiceSides,
            int durationTurns,
            int baseDc,
            CardModel sourceCard)
        {
            _baseDiceCount = baseDiceCount;
            _baseDiceSides = baseDiceSides;
            _growthDiceCount = growthDiceCount;
            _growthDiceSides = growthDiceSides;
            _durationTurns = durationTurns;
            _baseDc = baseDc;
            _sourceCard = sourceCard;
        }

        public string EffectId => "DELAYED_CALL";
        public string DisplayName => ModelDb.Card<LilyDelayedCall>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            LilyDelayedCallPower power = (LilyDelayedCallPower)ModelDb.Power<LilyDelayedCallPower>().ToMutable();
            power.Configure(
                _baseDiceCount,
                _baseDiceSides,
                _growthDiceCount,
                _growthDiceSides,
                _baseDc,
                _sourceCard,
                this);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, owner, _durationTurns, owner, _sourceCard);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            LilyDelayedCallPower? power = owner.GetPowerInstances<LilyDelayedCallPower>()
                .FirstOrDefault(p => p.BoundFocusEffect == this);
            if (power != null)
            {
                await power.DetonateAndRemoveAsync(owner);
            }
        }
    }

    public LilyDelayedCall()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 2;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDelayedCall.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Turns", 3),
            new IntVar("BaseDiceCount", 8),
            new IntVar("BaseDiceSides", 6),
            new IntVar("GrowthDiceCount", 4),
            new IntVar("GrowthDiceSides", 6),
            new IntVar("Dc", 15)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-FOCUS", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["BaseDiceSides"].UpgradeValueBy(2m);
        DynamicVars["GrowthDiceCount"].UpgradeValueBy(1m);
        DynamicVars["Dc"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        DelayedCallFocusEffect effect = new(
            baseDiceCount: 8,
            baseDiceSides: IsUpgraded ? 8 : 6,
            growthDiceCount: IsUpgraded ? 5 : 4,
            growthDiceSides: 6,
            durationTurns: 3,
            baseDc: IsUpgraded ? 16 : 15,
            sourceCard: this);

        await LilyFocusSystem.StartFocusAsync(Owner.Creature, effect, replaceSameEffectId: false);
    }
}
