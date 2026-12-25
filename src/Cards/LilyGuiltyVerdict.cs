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
/// 35. Guilty Verdict（有罪判决）：稀有技能，2 费（升级后 1 费），消耗 1 瓶调香瓶；
/// 结束本回合进入专注（未升级时专注检定 -2）；若撑过敌方 1 个回合未被打断，
/// 下回合开始时使目标眩晕 3 回合、易伤 3 层。
/// </summary>
public sealed class LilyGuiltyVerdict : LilyCardModel
{
    public sealed class EvilSentenceFocusEffect : ILilyFocusEffect
    {
        private readonly Creature _target;
        private readonly int _waitTurns;
        private readonly int _dazeRounds;
        private readonly int _vulnerableAmount;
        private readonly int _focusCheckPenalty;
        private readonly CardModel _sourceCard;

        public EvilSentenceFocusEffect(
            Creature target,
            int waitTurns,
            int dazeRounds,
            int vulnerableAmount,
            int focusCheckPenalty,
            CardModel sourceCard)
        {
            _target = target;
            _waitTurns = waitTurns;
            _dazeRounds = dazeRounds;
            _vulnerableAmount = vulnerableAmount;
            _focusCheckPenalty = focusCheckPenalty;
            _sourceCard = sourceCard;
        }

        public string EffectId => "EVIL_SENTENCE";
        public string DisplayName => ModelDb.Card<LilyGuiltyVerdict>().Title;

        public async Task OnFocusStartedAsync(Creature owner)
        {
            LilyEvilSentenceFocusPower power = (LilyEvilSentenceFocusPower)ModelDb.Power<LilyEvilSentenceFocusPower>().ToMutable();
            power.Configure(_target, _dazeRounds, _vulnerableAmount, _focusCheckPenalty, _sourceCard, this);
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, owner, _waitTurns, owner, _sourceCard);
        }

        public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
        {
            LilyEvilSentenceFocusPower? power = owner.GetPowerInstances<LilyEvilSentenceFocusPower>()
                .FirstOrDefault(p => p.BoundFocusEffect == this);
            if (power != null)
            {
                await PowerCmd.Remove(power);
            }
        }
    }

    public LilyGuiltyVerdict()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyGuiltyVerdict.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("EffectValue", 3) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-FOCUS").ToList();
            tips.Add(HoverTipFactory.FromPower<MegaCrit.Sts2.Core.Models.Powers.VulnerablePower>());
            tips.Add(HoverTipFactory.Static(StaticHoverTip.Stun));
            return tips;
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (cardPlay.Target.IsDead || !TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        EvilSentenceFocusEffect effect = new(
            cardPlay.Target,
            waitTurns: 1,
            dazeRounds: 3,
            vulnerableAmount: 3,
            focusCheckPenalty: IsUpgraded ? 0 : 2,
            sourceCard: this);

        await LilyFocusSystem.StartFocusAsync(Owner.Creature, effect);
        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }
}
